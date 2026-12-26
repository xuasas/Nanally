using LinePutScript;
using LinePutScript.Converter;
using LinePutScript.Dictionary;
using LinePutScript.Localization.WPF;
using Panuon.WPF.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using VPet_Simulator.Core;
using VPet_Simulator.Windows.Interface;
using static VPet_Simulator.Core.GraphHelper;
using static VPet_Simulator.Core.GraphInfo;
using static VPet_Simulator.Windows.Interface.Food;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using ContextMenu = System.Windows.Forms.ContextMenuStrip;
using Image = System.Windows.Controls.Image;
using Line = LinePutScript.Line;
using MenuItem = System.Windows.Forms.ToolStripMenuItem;
using MessageBox = System.Windows.MessageBox;
using Timer = System.Timers.Timer;
using ToolBar = VPet_Simulator.Core.ToolBar;

namespace VPet_Simulator.Windows
{
    public partial class MainWindow : IMainWindow
    {
        private Image? hashcheckimg;
        private BuffViewer? buffViewer;

        /// <summary>
        /// 关闭该玩家的HashCheck检查
        /// 如果你的mod属于作弊mod/有作弊内容,请在作弊前调用这个方法
        /// </summary>
        public void HashCheckOff()
        {
            HashCheck = false;
        }
        /// <summary>
        /// 存档 Hash检查 是否通过
        /// </summary>
        public bool HashCheck
        {
            get => GameSavesData.HashCheck;
            set
            {
                if (!value)
                {
                    GameSavesData.HashCheckOff();
                }
                Main?.Dispatcher.Invoke(() =>
                {
                    if (Main.ToolBar != null && buffViewer == null)
                    {
                        buffViewer = new BuffViewer(this);
                        Main.ToolBar.gdPanel.Children.Add(buffViewer.Entry);
                    }
                    // HashCheck 图标隐藏后，增减益移到面板最右侧。
                    if (buffViewer != null)
                        buffViewer.Entry.Margin = new Thickness(0, 0, GameSavesData.HashCheck ? 70 : 0, 0);
                    if (GameSavesData.HashCheck)
                    {
                        if (hashcheckimg == null)
                        {
                            hashcheckimg = new Image();
                            int hours = GameSavesData.Statistics[(gint)"stat_total_time"] / 3600;

                            if (hours < 10)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash.png");
                            else if (hours < 50)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash0.png");
                            else if (hours < 100)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash1.png");
                            else if (hours < 200)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash2.png");
                            else if (hours < 500)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash3.png");
                            else if (hours < 1000)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash4.png");
                            else if (hours < 2000)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash5.png");
                            else if (hours < 5000)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash6.png");
                            else if (hours < 10000)
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash7.png");
                            else
                                hashcheckimg.Source = ImageResources.NewSafeBitmapImage("pack://application:,,,/Res/hash8.png");


                            hashcheckimg.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
                            hashcheckimg.ToolTip = "是没有修改过存档/使用超模MOD的玩家专属标志".Translate() + ' ' + ((int)(Math.Sqrt(hours))).ToString("X");
                            hashcheckimg.Width = 64;
                            hashcheckimg.Height = 64;
                            Grid.SetColumn(hashcheckimg, 4);
                            Grid.SetRowSpan(hashcheckimg, 2);
                            if (Main.ToolBar != null)
                                Main.ToolBar.gdPanel.Children.Add(hashcheckimg);
                        }
                    }
                    else
                    {
                        if (hashcheckimg != null)
                        {
                            if (Main.ToolBar != null)
                                Main.ToolBar.gdPanel.Children.Remove(hashcheckimg);
                            hashcheckimg = null;
                        }
                    }
                });

            }
        }
        /// <summary>
        /// 游戏加载
        /// </summary>
        public void GameInitialization()
        {
            Console.SetOut(new ConsoleRedirectWriter(ActivityLogs));

            Console.WriteLine($"Nanally Desktop Pet {Version}");

            App.MainWindows.Add(this);
            try
            {
                //加载游戏设置
                if (new FileInfo(ExtensionValue.BaseDirectory + @$"\Setting{PrefixSave}.lps").Exists)
                {
                    Set = new Setting(this, File.ReadAllText(ExtensionValue.BaseDirectory + @$"\Setting{PrefixSave}.lps"));
                }
                if (PrefixSave == "" && (Set == null || (Set != null && !Set["SingleTips"].GetBool("helloworld"))) && File.Exists(ExtensionValue.BaseDirectory + @"\Setting.bkp"))
                {//如果设置是损坏的, 读取备份设置
                    Set = new Setting(this, File.ReadAllText(ExtensionValue.BaseDirectory + @"\Setting.bkp"));
                }

                Set ??= new Setting(this, "Setting#VPET:|\n");


                var visualTree = new FrameworkElementFactory(typeof(Border));
                visualTree.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
                var childVisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
                childVisualTree.SetValue(ClipToBoundsProperty, true);
                visualTree.AppendChild(childVisualTree);

                Template = new ControlTemplate
                {
                    TargetType = typeof(Window),
                    VisualTree = visualTree,
                };

                InitializeComponent();

                //MGrid.Height = 500 * Set.ZoomLevel;
                MGrid.Width = 500 * Set.ZoomLevel;
                if (Set.OpacityMain)
                    this.Opacity = Set.Opacity;

                double L = 0, T = 0;
                if (Set.StartRecordLast)
                {
                    var point = Set.StartRecordLastPoint;
                    if (point.X != 0 || point.Y != 0)
                    {
                        L = point.X;
                        T = point.Y;
                    }
                }
                else
                {
                    var point = Set.StartRecordPoint;
                    L = point.X; T = point.Y;
                }

                Left = L;
                Top = T;

                // control position inside bounds
                MWController = new MWController(this);
                Core.Controller = MWController;
                _ = ConstrainStartupPositionAsync();
                if (Set.TopMost)
                {
                    Topmost = true;
                }

                //不存在就关掉
                if (!Directory.Exists(ModPath))
                {
                    throw new DirectoryNotFoundException($"缺少运行资源目录：{ModPath}\n请重新部署本项目资源。无需安装原版 VPet。");
                }

            }
            catch (Exception e)
            {
                if (ApplicationLifecycle.IsSmokeTest)
                    throw;
                string errstr = "游戏发生错误,可能是".Translate() + (string.IsNullOrWhiteSpace(CoreMOD.NowLoading) ?
              "游戏或者MOD".Translate() : $"MOD({CoreMOD.NowLoading})") +
              "导致的\n如有可能请发送 错误信息截图和引发错误之前的操作 保留本机日志并反馈给娜娜莉项目维护者\n感谢您对游戏开发的支持\n".Translate()
              + e.ToString();
                MessageBoxX.Show(errstr, "游戏致命性错误".Translate() + ' ' + "启动错误".Translate(), Panuon.WPF.UI.MessageBoxIcon.Error);
                Close();
            }
        }

