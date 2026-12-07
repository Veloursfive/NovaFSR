using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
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
        private UserSettings _settings;
        private int _busyDepth;
        private bool _isBusy { get { return _busyDepth > 0; } }

        // Controls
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
        private CheckBox _chkAutoCleanCache;
        private CheckBox _chkDeltaForceFix;
        private Button _btnCleanCache;
        private TextBlock _txtTdrStatus;
        private Button _btnToggleTdr;

        private ComboBox _cmbGpu;
        private TextBlock _txtWuStatus;
        private Button _btnToggleWu;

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

            Title = "NovaFSR";
            Width = 860;
            Height = 720;
            MinWidth = 780;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
            Background = _bgCanvas;
            Foreground = _textPrimary;
            AllowDrop = true;

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;

            BuildUi();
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
            var btnRefresh = CreateSubtleButton("刷新状态", 84, 30);
            btnRefresh.Margin = new Thickness(0, 0, 8, 0);
            btnRefresh.Click += async (s, e) => await RefreshAllAsync();

            var btnBackups = CreateSubtleButton("备份目录", 84, 30);
            btnBackups.Margin = new Thickness(0, 0, 8, 0);
            btnBackups.Click += (s, e) =>
            {
                try
                {
                    Directory.CreateDirectory(DriverEngine.BackupDir);
                    Process.Start("explorer.exe", DriverEngine.BackupDir);
                }
                catch { }
            };

            var btnDisclaimer = CreateSubtleButton("风险说明", 84, 30);
            btnDisclaimer.Click += (s, e) => ShowRiskDisclaimerModal(forceChoice: false);

            navBtns.Children.Add(btnRefresh);
            navBtns.Children.Add(btnBackups);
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
                Text = "NovaFSR v" + DriverEngine.AppVersion + "  ·  作者：" + DriverEngine.AuthorName,
                FontSize = 11.5,
                Foreground = _textMuted,
                VerticalAlignment = VerticalAlignment.Center
            });
            var fRight = new TextBlock
            {
                Text = "仅供图形兼容性研究与学习，风险自担",
                FontSize = 11.5,
                Foreground = _textMuted,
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
            sp.Children.Add(CreateCardTitle("稳定性与防闪退", "减少游戏内崩溃、掉驱动与缓存冲突"));

            _chkDeltaForceFix = CreateSteamToggle("三角洲行动防闪退内核修复（推荐）", _settings.EnableDeltaForceCrashFix);
            _chkDeltaForceFix.Margin = new Thickness(0, 10, 0, 5);
            _chkDeltaForceFix.Checked += (s, e) => { _settings.EnableDeltaForceCrashFix = true; DriverEngine.SaveSettings(_settings); };
            _chkDeltaForceFix.Unchecked += (s, e) => { _settings.EnableDeltaForceCrashFix = false; DriverEngine.SaveSettings(_settings); };
            sp.Children.Add(_chkDeltaForceFix);

            _chkBootSelfHeal = CreateSteamToggle("黑屏 / 掉驱动重启后自动恢复原版驱动", _settings.EnableBootSelfHeal);
            _chkBootSelfHeal.Margin = new Thickness(0, 4, 0, 5);
            _chkBootSelfHeal.Checked += (s, e) => { _settings.EnableBootSelfHeal = true; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            _chkBootSelfHeal.Unchecked += (s, e) => { _settings.EnableBootSelfHeal = false; DriverEngine.SaveSettings(_settings); UpdateHeroUi(); };
            sp.Children.Add(_chkBootSelfHeal);

            _chkAutoCleanCache = CreateSteamToggle("启用补丁时自动清理旧着色器缓存", _settings.AutoCleanShaderCache);
            _chkAutoCleanCache.Margin = new Thickness(0, 4, 0, 10);
            _chkAutoCleanCache.Checked += (s, e) => { _settings.AutoCleanShaderCache = true; DriverEngine.SaveSettings(_settings); };
            _chkAutoCleanCache.Unchecked += (s, e) => { _settings.AutoCleanShaderCache = false; DriverEngine.SaveSettings(_settings); };
            sp.Children.Add(_chkAutoCleanCache);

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

            sp.Children.Add(new TextBlock
            {
                Text = "建议：游玩前在游戏内重编一次着色器，并关闭 Adrenalin 悬浮窗 / AFMF / Radeon Boost。",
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
            _cmbGpu.SelectionChanged += (s, e) =>
            {
                var g = _cmbGpu.SelectedItem as AmdGpuInfo;
                if (g != null)
                {
                    _selectedGpu = g;
                    _settings.SelectedPnpDeviceId = g.PnpDeviceId;
                    DriverEngine.SaveSettings(_settings);
                    UpdateHeroUi();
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
                try
                {
                    Clipboard.SetText("1132943188");
                    btnCopyQq.Content = "已复制 ✓";
                    Log("已复制反馈 QQ 群号：1132943188");
                    await Task.Delay(1600);
                    btnCopyQq.Content = "复制群号";
                }
                catch { }
            };
            Grid.SetColumn(btnCopyQq, 1);
            qqGrid.Children.Add(btnCopyQq);
            qqBox.Child = qqGrid;
            sp.Children.Add(qqBox);

            card.Child = sp;
            return card;
        }

        private Border BuildLogCard()
        {
            var card = CreateSteamCard();
            card.Padding = new Thickness(14, 10, 14, 12);
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "运行日志",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _textSecondary,
                Margin = new Thickness(0, 0, 0, 6)
            });
            _txtLog = new TextBox
            {
                IsReadOnly = true,
                Height = 92,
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
                    "3. 防闪退建议：使用前请关闭 Windows 与 Adrenalin 驱动自动更新，并保持「重启自动恢复」与「清理着色器缓存」开启。",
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
                Close();
            }
        }

        // ==================== Lifecycle & Actions ====================
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (DriverEngine.IsRunningFromTempArchive())
            {
                MessageBox.Show(this,
                    "检测到你正在压缩包临时目录中运行 NovaFSR！\n\n请先将整个压缩包解压到固定文件夹（如桌面或 D 盘）后再双击运行，否则驱动备份文件与开机自愈功能可能失效。",
                    "请先解压后运行 · NovaFSR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                Close();
                return;
            }

            Log("NovaFSR v" + DriverEngine.AppVersion + " 已就绪（作者：" + DriverEngine.AuthorName + "）。");
            await RefreshAllAsync();

            if (!_settings.RiskAcknowledged)
            {
                ShowRiskDisclaimerModal(forceChoice: true);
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

                _gpus = gpus;
                _cmbGpu.ItemsSource = null;
                _cmbGpu.ItemsSource = _gpus;

                AmdGpuInfo pick = null;
                if (!string.IsNullOrEmpty(_settings.SelectedPnpDeviceId))
                    pick = _gpus.FirstOrDefault(g => string.Equals(g.PnpDeviceId, _settings.SelectedPnpDeviceId, StringComparison.OrdinalIgnoreCase));
                if (pick == null && _gpus.Count > 0)
                    pick = _gpus[0];

                _selectedGpu = pick;
                if (pick != null) _cmbGpu.SelectedItem = pick;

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

                UpdateHeroUi();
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
            else if (hasPending && !isPatched && sigValid)
            {
                _recoveryBanner.Visibility = Visibility.Visible;
                _recoveryBannerText.Text = "检测到显卡驱动已更新为官方原版，点击右侧可清理旧状态。";
            }
            else
            {
                _recoveryBanner.Visibility = Visibility.Collapsed;
            }

            if (isPatched)
            {
                bool cfActive = g.Scan != null && g.Scan.CrashFix != null && g.Scan.CrashFix.AlreadyPatched;
                SetHeroStatus(cfActive ? "补丁+防闪退生效" : "补丁生效中", _amberBg, _amberFg,
                    cfActive ? "FSR 4 与三角洲防闪退已启用" : "FSR 4 补丁已启用（未含防闪退修复）");
                _btnApplyPatch.Visibility = Visibility.Collapsed;
                _btnRestorePatch.Visibility = Visibility.Visible;
                _btnRestorePatch.Content = "恢复原版驱动";
                _btnRestorePatch.IsEnabled = !_isBusy;
                if (!cfActive && hasPending)
                {
                    _recoveryBanner.Visibility = Visibility.Visible;
                    _recoveryBannerText.Text = "检测到旧版补丁（未含三角洲防闪退修复），请先恢复原版后再重新启用。";
                }
            }
            else if (isPatchable)
            {
                SetHeroStatus("官方原版", _greenBg, _greenFg, sigValid ? "官方原版驱动（签名完整）" : "原版驱动已就绪");
                _btnApplyPatch.Visibility = Visibility.Visible;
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

            string signerText = g.Signature != null && !string.IsNullOrEmpty(g.Signature.SignerCommonName)
                ? g.Signature.SignerCommonName
                : (g.Signature != null ? g.Signature.StatusText : "未知");

            _gpuMetaLine.Text = string.Format("显卡：{0}  ·  驱动 {1}", g.DisplayName, g.ShownDriverVersion);
            _dllMetaLine.Text = string.Format("组件：amdxcffx64.dll v{0}  ·  签名：{1} ({2})",
                g.FileVersion, sigValid ? "有效" : "暂失效", signerText);

            _bootStateCaption.Text = bootTaskArmed
                ? "重启自愈任务：已挂载（重启自动还原）"
                : (_chkBootSelfHeal.IsChecked == true ? "重启自愈：启用时自动挂载" : "重启自愈：已关闭");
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
                bool cleanCache = _chkAutoCleanCache.IsChecked == true;
                bool enableCrashFix = _chkDeltaForceFix.IsChecked == true;
                var gpu = _selectedGpu;

                Log("正在备份原版驱动、写入 FSR 4" + (enableCrashFix ? " 与三角洲防闪退修复" : "") + " 并重算 PE 校验和...");
                var res = await Task.Run(() => DriverEngine.ApplyPatch(gpu, enableBoot, enableCrashFix));
                if (!res.Success)
                {
                    ShowOperationError("启用失败", res);
                }
                else
                {
                    Log(res.Message);
                    string extra = "";
                    if (cleanCache)
                    {
                        var cacheRes = await Task.Run(() => DriverEngine.ClearAmdShaderCaches());
                        Log(cacheRes.Summary);
                        extra = "\n" + cacheRes.Summary;
                    }
                    MessageBox.Show(this,
                        res.Message + extra + "\n\n建议进入游戏后重新编译一次着色器；游玩结束后记得回来点击「恢复原版驱动」。",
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
                    ShowOperationError("恢复失败", res);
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
            }
            else
            {
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = true;
                if (_selectedGpu != null || _gpus.Count == 0)
                    UpdateHeroUi();
            }
            Cursor = active ? Cursors.Wait : Cursors.Arrow;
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
