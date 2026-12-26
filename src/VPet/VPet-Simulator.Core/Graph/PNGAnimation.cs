using LinePutScript;
using SkiaSharp;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using static VPet_Simulator.Core.IGraph;
using static VPet_Simulator.Core.Picture;

namespace VPet_Simulator.Core
{

    /// <summary>
    /// PNGAnimation.xaml 的交互逻辑
    /// </summary>
    public partial class PNGAnimation : IImageRun
    {
        /// <summary>
        /// 所有动画帧
        /// </summary>
        public List<Animation> Animations;
        /// <summary>
        /// 是否循环播放
        /// </summary>
        public bool IsLoop { get; set; }

        /// <summary>
        /// 动画信息
        /// </summary>
        public GraphInfo GraphInfo { get; private set; }

        /// <summary>
        /// 是否准备完成
        /// </summary>
        public bool IsReady { get; private set; } = false;

        public TaskControl? Control { get; set; }

        int nowid;
        /// <summary>
        /// 图片资源
        /// </summary>
        public string Path { get; set; } = "";
        private GraphCore GraphCore;
        private BitmapSource? SpriteSheetSource;
        private Int32Rect[]? FrameRects;
        private readonly object SpriteSheetLock = new object();
        private readonly object FrameCacheLock = new object();
        private BitmapSource?[]? FrameCache;
        private int FrameWidth;
        private int FrameHeight;
        public long LastUseTimeTicks = DateTime.UtcNow.Ticks;

        public bool IsFail { get; set; } = false;

        public string FailMessage { get; set; } = "";

        /// <summary>
        /// 新建 PNG 动画
        /// </summary>
        /// <param name="path">文件夹位置</param>
        /// <param name="paths">文件内容列表</param>
        /// <param name="isLoop">是否循环</param>
        /// <param name="frameDurations">可选的显式帧时长列表（毫秒）</param>
        public PNGAnimation(GraphCore graphCore, string path, FileInfo[] paths, GraphInfo graphinfo, bool isLoop = false, int[]? frameDurations = null)
        {
            Animations = new List<Animation>();
            IsLoop = isLoop;
            GraphInfo = graphinfo;
            GraphCore = graphCore;
            if (!GraphCore.CommConfig.ContainsKey("PA_Setup"))
            {
                GraphCore.CommConfig["PA_Setup"] = true;
                GraphCore.Dispatcher.Invoke(() =>
                {
                    GraphCore.CommUIElements["Image1.PNGAnimation"] = new System.Windows.Controls.Image() { Height = 500 };
                    GraphCore.CommUIElements["Image2.PNGAnimation"] = new System.Windows.Controls.Image() { Height = 500 };
                    GraphCore.CommUIElements["Image3.PNGAnimation"] = new System.Windows.Controls.Image() { Height = 500 }; // 多整个, 防止动画闪烁
                });
            }
            Task.Run(() => startup(path, paths, frameDurations));
        }

        public static void LoadGraph(GraphCore graph, FileSystemInfo path, ILine info)
        {
            string? framesSpec = info.GetString("frames");
            if (!string.IsNullOrWhiteSpace(framesSpec))
            {
                string baseDir = path is DirectoryInfo dir
                    ? dir.FullName
                    : System.IO.Path.GetDirectoryName(path.FullName)!;
                var entries = framesSpec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var frameFiles = new FileInfo[entries.Length];
                var durations = new int[entries.Length];
                for (int i = 0; i < entries.Length; i++)
                {
                    int sep = entries[i].LastIndexOf('@');
                    if (sep <= 0 || sep >= entries[i].Length - 1)
                        throw new InvalidDataException($"Invalid frames entry '{entries[i]}' in {path.FullName}");
                    string rel = entries[i].Substring(0, sep);
                    int ms = int.Parse(entries[i].Substring(sep + 1));
                    if (ms <= 0)
                        throw new InvalidDataException($"Invalid frame duration in '{entries[i]}' in {path.FullName}");
                    frameFiles[i] = new FileInfo(System.IO.Path.Combine(baseDir, rel));
                    durations[i] = ms;
                }
                if (frameFiles.Length == 0)
                    return;
                bool loopFrames = info[(gbol)"loop"];
                var frameAnim = new PNGAnimation(graph, baseDir, frameFiles, new GraphInfo(path, info), loopFrames, durations);
                graph.AddGraph(frameAnim);
                return;
            }
            if (!(path is DirectoryInfo p))
            {
                Picture.LoadGraph(graph, path, info);
                return;
            }
            var paths = p.GetFiles("*.png").OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
            if (paths.Length == 0)
            {
                return;
            }
            else if (paths.Length == 1)
            {
                Picture.LoadGraph(graph, paths[0], info);
                return;
            }

            bool isLoop = info[(gbol)"loop"];
            PNGAnimation pa = new PNGAnimation(graph, path.FullName, paths, new GraphInfo(path, info), isLoop);
            graph.AddGraph(pa);
        }