        /// <summary>
        /// 支持多开的启动方式
        /// </summary>
        /// <param name="prefixsave">存档前缀</param>
        /// <param name="basemw">基础窗口</param>
        public MainWindow(string? prefixsave, MainWindow? basemw = null)
        {
            PrefixSave = prefixsave ?? "";
            if (prefixsave != string.Empty && !PrefixSave.StartsWith("-"))
                PrefixSave = '-' + prefixsave;



            //处理ARGS
            Args = new LPS_D();
            foreach (var str in App.Args)
            {
                Args.Add(new Line(str));
            }
            _dwmEnabled = Win32.Dwmapi.DwmIsCompositionEnabled();
            _hwnd = new WindowInteropHelper(this).EnsureHandle();

            GameInitialization();

            if (basemw != null)
            {

                Set.Resolution = basemw.Set.Resolution;
            }


            //加载所有MOD
            List<(long, long, DirectoryInfo)> Path = new();
            Path.AddRange(new DirectoryInfo(ModPath).EnumerateDirectories().Where(directory => directory.Name is "0000_core" or "Nanally")
                .Select(directory => (-2L, -2L, directory)));

            Task.Run(() => ApplicationLifecycle.RunAsync(this, async () =>
            {
                await GameLoad(Path);
                await Dispatcher.InvokeAsync(() => ApplicationLifecycle.LoadedAsync(this)).Task.Unwrap();
            }));
        }
        /// <summary>
        /// MOD地址
        /// </summary>
        public List<DirectoryInfo> MODPath { get; private set; } = new List<DirectoryInfo>();

        public IEnumerable<IModInfo> ModInfo => CoreMODs;

        public IEnumerable<IModInfo> OnModInfo => CoreMODs.FindAll(x => x.IsOnMOD(this));

