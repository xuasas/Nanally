using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VPet_Simulator.Core;

public static class AnimationCacheIdentity
{
    /// <summary>Names include ordering, duration-bearing names/durations, resolution and exact source bytes.</summary>
    public static string Name(int resolution, FileInfo[] frames, int[]? durations = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"nanally-sheet-v3\0{resolution}\0{frames.Length}\0"));
        var fileHashes = new Dictionary<string, byte[]>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < frames.Length; i++)
        {
            var frame = frames[i];
            string token = durations != null ? $"{durations[i]}\0" : $"{frame.Name}\0";
            hash.AppendData(Encoding.UTF8.GetBytes(token));
            if (!fileHashes.TryGetValue(frame.FullName, out var digest))
            {
                using var input = frame.OpenRead();
                digest = SHA256.HashData(input);
                fileHashes[frame.FullName] = digest;
            }
            hash.AppendData(digest);
        }
        return $"{resolution}_{System.Convert.ToHexString(hash.GetHashAndReset())}_{frames.Length}.png";
    }
}