        /// <summary>
        /// 最大同时加载数
        /// </summary>
        public static int MaxLoadMemory = 2000;

        private (int width, int height) ComputeFrameSize(int srcWidth, int srcHeight, int frameCount)
        {
            int w = srcWidth;
            int h = srcHeight;
            if (w > GraphCore.Resolution)
            {
                w = GraphCore.Resolution;
                h = (int)(h * (GraphCore.Resolution / (double)srcWidth));
            }
            if (frameCount * w >= 60000)
            {//修复大长动画导致过长分辨率导致可能的报错
                w = 60000 / frameCount;
                h = (int)(srcHeight * (w / (double)srcWidth));
            }
            return (w, h);
        }

        private async Task startup(string path, FileInfo[] paths, int[]? frameDurations)
        {
            while (Function.MemoryUsage() > MaxLoadMemory)
            {
                await Task.Delay(100);
            }
            try
            {
                Path = System.IO.Path.Combine(GraphCore.CachePath, AnimationCacheIdentity.Name(GraphCore.Resolution, paths, frameDurations));
                var sem = GraphCore.SpriteSheetBuildLocks.GetOrAdd(Path, _ => new SemaphoreSlim(1, 1));
                await sem.WaitAsync();
                try
                {
                    if (File.Exists(Path))
                    {
                        using var cached = SKCodec.Create(Path);
                        if (cached == null) File.Delete(Path);
                    }
                    if (!File.Exists(Path))
                    {
                        var decoded = new ConcurrentDictionary<string, SKBitmap>(StringComparer.OrdinalIgnoreCase);
                        try
                        {
                            string firstFull = paths[0].FullName;
                            SKBitmap firstImage = SKBitmap.Decode(firstFull)
                                ?? throw new InvalidDataException($"Failed to decode PNG frame: {firstFull}");
                            decoded[firstFull] = firstImage;
                            (FrameWidth, FrameHeight) = ComputeFrameSize(firstImage.Width, firstImage.Height, paths.Length);
                            int w = FrameWidth;
                            int h = FrameHeight;

                            var remainingDistinct = paths
                                .Select(f => f.FullName)
                                .Where(f => !string.Equals(f, firstFull, StringComparison.OrdinalIgnoreCase))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToArray();
                            if (remainingDistinct.Length > 0)
                            {
                                Parallel.ForEach(remainingDistinct, fullPath =>
                                {
                                    var img = SKBitmap.Decode(fullPath)
                                        ?? throw new InvalidDataException($"Failed to decode PNG frame: {fullPath}");
                                    decoded[fullPath] = img;
                                });
                            }

                            using (var combinedBitmap = new SKBitmap(w * paths.Length, h))
                            using (var canvas = new SKCanvas(combinedBitmap))
                            {
                                for (int i = 0; i < paths.Length; i++)
                                {
                                    canvas.DrawBitmap(decoded[paths[i].FullName], new SKRect(w * i, 0, w * (i + 1), h));
                                }
                                using (var image = SKImage.FromBitmap(combinedBitmap))
                                using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
                                {
                                    string temporary = Path + ".tmp";
                                    try
                                    {
                                        using (var stream = File.Create(temporary)) data.SaveTo(stream);
                                        File.Move(temporary, Path, true);
                                    }
                                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                                }
                            }
                        }
                        finally
                        {
                            foreach (var bitmap in decoded.Values)
                                bitmap?.Dispose();
                        }
                    }
                }
                finally
                {
                    sem.Release();
                }
                if (FrameWidth == 0 || FrameHeight == 0)
                {
                    using var codec = SKCodec.Create(paths[0].FullName);
                    if (codec != null)
                    {
                        (FrameWidth, FrameHeight) = ComputeFrameSize(codec.Info.Width, codec.Info.Height, paths.Length);
                    }
                    else
                    {
                        using var firstImage = SKBitmap.Decode(paths[0].FullName);
                        (FrameWidth, FrameHeight) = ComputeFrameSize(firstImage.Width, firstImage.Height, paths.Length);
                    }
                }

                FrameRects = new Int32Rect[paths.Length];

                for (int i = 0; i < paths.Length; i++)
                {
                    FrameRects[i] = new Int32Rect(FrameWidth * i, 0, FrameWidth, FrameHeight);
                    int time;
                    if (frameDurations != null)
                    {
                        time = frameDurations[i];
                    }
                    else
                    {
                        var noExtFileName = System.IO.Path.GetFileNameWithoutExtension(paths[i].Name);
                        time = int.Parse(noExtFileName.Substring(noExtFileName.LastIndexOf('_') + 1));
                    }
                    Animations.Add(new Animation(this, time, i));
                }
                IsReady = true;
            }
            catch (Exception e)
            {
                IsFail = true;
                FailMessage = $"--PNGAnimation--{GraphInfo}--\nPath: {path}\n{e.Message}";
            }
        }

