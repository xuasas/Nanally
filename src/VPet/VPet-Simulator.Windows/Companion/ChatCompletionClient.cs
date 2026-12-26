using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VPet_Simulator.Windows.Companion;

/// <summary>Transport adapter: no retries, tools or automatic background requests.</summary>
internal sealed class ChatCompletionClient : IDisposable
{
    private readonly HttpClient http;
    public ChatCompletionClient(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
        http.Timeout = Timeout.InfiniteTimeSpan;
    }

    public async Task<CompanionReply> CompleteAsync(CompanionOptions options, string key,
        IReadOnlyList<ChatMessage> messages, CancellationToken cancellation, Action<string>? onPartialText = null)
    {
        options.Validate();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        var endpoint = options.Endpoint();
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        if (!string.IsNullOrWhiteSpace(key)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        var bodyValues = new Dictionary<string, object>
        {
            ["model"] = options.Model, ["messages"] = messages, ["stream"] = options.EnableStreaming, ["max_tokens"] = options.MaxOutputTokens
        };
        if (options.DisableThinking &&
            (endpoint.Host.EndsWith(".aliyuncs.com", StringComparison.OrdinalIgnoreCase) ||
             options.Model.StartsWith("qwen", StringComparison.OrdinalIgnoreCase) ||
             options.Model.StartsWith("glm", StringComparison.OrdinalIgnoreCase)))
        {
            bodyValues["enable_thinking"] = false;
            bodyValues["preserve_thinking"] = false;
        }
        try
        {
            // Base64 histories can be tens of MiB. Keep serialization and UTF-8 encoding
            // off the WPF dispatcher; use the same cancellation generation as transport.
            request.Content = await Task.Run(() =>
            {
                timeout.Token.ThrowIfCancellationRequested();
                string json = JsonSerializer.Serialize(bodyValues);
                timeout.Token.ThrowIfCancellationRequested();
                return new StringContent(json, Encoding.UTF8, "application/json");
            }, timeout.Token).ConfigureAwait(false);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string? detail = await TryReadErrorMessageAsync(response, timeout.Token).ConfigureAwait(false);
                string messageText = detail != null
                    ? $"模型服务返回 HTTP {(int)response.StatusCode}：{detail}"
                    : $"模型服务返回 HTTP {(int)response.StatusCode}。请检查模型名称、密钥权限和服务地址。";
                throw new HttpRequestException(messageText, null, response.StatusCode);
            }
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            if (string.Equals(mediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            {
                return await ReadStreamAsync(stream, onPartialText, timeout.Token).ConfigureAwait(false);
            }
            using var buffer = new MemoryStream();
            byte[] block = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(block, timeout.Token).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + count > 1024 * 1024) throw new FormatException("模型回复过大，已停止接收。");
                buffer.Write(block, 0, count);
            }
            using var body = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            if (!body.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0 ||
                !choices[0].TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String)
                throw new FormatException("服务没有返回文字回复；本版不执行工具调用。");
            return ReplyProtocol.Parse(content.GetString()!);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { throw new TimeoutException("模型回复超时，请稍后重试。桌宠仍可正常互动。"); }
        catch (JsonException) { throw new FormatException("服务响应格式异常，请检查接口兼容性。"); }
    }

    private static async Task<CompanionReply> ReadStreamAsync(Stream stream, Action<string>? onPartialText, CancellationToken token)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        var fullContent = new StringBuilder();
        long totalChars = 0;
        int lastEmittedLength = 0;
        string? line;
        while ((line = await reader.ReadLineAsync(token).ConfigureAwait(false)) != null)
        {
            totalChars += line.Length + 1;
            if (totalChars > 1024 * 1024) throw new FormatException("模型回复过大，已停止接收。");
            if (line.Length == 0 || line[0] == ':') continue;
            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            string payload = line[5..].Trim();
            if (payload.Length == 0) continue;
            if (payload == "[DONE]") break;
            using var chunk = JsonDocument.Parse(payload);
            if (!chunk.RootElement.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0) continue;
            var first = choices[0];
            if (first.TryGetProperty("delta", out var delta) &&
                delta.ValueKind == JsonValueKind.Object &&
                delta.TryGetProperty("content", out var deltaContent) &&
                deltaContent.ValueKind == JsonValueKind.String)
            {
                fullContent.Append(deltaContent.GetString());
                if (onPartialText != null)
                {
                    string? partial = ReplyProtocol.TryExtractPartialText(fullContent.ToString());
                    if (partial != null && partial.Length > lastEmittedLength)
                    {
                        lastEmittedLength = partial.Length;
                        onPartialText(partial);
                    }
                }
            }
        }
        return ReplyProtocol.Parse(fullContent.ToString());
    }

    private static async Task<string?> TryReadErrorMessageAsync(HttpResponseMessage response, CancellationToken token)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var buffer = new MemoryStream();
            byte[] block = new byte[1024];
            int count;
            while (buffer.Length < 4096 && (count = await stream.ReadAsync(block.AsMemory(0, Math.Min(block.Length, 4096 - (int)buffer.Length)), token).ConfigureAwait(false)) > 0)
                buffer.Write(block, 0, count);
            if (buffer.Length == 0) return null;
            using var doc = JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
            string? msg = null;
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.Object &&
                    err.TryGetProperty("message", out var errMsg) && errMsg.ValueKind == JsonValueKind.String)
                    msg = errMsg.GetString();
                else if (doc.RootElement.TryGetProperty("message", out var topMsg) && topMsg.ValueKind == JsonValueKind.String)
                    msg = topMsg.GetString();
            }
            if (string.IsNullOrWhiteSpace(msg)) return null;
            string singleLine = string.Join(' ', msg.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return singleLine.Length > 160 ? singleLine[..160] + "…" : singleLine;
        }
        catch (Exception ex) when (ex is JsonException or IOException or OperationCanceledException)
        {
            return null;
        }
    }

    public void Dispose() => http.Dispose();
}