        /// <summary>
        /// 加载游戏
        /// </summary>
        /// <param name="Path">MOD地址</param>
        public async Task GameLoad(List<(long, long, DirectoryInfo)> Path)
        {
            await Dispatcher.InvokeAsync(() => { IdleTrial?.Dispose(); IdleTrial = null; ChatCompanion?.Dispose(); ChatCompanion = null; Fall?.Dispose(); Fall = null; GravityWalk?.Dispose(); GravityWalk = null; });
            Path = Path.GroupBy(x => x.Item3.FullName, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First()).ToList();
            MODPath = Path.Select(x => x.Item3).ToList();
            await Dispatcher.InvokeAsync(new Action(() => LoadingText.Content = "Loading MOD"));


            //加载mod
            foreach (var modPath in Path)
            {
                DirectoryInfo di = modPath.Item3;
                if (!File.Exists(di.FullName + @"\info.lps"))
                    continue;
                await Dispatcher.InvokeAsync(new Action(() => LoadingText.Content = $"Loading MOD: {di.Name}"));

                

                CoreMODs.Add(new CoreMOD(di, this));
            }

            CoreMOD.NowLoading = null;

            if (CoreMODs.Count == 0 || Pets.Count == 0)
                throw new InvalidDataException($"没有找到可加载的角色配置。请检查 {ModPath} 下的 info.lps 和 pet 配置。");

            

            //判断是否需要清空缓存
            if (App.MainWindows.Count == 1 && Set.LastCacheDate < CoreMODs.Max(x => x.CacheDate))
            {//需要清理缓存
                Set.LastCacheDate = DateTime.Now;
                if (Directory.Exists(GraphCore.CachePath))
                {
                    Directory.Delete(GraphCore.CachePath, true);
                    Directory.CreateDirectory(GraphCore.CachePath);
                }
            }



            await Dispatcher.InvokeAsync(() =>
            {
                MessageBoxXSettings.Setting.OKButtonContent = "好的".Translate();
                MessageBoxXSettings.Setting.CancelButtonContent = "取消".Translate();
                MessageBoxXSettings.Setting.YesButtonContent = "是".Translate();
                MessageBoxXSettings.Setting.NoButtonContent = "否".Translate();
                PendingBoxSettings.Setting.CancelButtonContent = "取消".Translate();
                LoadingText.Content = "尝试加载游戏MOD".Translate();
            });

            // Migrate the previous bundled default once; preserve explicit role choices thereafter.
            var petloader = NanallyCharacter.Select(this);
            //去除其他语言内容
            var tag = petloader!.Config.Data.GetString("tag", "all")!.Split(',');
            LowDrinkText.RemoveAll(x => !x.FindTag(tag));
            LowFoodText.RemoveAll(x => !x.FindTag(tag));
            ClickTexts.RemoveAll(x => !x.FindTag(tag));
            SelectTexts.RemoveAll(x => !x.FindTag(tag));

            // 读取存档需要动画中的工作配置与 WorkTimer，但此时还不启动游戏时钟。
            await Dispatcher.InvokeAsync(() => LoadingText.Content = "尝试加载动画和生成缓存\n该步骤可能会耗时比较长\n请耐心等待".Translate());
            Core.Save = GameSavesData.GameSave;
            Core.Graph = petloader.Graph(Set.Resolution, Dispatcher);
            if (NanallyCharacter.IsNanally(petloader))
            {
                NanallyMotionAssets.Register(Core.Graph);
                NanallyCharacter.ValidateGraph(Core.Graph);
            }
            Main = await Dispatcher.InvokeAsync(() => new Main(Core));
            Main.Load_0_BaseConsole();
            Main.Load_2_TouchEvent();
            Main.Load_2_WaitGraph(c => Dispatcher.Invoke(() => LoadingText.Content =
                "尝试加载动画和生成缓存\n该步骤可能会耗时比较长\n请耐心等待".Translate()
                + $"\n  {c} / {petloader.GraphCount}")).Wait();

            await Dispatcher.InvokeAsync(new Action(() => LoadingText.Content = "尝试加载游戏存档".Translate()));
            //加载存档
            if (File.Exists(ExtensionValue.BaseDirectory + @"\Save.lps")) //有老的旧存档,优先旧存档
                try
                {
                    if (!SavesLoad(new LpsDocument(File.ReadAllText(ExtensionValue.BaseDirectory + @"\Save.lps"))))
                    {
                        //如果加载存档失败了,试试加载备份,如果没备份,就新建一个
                        LoadLatestSave(petloader.PetName);
                    }

                }
                catch (Exception ex)
                {
                    MessageBoxX.Show("存档损毁,无法加载该存档\n可能是数据溢出/超模导致的" + '\n' + ex.Message, "存档损毁".Translate());
                    //如果加载存档失败了,试试加载备份,如果没备份,就新建一个
                    LoadLatestSave(petloader.PetName);
                }
            else
                //如果加载存档失败了,试试加载备份,如果没备份,就新建一个
                LoadLatestSave(petloader.PetName);

            //加载数据合理化:文本
            if (!Set["gameconfig"].GetBool("noAutoCal"))
            {
                foreach (var selet in SelectTexts)
                {
                    selet.Exp = Math.Max(Math.Min(selet.Exp, 1000), -1000);
                    selet.Feeling = Math.Max(Math.Min(selet.Feeling, 100), -100);
                    selet.Health = Math.Max(Math.Min(selet.Health, 100), -100);
                    selet.Likability = Math.Max(Math.Min(selet.Likability, 50), -50);
                    selet.Money = Math.Max(Math.Min(selet.Money, 1000), -1000);
                    selet.Strength = Math.Max(Math.Min(selet.Strength, 1000), -1000);
                    selet.StrengthDrink = Math.Max(Math.Min(selet.StrengthDrink, 1000), -1000);
                    selet.StrengthFood = Math.Max(Math.Min(selet.StrengthFood, 1000), -1000);
                }
                foreach (var selet in ClickTexts)
                {
                    selet.Exp = Math.Max(Math.Min(selet.Exp, 1000), -1000);
                    selet.Feeling = Math.Max(Math.Min(selet.Feeling, 1000), -1000);
                    selet.Health = Math.Max(Math.Min(selet.Health, 100), -100);
                    selet.Likability = Math.Max(Math.Min(selet.Likability, 50), -50);
                    selet.Money = Math.Max(Math.Min(selet.Money, 1000), -1000);
                    selet.Strength = Math.Max(Math.Min(selet.Strength, 1000), -1000);
                    selet.StrengthDrink = Math.Max(Math.Min(selet.StrengthDrink, 1000), -1000);
                    selet.StrengthFood = Math.Max(Math.Min(selet.StrengthFood, 1000), -1000);
                }
            }


            //第一次启动日期
            if (GameSavesData.Data.FindLine("birthday") == null)
            {
                var sf = new FileInfo(ExtensionValue.BaseDirectory + @$"\Setting{PrefixSave}.lps");
                if (sf.Exists)
                {
                    GameSavesData[(gdat)"birthday"] = sf.CreationTime.Date;
                }
                else
                    GameSavesData[(gdat)"birthday"] = DateTime.Now.Date;
            }

            //补充数据信息
            if (string.IsNullOrEmpty(GameSavesData.GameSave.HostName))
            {
                GameSavesData.GameSave.HostName = Environment.UserName;
            }

            //if (GameSavesData.Data.FindLine("HostBDay") == null)
            //{
            //    GameSavesData[(gdat)"HostBDay"] = GameSavesData[(gdat)"birthday"];
            //}


            AutoSaveTimer.Elapsed -= AutoSaveTimer_Elapsed;
            AutoSaveTimer.Elapsed += AutoSaveTimer_Elapsed;
            if (GameSavesData.Statistics![(gdbe)"stat_bb_food"] < 0 || GameSavesData.Statistics[(gdbe)"stat_bb_drink"] < 0 || GameSavesData.Statistics[(gdbe)"stat_bb_drug"] < 0
                || GameSavesData.Statistics[(gdbe)"stat_bb_snack"] < 0 || GameSavesData.Statistics[(gdbe)"stat_bb_functional"] < 0 || GameSavesData.Statistics[(gdbe)"stat_bb_meal"] < 0
                || GameSavesData.Statistics[(gdbe)"stat_bb_gift"] < 0)
            {
                HashCheck = false;
            }

            if (Set.AutoSaveInterval > 0)
            {
                AutoSaveTimer.Interval = Set.AutoSaveInterval * 60000;
                AutoSaveTimer.Start();
            }
            ClickTexts.Add(new ClickText("你知道吗? 鼠标右键可以打开菜单栏"));
            ClickTexts.Add(new ClickText("你知道吗? 你可以在设置里面修改游戏的缩放比例"));
            ClickTexts.Add(new ClickText("想要宠物不乱动? 设置里可以设置智能移动或者关闭移动"));

            ClickTexts.Add(new ClickText("长按脑袋拖动桌宠到你喜欢的任意位置"));

            ////临时聊天内容
            //"如果你觉得目前功能太少,那就多挂会机. 宠物会自己动的".Translate(),
            //"你知道吗? 你可以在设置里面修改游戏的缩放比例".Translate(),
            //"你现在乱点说话是说话系统的一部分,不过还没做,在做了在做了ing".Translate(),

            await Dispatcher.InvokeAsync(() => LoadingText.Content = "尝试启动桌宠".Translate());
            Main.NoFunctionMOD = Set.CalFunState;
            Main.Load_3_BindingTimer();
            Main.Load_4_Start();
            await Dispatcher.InvokeAsync(() =>
              {
                  //清空资源
                  Main.Resources = Application.Current.Resources;
                  if (Main.MsgBar != null)
                      Main.MsgBar.This.Resources = Application.Current.Resources;
                  if (Main.ToolBar != null)
                      Main.ToolBar.Resources = Application.Current.Resources;
                  Main.ToolBar?.LoadClean();
                  Main.WorkList(out List<Work> ws, out List<Work> ss, out List<Work> ps);

                  if (ws.Count == 0)
                  {
                      Main.ToolBar!.MenuWork.Visibility = Visibility.Collapsed;
                  }
                  else
                  {
                      Main.ToolBar!.MenuWork.MouseDoubleClick += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          ShowWorkMenu(Work.WorkType.Work);
                      };
                      Main.ToolBar.MenuWork.Click += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          if (Main.ToolBar.MenuWork.Items.Count == 0)
                              ShowWorkMenu(Work.WorkType.Work);
                      };
                  }
                  if (ss.Count == 0)
                  {
                      Main.ToolBar.MenuStudy.Visibility = Visibility.Collapsed;
                  }
                  else
                  {
                      Main.ToolBar.MenuStudy.MouseDoubleClick += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          ShowWorkMenu(Work.WorkType.Study);
                      };
                      Main.ToolBar.MenuStudy.Click += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          if (Main.ToolBar.MenuStudy.Items.Count == 0) ShowWorkMenu(Work.WorkType.Study);
                      };
                  }
                  if (ps.Count == 0)
                  {
                      Main.ToolBar.MenuPlay.Visibility = Visibility.Collapsed;
                  }
                  else
                  {
                      Main.ToolBar.MenuPlay.MouseDoubleClick += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          ShowWorkMenu(Work.WorkType.Play);
                      };
                      Main.ToolBar.MenuPlay.Click += (x, y) =>
                      {
                          Main.ToolBar.Visibility = Visibility.Collapsed;
                          if (Main.ToolBar.MenuPlay.Items.Count == 0) ShowWorkMenu(Work.WorkType.Play);
                      };
                  }
                  WorkStarMenu = new System.Windows.Controls.MenuItem()
                  {
                      Header = "收藏".Translate(),
                      HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center,
                  };
                  foreach (var w in WorkStar())
                  {
                      var mi = new System.Windows.Controls.MenuItem()
                      {
                          Header = w.NameTrans
                      };
                      mi.Click += (s, e) => Main.ToolBar.StartWork(w.Double(Set["workmenu"].GetInt("double_" + w.Name, 1)));
                      WorkStarMenu.Items.Add(mi);
                  }
                  Main.ToolBar.MenuInteract.Items.Add(WorkStarMenu);

                  //加载主题:
                  LoadTheme(Set.Theme);
                  //加载字体
                  LoadFont(Set.Font);

                  LoadingText.Content = "正在加载游戏\n该步骤可能会耗时比较长\n请耐心等待".Translate();


                  //加载数据合理化:工作
                  if (!Set["gameconfig"].GetBool("noAutoCal"))
                  {
                      foreach (var work in Core.Graph!.GraphConfig.Works)
                      {
                          if (work.LevelLimit > 200)//导入的最大合理工作不能超过200级
                              work.LevelLimit = 200;
                          work.FixOverLoad();//导入的工作默认1.2倍
                      }
                  }
                  //加载数据合理化:自动工作
                  foreach (var stp in SchedulePackage)
                      stp.FixOverLoad();


                  Main.FunctionSpendHandle += lowStrength;
                  if (Main.WorkTimer != null)
                      Main.WorkTimer.E_FinishWork += WorkTimer_E_FinishWork;
                  Main.ToolBar.MenuMODConfig.Visibility = Visibility.Collapsed;
                  Foods.ForEach(item => item.LoadImageSource(this));
                  //加载数据合理化:食物
                  if (!Set["gameconfig"].GetBool("noAutoCal"))
                  {
                      foreach (Food f in Foods)
                      {
                          if (f.IsOverLoad())
                          {
                              f.Price = Math.Max((int)f.RealPrice, 1);
                              f.isoverload = false;
                          }
                      }
                  }

                  //每日礼盒
                  everydaygift();







                  var tlv = Main.ToolBar.Tlv;
                  Main.ToolBar.gdPanel.Children.Remove(tlv);
                  var sp = new StackPanel();
                  Grid.SetColumnSpan(sp, 3);
                  sp.Orientation = System.Windows.Controls.Orientation.Horizontal;
                  sp.Children.Add(tlv);
                  tlvplus = new TextBlock();
                  tlvplus.Margin = new Thickness(1);
                  tlvplus.VerticalAlignment = VerticalAlignment.Bottom;
                  tlvplus.FontSize = 18;
                  tlvplus.Foreground = Function.ResourcesBrush(Function.BrushType.PrimaryText);
                  sp.Children.Add(tlvplus);
                  Main.ToolBar.gdPanel.Children.Add(sp);
                  Main.TimeUIHandle += MWUIHandle;
                  Main.ToolBar.EventMenuPanelShow += () => MWUIHandle(Main);


                  //窗口部件
                  winSetting = new winGameSetting(this);
                  winBetterBuy = new winBetterBuy(this);

                  Main.DefaultClickAction = () =>
                  {
                      if (new TimeSpan(DateTime.Now.Ticks - lastclicktime).TotalSeconds > 20)
                      {
                          lastclicktime = DateTime.Now.Ticks;
                          var rt = GetClickText();
                          if (rt != null)
                          {
                              //聊天效果
                              if (rt.Exp != 0)
                              {
                                  if (rt.Exp > 0)
                                  {
                                      GameSavesData.Statistics[(gint)"stat_say_exp_p"]++;
                                  }
                                  else
                                      GameSavesData.Statistics[(gint)"stat_say_exp_d"]++;
                              }
                              if (rt.Likability != 0)
                              {
                                  if (rt.Likability > 0)
                                      GameSavesData.Statistics[(gint)"stat_say_like_p"]++;
                                  else
                                      GameSavesData.Statistics[(gint)"stat_say_like_d"]++;
                              }
                              if (rt.Money != 0)
                              {
                                  if (rt.Money > 0)
                                      GameSavesData.Statistics[(gint)"stat_say_money_p"]++;
                                  else
                                      GameSavesData.Statistics[(gint)"stat_say_money_d"]++;
                              }
                              Main.Core.Save!.EatFood(rt);
                              Main.Core.Save!.Money += rt.Money;
                              Main.SayRnd(rt.TranslateTextConvert(Main), desc: rt.FoodToDescription());
                          }
                      }
                  };
                  Main.FunctionSpendHandle += StatisticsCalHandle;
                  InitializeEvaluationStatistics();
                  DisplayGrid.Child = Main;
                  _ = RevealWhenReadyAsync(Main);

                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Setting, "退出桌宠".Translate(), () => { Main.ToolBar.Visibility = Visibility.Collapsed; Close(); });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Setting, "设置面板".Translate(), () =>
                  {
                      Main.ToolBar.Visibility = Visibility.Collapsed;
                      winSetting.Show();
                      winSetting.Activate();
                  });

                  //this.Background = new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/Res/TopLogo2019.PNG")));

                  //Main.ToolBar.AddMenuButton(VPet_Simulator.Core.ToolBar.MenuType.Feed, "喂食测试", () =>
                  //    {
                  //        Main.ToolBar.Visibility = Visibility.Collapsed;
                  //        IRunImage eat = (IRunImage)Core.Graph!.FindGraph(GraphType.Eat, GameSave.ModeType.Nomal);
                  //        var b = Main.FindDisplayBorder(eat);
                  //        eat.Run(b, new BitmapImage(new Uri("pack://application:,,,/Res/汉堡.png")), Main.DisplayToNomal);
                  //    }
                  //);
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "吃饭".Translate(), () =>
                  {
                      winBetterBuy.Show(Food.FoodType.Meal);
                  });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "喝水".Translate(), () =>
                  {
                      winBetterBuy.Show(Food.FoodType.Drink);
                  });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "收藏".Translate(), () =>
                  {
                      winBetterBuy.Show(Food.FoodType.Star);
                  });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "药品".Translate(), () =>
                  {
                      winBetterBuy.Show(Food.FoodType.Drug);
                  });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "礼品".Translate(), () =>
                  {
                      winBetterBuy.Show(Food.FoodType.Gift);
                  });
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Feed, "背包".Translate(), () =>
                  {
                      if (winInventory != null && !winInventory.IsClosed)
                          winInventory.Show();
                      else
                      {
                          winInventory = new winInventory(this);
                          winInventory.Show();
                      }
                  });
                  GravityWalk?.Dispose();
                  GravityWalk = new GravityWalkController(this);
                  Fall?.Dispose();
                  Fall = new NanallyFallController(this);
                  ChatCompanion = new Companion.CompanionController(this);
                  winSetting.AttachCompanionSettings(ChatCompanion);
                  IdleTrial = new NanallyIdleTrial(this);
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Interact, "娜娜莉待机", () => _ = IdleTrial.ToggleAsync());
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Interact, "和娜娜莉聊聊", () => ChatCompanion.Show());
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Interact, "重力贴边行走", () =>
                      GravityWalk.SetEnabled(!GravityWalk.Enabled));
                  Main.ToolBar.AddMenuButton(ToolBar.MenuType.Interact, "窗口外缘行走", () => GravityWalk.ShowWindowPicker());
                  Main.SetMoveMode(Set.AllowMove, Set.SmartMove, Set.SmartMoveInterval * 1000);
                  Main.SetLogicInterval((int)(Set.LogicInterval * 1000));
                  if (Set.MessageBarOutside)
                      Main.MsgBar?.SetPlaceOUT();

                  Main.WorkCheck = WorkCheck;

                  //加载图标
                  notifyIcon = new NotifyIcon();
                  notifyIcon.Text = ApplicationPaths.ProductName + PrefixSave;
                  ContextMenu m_menu;

                  if (Set.PetHelper)
                      LoadPetHelper();



                  m_menu = new ContextMenu();
                  m_menu.Items.Add(new MenuItem("和娜娜莉聊聊", null, (_, _) => ChatCompanion.Show()));
                  m_menu.Items.Add(new MenuItem("AI 设置", null, (_, _) => ChatCompanion.Show(true)));
                  m_menu.Items.Add(new MenuItem("停止回复", null, (_, _) => ChatCompanion.Stop()));
                  var gravityMenu = new MenuItem("重力贴边行走");
                  var gravityToggle = new MenuItem("启用", null, (_, _) => GravityWalk.SetEnabled(!GravityWalk.Enabled));
                  gravityMenu.DropDownOpening += (_, _) => gravityToggle.Checked = GravityWalk.Enabled;
                  gravityMenu.DropDownItems.Add(gravityToggle);
                  foreach (SupportEdge edge in Enum.GetValues<SupportEdge>())
                  {
                      string label = edge switch { SupportEdge.Bottom => "底边", SupportEdge.Right => "右边", SupportEdge.Top => "顶边（倒置）", _ => "左边" };
                      gravityMenu.DropDownItems.Add(new MenuItem(label, null, (_, _) => GravityWalk.SelectEdge(edge)));
                  }
                  gravityMenu.DropDownItems.Add(new MenuItem("反向行走", null, (_, _) => GravityWalk.Reverse()));
                  m_menu.Items.Add(gravityMenu);
                  m_menu.Items.Add(new MenuItem("窗口外缘行走", null, (_, _) => GravityWalk.ShowWindowPicker()));
                  m_menu.Opening += (x, y) => { if (GameSavesData.Statistics != null) GameSavesData.Statistics[(gint)"stat_menu_pop"]++; };
                  var hitThrough = new MenuItem("鼠标穿透".Translate(), null, (x, y) => { SetTransparentHitThrough(); })
                  {
                      Name = "NotifyIcon_HitThrough",
                      Checked = HitThrough
                  };
                  m_menu.Items.Add(hitThrough);
                  var topmost = new MenuItem("置于顶层".Translate(), null, (x, y) =>
                  {
                      Topmost = ((MenuItem)x!).Checked;
                  })
                  {
                      Name = "NotifyIcon_TopMost",
                      CheckOnClick = true,
                      Checked = Topmost
                  };
                  m_menu.Items.Add(topmost);
                  m_menu.Items.Add(new MenuItem("重置位置与状态".Translate(), null, (x, y) =>
                  {
                      GravityWalk.SetEnabled(false);
                      Main.CleanState();
                      Main.DisplayToNomal();
                      Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
                      Top = (SystemParameters.PrimaryScreenHeight - Height) / 2;
                  }));
                  m_menu.Items.Add(new MenuItem("设置面板".Translate(), null, (x, y) =>
                  {
                      winSetting.Show();
                  }));
                  m_menu.Items.Add(new MenuItem("重启桌宠".Translate(), null, (x, y) => Restart()));
                  m_menu.Items.Add(new MenuItem("退出桌宠".Translate(), null, (x, y) => Close()));

                  LoadDIY();

                  notifyIcon.ContextMenuStrip = m_menu;

                  using (var iconStream = Application.GetResourceStream(new Uri("pack://application:,,,/Nanally.ico")).Stream)
                  using (var sourceIcon = new System.Drawing.Icon(iconStream, System.Windows.Forms.SystemInformation.SmallIconSize))
                  {
                      var previousIcon = notifyIcon.Icon;
                      notifyIcon.Icon = (System.Drawing.Icon)sourceIcon.Clone();
                      previousIcon?.Dispose();
                  }

                  notifyIcon.Visible = true;
                  notifyIcon.BalloonTipClicked += (a, b) =>
                  {
                      winSetting.Show();
                  };
                  if (Set.StartUPBoot == true && !Set["v"][(gbol)"newverstartup"])
                  {//更新到最新版开机启动方式
                      try
                      {
                          winSetting.GenStartUP();
                          Set["v"][(gbol)"newverstartup"] = true;
                      }
                      catch
                      {

                      }
                  }


                  //成就和统计 
                  GameSavesData.Statistics![(gint)"stat_open_times"]++;
                  Main.MoveTimer.Elapsed += MoveTimer_Elapsed;
                  Main.SayProcess.Add(Main_OnSay);
                  Main.Event_TouchHead += Main_Event_TouchHead;
                  Main.Event_TouchBody += Main_Event_TouchBody;

                  HashCheck = HashCheck;

                  //添加捏脸动画(若有)
                  if (Core.Graph!.GraphConfig.Data.ContainsLine("pinch"))
                  {
                      var pin = Core.Graph!.GraphConfig.Data["pinch"];
                      Main.Core.TouchEvent.Insert(0, new TouchArea(
                          new Point(pin[(gdbe)"px"], pin[(gdbe)"py"]), new Size(pin[(gdbe)"sw"], pin[(gdbe)"sh"])
                          , DisplayPinch, true));
                  }


                  if (Set.HitThrough)
                  {
                      if (!Set["v"][(gbol)"HitThrough"])
                      {
                          Set["v"][(gbol)"HitThrough"] = true;
                          Set.HitThrough = false;
                      }
                      else
                          SetTransparentHitThrough();
                  }

                  if (!Set["SingleTips"].GetBool("helloworld"))
                  {
                      _ = RunReminderAsync(2000, () =>
                      {
                          Set["SingleTips"].SetBool("helloworld", true);
                          NoticeBox.Show("欢迎使用娜娜莉桌宠!\n如果遇到桌宠爬不见了,可以在我这里设置居中或退出桌宠".Translate(),
                             "你好".Translate() + Environment.UserName, Panuon.WPF.UI.MessageBoxIcon.Info, true, 5000);
                          //Thread.Sleep(2000);
                      });
                  }
                  if (Set["v"][(gint)"rank"] != DateTime.Now.Year && GameSavesData.Statistics?[(gint)"stat_total_time"] > 3600)
                  {//年度报告提醒
                      _ = RunReminderAsync(Function.Rnd.Next(200000, 400000), () =>
                      {
                          Set["v"][(gint)"rank"] = DateTime.Now.Year;
                          var btn = Dispatcher.Invoke(() =>
                          {
                              var button = new System.Windows.Controls.Button()
                              {
                                  Content = "点击前往查看".Translate(),
                                  FontSize = 20,
                                  HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                                  Background = Function.ResourcesBrush(Function.BrushType.PrimaryDark),
                                  Foreground = Function.ResourcesBrush(Function.BrushType.PrimaryText),
                              };
                              button.Click += (x, y) =>
                              {
                                  var panelWindow = new winCharacterPanel(this);
                                  panelWindow.MainTab.SelectedIndex = 1;
                                  panelWindow.Show();
                                  Main.MsgBar?.ForceClose();
                              };
                              return button;
                          });
                          Main.Say("哼哼~主人，我的考试成绩出炉了哦，快来和我一起看我的成绩单喵".Translate(), btn, "shining");
                      });
                  }
                  //生日设置提醒
                  if (GameSavesData.Data.FindLine("HostBDay") == null)
                  {
                      _ = RunReminderAsync(Function.Rnd.Next(100000, 200000), () =>
                      {
                          var btn = Dispatcher.Invoke(() =>
                          {
                              var button = new System.Windows.Controls.Button()
                              {
                                  Content = "设置".Translate(),
                                  FontSize = 20,
                                  HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                                  Background = Function.ResourcesBrush(Function.BrushType.PrimaryDark),
                                  Foreground = Function.ResourcesBrush(Function.BrushType.PrimaryText),
                              };
                              button.Click += (x, y) =>
                              {
                                  ShowSetting(2);
                              };
                              return button;
                          });
                          Main.Say("不要忘记设置生日时间哦 {0}，我会偷偷给你准备礼物的。".Translate(GameSavesData.GameSave.HostName), btn, "shining");
                      });
                  }
                  else
                  {
                      var bdt = GameSavesData.GetDateTime("HostBDay");
                      if (DateTime.Now.Month == bdt.Month && DateTime.Now.Day == bdt.Day)
                      {
                          _ = RunReminderAsync(Function.Rnd.Next(100000, 200000), () =>
                          {
                              HostBDay();
                          });
                      }
                  }
                  //原角色的三款专属生日蛋糕与四周年生日活动已随角色资源移除；用户的生日庆祝（HostBDay）保留。
                  newday = DateTime.Now.Day;
                  Main.TimeHandle += NewDayHandle;
                  Event_NewDay += () =>
                  {
                      var bdt = GameSavesData.GetDateTime("HostBDay");
                      if (DateTime.Now.Month == bdt.Month && DateTime.Now.Day == bdt.Day)
                      {
                          HostBDay();
                      }
                  };
                  Event_NewDay += everydaygift;

                  //添加购买事件
                  Event_TakeItemHandle += (item, count, from) => ActivityLogs.Add(new ActivityLog("take_" + from, item.TranslateName, count.ToString()));
                  //添加工作事件
                  Main.Event_WorkStart += (work) => ActivityLogs.Add(new ActivityLog("work_start", work.NameTrans));
                  Main.Event_WorkEnd += (workinfo) => ActivityLogs.Add(new ActivityLog("work_end", workinfo.work.NameTrans, workinfo.Reason.ToString(), workinfo.spendtime.ToString("f0"), workinfo.count.ToString("f0")));
                  Main.SayProcess.Add(sayinfo => _ = LogPetSpeechAsync(sayinfo));
                  //if (DateTime.Now.DayOfYear == 1)
                  //{
                  //    Task.Run(() =>
                  //    {
                  //        Thread.Sleep(5000);
                  //        Main.SayRnd("25年都跨过去了, 还有什么是跨不过的呢? {0}这一年辛苦了! 新年请多多指教!".Translate(GameSavesData.GameSave.HostName));
                  //    });
                  //}
                  //修复因为26年元旦bug导致HashCheck失效的问题
                  //简单来讲就是给所有有 2026跨年 这个照片的用户恢复一次HashCheck, 就当福利了(, 因为有这个照片的基本上都在bug周期里
                  //请看到这个代码的人不要外传, 避免滥用
                  //var photo25 = Photos.Find(x => x.Name == "2026跨年");
                  //if (photo25?.IsUnlock == true && GameSavesData.HashCheck == false && GameSavesData.Data["debug"][(gbol)"fix26"] == false)
                  //{
                  //    GameSave_v2 ogs = GameSavesData;
                  //    GameSavesData = new GameSave_v2(ogs.GameSave.Name);
                  //    GameSavesData.Data = ogs.Data;
                  //    GameSavesData.GameSave = ogs.GameSave;
                  //    GameSavesData.Statistics = ogs.Statistics;
                  //    HashCheck = true;
                  //}
                  //GameSavesData.Data["debug"][(gbol)"fix26"] = true;
                  if (GameSavesData.HashCheck == false && GameSavesData["debug"].Find("losthash") == null)
                  {
                      GameSavesData["debug"][(gdat)"losthash"] = DateTime.Now;
                  }

                  //动画错误
                  if (Main.ErrorMessage.Count != 0)
                  {
                      var errstr = string.Join("\n------\n", Main.ErrorMessage);
                      if (errstr.Contains("0000_core"))
                      {
                          MessageBoxX.Show($"动画加载错误。请退出后重新生成缓存，或重新部署角色资源。\n缓存目录：{ApplicationPaths.CacheDirectory}\n资源目录：{ModPath}", "动画加载错误");
                          Console.WriteLine(errstr);
                      }
                      else
                          MessageBoxX.Show("动画加载错误\n娜娜莉桌宠未能成功加载该动画\n请联系MOD作者修复该问题".Translate() + '\n' + errstr, "动画加载错误".Translate());

                      Main.ErrorMessage.Clear();
                  }
                  //这里写的都是共通的功能, 如果限定第一个MW使用的功能, 请前往

                  if (Set.DeBug)
                      ActivityLogs.CollectionChanged += ActivityLogs_WriteFile;
              });


            ////游戏提示
            //{
            //    await Dispatcher.InvokeAsync(new Action(() =>
            //    {
            //        MessageBoxX.Show("检测到您开启了开机启动, 以下是开机启动相关提示信息: (仅显示一次)".Translate() + "\n------\n" +
            //             "游戏开机启动的实现方式是创建快捷方式,不是注册表,更健康,所以游戏卸了也不知道\n如果游戏打不开,可以去这里手动删除游戏开机启动快捷方式:\n%appdata%\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\".Translate()
            //          , "关于卸载不掉的问题是因为开启了开机启动".Translate(), Panuon.WPF.UI.MessageBoxIcon.Info);
            //        Set["SingleTips"][(gint)"open"] = 1;
            //    }));
            //}

        }
    }
}