        /// <summary>
        /// 单帧动画
        /// </summary>
        public class Animation
        {
            private PNGAnimation parent;
            public int FrameIndex;
            ///// <summary>
            ///// 显示
            ///// </summary>
            //public Action Visible;
            ///// <summary>
            ///// 隐藏
            ///// </summary>
            //public Action Hidden;
            /// <summary>
            /// 帧时间
            /// </summary>
            public int Time;
            public Animation(PNGAnimation parent, int time, int frameIndex)//, Action hidden)
            {
                this.parent = parent;
                Time = time;
                //Visible = visible;
                //Hidden = hidden;
                FrameIndex = frameIndex;
            }
            /// <summary>
            /// 运行该图层
            /// </summary>
            /// <param name="Control">动画控制</param>
            /// <param name="This">显示的图层</param>
            public void Run(FrameworkElement This, TaskControl Control)
                => parent.RunLoopAsync(This, Control, FrameIndex).GetAwaiter().GetResult();
        }
        private async Task RunLoopAsync(FrameworkElement target, TaskControl control, int startIndex = 0)
        {
            int index = startIndex;
            while (true)
            {
                if (index < 0 || index >= Animations.Count)
                {
                    control.Type = TaskControl.ControlType.Status_Stoped;
                    control.EndAction?.Invoke();
                    return;
                }
                nowid = index;
                var anim = Animations[index];
                var frameSource = GetFrameSource(anim.FrameIndex);
                await target.Dispatcher.InvokeAsync(() =>
                {
                    if (target is System.Windows.Controls.Image image)
                    {
                        image.Source = frameSource;
                    }
                    target.Margin = new Thickness(0, 0, 0, 0);
                });
                await Task.Delay(anim.Time).ConfigureAwait(false);
                switch (control.Type)
                {
                    case TaskControl.ControlType.Stop:
                        control.EndAction?.Invoke();
                        return;
                    case TaskControl.ControlType.Status_Stoped:
                        return;
                    case TaskControl.ControlType.Status_Quo:
                    case TaskControl.ControlType.Continue:
                        index++;
                        if (index >= Animations.Count)
                        {
                            if (IsLoop)
                            {
                                index = 0;
                            }
                            else if (control.Type == TaskControl.ControlType.Continue)
                            {
                                control.Type = TaskControl.ControlType.Status_Quo;
                                index = 0;
                            }
                            else
                            {
                                control.Type = TaskControl.ControlType.Status_Stoped;
                                control.EndAction?.Invoke();
                                return;
                            }
                        }
                        break;
                }
            }
        }
        /// <summary>
        /// 从0开始运行该动画
        /// </summary>
        public void Run(Decorator parant, Action? EndAction = null)
        {
            Touch();
            if (!IsReady)
            {
                EndAction?.Invoke();
                return;
            }
            if (Control?.PlayState == true)
            {//如果当前正在运行,重置状态
                Control.Stop(() => Run(parant, EndAction));
                return;
            }
            nowid = 0;
            var NEWControl = new TaskControl(EndAction);
            Control = NEWControl;
            parant.Dispatcher.Invoke(() =>
            {
                if (parant.Tag == this)
                {
                    var existing = (System.Windows.Controls.Image)parant.Child;
                    _ = Task.Run(() => RunLoopAsync(existing, NEWControl));
                    return;
                }
                System.Windows.Controls.Image img;

                if (parant.Child == GraphCore!.CommUIElements["Image1.PNGAnimation"])
                {
                    img = (System.Windows.Controls.Image)GraphCore.CommUIElements["Image1.PNGAnimation"];
                }
                else if (parant.Child == GraphCore.CommUIElements["Image3.PNGAnimation"])
                {
                    img = (System.Windows.Controls.Image)GraphCore.CommUIElements["Image3.PNGAnimation"];
                }
                else
                {
                    img = (System.Windows.Controls.Image)GraphCore.CommUIElements["Image2.PNGAnimation"];
                    if (!ReferenceEquals(parant.Child, img))
                    {
                        if (img.Parent is not null)
                        {
                            img = (System.Windows.Controls.Image)GraphCore.CommUIElements["Image1.PNGAnimation"];
                        }

                        if (!ReferenceEquals(parant.Child, img))
                        {
                            if (img.Parent is Decorator oldParent)
                                oldParent.Child = null;
                            parant.Child = img;
                        }
                    }
                }
                parant.Tag = this;
                img.Source = GetFrameSource(0);
                img.Width = 500;
                _ = Task.Run(() => RunLoopAsync(img, NEWControl));
            });
        }
        /// <summary>
        /// 指定图像图像控件准备运行该动画
        /// </summary>
        /// <param name="img">用于显示的Image</param>
        /// <param name="EndAction">结束动画</param>
        /// <returns>准备好的线程</returns>
        public Task Run(System.Windows.Controls.Image img, Action? EndAction = null)
        {
            Touch();
            if (!IsReady)
            {
                EndAction?.Invoke();
                return Task.CompletedTask;
            }
            if (Control?.PlayState == true)
            {//如果当前正在运行,重置状态
                Control.EndAction = null;
                Control.Type = TaskControl.ControlType.Stop;
            }
            nowid = 0;
            var control = new TaskControl(EndAction);
            Control = control;
            return img.Dispatcher.Invoke(() =>
            {
                if (img.Tag == this)
                {
                    return new Task(() => _ = RunLoopAsync(img, control));
                }
                img.Tag = this;
                img.Source = GetFrameSource(0);
                img.Width = 500;
                return new Task(() => _ = RunLoopAsync(img, control));
            });
        }

