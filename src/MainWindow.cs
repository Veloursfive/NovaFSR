using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace NovaFSR
{
    public class MainWindow : Window
    {
        // Steam Client Modern Dark Palette
        private readonly SolidColorBrush _bgCanvas = BrushHex("#171A21");
        private readonly SolidColorBrush _bgCard = BrushHex("#1E2530");
        private readonly SolidColorBrush _bgInner = BrushHex("#151A22");
        private readonly SolidColorBrush _borderHair = BrushHex("#2A3646");
        private readonly SolidColorBrush _borderAccent = BrushHex("#2A475E");

        private readonly SolidColorBrush _textPrimary = BrushHex("#E5E9F0");
        private readonly SolidColorBrush _textSecondary = BrushHex("#8F98A0");
        private readonly SolidColorBrush _textMuted = BrushHex("#66707B");

        private readonly LinearGradientBrush _steamBlueGrad;
        private readonly LinearGradientBrush _steamBlueHover;
        private readonly LinearGradientBrush _steamGreenGrad;
        private readonly LinearGradientBrush _steamGreenHover;
        private readonly LinearGradientBrush _heroGrad;
        private readonly LinearGradientBrush _headerGrad;

        private readonly SolidColorBrush _subtleBtnBg = BrushHex("#2A3340");
        private readonly SolidColorBrush _subtleBtnHover = BrushHex("#374354");

        private readonly SolidColorBrush _greenFg = BrushHex("#8ED629");
        private readonly SolidColorBrush _greenBg = BrushHex("#1F3624");
        private readonly SolidColorBrush _amberFg = BrushHex("#F0B429");
        private readonly SolidColorBrush _amberBg = BrushHex("#382C18");
        private readonly SolidColorBrush _redFg = BrushHex("#F26D6D");
        private readonly SolidColorBrush _redBg = BrushHex("#3B1E22");
        private readonly SolidColorBrush _cyanFg = BrushHex("#66C0F4");

        // State
        private List<AmdGpuInfo> _gpus = new List<AmdGpuInfo>();
        private AmdGpuInfo _selectedGpu;
        private GpuSpoofStatus _spoofStatus;
        private bool _hasRecoverableBackup;
        private UpdateCheckResult _cachedUpdate;
        private UserSettings _settings;
        private int _busyDepth;
        private bool _isBusy { get { return _busyDepth > 0; } }
        private bool _allowDirectExit;
        private bool _suppressGpuComboEvent;
        private bool _seenGameRunning;
        private bool _notifiedGameExit;

        private Forms.NotifyIcon _trayIcon;
        private DispatcherTimer _gameWatchTimer;
        private EventWaitHandle _activateEvent;
        private RegisteredWaitHandle _activateWaitReg;

        // Controls
        private Button _btnCheckUpdate;
        private Border _recoveryBanner;
        private TextBlock _recoveryBannerText;

        private Ellipse _statusDot;
        private Border _statusPill;
        private TextBlock _statusPillText;
        private TextBlock _heroTitle;
        private TextBlock _gpuMetaLine;
        private TextBlock _dllMetaLine;
        private TextBlock _bootStateCaption;
        private Button _btnApplyPatch;
        private Button _btnRestorePatch;

        private CheckBox _chkBootSelfHeal;
        private CheckBox _chkDeltaForceFix;
        private CheckBox _chkQualityNativeAa;
        private RadioButton _rbModelDefault;
        private RadioButton _rbModelCybomanExact;
        private RadioButton _rbModelLite;
        private TextBlock _txtModelHint;
        private Button _btnCleanCache;
        private TextBlock _txtTdrStatus;
        private Button _btnToggleTdr;
        private TextBlock _txtWatermarkStatus;
        private Button _btnToggleWatermark;

        private ComboBox _cmbGpu;
        private TextBlock _txtWuStatus;
        private Button _btnToggleWu;

        private Border _spoofPill;
        private TextBlock _spoofPillText;
        private TextBlock _txtSpoofInfo;
        private Button _btnSpoofApply;
        private Button _btnSpoofRestore;

        private TextBlock _txtDiagHint;
        private StackPanel _diagResultPanel;
        private TextBox _txtLog;

        public MainWindow()
        {
            _steamBlueGrad = CreateGrad("#06BFFF", "#2D73FF", 0, 0, 1, 0);
            _steamBlueHover = CreateGrad("#2ACAFF", "#4785FF", 0, 0, 1, 0);
            _steamGreenGrad = CreateGrad("#75B022", "#588A1B", 0, 0, 1, 0);
            _steamGreenHover = CreateGrad("#8ED629", "#6AA621", 0, 0, 1, 0);
            _heroGrad = CreateGrad("#1F2D3D", "#19222D", 0, 0, 1, 1);
            _headerGrad = CreateGrad("#1B2838", "#171A21", 0, 0, 0, 1);

            _settings = DriverEngine.LoadSettings();

            Title = "NovaFSR v" + DriverEngine.AppVersion + " · 免费开源（严禁倒卖）";
            Width = 860;
            Height = 815;
            MinWidth = 780;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
            Background = _bgCanvas;
            Foreground = _textPrimary;
            AllowDrop = true;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closing += OnWindowClosing;
            Closed += OnWindowClosed;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;

            BuildUi();
            InitTrayAndGameWatcher();
        }

        private static SolidColorBrush BrushHex(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static LinearGradientBrush CreateGrad(string c1, string c2, double x1, double y1, double x2, double y2)
        {
            var g = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString(c1),
                (Color)ColorConverter.ConvertFromString(c2),
                new Point(x1, y1), new Point(x2, y2));
            g.Freeze();
            return g;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeWin32.ApplySteamDarkWindowStyle(hwnd);
        }

        // ==================== Build Steam-Style Modern Dark UI ====================
        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top Header
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. Top Steam Header Bar
            var headerBorder = new Border
            {
                Background = _headerGrad,
                BorderBrush = _borderAccent,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(22, 12, 22, 12)
            };
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brandStack.Children.Add(CreateBrandLogoMark());
            brandStack.Children.Add(new TextBlock
            {
                Text = "NovaFSR",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            });
            brandStack.Children.Add(new Border
            {
                Background = _bgInner,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(10, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "v" + DriverEngine.AppVersion,
                    FontSize = 11,
                    Foreground = _cyanFg,
                    FontWeight = FontWeights.SemiBold
                }
            });
            brandStack.Children.Add(new TextBlock
            {
                Text = "by " + DriverEngine.AuthorName,
                FontSize = 12,
                Foreground = _textSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 2, 0, 0)
            });
            headerGrid.Children.Add(brandStack);

            var navBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnRefresh = CreateSubtleButton("刷新状态", 76, 30);
            btnRefresh.Margin = new Thickness(0, 0, 6, 0);
            btnRefresh.Click += async (s, e) => await RefreshAllAsync();

            var btnBackups = CreateSubtleButton("备份目录", 76, 30);
            btnBackups.Margin = new Thickness(0, 0, 6, 0);
            btnBackups.Click += (s, e) =>
            {
                try
                {
                    Directory.CreateDirectory(DriverEngine.BackupDir);
                    Process.Start("explorer.exe", DriverEngine.BackupDir);
                }
                catch { }
            };

            var btnShortcut = CreateSubtleButton("桌面快捷方式", 96, 30);
            btnShortcut.Margin = new Thickness(0, 0, 6, 0);
            btnShortcut.Click += (s, e) =>
            {
                string lnkPath, err;
                if (SelfUpdater.CreateOrUpdateDesktopShortcut(DriverEngine.ExePath, out lnkPath, out err))
                {
                    Log("已创建/更新桌面快捷方式：" + lnkPath);
                    MessageBox.Show(this, "已在桌面创建/更新快捷方式：\n" + lnkPath + "\n\n指向：" + DriverEngine.ExePath,
                        "桌面快捷方式 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    Log(err);
                    MessageBox.Show(this, err, "桌面快捷方式 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };

            _btnCheckUpdate = CreateSubtleButton("检查更新", 82, 30);
            _btnCheckUpdate.Margin = new Thickness(0, 0, 6, 0);
            _btnCheckUpdate.Click += async (s, e) => await CheckAndShowUpdateAsync(silent: false);

            var btnDisclaimer = CreateSubtleButton("风险说明", 76, 30);
            btnDisclaimer.Click += (s, e) => ShowRiskDisclaimerModal(forceChoice: false);

            navBtns.Children.Add(btnRefresh);
            navBtns.Children.Add(btnBackups);
            navBtns.Children.Add(btnShortcut);
            navBtns.Children.Add(_btnCheckUpdate);
            navBtns.Children.Add(btnDisclaimer);
            Grid.SetColumn(navBtns, 1);
            headerGrid.Children.Add(navBtns);
            headerBorder.Child = headerGrid;
            Grid.SetRow(headerBorder, 0);
            root.Children.Add(headerBorder);

            // 2. Scrollable Main Content
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(22, 16, 22, 16)
            };
            var content = new StackPanel();

            // 2.1 Concise Risk Strip
            var riskStrip = new Border
            {
                Background = _amberBg,
                BorderBrush = BrushHex("#5C4620"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 12)
            };
            riskStrip.Child = new TextBlock
            {
                Text = "风险提示：启用后驱动签名将临时失效，联网反作弊游戏并非零风险；使用前请关闭驱动自动更新。",
                FontSize = 12,
                Foreground = _amberFg,
                TextWrapping = TextWrapping.Wrap
            };
            content.Children.Add(riskStrip);

            // 2.2 Pending Crash Recovery Banner (Hidden unless needed)
            _recoveryBanner = new Border
            {
                Background = _redBg,
                BorderBrush = _redFg,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            var recGrid = new Grid();
            recGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            recGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _recoveryBannerText = new TextBlock
            {
                Text = "检测到上次补丁尚未恢复，点击右侧可一键还原官方原版驱动。",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _redFg,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 12, 0)
            };
            var btnQuickRec = CreateGradientButton("立即恢复原版", 122, 32, _steamGreenGrad, _steamGreenHover);
            btnQuickRec.Click += async (s, e) => await ExecuteRestoreAsync();
            Grid.SetColumn(btnQuickRec, 1);
            recGrid.Children.Add(_recoveryBannerText);
            recGrid.Children.Add(btnQuickRec);
            _recoveryBanner.Child = recGrid;
            content.Children.Add(_recoveryBanner);

            // 2.3 Hero Status & Primary Action Banner (Steam Library Header Style)
            content.Children.Add(BuildHeroPanel());

            // 2.4 Two-Column Steam Tool Cards
            var twoCol = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCard = BuildAntiCrashCard();
            Grid.SetColumn(leftCard, 0);
            twoCol.Children.Add(leftCard);

            var rightCard = BuildGpuAndDiagCard();
            Grid.SetColumn(rightCard, 2);
            twoCol.Children.Add(rightCard);

            content.Children.Add(twoCol);

            // 2.45 Compact GPU Model Spoof Strip (RX 560)
            content.Children.Add(BuildGpuSpoofCard());

            // 2.5 Compact Log Console
            content.Children.Add(BuildLogCard());

            scroll.Content = content;
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            // 3. Minimal Footer
            var footer = new Border
            {
                Background = _bgInner,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 8, 22, 8)
            };
            var fGrid = new Grid();
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fGrid.Children.Add(new TextBlock
            {
                Text = "NovaFSR v" + DriverEngine.AppVersion + "  ·  作者：" + DriverEngine.AuthorName + "  ·  GPL-3.0 免费开源",
                FontSize = 11.5,
                Foreground = _textMuted,
                VerticalAlignment = VerticalAlignment.Center
            });
            var fRight = new TextBlock
            {
                Text = "本软件完全免费，严禁倒卖！如花钱购买请立即退款 · 仅供学习研究",
                FontSize = 11.5,
                Foreground = _amberFg,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(fRight, 1);
            fGrid.Children.Add(fRight);
            footer.Child = fGrid;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private UIElement CreateBrandLogoMark()
        {
            var container = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Background = CreateGrad("#1D3349", "#131C26", 0, 0, 1, 1),
                BorderBrush = _borderAccent,
                BorderThickness = new Thickness(1)
            };
            var canvas = new Canvas { Width = 26, Height = 26 };
            // Minimalist geometric prism chevron (clean Steam/hardware aesthetic)
            var poly = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(13, 4),
                    new Point(21, 14),
                    new Point(17.5, 14),
                    new Point(13, 8.8),
                    new Point(8.5, 14),
                    new Point(5, 14)
                }),
                Fill = CreateGrad("#66C0F4", "#1A9FFF", 0, 0, 1, 1)
            };
            var spark = new Polygon
            {
                Points = new PointCollection(new[]
                {
                    new Point(13, 12.5),
                    new Point(16.8, 17),
                    new Point(13, 21.5),
                    new Point(9.2, 17)
                }),
                Fill = BrushHex("#8ED629")
            };
            canvas.Children.Add(poly);
            canvas.Children.Add(spark);
            container.Child = canvas;
            return container;
        }

        private Border BuildHeroPanel()
        {
            var hero = new Border
            {
                Background = _heroGrad,
                BorderBrush = _borderAccent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(20, 18, 20, 18),
                Margin = new Thickness(0, 0, 0, 12)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };

            var statusRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusPill = new Border
            {
                Background = _greenBg,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 3, 9, 3),
                Margin = new Thickness(0, 0, 10, 0)
            };
            var pillInner = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new Ellipse { Width = 7, Height = 7, Fill = _greenFg, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _statusPillText = new TextBlock { Text = "检测中", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = _greenFg };
            pillInner.Children.Add(_statusDot);
            pillInner.Children.Add(_statusPillText);
            _statusPill.Child = pillInner;
            statusRow.Children.Add(_statusPill);

            _heroTitle = new TextBlock
            {
                Text = "正在读取 AMD 显卡驱动",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusRow.Children.Add(_heroTitle);
            left.Children.Add(statusRow);

            _gpuMetaLine = new TextBlock
            {
                FontSize = 12.5,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 9, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            _dllMetaLine = new TextBlock
            {
                FontSize = 12,
                Foreground = _textMuted,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            left.Children.Add(_gpuMetaLine);
            left.Children.Add(_dllMetaLine);

            grid.Children.Add(left);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            _btnApplyPatch = CreateGradientButton("启用 FSR 4 补丁", 174, 42, _steamBlueGrad, _steamBlueHover);
            _btnApplyPatch.FontSize = 14;
            _btnApplyPatch.FontWeight = FontWeights.SemiBold;
            _btnApplyPatch.Click += async (s, e) => await ExecuteApplyAsync();

            _btnRestorePatch = CreateGradientButton("恢复原版驱动", 174, 42, _steamGreenGrad, _steamGreenHover);
            _btnRestorePatch.FontSize = 14;
            _btnRestorePatch.FontWeight = FontWeights.SemiBold;
            _btnRestorePatch.Visibility = Visibility.Collapsed;
            _btnRestorePatch.Click += async (s, e) => await ExecuteRestoreAsync();

            _bootStateCaption = new TextBlock
            {
                Text = "重启自愈保护：待命",
                FontSize = 11,
                Foreground = _textSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };

            right.Children.Add(_btnApplyPatch);
            right.Children.Add(_btnRestorePatch);
            right.Children.Add(_bootStateCaption);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            hero.Child = grid;
            return hero;
        }

        private Border BuildAntiCrashCard()
        {
            var card = CreateSteamCard();
            var sp = new StackPanel();
            sp.Children.Add(CreateCardTitle("补丁选项与防闪退", "模型切换、内核防闪退与缓存维护"));

            _chkDeltaForceFix = CreateSteamToggle("三角洲行动防闪退内核修复（推荐）", _settings.EnableDeltaForceCrashFix);
            _chkDeltaForceFix.Margin = new Thickness(0, 10, 0, 5);
            _chkDeltaForceFix.Checked += (s, e) => { _settings.EnableDeltaForceCrashFix = true; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            _chkDeltaForceFix.Unchecked += (s, e) => { _settings.EnableDeltaForceCrashFix = false; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            sp.Children.Add(_chkDeltaForceFix);

            _chkQualityNativeAa = CreateSteamToggle("质量优先强制 1.0x Native AA（等效 DLAA）", _settings.EnableQualityNativeAa);
            _chkQualityNativeAa.Margin = new Thickness(0, 2, 0, 5);
            _chkQualityNativeAa.ToolTip = "P6 补丁：在驱动侧将 FSR「质量优先」默认 1.5x 倍率覆写为 1.0x 原生分辨率（等效 DLAA），完全不动游戏文件。已实测支持《三角洲行动》（水印显示 NATIVE-AA 1.00x），建议进游戏后切一次 FSR 档位确认生效。";
            _chkQualityNativeAa.Checked += (s, e) => { _settings.EnableQualityNativeAa = true; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            _chkQualityNativeAa.Unchecked += (s, e) => { _settings.EnableQualityNativeAa = false; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            sp.Children.Add(_chkQualityNativeAa);

            // 3-tier mutually exclusive FSR 4 model selector
            var modelBox = CreateInnerRow();
            modelBox.Margin = new Thickness(0, 6, 0, 6);
            var modelSp = new StackPanel();
            modelSp.Children.Add(new TextBlock
            {
                Text = "FSR 4.1.2 升频模型（需驱动 26.10.1 及以上）",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 0, 0, 5)
            });

            Fsr4ModelMode initMode = _settings.GetEffectiveModelMode();
            _rbModelDefault = CreateSteamRadio("标准 FSR 4.1.2（原版）", "Fsr4ModelGroup", initMode == Fsr4ModelMode.Default);
            _rbModelDefault.ToolTip = "保持 AMD 官方驱动内置的完整版 FSR 4.1.2 原版模型（需驱动 26.10.1 及以上）。";
            _rbModelDefault.Checked += (s, e) => OnModelModeSelected(Fsr4ModelMode.Default);

            _rbModelCybomanExact = CreateSteamRadio("Cyboman Exact（全系无损画质提帧 · 推荐）", "Fsr4ModelGroup", initMode == Fsr4ModelMode.CybomanExact);
            _rbModelCybomanExact.Margin = new Thickness(0, 4, 0, 0);
            _rbModelCybomanExact.ToolTip = "全系独显（RX 6000 / 7000 / 9000）无损画质提帧，与 AMD 官方画质逐字节一致；水印 FSR4-C8-2 / FSR4-C8 / FS4C。";
            _rbModelCybomanExact.Checked += (s, e) => OnModelModeSelected(Fsr4ModelMode.CybomanExact);

            _rbModelLite = CreateSteamRadio("FSR 4.1.2 Lite（仅 RX 6000 / 7000 有效 · 极限提帧）", "Fsr4ModelGroup", initMode == Fsr4ModelMode.Lite);
            _rbModelLite.Margin = new Thickness(0, 4, 0, 0);
            _rbModelLite.ToolTip = "仅对 RX 6000 / 7000（及部分核显）有效（水印 FSR4L-i8）；RX 9000 原生 FP8 更快更清晰，切 Lite 会变糊且无提帧。";
            _rbModelLite.Checked += (s, e) => OnModelModeSelected(Fsr4ModelMode.Lite);

            _txtModelHint = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20, 5, 0, 0)
            };

            modelSp.Children.Add(_rbModelDefault);
            modelSp.Children.Add(_rbModelCybomanExact);
            modelSp.Children.Add(_rbModelLite);
            modelSp.Children.Add(_txtModelHint);
            modelBox.Child = modelSp;
            sp.Children.Add(modelBox);

            _chkBootSelfHeal = CreateSteamToggle("黑屏 / 掉驱动重启后自动恢复原版驱动", _settings.EnableBootSelfHeal);
            _chkBootSelfHeal.Margin = new Thickness(0, 4, 0, 10);
            _chkBootSelfHeal.Checked += (s, e) => { _settings.EnableBootSelfHeal = true; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            _chkBootSelfHeal.Unchecked += (s, e) => { _settings.EnableBootSelfHeal = false; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            sp.Children.Add(_chkBootSelfHeal);

            // Shader cache action row
            var cacheBox = CreateInnerRow();
            var cacheGrid = new Grid();
            cacheGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cacheGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cacheGrid.Children.Add(new TextBlock
            {
                Text = "AMD 着色器缓存",
                FontSize = 12,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            _btnCleanCache = CreateSubtleButton("立即清理", 84, 28);
            _btnCleanCache.Click += async (s, e) => await CleanShaderCachesAsync();
            Grid.SetColumn(_btnCleanCache, 1);
            cacheGrid.Children.Add(_btnCleanCache);
            cacheBox.Child = cacheGrid;
            sp.Children.Add(cacheBox);

            // TDR timeout row
            var tdrBox = CreateInnerRow();
            tdrBox.Margin = new Thickness(0, 8, 0, 0);
            var tdrGrid = new Grid();
            tdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtTdrStatus = new TextBlock
            {
                Text = "驱动超时：检测中",
                FontSize = 12,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            _btnToggleTdr = CreateSubtleButton("放宽至 8s", 84, 28);
            _btnToggleTdr.Click += (s, e) => ToggleTdrDelay();
            Grid.SetColumn(_btnToggleTdr, 1);
            tdrGrid.Children.Add(_txtTdrStatus);
            tdrGrid.Children.Add(_btnToggleTdr);
            tdrBox.Child = tdrGrid;
            sp.Children.Add(tdrBox);

            // FSR 4 Upscaler Watermark row (MLSR-WATERMARK env var, zero game file modification)
            var wmBox = CreateInnerRow();
            wmBox.Margin = new Thickness(0, 8, 0, 0);
            wmBox.ToolTip = "通过 AMD 驱动内置环境变量 MLSR-WATERMARK 在游戏画面显示当前超分模型（如 FSR4 / FS4C / FSR4-i8-2 / FSR4-C8-2 / FSR4-C8 / FSR4L-i8），不修改游戏文件，重启游戏后生效。";
            var wmGrid = new Grid();
            wmGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            wmGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtWatermarkStatus = new TextBlock
            {
                Text = "超分模型水印：检测中",
                FontSize = 12,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _btnToggleWatermark = CreateSubtleButton("开启水印", 84, 28);
            _btnToggleWatermark.Click += async (s, e) => await ToggleWatermarkAsync();
            Grid.SetColumn(_btnToggleWatermark, 1);
            wmGrid.Children.Add(_txtWatermarkStatus);
            wmGrid.Children.Add(_btnToggleWatermark);
            wmBox.Child = wmGrid;
            sp.Children.Add(wmBox);

            sp.Children.Add(new TextBlock
            {
                Text = "要求：AMD Adrenalin 26.10.1 及以上驱动；游玩前建议重编着色器，并关闭悬浮窗 / AFMF / Boost。",
                FontSize = 11.5,
                Foreground = _textMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });

            card.Child = sp;
            return card;
        }

        private Border BuildGpuAndDiagCard()
        {
            var card = CreateSteamCard();
            var sp = new StackPanel();
            sp.Children.Add(CreateCardTitle("显卡与环境检测", "选择目标 AMD 显卡、拦截自动更新与诊断游戏签名"));

            _cmbGpu = CreateSteamComboBox();
            _cmbGpu.Margin = new Thickness(0, 10, 0, 8);
            _cmbGpu.SelectionChanged += async (s, e) =>
            {
                if (_suppressGpuComboEvent) return;
                var g = _cmbGpu.SelectedItem as AmdGpuInfo;
                if (g != null)
                {
                    _selectedGpu = g;
                    _settings.SelectedPnpDeviceId = g.PnpDeviceId;
                    DriverEngine.SaveSettings(_settings);
                    var spoofSt = await Task.Run(() => GpuSpoofEngine.InspectGpu(g));
                    bool isGPatched = g.Scan != null && g.Scan.State == PatchScanState.Patched;
                    bool hasBk = isGPatched && await Task.Run(() => DriverEngine.HasRecoverableBackupFor(g));
                    if (!ReferenceEquals(_selectedGpu, g)) return;
                    _spoofStatus = spoofSt;
                    _hasRecoverableBackup = hasBk;
                    UpdateHeroUi();
                    UpdateSpoofUi();
                }
            };
            sp.Children.Add(_cmbGpu);

            // Windows Update Guard Row
            var wuBox = CreateInnerRow();
            var wuGrid = new Grid();
            wuGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            wuGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtWuStatus = new TextBlock
            {
                Text = "驱动自动更新状态：检测中",
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _btnToggleWu = CreateSubtleButton("禁止更新", 84, 28);
            _btnToggleWu.Click += (s, e) => ToggleWuDriverUpdate();
            Grid.SetColumn(_btnToggleWu, 1);
            wuGrid.Children.Add(_txtWuStatus);
            wuGrid.Children.Add(_btnToggleWu);
            wuBox.Child = wuGrid;
            sp.Children.Add(wuBox);

            // Game FSR Signature Diagnostics
            var diagBox = CreateInnerRow();
            diagBox.Margin = new Thickness(0, 8, 0, 0);
            var diagStack = new StackPanel();
            var diagHead = new Grid();
            diagHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            diagHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            diagHead.Children.Add(new TextBlock
            {
                Text = "游戏 FSR 3.1 签名诊断",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            var btnScan = CreateSubtleButton("选择目录", 84, 26);
            btnScan.Click += async (s, e) =>
            {
                using (var dlg = new Forms.FolderBrowserDialog { Description = "选择游戏安装目录" })
                {
                    if (dlg.ShowDialog() == Forms.DialogResult.OK)
                        await RunGameScanAsync(dlg.SelectedPath);
                }
            };
            Grid.SetColumn(btnScan, 1);
            diagHead.Children.Add(btnScan);
            diagStack.Children.Add(diagHead);

            _txtDiagHint = new TextBlock
            {
                Text = "可直接拖入游戏文件夹，检测是否为厂商自签名。",
                FontSize = 11.5,
                Foreground = _textMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            diagStack.Children.Add(_txtDiagHint);

            _diagResultPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            diagStack.Children.Add(_diagResultPanel);
            diagBox.Child = diagStack;
            sp.Children.Add(diagBox);

            // Community QQ Feedback Group Row
            var qqBox = CreateInnerRow();
            qqBox.Margin = new Thickness(0, 8, 0, 0);
            var qqGrid = new Grid();
            qqGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qqGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var qqInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            qqInfo.Children.Add(new TextBlock
            {
                Text = "问题反馈 / 交流群",
                FontSize = 11.5,
                Foreground = _textSecondary
            });
            qqInfo.Children.Add(new TextBlock
            {
                Text = "QQ群：1132943188",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _cyanFg,
                Margin = new Thickness(0, 2, 0, 0)
            });
            qqGrid.Children.Add(qqInfo);

            var btnCopyQq = CreateSubtleButton("复制群号", 84, 28);
            btnCopyQq.Click += async (s, e) =>
            {
                if (TryCopyToClipboard("1132943188"))
                {
                    btnCopyQq.Content = "已复制 ✓";
                    Log("已复制反馈 QQ 群号：1132943188");
                    await Task.Delay(1600);
                    btnCopyQq.Content = "复制群号";
                }
                else
                {
                    Log("复制 QQ 群号失败：剪贴板正被其他程序占用（QQ群：1132943188）。");
                }
            };
            Grid.SetColumn(btnCopyQq, 1);
            qqGrid.Children.Add(btnCopyQq);
            qqBox.Child = qqGrid;
            sp.Children.Add(qqBox);

            // Free & Open-Source Anti-Resale Notice (fills right-card lower blank area)
            var freeNoticeBox = new Border
            {
                Background = BrushHex("#291E1C"),
                BorderBrush = BrushHex("#7A3E36"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 8, 0, 0)
            };
            var freeNoticeSp = new StackPanel();
            freeNoticeSp.Children.Add(new TextBlock
            {
                Text = "免费开源声明 · 严禁任何形式倒卖",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = _amberFg
            });
            freeNoticeSp.Children.Add(new TextBlock
            {
                Text = "NovaFSR 由作者「时一Five」基于 GPL-3.0 协议完全免费开源，从未在任何平台收费售卖或授权代售。如果您是花钱购买本软件，请立即申请退款并举报无良倒卖商！免费原版请加 QQ 群 1132943188 或前往 GitHub 获取。",
                FontSize = 11.5,
                Foreground = _textPrimary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17,
                Margin = new Thickness(0, 4, 0, 0)
            });
            freeNoticeBox.Child = freeNoticeSp;
            sp.Children.Add(freeNoticeBox);

            card.Child = sp;
            return card;
        }

        private Border BuildGpuSpoofCard()
        {
            var card = CreateSteamCard();
            card.Padding = new Thickness(16, 11, 16, 11);
            card.Margin = new Thickness(0, 0, 0, 12);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(new TextBlock
            {
                Text = "显卡型号伪装（AMD 独显）",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            _spoofPill = new Border
            {
                Background = _bgInner,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _spoofPillText = new TextBlock
            {
                Text = "检测中",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textSecondary
            };
            _spoofPill.Child = _spoofPillText;
            head.Children.Add(_spoofPill);
            left.Children.Add(head);

            _txtSpoofInfo = new TextBlock
            {
                Text = "正在读取独显硬件原型号...",
                FontSize = 11.5,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            };
            left.Children.Add(_txtSpoofInfo);
            grid.Children.Add(left);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnSpoofApply = CreateGradientButton("改为 RX 560", 112, 30, _steamBlueGrad, _steamBlueHover);
            _btnSpoofApply.Click += async (s, e) => await ExecuteApplySpoofAsync();

            _btnSpoofRestore = CreateGradientButton("还原型号", 112, 30, _steamGreenGrad, _steamGreenHover);
            _btnSpoofRestore.Visibility = Visibility.Collapsed;
            _btnSpoofRestore.Click += async (s, e) => await ExecuteRestoreSpoofAsync();

            btns.Children.Add(_btnSpoofApply);
            btns.Children.Add(_btnSpoofRestore);
            Grid.SetColumn(btns, 1);
            grid.Children.Add(btns);

            card.Child = grid;
            return card;
        }

        private Border BuildLogCard()
        {
            var card = CreateSteamCard();
            card.Padding = new Thickness(14, 10, 14, 12);
            var sp = new StackPanel();
            var logHead = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            logHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            logHead.Children.Add(new TextBlock
            {
                Text = "运行日志",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });
            var btnDiag = CreateSubtleButton("复制诊断信息", 98, 24);
            btnDiag.FontSize = 11.5;
            btnDiag.Click += async (s, e) =>
            {
                try
                {
                    string report = await Task.Run(() => DriverEngine.BuildDiagnosticReport(_gpus));
                    if (TryCopyToClipboard(report))
                    {
                        btnDiag.Content = "已复制 ✓";
                        Log("已复制完整诊断信息到剪贴板，可直接发群排查。");
                        await Task.Delay(1600);
                        btnDiag.Content = "复制诊断信息";
                    }
                    else
                    {
                        Directory.CreateDirectory(DriverEngine.LogsDir);
                        string fallbackFile = System.IO.Path.Combine(DriverEngine.LogsDir, "diagnostic_report.txt");
                        File.WriteAllText(fallbackFile, report, System.Text.Encoding.UTF8);
                        Log("剪贴板被其他程序占用，已自动导出诊断文件：" + fallbackFile);
                        try { Process.Start("notepad.exe", fallbackFile); } catch { }
                    }
                }
                catch (Exception ex)
                {
                    Log("复制诊断信息失败：" + ex.Message);
                }
            };
            Grid.SetColumn(btnDiag, 1);
            logHead.Children.Add(btnDiag);
            sp.Children.Add(logHead);
            _txtLog = new TextBox
            {
                IsReadOnly = true,
                Height = 86,
                Padding = new Thickness(8, 6, 8, 6),
                FontFamily = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),
                FontSize = 11.5,
                Background = _bgInner,
                Foreground = _textSecondary,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(_txtLog);
            card.Child = sp;
            return card;
        }

        // ==================== Steam Styled Controls ====================
        private Border CreateSteamCard()
        {
            return new Border
            {
                Background = _bgCard,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16, 14, 16, 14)
            };
        }

        private Border CreateInnerRow()
        {
            return new Border
            {
                Background = _bgInner,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 8, 10, 8)
            };
        }

        private StackPanel CreateCardTitle(string title, string sub)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textPrimary
            });
            sp.Children.Add(new TextBlock
            {
                Text = sub,
                FontSize = 11.5,
                Foreground = _textMuted,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            return sp;
        }

        private Button CreateGradientButton(string text, double width, double height, Brush normalBg, Brush hoverBg)
        {
            return CreateStyledButton(text, width, height, normalBg, hoverBg, Brushes.White, Brushes.Transparent);
        }

        private Button CreateSubtleButton(string text, double width, double height)
        {
            return CreateStyledButton(text, width, height, _subtleBtnBg, _subtleBtnHover, _textPrimary, _borderHair);
        }

        private Button CreateStyledButton(string text, double width, double height, Brush bg, Brush hoverBg, Brush fg, Brush border)
        {
            var btn = new Button
            {
                Content = text,
                MinWidth = width,
                Height = height,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = fg,
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.PaddingProperty, new Thickness(14, 0, 14, 0));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "bd"));
            tpl.Triggers.Add(hoverTrigger);

            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42, "bd"));
            tpl.Triggers.Add(disabledTrigger);

            btn.Template = tpl;
            return btn;
        }

        private RadioButton CreateSteamRadio(string label, string groupName, bool isChecked)
        {
            return new RadioButton
            {
                Content = label,
                GroupName = groupName,
                IsChecked = isChecked,
                Foreground = _textPrimary,
                FontSize = 12,
                Cursor = Cursors.Hand,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private Fsr4ModelMode GetSelectedModelModeFromUi()
        {
            if (_rbModelCybomanExact != null && _rbModelCybomanExact.IsChecked == true) return Fsr4ModelMode.CybomanExact;
            if (_rbModelLite != null && _rbModelLite.IsChecked == true) return Fsr4ModelMode.Lite;
            return Fsr4ModelMode.Default;
        }

        private void OnModelModeSelected(Fsr4ModelMode mode)
        {
            _settings.SetEffectiveModelMode(mode);
            DriverEngine.SaveSettings(_settings);
            if (mode == Fsr4ModelMode.Lite && DriverEngine.IsRdna4Rx9000Gpu(_selectedGpu))
                Log("提醒：检测到 RX 9000 (RDNA 4) 显卡。原生 FP8 模型已是最优解，强制切回 INT8 Lite (FSR4L-i8) 无帧数提升且画面变糊，不建议开启。");
            if (IsCurrentGpuPatched())
                Log("已切换模型模式为「" + GetModelModeLabel(mode) + "」：请先点击「恢复原版驱动」，再重新启用补丁以生效。");
            UpdateHeroUi();
        }

        private static string GetModelModeLabel(Fsr4ModelMode mode)
        {
            if (mode == Fsr4ModelMode.CybomanExact) return "Cyboman Exact 加速";
            if (mode == Fsr4ModelMode.Lite) return "FSR 4.1.2 Lite 高性能模型";
            return "标准 FSR 4.1.2 完整模型";
        }

        private CheckBox CreateSteamToggle(string label, bool isChecked)
        {
            var cb = new CheckBox
            {
                Content = label,
                IsChecked = isChecked,
                Foreground = _textPrimary,
                FontSize = 12.5,
                Cursor = Cursors.Hand
            };

            var tpl = new ControlTemplate(typeof(CheckBox));
            var grid = new FrameworkElementFactory(typeof(Grid));
            var c1 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c1.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
            var c2 = new FrameworkElementFactory(typeof(ColumnDefinition));
            c2.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
            grid.AppendChild(c1);
            grid.AppendChild(c2);

            var track = new FrameworkElementFactory(typeof(Border));
            track.Name = "track";
            track.SetValue(Border.WidthProperty, 36.0);
            track.SetValue(Border.HeightProperty, 19.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(9.5));
            track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            track.SetValue(Border.BorderBrushProperty, _borderAccent);
            track.SetValue(Border.BackgroundProperty, _bgInner);
            track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            track.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));

            var thumb = new FrameworkElementFactory(typeof(Border));
            thumb.Name = "thumb";
            thumb.SetValue(Border.WidthProperty, 13.0);
            thumb.SetValue(Border.HeightProperty, 13.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(6.5));
            thumb.SetValue(Border.BackgroundProperty, _textSecondary);
            thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(2.5, 0, 2.5, 0));
            track.AppendChild(thumb);

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(Grid.ColumnProperty, 1);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);

            grid.AppendChild(track);
            grid.AppendChild(cp);
            tpl.VisualTree = grid;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, BrushHex("#1A9FFF"), "track"));
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, BrushHex("#1A9FFF"), "track"));
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, Brushes.White, "thumb"));
            checkedTrigger.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "thumb"));
            tpl.Triggers.Add(checkedTrigger);

            cb.Template = tpl;
            return cb;
        }

        private ComboBox CreateSteamComboBox()
        {
            var cb = new ComboBox
            {
                FontSize = 12,
                Height = 32,
                Foreground = _textPrimary,
                Background = _bgInner,
                BorderBrush = _borderHair,
                DisplayMemberPath = "ComboLabel"
            };

            // Full dark Steam ControlTemplate so dropdown & box are crisp on every Windows version
            var tpl = new ControlTemplate(typeof(ComboBox));
            var rootGrid = new FrameworkElementFactory(typeof(Grid));

            var toggle = new FrameworkElementFactory(typeof(ToggleButton));
            toggle.Name = "ToggleButton";
            toggle.SetValue(ToggleButton.FocusableProperty, false);
            toggle.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent),
                Mode = System.Windows.Data.BindingMode.TwoWay
            });

            var toggleTpl = new ControlTemplate(typeof(ToggleButton));
            var tBd = new FrameworkElementFactory(typeof(Border));
            tBd.Name = "tBd";
            tBd.SetValue(Border.BackgroundProperty, _bgInner);
            tBd.SetValue(Border.BorderBrushProperty, _borderHair);
            tBd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tBd.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            var arrow = new FrameworkElementFactory(typeof(TextBlock));
            arrow.SetValue(TextBlock.TextProperty, "▾");
            arrow.SetValue(TextBlock.ForegroundProperty, _textSecondary);
            arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            tBd.AppendChild(arrow);
            toggleTpl.VisualTree = tBd;
            toggle.SetValue(Control.TemplateProperty, toggleTpl);
            rootGrid.AppendChild(toggle);

            var contentSite = new FrameworkElementFactory(typeof(ContentPresenter));
            contentSite.Name = "ContentSite";
            contentSite.SetValue(UIElement.IsHitTestVisibleProperty, false);
            contentSite.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            contentSite.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("SelectionBoxItemTemplate")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            contentSite.SetValue(TextBlock.ForegroundProperty, _textPrimary);
            contentSite.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            contentSite.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 26, 0));
            contentSite.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            rootGrid.AppendChild(contentSite);

            var popup = new FrameworkElementFactory(typeof(Popup));
            popup.Name = "Popup";
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Fade);
            popup.SetBinding(Popup.IsOpenProperty, new System.Windows.Data.Binding("IsDropDownOpen")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });

            var dropBorder = new FrameworkElementFactory(typeof(Border));
            dropBorder.SetValue(Border.BackgroundProperty, _bgCard);
            dropBorder.SetValue(Border.BorderBrushProperty, _borderAccent);
            dropBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            dropBorder.SetBinding(FrameworkElement.MinWidthProperty, new System.Windows.Data.Binding("ActualWidth")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            var sv = new FrameworkElementFactory(typeof(ScrollViewer));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            sv.AppendChild(itemsPresenter);
            dropBorder.AppendChild(sv);
            popup.AppendChild(dropBorder);
            rootGrid.AppendChild(popup);

            tpl.VisualTree = rootGrid;
            cb.Template = tpl;

            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, _textPrimary));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(10, 7, 10, 7)));
            var hoverT = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverT.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, _subtleBtnBg));
            itemStyle.Triggers.Add(hoverT);
            cb.ItemContainerStyle = itemStyle;

            return cb;
        }

        // ==================== Risk Disclaimer Modal (SizeToContent = Height, Zero Clipping!) ====================
        private void ShowRiskDisclaimerModal(bool forceChoice)
        {
            var dlg = new Window
            {
                Title = "风险提示 · NovaFSR (by " + DriverEngine.AuthorName + ")",
                Owner = this,
                Width = 520,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = _bgCanvas,
                Foreground = _textPrimary,
                FontFamily = FontFamily
            };
            dlg.SourceInitialized += (s, e) =>
            {
                IntPtr h = new WindowInteropHelper(dlg).Handle;
                NativeWin32.ApplySteamDarkWindowStyle(h);
            };

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 22) };

            root.Children.Add(new TextBlock
            {
                Text = "使用前风险告知",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = _amberFg
            });
            root.Children.Add(new TextBlock
            {
                Text = "NovaFSR v" + DriverEngine.AppVersion + " · 作者：" + DriverEngine.AuthorName,
                FontSize = 12,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 3, 0, 14)
            });

            var box = new Border
            {
                Background = _bgCard,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16, 14, 16, 14)
            };
            box.Child = new TextBlock
            {
                Text =
                    "1. 驱动签名变动：启用补丁后，系统驱动组件将暂时失去官方数字签名；游戏结束后请及时点击「恢复原版驱动」。\n\n" +
                    "2. 反作弊风险：本工具不修改游戏文件，但在含内核级反作弊（ACE / EAC / Vanguard 等）的联网游戏中使用并非零风险，如触发策略拦截或账号异常需自行承担后果。\n\n" +
                    "3. 防闪退建议：使用前请关闭 Windows 与 Adrenalin 驱动自动更新，保持「重启自动恢复」开启，并在游戏内重新预热着色器。",
                FontSize = 12.5,
                Foreground = _textPrimary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20
            };
            root.Children.Add(box);

            var chkAgree = new CheckBox
            {
                Content = "我已了解上述风险，自愿承担使用后果",
                IsChecked = _settings.RiskAcknowledged,
                Foreground = _textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 16, 0, 18),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            root.Children.Add(chkAgree);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var btnCancel = CreateSubtleButton(forceChoice ? "退出软件" : "关闭", 104, 36);
            btnCancel.Margin = new Thickness(0, 0, 10, 0);
            btnCancel.Click += (s, e) =>
            {
                dlg.DialogResult = false;
                dlg.Close();
            };

            var btnOk = CreateGradientButton("同意并继续", 126, 36, _steamBlueGrad, _steamBlueHover);
            btnOk.IsEnabled = chkAgree.IsChecked == true;
            chkAgree.Checked += (s, e) => btnOk.IsEnabled = true;
            chkAgree.Unchecked += (s, e) => btnOk.IsEnabled = false;
            btnOk.Click += (s, e) =>
            {
                _settings.RiskAcknowledged = true;
                DriverEngine.SaveSettings(_settings);
                dlg.DialogResult = true;
                dlg.Close();
            };

            btnRow.Children.Add(btnCancel);
            btnRow.Children.Add(btnOk);
            root.Children.Add(btnRow);

            dlg.Content = root;
            bool? res = dlg.ShowDialog();
            if (forceChoice && res != true)
            {
                _allowDirectExit = true;
                Close();
            }
        }

        // ==================== Lifecycle & Actions ====================
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            SelfUpdater.CleanupOldExecutable();

            if (DriverEngine.IsRunningFromTempArchive())
            {
                MessageBox.Show(this,
                    "检测到你正在压缩包临时目录中运行 NovaFSR！\n\n请先将整个压缩包解压到固定文件夹（如桌面或 D 盘）后再双击运行，否则驱动备份文件与开机自愈功能可能失效。",
                    "请先解压后运行 · NovaFSR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                _allowDirectExit = true;
                Close();
                return;
            }

            Log("NovaFSR v" + DriverEngine.AppVersion + " 已就绪（作者：" + DriverEngine.AuthorName + "） · 备份目录：" + DriverEngine.BackupDir);
            await Task.Run(() => DriverEngine.SyncCybomanPakCacheIfAvailable());

            var olderInstall = await Task.Run(() => SelfUpdater.FindExistingOlderInstallation());
            if (olderInstall != null)
            {
                bool migrated = ShowMigrateOldVersionModal(olderInstall);
                if (migrated) return;
                if (!SelfUpdater.IsDevWorkspaceDir(DriverEngine.BaseDir))
                    SelfUpdater.SaveInstallRecord(DriverEngine.ExePath, DriverEngine.AppVersion);
            }
            else if (!SelfUpdater.IsDevWorkspaceDir(DriverEngine.BaseDir))
            {
                SelfUpdater.SaveInstallRecord(DriverEngine.ExePath, DriverEngine.AppVersion);
            }

            await RefreshAllAsync();

            if (!_settings.RiskAcknowledged)
            {
                ShowRiskDisclaimerModal(forceChoice: true);
            }

            // Silent background update check (never pops up unless user clicks)
            var _ = CheckAndShowUpdateAsync(silent: true);
        }

        private void InitTrayAndGameWatcher()
        {
            try
            {
                _trayIcon = new Forms.NotifyIcon
                {
                    Text = "NovaFSR v" + DriverEngine.AppVersion,
                    Visible = false
                };
                try
                {
                    _trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(DriverEngine.ExePath);
                }
                catch { }

                var menu = new Forms.ContextMenuStrip();
                menu.Items.Add("打开 NovaFSR", null, (s, e) => Dispatcher.BeginInvoke(new Action(RestoreFromTray)));
                menu.Items.Add("立即恢复原版驱动", null, (s, e) => Dispatcher.BeginInvoke(new Action(async () =>
                {
                    RestoreFromTray();
                    await ExecuteRestoreAsync();
                })));
                menu.Items.Add(new Forms.ToolStripSeparator());
                menu.Items.Add("退出", null, (s, e) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    _allowDirectExit = true;
                    Close();
                })));
                _trayIcon.ContextMenuStrip = menu;
                _trayIcon.DoubleClick += (s, e) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
                _trayIcon.BalloonTipClicked += (s, e) => Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            }
            catch { }

            _gameWatchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _gameWatchTimer.Tick += (s, e) => PollGameExitState();
            _gameWatchTimer.Start();

            try
            {
                _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ActivateEventName);
                _activateWaitReg = ThreadPool.RegisterWaitForSingleObject(
                    _activateEvent,
                    (state, timedOut) => Dispatcher.BeginInvoke(new Action(RestoreFromTray)),
                    null, -1, false);
            }
            catch { }
        }

        private bool IsCurrentGpuPatched()
        {
            return _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Patched;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            if (_trayIcon != null) _trayIcon.Visible = false;
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            if (!_allowDirectExit && IsCurrentGpuPatched() && _trayIcon != null)
            {
                e.Cancel = true;
                Hide();
                _trayIcon.Visible = true;
                _trayIcon.ShowBalloonTip(
                    4000,
                    "NovaFSR 仍在托盘守护",
                    "FSR 4 补丁当前处于生效状态，游玩结束后请双击托盘图标恢复原版驱动。",
                    Forms.ToolTipIcon.Info);
            }
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            try
            {
                if (_gameWatchTimer != null) _gameWatchTimer.Stop();
                if (_activateWaitReg != null) { _activateWaitReg.Unregister(null); _activateWaitReg = null; }
                if (_activateEvent != null) { _activateEvent.Dispose(); _activateEvent = null; }
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
            }
            catch { }
        }

        private void PollGameExitState()
        {
            if (!IsCurrentGpuPatched())
            {
                _seenGameRunning = false;
                _notifiedGameExit = false;
                return;
            }

            bool runningNow = false;
            try
            {
                string[] watched = new[] { "DeltaForceClient-Win64-Shipping", "DeltaForceClient" };
                foreach (string name in watched)
                {
                    if (Process.GetProcessesByName(name).Length > 0)
                    {
                        runningNow = true;
                        break;
                    }
                }
            }
            catch { }

            if (runningNow)
            {
                _seenGameRunning = true;
                _notifiedGameExit = false;
            }
            else if (_seenGameRunning && !_notifiedGameExit)
            {
                _notifiedGameExit = true;
                _seenGameRunning = false;
                Log("检测到游戏已退出，提醒恢复官方原版驱动。");
                if (_trayIcon != null)
                {
                    bool wasVisible = _trayIcon.Visible;
                    _trayIcon.Visible = true;
                    _trayIcon.ShowBalloonTip(
                        5000,
                        "游戏已退出 · NovaFSR 提醒",
                        "点击此处返回 NovaFSR 一键恢复官方原版驱动。",
                        Forms.ToolTipIcon.Warning);
                    if (!wasVisible && IsVisible)
                    {
                        Task.Delay(6000).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (_trayIcon != null && IsVisible) _trayIcon.Visible = false;
                        })));
                    }
                }
            }
        }

        private async Task RefreshAllAsync()
        {
            SetBusy(true);
            try
            {
                var gpus = await Task.Run(() => DriverEngine.DiscoverAmdGpus());
                var wu = await Task.Run(() => DriverEngine.CheckDriverAutoUpdateStatus());
                int tdr = await Task.Run(() => DriverEngine.GetTdrDelaySeconds());
                bool wmEnabled = await Task.Run(() => DriverEngine.IsFsr4WatermarkEnabled());

                _gpus = gpus;
                _suppressGpuComboEvent = true;
                try
                {
                    _cmbGpu.ItemsSource = null;
                    _cmbGpu.ItemsSource = _gpus;

                    AmdGpuInfo pick = null;
                    if (!string.IsNullOrEmpty(_settings.SelectedPnpDeviceId))
                        pick = _gpus.FirstOrDefault(g => string.Equals(g.PnpDeviceId, _settings.SelectedPnpDeviceId, StringComparison.OrdinalIgnoreCase));
                    if (pick == null && _gpus.Count > 0)
                        pick = _gpus[0];

                    _selectedGpu = pick;
                    if (pick != null) _cmbGpu.SelectedItem = pick;
                }
                finally
                {
                    _suppressGpuComboEvent = false;
                }

                bool isSelPatched = _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Patched;
                _hasRecoverableBackup = isSelPatched && await Task.Run(() => DriverEngine.HasRecoverableBackupFor(_selectedGpu));
                _spoofStatus = _selectedGpu != null ? await Task.Run(() => GpuSpoofEngine.InspectGpu(_selectedGpu)) : null;

                _txtWuStatus.Text = wu.WuDriverUpdatesBlocked
                    ? "Win 自动更新驱动：已拦截"
                    : "Win 自动更新驱动：未拦截（建议禁止）";
                _txtWuStatus.Foreground = wu.WuDriverUpdatesBlocked ? _greenFg : _amberFg;
                _btnToggleWu.Content = wu.WuDriverUpdatesBlocked ? "恢复默认" : "禁止更新";
                _btnToggleWu.Tag = wu.WuDriverUpdatesBlocked;

                bool tdrExtended = tdr >= 8;
                _txtTdrStatus.Text = string.Format("驱动超时：{0}s", tdr);
                _btnToggleTdr.Content = tdrExtended ? "恢复默认" : "放宽至 8s";
                _btnToggleTdr.Tag = tdrExtended;

                UpdateWatermarkUi(wmEnabled);

                UpdateHeroUi();
                UpdateSpoofUi();
                Log(string.Format("环境刷新完成：检测到 {0} 张 AMD 显卡。", _gpus.Count));
            }
            catch (Exception ex)
            {
                Log("刷新失败：" + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void UpdateSpoofUi()
        {
            if (_spoofPill == null || _txtSpoofInfo == null) return;

            var st = _spoofStatus;
            if (st == null)
            {
                _spoofPill.Background = _redBg;
                _spoofPillText.Foreground = _redFg;
                _spoofPillText.Text = "未检测到";
                _txtSpoofInfo.Text = "未检测到可修改的 AMD 独立显卡";
                _txtSpoofInfo.Foreground = _textSecondary;
                _btnSpoofApply.Visibility = Visibility.Visible;
                _btnSpoofApply.IsEnabled = false;
                _btnSpoofRestore.Visibility = Visibility.Collapsed;
                return;
            }

            _txtSpoofInfo.Text = st.Summary;

            switch (st.State)
            {
                case GpuSpoofState.Original:
                    _spoofPill.Background = _greenBg;
                    _spoofPillText.Foreground = _greenFg;
                    _spoofPillText.Text = "原版";
                    _txtSpoofInfo.Foreground = _textSecondary;
                    _btnSpoofApply.Visibility = Visibility.Visible;
                    _btnSpoofApply.IsEnabled = !_isBusy && st.CanSpoof;
                    _btnSpoofRestore.Visibility = Visibility.Collapsed;
                    break;

                case GpuSpoofState.SpoofedByNovaFsr:
                    _spoofPill.Background = _amberBg;
                    _spoofPillText.Foreground = _amberFg;
                    _spoofPillText.Text = "已改为 RX 560";
                    _txtSpoofInfo.Foreground = _amberFg;
                    _btnSpoofApply.Visibility = Visibility.Collapsed;
                    _btnSpoofRestore.Visibility = Visibility.Visible;
                    _btnSpoofRestore.IsEnabled = !_isBusy && st.CanRestore;
                    break;

                case GpuSpoofState.ModifiedExternally:
                    _spoofPill.Background = _redBg;
                    _spoofPillText.Foreground = _redFg;
                    _spoofPillText.Text = "外部已修改";
                    _txtSpoofInfo.Foreground = _amberFg;
                    _btnSpoofApply.Visibility = Visibility.Visible;
                    _btnSpoofApply.IsEnabled = false;
                    _btnSpoofRestore.Visibility = Visibility.Collapsed;
                    break;

                default:
                    _spoofPill.Background = _bgInner;
                    _spoofPillText.Foreground = _textMuted;
                    _spoofPillText.Text = "已跳过";
                    _txtSpoofInfo.Foreground = _textMuted;
                    _btnSpoofApply.Visibility = Visibility.Visible;
                    _btnSpoofApply.IsEnabled = false;
                    _btnSpoofRestore.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        private async Task ExecuteApplySpoofAsync()
        {
            if (_selectedGpu == null) return;
            var st = _spoofStatus;
            if (st != null && st.State == GpuSpoofState.ModifiedExternally)
            {
                MessageBox.Show(this, st.Summary, "显卡型号修改 · 提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string hwName = st != null && !string.IsNullOrWhiteSpace(st.OriginalHardwareName) ? st.OriginalHardwareName : _selectedGpu.DisplayName;
            var confirm = MessageBox.Show(this,
                string.Format("将把当前独显「{0}」修改为「{1}」。\n\n仅修改所选 AMD 独显，不会影响核显或虚拟显卡。是否继续？",
                    hwName, GpuSpoofEngine.DefaultSpoofTargetName),
                "确认修改显卡型号 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            SetBusy(true);
            try
            {
                var gpu = _selectedGpu;
                var res = await Task.Run(() => GpuSpoofEngine.ApplySpoof(gpu, GpuSpoofEngine.DefaultSpoofTargetName));
                Log(res.Message.Replace("\n", " "));
                if (!res.Success)
                {
                    MessageBox.Show(this, res.Message, "修改失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    var heavyProcs = await Task.Run(() => GpuSpoofEngine.DetectActiveGpuHeavyProcesses());
                    string action = ShowGpuSpoofEffectModal("修改成功 · NovaFSR", res.Message, heavyProcs);
                    if (action == "reboot")
                    {
                        var rb = MessageBox.Show(this,
                            "即将重启电脑使显卡型号修改生效，请确认已保存所有工作。\n\n是否立即重启？",
                            "确认重启 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (rb == MessageBoxResult.Yes)
                            GpuSpoofEngine.RebootComputer();
                    }
                    else if (action == "hotreload")
                    {
                        await ExecuteRestartGpuCoreAsync(gpu.PnpDeviceId);
                    }
                    else
                    {
                        Log("已保存显卡型号修改，手动重启电脑后稳定生效。");
                    }
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateSpoofUi();
            }
        }

        private async Task ExecuteRestoreSpoofAsync()
        {
            SetBusy(true);
            try
            {
                var rec = GpuSpoofEngine.LoadSpoofRecord();
                string pnpId = (rec != null && !string.IsNullOrWhiteSpace(rec.PnpDeviceId))
                    ? rec.PnpDeviceId
                    : (_selectedGpu != null ? _selectedGpu.PnpDeviceId : "");
                var res = await Task.Run(() => GpuSpoofEngine.RestoreSpoof(isBootRecover: false));
                Log(res.Message.Replace("\n", " "));
                if (!res.Success)
                {
                    MessageBox.Show(this, res.Message, "还原失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                else
                {
                    var heavyProcs = await Task.Run(() => GpuSpoofEngine.DetectActiveGpuHeavyProcesses());
                    string action = ShowGpuSpoofEffectModal("还原成功 · NovaFSR", res.Message, heavyProcs);
                    if (action == "reboot")
                    {
                        var rb = MessageBox.Show(this,
                            "即将重启电脑使显卡型号还原生效，请确认已保存所有工作。\n\n是否立即重启？",
                            "确认重启 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (rb == MessageBoxResult.Yes)
                            GpuSpoofEngine.RebootComputer();
                    }
                    else if (action == "hotreload" && !string.IsNullOrEmpty(pnpId))
                    {
                        await ExecuteRestartGpuCoreAsync(pnpId);
                    }
                    else
                    {
                        Log("已保存显卡型号还原，手动重启电脑后稳定生效。");
                    }
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateSpoofUi();
            }
        }

        private string ShowGpuSpoofEffectModal(string title, string resultMessage, List<string> heavyProcs)
        {
            string chosen = "later";
            var dlg = new Window
            {
                Title = title,
                Owner = this,
                Width = 500,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = _bgCanvas,
                Foreground = _textPrimary,
                FontFamily = FontFamily
            };
            dlg.SourceInitialized += (s, e) => NativeWin32.ApplySteamDarkWindowStyle(new WindowInteropHelper(dlg).Handle);

            var root = new StackPanel { Margin = new Thickness(22, 18, 22, 20) };
            root.Children.Add(new TextBlock
            {
                Text = resultMessage,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _greenFg,
                TextWrapping = TextWrapping.Wrap
            });

            root.Children.Add(new TextBlock
            {
                Text = "推荐重启电脑生效（最稳定，不会出现长时间黑屏）。\n\n「热重载显卡驱动」会执行内核级卸载并重建整张 AMD 独显：在高刷/DSC/HDR/多屏、双显卡切换或后台运行动态壁纸/录屏/浏览器时，可能黑屏 10~30 秒甚至更久；若黑屏无反应可尝试按 Win+Ctrl+Shift+B 唤醒。",
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });

            if (heavyProcs != null && heavyProcs.Count > 0)
            {
                var warnBox = new Border
                {
                    Background = _amberBg,
                    BorderBrush = BrushHex("#5C4620"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 10, 0, 0)
                };
                warnBox.Child = new TextBlock
                {
                    Text = "检测到高占用 GPU 程序正在运行：" + string.Join("、", heavyProcs.ToArray()) + "\n建议直接重启电脑，或先退出上述程序后再尝试热重载。",
                    FontSize = 11.5,
                    Foreground = _amberFg,
                    TextWrapping = TextWrapping.Wrap
                };
                root.Children.Add(warnBox);
            }

            if (IsCurrentGpuPatched() && DriverEngine.IsBootRecoveryTaskArmed())
            {
                root.Children.Add(new TextBlock
                {
                    Text = "提示：当前 FSR 4 补丁处于开启状态，重启电脑会触发开机自愈自动还原补丁（不会还原显卡型号伪装）。",
                    FontSize = 11.5,
                    Foreground = _cyanFg,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 10, 0, 0)
                });
            }

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            var btnHotReload = CreateSubtleButton("热重载显卡驱动", 116, 32);
            btnHotReload.Margin = new Thickness(0, 0, 8, 0);
            btnHotReload.Click += (s, e) => { chosen = "hotreload"; dlg.Close(); };

            var btnReboot = CreateSubtleButton("立即重启电脑", 104, 32);
            btnReboot.Margin = new Thickness(0, 0, 8, 0);
            btnReboot.Click += (s, e) => { chosen = "reboot"; dlg.Close(); };

            var btnLater = CreateGradientButton("稍后手动重启（推荐）", 148, 32, _steamGreenGrad, _steamGreenHover);
            btnLater.Click += (s, e) => { chosen = "later"; dlg.Close(); };

            btnRow.Children.Add(btnHotReload);
            btnRow.Children.Add(btnReboot);
            btnRow.Children.Add(btnLater);
            root.Children.Add(btnRow);

            dlg.Content = root;
            dlg.ShowDialog();
            return chosen;
        }

        private bool ShowMigrateOldVersionModal(ExistingInstallInfo olderInstall)
        {
            bool startedMigration = false;
            var dlg = new Window
            {
                Title = "检测到旧版本 · NovaFSR",
                Owner = this,
                Width = 500,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = _bgCanvas,
                Foreground = _textPrimary,
                FontFamily = FontFamily
            };
            dlg.SourceInitialized += (s, e) => NativeWin32.ApplySteamDarkWindowStyle(new WindowInteropHelper(dlg).Handle);

            var root = new StackPanel { Margin = new Thickness(22, 18, 22, 20) };
            root.Children.Add(new TextBlock
            {
                Text = string.Format("检测到旧版本：v{0} → v{1}", olderInstall.Version, DriverEngine.AppVersion),
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = _greenFg
            });
            root.Children.Add(new TextBlock
            {
                Text = string.Format("来源：{0}\n旧版本位置：{1}\n\n是否自动用当前新版覆盖旧版本目录（同时保留原版驱动备份、同步 cyboman_exact.pak），并从原目录重启？",
                    olderInstall.Source, olderInstall.ExePath),
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 10)
            });

            var chkShortcut = new CheckBox
            {
                Content = "覆盖后自动创建/更新桌面快捷方式（NovaFSR）",
                IsChecked = true,
                Foreground = _textPrimary,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0)
            };
            root.Children.Add(chkShortcut);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            var btnKeep = CreateSubtleButton("仅在当前目录运行", 126, 32);
            btnKeep.Margin = new Thickness(0, 0, 8, 0);
            btnKeep.Click += (s, e) => dlg.Close();

            var btnOverwrite = CreateGradientButton("立即覆盖旧版本并重启（推荐）", 198, 32, _steamGreenGrad, _steamGreenHover);
            btnOverwrite.Click += (s, e) =>
            {
                bool ensureSc = chkShortcut.IsChecked == true;
                var res = SelfUpdater.LaunchOverwriteExistingInstall(olderInstall.ExePath, ensureSc);
                if (!res.Success)
                {
                    MessageBox.Show(dlg, res.Message, "覆盖升级失败 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Log(res.Message);
                startedMigration = true;
                _allowDirectExit = true;
                dlg.Close();
                Application.Current.Shutdown();
            };

            btnRow.Children.Add(btnKeep);
            btnRow.Children.Add(btnOverwrite);
            root.Children.Add(btnRow);

            dlg.Content = root;
            dlg.ShowDialog();
            return startedMigration;
        }

        private async Task ExecuteRestartGpuCoreAsync(string pnpDeviceId)
        {
            Log("正在重载 AMD 独显驱动...");
            var res = await Task.Run(() => GpuSpoofEngine.RestartGpuDriver(pnpDeviceId));
            Log(res.Message);
            if (!res.Success || res.Message.Contains("重启电脑"))
            {
                string extraWarn = IsCurrentGpuPatched() && DriverEngine.IsBootRecoveryTaskArmed()
                    ? "\n\n提示：当前 FSR 4 补丁处于开启状态，重启电脑会触发开机自愈自动还原补丁。"
                    : "";
                var rb = MessageBox.Show(this,
                    res.Message + extraWarn + "\n\n是否立即重启电脑？",
                    "显卡驱动重载提示 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (rb == MessageBoxResult.Yes)
                {
                    GpuSpoofEngine.RebootComputer();
                }
            }
        }

        // ==================== One-Click Client Upgrade ====================
        private async Task CheckAndShowUpdateAsync(bool silent)
        {
            if (!silent)
            {
                _btnCheckUpdate.IsEnabled = false;
                _btnCheckUpdate.Content = "检查中...";
            }

            try
            {
                var info = await Task.Run(() => SelfUpdater.CheckForUpdates());
                if (info.Success)
                {
                    _cachedUpdate = info;
                    if (info.HasUpdate)
                    {
                        _btnCheckUpdate.Content = "升级 v" + info.LatestVersion;
                        _btnCheckUpdate.Foreground = _greenFg;
                        _btnCheckUpdate.BorderBrush = _greenFg;
                        Log("发现新版本：NovaFSR v" + info.LatestVersion + "（点击顶部按钮可一键升级）。");
                    }
                    else
                    {
                        _btnCheckUpdate.Content = "检查更新";
                        _btnCheckUpdate.Foreground = _textPrimary;
                        _btnCheckUpdate.BorderBrush = _borderHair;
                    }
                }

                if (silent) return;

                if (!info.Success)
                {
                    var open = MessageBox.Show(this,
                        info.ErrorMessage + "\n\n是否打开 GitHub Releases 页面手动查看？",
                        "检查更新失败 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (open == MessageBoxResult.Yes)
                    {
                        try { Process.Start(info.ReleasePageUrl); } catch { }
                    }
                    return;
                }

                if (!info.HasUpdate)
                {
                    if (!DriverEngine.IsValidCybomanPakFile(DriverEngine.CybomanExactPakPath))
                    {
                        var dl = MessageBox.Show(this,
                            "当前已是最新版本（v" + DriverEngine.AppVersion + "），但程序目录缺少 cyboman_exact.pak 加速差量包，是否立即自动从 GitHub Release 下载补全？",
                            "补全加速差量包 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (dl == MessageBoxResult.Yes)
                        {
                            _btnCheckUpdate.Content = "补全中...";
                            Log("开始从 GitHub Release 自动下载补全 cyboman_exact.pak...");
                            var pakRes = await Task.Run(() => SelfUpdater.DownloadMissingPak(info, pct =>
                                Dispatcher.BeginInvoke(new Action(() => _btnCheckUpdate.Content = "补全 " + pct + "%"))));
                            if (pakRes.Success)
                            {
                                Log(pakRes.Message);
                                await RefreshAllAsync();
                                MessageBox.Show(this, pakRes.Message, "补全成功 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                            }
                            else
                            {
                                Log("补全 cyboman_exact.pak 失败：" + pakRes.Message);
                                MessageBox.Show(this, pakRes.Message, "补全失败 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                            }
                        }
                        return;
                    }
                    MessageBox.Show(this,
                        "当前已是最新版本（v" + DriverEngine.AppVersion + "）。",
                        "检查更新 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                ShowUpdateModal(info);
            }
            finally
            {
                if (!silent)
                {
                    _btnCheckUpdate.IsEnabled = true;
                    if (_cachedUpdate == null || !_cachedUpdate.HasUpdate)
                        _btnCheckUpdate.Content = "检查更新";
                }
            }
        }

        private void ShowUpdateModal(UpdateCheckResult info)
        {
            var dlg = new Window
            {
                Title = "发现新版本 · NovaFSR",
                Owner = this,
                Width = 480,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = _bgCanvas,
                Foreground = _textPrimary,
                FontFamily = FontFamily
            };
            dlg.SourceInitialized += (s, e) => NativeWin32.ApplySteamDarkWindowStyle(new WindowInteropHelper(dlg).Handle);

            var root = new StackPanel { Margin = new Thickness(22, 18, 22, 20) };
            root.Children.Add(new TextBlock
            {
                Text = string.Format("NovaFSR v{0} → v{1}", DriverEngine.AppVersion, info.LatestVersion),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = _greenFg
            });
            root.Children.Add(new TextBlock
            {
                Text = IsCurrentGpuPatched()
                    ? "原地一键升级，无需卸载旧版本；当前原版驱动备份保存在系统目录，升级过程完全保留。"
                    : "原地一键升级，无需卸载旧版本，原版驱动备份与配置将完整保留。",
                FontSize = 12,
                Foreground = _textSecondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 12)
            });

            string notes = info.ReleaseNotes ?? "";
            if (notes.Length > 900) notes = notes.Substring(0, 900) + "...";
            var notesBox = new TextBox
            {
                Text = notes,
                IsReadOnly = true,
                Height = 140,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = _bgInner,
                Foreground = _textPrimary,
                BorderBrush = _borderHair,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12
            };
            root.Children.Add(notesBox);

            var chkShortcut = new CheckBox
            {
                Content = "升级后自动创建/更新桌面快捷方式（NovaFSR）",
                IsChecked = true,
                Foreground = _textPrimary,
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 0)
            };
            root.Children.Add(chkShortcut);

            var txtProg = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                Foreground = _cyanFg,
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            root.Children.Add(txtProg);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var btnWeb = CreateSubtleButton("打开发布页", 96, 32);
            btnWeb.Margin = new Thickness(0, 0, 8, 0);
            btnWeb.Click += (s, e) => { try { Process.Start(info.ReleasePageUrl); } catch { } };

            var btnCancel = CreateSubtleButton("稍后", 76, 32);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += (s, e) => dlg.Close();

            var btnUpgrade = CreateGradientButton("立即一键升级", 122, 32, _steamGreenGrad, _steamGreenHover);
            btnUpgrade.Click += async (s, e) =>
            {
                bool ensureSc = chkShortcut.IsChecked == true;
                chkShortcut.IsEnabled = false;
                btnUpgrade.IsEnabled = false;
                btnCancel.IsEnabled = false;
                btnWeb.IsEnabled = false;
                txtProg.Visibility = Visibility.Visible;
                txtProg.Text = "正在下载新版本安装包 (0%)...";

                var res = await Task.Run(() => SelfUpdater.DownloadAndLaunchUpgrade(info, pct =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        txtProg.Text = pct < 100
                            ? string.Format("正在下载新版本安装包 ({0}%)...", pct)
                            : "下载完成，正在校验并启动原地替换...";
                    }));
                }, ensureSc));

                if (!res.Success)
                {
                    txtProg.Foreground = _redFg;
                    txtProg.Text = res.Message;
                    chkShortcut.IsEnabled = true;
                    btnUpgrade.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                    btnWeb.IsEnabled = true;
                }
                else
                {
                    Log(res.Message);
                    _allowDirectExit = true;
                    dlg.Close();
                    Application.Current.Shutdown();
                }
            };

            btnRow.Children.Add(btnWeb);
            btnRow.Children.Add(btnCancel);
            btnRow.Children.Add(btnUpgrade);
            root.Children.Add(btnRow);

            dlg.Content = root;
            dlg.ShowDialog();
        }

        private void UpdateHeroUi()
        {
            var state = DriverEngine.LoadState();
            bool bootTaskArmed = DriverEngine.IsBootRecoveryTaskArmed();

            if (_selectedGpu == null)
            {
                SetHeroStatus("未检测到显卡", _redBg, _redFg, "未找到可用的 AMD 显卡设备");
                _gpuMetaLine.Text = "请确认已安装 AMD Radeon 显卡及官方驱动。";
                _dllMetaLine.Text = "";
                _bootStateCaption.Text = "";
                _btnApplyPatch.Visibility = Visibility.Visible;
                _btnApplyPatch.IsEnabled = false;
                _btnRestorePatch.Visibility = Visibility.Collapsed;
                return;
            }

            var g = _selectedGpu;
            bool isPatched = g.Scan != null && g.Scan.State == PatchScanState.Patched;
            bool isPatchable = g.Scan != null && g.Scan.State == PatchScanState.OriginalPatchable;
            bool sigValid = g.Signature != null && g.Signature.IsValid;

            bool hasPending = state != null && state.PendingRecovery;
            if (hasPending && isPatched)
            {
                _recoveryBanner.Visibility = Visibility.Visible;
                _recoveryBannerText.Text = "驱动当前处于补丁态，游玩结束后请点击恢复原版驱动。";
            }
            else if (isPatched && !hasPending)
            {
                _recoveryBanner.Visibility = Visibility.Visible;
                _recoveryBannerText.Text = _hasRecoverableBackup
                    ? "驱动处于补丁态（已自动关联本地原版备份），点击右侧可恢复官方原版。"
                    : "驱动处于补丁态，但未找到本地原版备份；请用原目录打开或覆盖安装官方 AMD 驱动恢复。";
            }
            else if (hasPending && !isPatched && sigValid)
            {
                _recoveryBanner.Visibility = Visibility.Visible;
                _recoveryBannerText.Text = "检测到显卡驱动已更新为官方原版，点击右侧可清理旧状态。";
            }
            else
            {
                _recoveryBanner.Visibility = Visibility.Collapsed;
            }

            bool liteAvail = g.Scan != null && g.Scan.LiteModel != null && g.Scan.LiteModel.Available;
            bool liteActive = g.Scan != null && g.Scan.LiteModel != null && g.Scan.LiteModel.AlreadyPatched;
            bool cyboAvail = g.Scan != null && g.Scan.CybomanExact != null && g.Scan.CybomanExact.Available;
            bool cyboActive = g.Scan != null && g.Scan.CybomanExact != null && g.Scan.CybomanExact.AlreadyPatched;
            bool naaAvail = g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.Available;
            bool naaActive = g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.AlreadyPatched;
            Fsr4ModelMode selectedMode = GetSelectedModelModeFromUi();

            if (_chkQualityNativeAa != null)
            {
                if (g.Scan != null && (isPatched || isPatchable) && !naaAvail)
                {
                    _chkQualityNativeAa.IsEnabled = false;
                    _chkQualityNativeAa.Content = "质量优先强制 1.0x Native AA（当前驱动暂未适配）";
                }
                else
                {
                    _chkQualityNativeAa.IsEnabled = true;
                    _chkQualityNativeAa.Content = "质量优先强制 1.0x Native AA（等效 DLAA）";
                }
            }

            if (isPatched)
            {
                bool cfActive = g.Scan != null && g.Scan.CrashFix != null && g.Scan.CrashFix.AlreadyPatched;
                Fsr4ModelMode activeMode = cyboActive ? Fsr4ModelMode.CybomanExact : (liteActive ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);

                string pillLabel;
                string heroHeadline;
                if (cyboActive && cfActive)
                {
                    pillLabel = "Exact+防闪退生效";
                    heroHeadline = "Cyboman Exact 加速与三角洲防闪退已启用";
                }
                else if (cyboActive)
                {
                    pillLabel = "Exact 加速生效";
                    heroHeadline = "Cyboman Exact 原版画质加速已启用";
                }
                else if (liteActive && cfActive)
                {
                    pillLabel = "Lite+防闪退生效";
                    heroHeadline = "FSR 4.1.2 Lite 与三角洲防闪退已启用";
                }
                else if (liteActive)
                {
                    pillLabel = "Lite 补丁生效";
                    heroHeadline = "FSR 4.1.2 Lite 高性能补丁已启用";
                }
                else if (cfActive)
                {
                    pillLabel = "补丁+防闪退生效";
                    heroHeadline = "FSR 4 与三角洲防闪退已启用";
                }
                else
                {
                    pillLabel = "补丁生效中";
                    heroHeadline = "FSR 4 补丁已启用（未含防闪退修复）";
                }

                if (naaActive)
                    heroHeadline += " + 1.0x Native AA";

                SetHeroStatus(pillLabel, _amberBg, _amberFg, heroHeadline);
                _btnApplyPatch.Visibility = Visibility.Collapsed;
                _btnRestorePatch.Visibility = Visibility.Visible;
                _btnRestorePatch.Content = "恢复原版驱动";
                _btnRestorePatch.IsEnabled = !_isBusy;

                if ((hasPending || _hasRecoverableBackup) && selectedMode != activeMode)
                {
                    _recoveryBanner.Visibility = Visibility.Visible;
                    _recoveryBannerText.Text = string.Format("已选择「{0}」，请先点击右侧恢复原版驱动，再重新启用即可切换生效。", GetModelModeLabel(selectedMode));
                }
                else if (!cfActive && hasPending)
                {
                    _recoveryBanner.Visibility = Visibility.Visible;
                    _recoveryBannerText.Text = "检测到旧版补丁（未含三角洲防闪退修复），请先恢复原版后再重新启用。";
                }
                else if (_recoveryBanner.Visibility != Visibility.Visible && (hasPending || _hasRecoverableBackup) && naaAvail && _chkQualityNativeAa != null && (_chkQualityNativeAa.IsChecked == true) != naaActive)
                {
                    _recoveryBanner.Visibility = Visibility.Visible;
                    _recoveryBannerText.Text = "已更改「质量优先 1.0x Native AA」开关，请先点击右侧恢复原版驱动，再重新启用即可生效。";
                }
            }
            else if (isPatchable)
            {
                SetHeroStatus("官方原版", _greenBg, _greenFg, sigValid ? "官方原版驱动（签名完整）" : "原版驱动已就绪");
                _btnApplyPatch.Visibility = Visibility.Visible;
                if (selectedMode == Fsr4ModelMode.CybomanExact && cyboAvail)
                    _btnApplyPatch.Content = "启用 Exact 加速";
                else if (selectedMode == Fsr4ModelMode.Lite && liteAvail)
                    _btnApplyPatch.Content = "启用 FSR 4 Lite";
                else
                    _btnApplyPatch.Content = "启用 FSR 4 补丁";
                _btnApplyPatch.IsEnabled = !_isBusy;
                _btnRestorePatch.Visibility = Visibility.Collapsed;
            }
            else
            {
                SetHeroStatus("暂未适配", _redBg, _redFg, "当前驱动未匹配唯一特征");
                if (hasPending || bootTaskArmed)
                {
                    _btnApplyPatch.Visibility = Visibility.Collapsed;
                    _btnRestorePatch.Visibility = Visibility.Visible;
                    _btnRestorePatch.Content = "清理保护状态";
                    _btnRestorePatch.IsEnabled = !_isBusy;
                }
                else
                {
                    _btnApplyPatch.Visibility = Visibility.Visible;
                    _btnApplyPatch.Content = "暂不可启用";
                    _btnApplyPatch.IsEnabled = false;
                    _btnRestorePatch.Visibility = Visibility.Collapsed;
                }
            }

            bool isRx9000 = DriverEngine.IsRdna4Rx9000Gpu(g);
            if (_rbModelLite != null)
            {
                if (g.Scan != null && (isPatched || isPatchable) && !liteAvail)
                    _rbModelLite.Content = "FSR 4.1.2 Lite（当前驱动未包含）";
                else if (isRx9000)
                    _rbModelLite.Content = "FSR 4.1.2 Lite（仅 6 / 7000 系有效 · 9000 系不推荐）";
                else
                    _rbModelLite.Content = "FSR 4.1.2 Lite（仅 6 / 7000 系有效 · 极限提帧）";
            }
            if (_rbModelCybomanExact != null)
            {
                bool cyboSelectable = cyboAvail || cyboActive;
                _rbModelCybomanExact.IsEnabled = cyboSelectable;
                if (!cyboSelectable && _rbModelCybomanExact.IsChecked == true && _rbModelDefault != null)
                {
                    _rbModelDefault.IsChecked = true;
                    selectedMode = Fsr4ModelMode.Default;
                }
                _rbModelCybomanExact.Content = cyboSelectable
                    ? "Cyboman Exact（全系无损画质提帧 · 推荐）"
                    : "Cyboman Exact（全系无损画质提帧 · 当前不可用）";
            }
            if (_txtModelHint != null)
            {
                var cybo = g.Scan != null ? g.Scan.CybomanExact : null;
                _txtModelHint.Foreground = _textSecondary;
                if (isRx9000)
                {
                    if (selectedMode == Fsr4ModelMode.Lite)
                    {
                        _txtModelHint.Foreground = _amberFg;
                        _txtModelHint.Text = "RX 9000 原生 FP8 更快更清晰，Lite 仅对 6/7000 系有效，请改选 Exact 或标准版。";
                    }
                    else if (selectedMode == Fsr4ModelMode.CybomanExact)
                    {
                        _txtModelHint.Text = "RX 9000 全系无损提帧（FP8 · 水印 FS4C），首次启用建议清理着色器缓存。";
                    }
                    else if (cybo != null && !cybo.PakPresent)
                    {
                        _txtModelHint.Text = "缺少 cyboman_exact.pak（点顶部「检查更新」可一键补全）。";
                    }
                    else if (cyboAvail && cybo != null)
                    {
                        _txtModelHint.Text = "支持 Exact 无损提帧（RX 9000 · " + cybo.TotalShaders + " 个着色器），推荐切换；勿选 Lite。";
                    }
                    else if (cybo != null && !cybo.Available && !cybo.AlreadyPatched)
                    {
                        _txtModelHint.Text = "Exact 提示：" + cybo.StatusSummary;
                    }
                    else
                    {
                        _txtModelHint.Text = "保持原生 FP8 完整模型（水印 FSR4 · 需驱动 26.10.1+）。";
                    }
                }
                else if (cybo != null && !cybo.PakPresent && selectedMode != Fsr4ModelMode.Lite)
                {
                    _txtModelHint.Text = "缺少 cyboman_exact.pak（点顶部「检查更新」可一键补全）。";
                }
                else if (selectedMode == Fsr4ModelMode.CybomanExact && cybo != null)
                {
                    string wmTag = string.Equals(cybo.TargetArch, "rx9000", StringComparison.OrdinalIgnoreCase) ? "FS4C"
                        : (string.Equals(cybo.TargetArch, "rx7000", StringComparison.OrdinalIgnoreCase) ? "FSR4-C8" : "FSR4-C8-2");
                    _txtModelHint.Text = "全系无损提帧 · " + cybo.TargetArch.ToUpperInvariant() + "（水印 " + wmTag + "），首次启用建议清理着色器缓存。";
                }
                else if (cybo != null && !cybo.Available && !cybo.AlreadyPatched)
                {
                    _txtModelHint.Text = "Exact 提示：" + cybo.StatusSummary;
                }
                else if (selectedMode == Fsr4ModelMode.Lite)
                {
                    _txtModelHint.Text = "仅对 6/7000 系有效（水印 FSR4L-i8），帧率最高，首次切换建议清理着色器缓存。";
                }
                else
                {
                    _txtModelHint.Text = cybo != null && cybo.Available
                        ? "支持 Exact 全系无损提帧（" + cybo.TargetArch.ToUpperInvariant() + " · " + cybo.TotalShaders + " 个着色器），推荐切换。"
                        : "保持官方原版模型（需驱动 26.10.1 及以上）。";
                }
            }

            string signerText = g.Signature != null && !string.IsNullOrEmpty(g.Signature.SignerCommonName)
                ? g.Signature.SignerCommonName
                : (g.Signature != null ? g.Signature.StatusText : "未知");

            string modelTag = "";
            if (isPatched && cyboActive)
                modelTag = "  ·  模型：Cyboman Exact (" + g.Scan.CybomanExact.TargetArch.ToUpperInvariant() + ")";
            else if (isPatched && liteActive)
                modelTag = "  ·  模型：4.1.2 Lite (FSR4L-i8)";
            else if (isPatchable && cyboAvail)
                modelTag = isRx9000 ? "  ·  支持 Exact 无损提帧" : "  ·  支持 Exact / Lite";
            else if (isPatchable && liteAvail)
                modelTag = "  ·  支持 4.1.2 Lite";

            if (isPatched && naaActive)
                modelTag += "  ·  质量档 1.0x AA";

            bool belowMinDriver = IsAdrenalinBelowMin(g.FriendlyDriverVersion);
            _gpuMetaLine.Text = string.Format("显卡：{0}  ·  驱动 {1}{2}",
                g.DisplayName, g.ShownDriverVersion, belowMinDriver ? "（驱动偏旧，需 26.10.1+）" : "（要求 26.10.1+）");
            _dllMetaLine.Text = string.Format("组件：amdxcffx64.dll v{0}  ·  签名：{1} ({2}){3}",
                g.FileVersion, sigValid ? "有效" : "暂失效", signerText, modelTag);

            _bootStateCaption.Text = bootTaskArmed
                ? "重启自愈任务：已挂载（重启自动还原）"
                : (_chkBootSelfHeal.IsChecked == true ? "重启自愈：启用时自动挂载" : "重启自愈：已关闭");
        }

        private static bool IsAdrenalinBelowMin(string friendlyVer)
        {
            if (string.IsNullOrWhiteSpace(friendlyVer)) return false;
            string[] parts = friendlyVer.Trim().Split('.');
            if (parts.Length < 2) return false;
            int maj, min, pat = 0;
            if (!int.TryParse(parts[0], out maj) || !int.TryParse(parts[1], out min)) return false;
            if (parts.Length >= 3) int.TryParse(parts[2], out pat);
            if (maj < 20 || maj > 29) return false;
            if (maj != 26) return maj < 26;
            if (min != 10) return min < 10;
            return pat < 1;
        }

        private void SetHeroStatus(string pillText, SolidColorBrush pillBg, SolidColorBrush pillFg, string headline)
        {
            _statusPill.Background = pillBg;
            _statusDot.Fill = pillFg;
            _statusPillText.Foreground = pillFg;
            _statusPillText.Text = pillText;
            _heroTitle.Text = headline;
        }

        private async Task ExecuteApplyAsync()
        {
            if (!_settings.RiskAcknowledged)
            {
                ShowRiskDisclaimerModal(forceChoice: false);
                if (!_settings.RiskAcknowledged) return;
            }
            if (_selectedGpu == null) return;

            SetBusy(true);
            try
            {
                bool enableBoot = _chkBootSelfHeal.IsChecked == true;
                bool enableCrashFix = _chkDeltaForceFix.IsChecked == true;
                bool enableQualityNativeAa = _chkQualityNativeAa != null && _chkQualityNativeAa.IsChecked == true;
                Fsr4ModelMode modelMode = GetSelectedModelModeFromUi();
                var gpu = _selectedGpu;

                var descParts = new List<string>();
                if (enableCrashFix) descParts.Add("三角洲防闪退修复");
                if (enableQualityNativeAa) descParts.Add("质量档 1.0x Native AA");
                if (modelMode == Fsr4ModelMode.CybomanExact) descParts.Add("Cyboman Exact 加速");
                else if (modelMode == Fsr4ModelMode.Lite) descParts.Add("FSR 4.1.2 Lite 高性能模型");
                string descExtra = descParts.Count > 0 ? (" 与" + string.Join("、", descParts.ToArray())) : "";
                Log("正在备份原版驱动、写入 FSR 4" + descExtra + " 并重算 PE 校验和...");
                var res = await Task.Run(() => DriverEngine.ApplyPatch(gpu, enableBoot, enableCrashFix, modelMode == Fsr4ModelMode.Lite, modelMode, enableQualityNativeAa));
                if (!res.Success)
                {
                    ShowOperationError("启用失败", res);
                }
                else
                {
                    Log(res.Message);
                    string cacheHint;
                    if (modelMode == Fsr4ModelMode.CybomanExact)
                        cacheHint = "\n\n提示：首次启用 Cyboman Exact 加速，强烈建议先点击「立即清理」清除一次 AMD 旧着色器缓存后再进游戏；游玩结束后记得回来点击「恢复原版驱动」。";
                    else if (modelMode == Fsr4ModelMode.Lite)
                        cacheHint = "\n\n提示：首次切换至 FSR 4.1.2 Lite 模型，建议先点击「立即清理」清除 AMD 旧着色器缓存后再进游戏；游玩结束后记得回来点击「恢复原版驱动」。";
                    else
                        cacheHint = "\n\n建议进游戏后自行重新预热一次着色器；游玩结束后记得回来点击「恢复原版驱动」。";
                    if (enableQualityNativeAa)
                        cacheHint += "\n\n【1.0x Native AA 提示】游戏内选择「质量优先」即按 1.00x 原生分辨率运行（等效 DLAA）；建议首次启用后在画质设置中切一次 FSR 档位（如平衡 → 质量优先），开启超分水印可确认显示 NATIVE-AA 1.00x。";
                    MessageBox.Show(this,
                        res.Message + cacheHint,
                        "NovaFSR · 启用成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateHeroUi();
            }
        }

        private async Task ExecuteRestoreAsync()
        {
            SetBusy(true);
            try
            {
                Log("正在恢复官方原版驱动与原始系统权限...");
                var res = await Task.Run(() => DriverEngine.RestoreOriginal(false, 3));
                if (!res.Success)
                {
                    if (_selectedGpu != null && res.Message != null && res.Message.Contains("原版备份文件"))
                    {
                        Log("错误：" + res.Message.Replace("\n", " "));
                        var pickAsk = MessageBox.Show(this,
                            res.Message + "\n\n是否现在手动选择一个原版 amdxcffx64.dll（或旧版 .orig.dll 备份文件）进行恢复？",
                            "恢复失败 · 手动选择备份", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (pickAsk == MessageBoxResult.Yes)
                        {
                            using (var ofd = new Forms.OpenFileDialog
                            {
                                Title = "选择原版 amdxcffx64.dll 或旧版备份文件",
                                Filter = "AMD FSR 原版备份|amdxcffx64*.dll|所有 DLL 文件|*.dll"
                            })
                            {
                                if (ofd.ShowDialog() == Forms.DialogResult.OK)
                                {
                                    var gpu = _selectedGpu;
                                    string chosen = ofd.FileName;
                                    var manualRes = await Task.Run(() => DriverEngine.RestoreFromManualBackupFile(gpu, chosen, 3));
                                    if (!manualRes.Success)
                                        ShowOperationError("手动恢复失败", manualRes);
                                    else
                                    {
                                        Log(manualRes.Message);
                                        MessageBox.Show(this, manualRes.Message, "NovaFSR · 恢复成功", MessageBoxButton.OK, MessageBoxImage.Information);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        ShowOperationError("恢复失败", res);
                    }
                }
                else
                {
                    Log(res.Message);
                    MessageBox.Show(this, res.Message, "NovaFSR · 恢复成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateHeroUi();
            }
        }

        private async Task CleanShaderCachesAsync()
        {
            SetBusy(true);
            try
            {
                Log("正在清理 AMD 旧着色器缓存...");
                var res = await Task.Run(() => DriverEngine.ClearAmdShaderCaches());
                Log(res.Summary);
                MessageBox.Show(this, res.Summary + "\n\n下次进游戏时请等待着色器重新编译完成。", "着色器缓存清理", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ToggleTdrDelay()
        {
            bool extended = _btnToggleTdr.Tag is bool && (bool)_btnToggleTdr.Tag;
            var res = DriverEngine.SetTdrDelayGuard(!extended);
            Log(res.Message);
            MessageBox.Show(this, res.Message, "防掉驱动超时设置", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

            int tdr = DriverEngine.GetTdrDelaySeconds();
            bool nowExt = tdr >= 8;
            _txtTdrStatus.Text = string.Format("驱动超时：{0}s", tdr);
            _btnToggleTdr.Content = nowExt ? "恢复默认" : "放宽至 8s";
            _btnToggleTdr.Tag = nowExt;
        }

        private void UpdateWatermarkUi(bool enabled)
        {
            if (_txtWatermarkStatus == null || _btnToggleWatermark == null) return;
            _txtWatermarkStatus.Text = enabled ? "超分模型水印：已开启" : "超分模型水印：已关闭";
            _txtWatermarkStatus.Foreground = enabled ? _greenFg : _textPrimary;
            _btnToggleWatermark.Content = enabled ? "关闭水印" : "开启水印";
            _btnToggleWatermark.Tag = enabled;
        }

        private async Task ToggleWatermarkAsync()
        {
            bool currentlyEnabled = _btnToggleWatermark.Tag is bool && (bool)_btnToggleWatermark.Tag;
            bool target = !currentlyEnabled;
            SetBusy(true);
            try
            {
                var res = await Task.Run(() => DriverEngine.SetFsr4WatermarkEnabled(target));
                Log(res.Message);
                bool actual = await Task.Run(() => DriverEngine.IsFsr4WatermarkEnabled());
                UpdateWatermarkUi(actual);
                MessageBox.Show(this, res.Message, "FSR 4 超分模型水印", MessageBoxButton.OK,
                    res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ToggleWuDriverUpdate()
        {
            bool blocked = _btnToggleWu.Tag is bool && (bool)_btnToggleWu.Tag;
            var res = DriverEngine.SetWuDriverUpdatesBlocked(!blocked);
            Log(res.Message);
            MessageBox.Show(this, res.Message, "驱动更新防护", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);

            var wu = DriverEngine.CheckDriverAutoUpdateStatus();
            _txtWuStatus.Text = wu.WuDriverUpdatesBlocked
                ? "Win 自动更新驱动：已拦截"
                : "Win 自动更新驱动：未拦截（建议禁止）";
            _txtWuStatus.Foreground = wu.WuDriverUpdatesBlocked ? _greenFg : _amberFg;
            _btnToggleWu.Content = wu.WuDriverUpdatesBlocked ? "恢复默认" : "禁止更新";
            _btnToggleWu.Tag = wu.WuDriverUpdatesBlocked;
        }

        // ==================== Drag-and-Drop Game FSR Scanner ====================
        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private async void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;

            string p = paths[0];
            string dir = Directory.Exists(p) ? p : System.IO.Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                await RunGameScanAsync(dir);
        }

        private async Task RunGameScanAsync(string dir)
        {
            _txtDiagHint.Text = "正在扫描：" + System.IO.Path.GetFileName(dir) + " ...";
            _diagResultPanel.Children.Clear();
            Log("扫描游戏目录：" + dir);

            var reports = await Task.Run(() => DriverEngine.ScanGameDirectoryForFsr(dir));
            if (reports.Count == 0)
            {
                _txtDiagHint.Text = "未发现独立 FidelityFX DLL。";
                Log("扫描完成：未找到 FidelityFX 组件。");
                return;
            }

            _txtDiagHint.Text = string.Format("共发现 {0} 个 FidelityFX 组件：", reports.Count);
            foreach (var r in reports)
            {
                var b = new Border
                {
                    Background = r.IsVendorSignedCandidate ? _amberBg : _bgCard,
                    BorderBrush = _borderHair,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 4, 0, 0)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} (v{1}) · {2}", r.FileName, r.FileVersion, r.Verdict),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = r.IsVendorSignedCandidate ? _amberFg : _textPrimary,
                    TextWrapping = TextWrapping.Wrap
                });
                sp.Children.Add(new TextBlock
                {
                    Text = "签发者：" + r.SignerName,
                    FontSize = 11,
                    Foreground = _textSecondary
                });
                b.Child = sp;
                _diagResultPanel.Children.Add(b);
            }
            Log(string.Format("扫描完成：{0} 个组件，其中 {1} 个为厂商自签名。",
                reports.Count, reports.Count(x => x.IsVendorSignedCandidate)));
        }

        private void ShowOperationError(string title, OperationResult res)
        {
            var sb = new System.Text.StringBuilder(res.Message);
            if (res.LockingProcesses != null && res.LockingProcesses.Count > 0)
            {
                sb.AppendLine().AppendLine().AppendLine("占用进程：");
                foreach (var p in res.LockingProcesses)
                    sb.AppendFormat("  • {0} (PID: {1})\r\n", p.Name, p.Pid);
                sb.AppendLine().Append("请先关闭游戏或 AMD Adrenalin 界面后重试。");
            }
            Log("错误：" + sb.ToString().Replace("\r\n", " "));
            MessageBox.Show(this, sb.ToString(), title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void SetBusy(bool busy)
        {
            if (busy) _busyDepth++;
            else _busyDepth = Math.Max(0, _busyDepth - 1);
            bool active = _isBusy;
            if (active)
            {
                if (_btnApplyPatch != null) _btnApplyPatch.IsEnabled = false;
                if (_btnRestorePatch != null) _btnRestorePatch.IsEnabled = false;
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = false;
                if (_btnToggleWatermark != null) _btnToggleWatermark.IsEnabled = false;
                if (_btnSpoofApply != null) _btnSpoofApply.IsEnabled = false;
                if (_btnSpoofRestore != null) _btnSpoofRestore.IsEnabled = false;
            }
            else
            {
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = true;
                if (_btnToggleWatermark != null) _btnToggleWatermark.IsEnabled = true;
                if (_selectedGpu != null || _gpus.Count == 0)
                    UpdateHeroUi();
                UpdateSpoofUi();
            }
            Cursor = active ? Cursors.Wait : Cursors.Arrow;
        }

        private static bool TryCopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                // WinForms SetDataObject has built-in retry against transient OpenClipboard locks (e.g. remote desktop / clipboard managers)
                Forms.Clipboard.SetDataObject(text, true, 12, 40);
                return true;
            }
            catch { }

            for (int i = 0; i < 6; i++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    return true;
                }
                catch
                {
                    Thread.Sleep(50);
                }
            }
            return false;
        }

        private void Log(string msg)
        {
            if (_txtLog == null) return;
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine;
            if (Dispatcher.CheckAccess())
            {
                _txtLog.AppendText(line);
                _txtLog.ScrollToEnd();
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _txtLog.AppendText(line);
                    _txtLog.ScrollToEnd();
                }));
            }
        }
    }
}