        private BitmapSource? GetFrameSource(int frameIndex)
        {
            Touch();
            EnsureSpriteSheetLoaded();
            if (FrameRects == null || frameIndex < 0 || frameIndex >= FrameRects.Length || SpriteSheetSource == null)
                return null;
            lock (FrameCacheLock)
            {
                if (FrameCache == null || FrameCache.Length != FrameRects.Length)
                    FrameCache = new BitmapSource?[FrameRects.Length];
                var cached = FrameCache[frameIndex];
                if (cached != null)
                    return cached;
                var frame = new CroppedBitmap(SpriteSheetSource, FrameRects[frameIndex]);
                frame.Freeze();
                FrameCache[frameIndex] = frame;
                return frame;
            }
        }

        private void EnsureSpriteSheetLoaded()
        {
            if (SpriteSheetSource != null)
                return;
            lock (SpriteSheetLock)
            {
                if (SpriteSheetSource != null)
                    return;
                BitmapImage spriteSheet = new BitmapImage();
                spriteSheet.BeginInit();
                spriteSheet.CacheOption = BitmapCacheOption.OnDemand;
                spriteSheet.CreateOptions = BitmapCreateOptions.DelayCreation;
                spriteSheet.UriSource = new Uri(Path);
                spriteSheet.EndInit();
                spriteSheet.Freeze();
                SpriteSheetSource = spriteSheet;
            }
        }
        /// <summary>
        /// 修改最后使用时间为当前时间，以便在清理空闲缓存时判断是否需要清理
        /// </summary>
        public void Touch() => Interlocked.Exchange(ref LastUseTimeTicks, DateTime.UtcNow.Ticks);


        public void CleanupIdleCache(long cleanTicks)
        {
            if (Control?.PlayState == true)
                return;
            if (SpriteSheetSource == null)
                return;
            long lastUse = Interlocked.Read(ref LastUseTimeTicks);
            if (cleanTicks < lastUse)
                return;

            lock (SpriteSheetLock)
            {
                SpriteSheetSource = null;
            }
            lock (FrameCacheLock)
            {
                FrameCache = null;
            }
        }

        public void Dispose()
        {
            Animations.Clear();
            FrameRects = [];
            lock (SpriteSheetLock)
            {
                SpriteSheetSource = null;
            }
            lock (FrameCacheLock)
            {
                FrameCache = null;
            }
            //GraphCore = null;
        }
    }
}
