using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace NovaFSR
{
    public class MainWindow : Window
    {
        private static readonly int[][] OutputPresets = new int[][]
        {
            new int[] { 2560, 1440 },
            new int[] { 1920, 1080 },
            new int[] { 3840, 2160 }
        };

        // Core State
        private List<AmdGpuInfo> _gpus = new List<AmdGpuInfo>();
        private AmdGpuInfo _selectedGpu;
        private GpuSpoofStatus _spoofStatus;
        private bool _hasRecoverableBackup;
        private bool _hasRepairableBackup;
        private string _repairableBackupPath = "";
        private bool _autoRepairPromptShown;
        private bool _hasDraftChangesInPatchedState;
        private bool _lastAutoRecoveredBanner;
        private Fsr4ModelMode _draftModelInPatchedState = Fsr4ModelMode.Default;
        private int _draftPercentInPatchedState = DriverEngine.DefaultScalePercent;
        private bool _draftCrashFixInPatchedState = true;
        private System.Windows.Threading.DispatcherTimer _knobSaveDebounceTimer;
        private bool _exactAvailable = true;
        private string _exactUnavailableReason = "";
        private bool _exactMissingPak;
        private bool _liteAvailable = true;
        private string _liteUnavailableReason = "";
        private string _knobUnavailableReason = "";
        private UpdateCheckResult _cachedUpdate;
        private UserSettings _settings;
        private int _busyDepth;
        private bool _isBusy { get { return _busyDepth > 0; } }
        private bool _suppressGpuComboEvent;
        private bool _isPreviewSnapshotMode;

        private int _outWidth = 2560;
        private int _outHeight = 1440;
        private int _outPresetIdx;

        // Single-instance listener
        private EventWaitHandle _activateEvent;
        private RegisteredWaitHandle _activateWaitReg;

        // Root & Responsive Containers
        private Border _chassisBorder;
        private Grid _mainPanelGrid;
        private BlurEffect _overlayBlur;
        private Grid _headerGrid;
        private Border _ventGrid;
        private StackPanel _headerChipsPanel;
        private Grid _machGrid;
        private ColumnDefinition _colLeft;
        private ColumnDefinition _colRight;
        private StackPanel _leftBank;
        private FrameworkElement _lcdOuter;
        private Border _lcdBezel;
        private Border _footerBorder;
        private Grid _footerGrid;

        // Header Controls
        private Button _btnVersionChip;
        private Button _btnToolsChip;
        private Button _btnLogsChip;
        private Button _btnAppearanceChip;
        private Button _btnSponsorChip;
        private Border _winKeyWell;
        private Button _btnMinimize;
        private Button _btnClose;

        // Theme & Backdrop State
        private UiThemeKind _currentTheme = UiThemeKind.Default;
        private string _currentAccentKey = "Auto";
        private bool _cachedTdrExtended;
        private int _cachedTdrSeconds = 2;
        private bool _cachedWatermarkEnabled;
        private bool _cachedWuBlocked;
        private string _cachedTdrText = "驱动超时：检测中";
        private string _cachedWatermarkText = "超分模型水印：检测中";
        private string _cachedWuText = "Win 驱动自动更新：检测中";
        private string _cachedDiagHint = "拖入游戏目录至主窗口，或点击选择。";

        // LCD Readout Controls
        private Ellipse _lcdStateDot;
        private TextBlock _lcdStateText;
        private TextBlock _lcdDriverText;
        private TextBlock _lcdDeviceName;
        private Border _lcdSpoofTag;
        private Button _lcdGpuCycleBtn;
        private TextBlock _lcdInternalRes;
        private TextBlock _lcdOutputRes;
        private Button _lcdOutputCycleBtn;
        private UIElement _lcdFlowArrows;

        // Model Key Group
        private Button _btnModelDefault;
        private Button _btnModelExact;
        private Button _btnModelLite;
        private Border _ledModelDefault;
        private Border _ledModelExact;
        private Border _ledModelLite;
        private TextBlock _txtModelDefault;
        private TextBlock _txtModelExact;
        private TextBlock _txtModelLite;
        private TextBlock _txtModelDividerVer;

        // Knob Control
        private TitaniumKnobControl _knob;

        // Footer Controls
        private Button _btnGuard;
        private TextBlock _txtGuardCount;
        private Button _btnRisk;
        private Button _btnDocs;
        private Border _powerLed;
        private Button _btnPower;
        private TextBlock _txtPowerLabel;

        // Overlay Sheet System
        private Grid _overlayVeil;
        private Grid _overlaySheetHost;
        private Border _overlaySheet;
        private TextBlock _overlayTitle;
        private Button _btnCloseOverlaySheet;
        private ContentControl _overlayBody;
        private UIElement _overlayRestoreFocus;
        private string _activeOverlayKind = "";
        private bool _overlayDismissible = true;

        // Embedded Sheet Controls (kept alive across opens for seamless state binding)
        private StackPanel _toolsContentHost;
        private ScrollViewer _toolsScrollViewer;
        private ComboBox _cmbGpu;
        private Button _btnRefreshEnv;
        private Button _btnCleanCache;
        private TextBlock _txtTdrStatus;
        private Button _btnToggleTdr;
        private TextBlock _txtWatermarkStatus;
        private Button _btnToggleWatermark;
        private TextBlock _txtFsrOverrideStatus;
        private Button _btnToggleFsrOverride;
        private Border _userBlbWarnCard;
        private TextBlock _txtUserBlbWarn;
        private Button _btnResetUserBlb;
        private UserBlbInspectionResult _userBlbInspection;
        private FsrOverrideState _fsrOverrideState = FsrOverrideState.Unknown;
        private SmartAppControlState _sacState = SmartAppControlState.NotApplicable;
        private int _filteredIgpuCount;
        private bool _filteredIgpuNeedsRestore;
        private TextBlock _txtWuStatus;
        private Button _btnToggleWu;
        private TextBlock _txtSpoofStatus;
        private Button _btnSpoofApply;
        private Button _btnSpoofRestore;
        private TextBlock _txtDiagHint;
        private StackPanel _diagResultPanel;
        private List<GameFsrDllReport> _lastDiagReports;

        private Grid _logsContentHost;
        private TextBox _txtLog;
        private readonly StringBuilder _logBuffer = new StringBuilder();

        // Snapshot preview fields (only set by ApplyVisualVerificationSnapshot)
        private bool _snapPowered;
        private bool _snapSafe = true;
        private bool _snapRecover = true;
        private bool _snapCorrupted;
        private Fsr4ModelMode _snapModel = Fsr4ModelMode.CybomanExact;

        public MainWindow()
        {
            _settings = DriverEngine.LoadSettings();
            _currentTheme = TitaniumPalette.ParseTheme(_settings.UiTheme);
            _currentAccentKey = string.IsNullOrWhiteSpace(_settings.AccentColorKey) ? "Auto" : _settings.AccentColorKey;
            TitaniumPalette.ApplyTheme(_currentTheme, _currentAccentKey);
            KnobAcousticEngine.IsMuted = _settings.MuteKnobSound;
            DetectPrimaryOutputResolution();

            Title = "NovaFSR v" + DriverEngine.AppVersion;
            Width = 992;
            Height = 627;
            MinWidth = 680;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            ResizeMode = ResizeMode.CanResize;
            Foreground = TitaniumPalette.Ink;
            FontFamily = TitaniumFonts.Sans;
            AllowDrop = true;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            ApplyWindowSurfaceAndTextMode();

            SourceInitialized += OnWindowSourceInitialized;
            Loaded += OnLoaded;
            Closed += OnWindowClosed;
            SizeChanged += OnWindowSizeChanged;
            StateChanged += OnWindowStateChanged;
            DragOver += OnWindowDragOver;
            Drop += OnWindowDrop;
            PreviewKeyDown += OnWindowPreviewKeyDown;

            BuildUi();
            InitSingleInstanceListener();
            ApplyResponsiveLayout(Width);
        }

        private Color GetOpaqueThemeSurfaceColor()
        {
            if (_currentTheme == UiThemeKind.Hermes)
                return Color.FromRgb(0x07, 0x07, 0x1A);
            if (_currentTheme == UiThemeKind.Y2K)
                return Color.FromRgb(0xDC, 0xEE, 0xFF);
            return Color.FromRgb(0xE4, 0xE4, 0xE1);
        }

        private void ApplyWindowSurfaceAndTextMode()
        {
            bool isMacGlass = _currentTheme == UiThemeKind.MacGlass;

            var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(this);
            if (chrome == null)
            {
                chrome = new System.Windows.Shell.WindowChrome
                {
                    CaptionHeight = 0,
                    CornerRadius = new CornerRadius(0),
                    ResizeBorderThickness = new Thickness(6)
                };
                System.Windows.Shell.WindowChrome.SetWindowChrome(this, chrome);
            }

            if (isMacGlass)
            {
                chrome.GlassFrameThickness = new Thickness(-1);
                Background = Brushes.Transparent;
                TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
                TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            }
            else
            {
                chrome.GlassFrameThickness = NativeWin32.IsWindows11OrGreater()
                    ? new Thickness(0)
                    : new Thickness(0, 0, 0, 1);
                Background = TitaniumPalette.ChassisBrush();
                TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
                TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            }

            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    var src = HwndSource.FromHwnd(hwnd);
                    if (src != null && src.CompositionTarget != null)
                    {
                        src.CompositionTarget.BackgroundColor = isMacGlass
                            ? Colors.Transparent
                            : GetOpaqueThemeSurfaceColor();
                    }
                }
            }
            catch { }
        }

        private void OnWindowSourceInitialized(object sender, EventArgs e)
        {
            try
            {
                ApplyWindowSurfaceAndTextMode();
                ApplyNativeWindowBackdrop();
            }
            catch { }
        }

        private void ApplyNativeWindowBackdrop()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                NativeWin32.ApplyWindowBackdrop(hwnd, _currentTheme == UiThemeKind.MacGlass, TitaniumPalette.IsDarkTheme);
            }
            catch { }
        }

        private void DetectPrimaryOutputResolution()
        {
            try
            {
                int w = Forms.Screen.PrimaryScreen.Bounds.Width;
                int h = Forms.Screen.PrimaryScreen.Bounds.Height;
                if (w >= 640 && h >= 480)
                {
                    _outWidth = w;
                    _outHeight = h;
                    _outPresetIdx = -1;
                    return;
                }
            }
            catch { }
            _outWidth = 2560;
            _outHeight = 1440;
            _outPresetIdx = 0;
        }

        private void BuildUi()
        {
            var outerHost = new Grid { Background = Brushes.Transparent };
            double outerRad = NativeWin32.IsWindows11OrGreater() ? 8.0 : 0.0;
            double innerRad = Math.Max(0.0, outerRad - 1.0);

            // Outer Titanium / Themed Chassis
            _chassisBorder = new Border
            {
                CornerRadius = new CornerRadius(outerRad),
                BorderBrush = TitaniumPalette.ChassisBorder,
                BorderThickness = new Thickness(1),
                Background = TitaniumPalette.ChassisBrush(),
                ClipToBounds = true
            };

            var chassisLayers = new Grid();

            // Layer 0: Theme-specific surface backdrop (no BitmapCache so high-DPI never blurs)
            var backdropHost = new Grid
            {
                IsHitTestVisible = false
            };
            BuildThemeBackdropLayers(backdropHost, innerRad);
            chassisLayers.Children.Add(backdropHost);

            // Layer 1: Inner top bevel & bottom chamfer
            var bevelTop = new Border
            {
                CornerRadius = new CornerRadius(innerRad),
                BorderBrush = TitaniumPalette.ChassisBevelTop,
                BorderThickness = new Thickness(1.5, 2, 0.8, 0),
                IsHitTestVisible = false
            };
            var bevelBot = new Border
            {
                CornerRadius = new CornerRadius(innerRad),
                BorderBrush = TitaniumPalette.ChassisBevelBot,
                BorderThickness = new Thickness(0, 0, 1.5, _currentTheme == UiThemeKind.MacGlass ? 1.0 : 4),
                IsHitTestVisible = false
            };
            var bevelBotLine = new Border
            {
                CornerRadius = new CornerRadius(Math.Max(0.0, innerRad - 1.0)),
                BorderBrush = TitaniumPalette.ChassisBevelBotLine,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Margin = new Thickness(0, 0, 0, _currentTheme == UiThemeKind.MacGlass ? 1.0 : 4),
                IsHitTestVisible = false
            };
            chassisLayers.Children.Add(bevelBot);
            chassisLayers.Children.Add(bevelBotLine);
            chassisLayers.Children.Add(bevelTop);

            // Layer 2: Main interactive panel (attach BlurEffect ONLY while an overlay sheet is open)
            _overlayBlur = new BlurEffect { Radius = 7, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
            _mainPanelGrid = new Grid();
            _mainPanelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(88) }); // Header
            _mainPanelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            _mainPanelGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(105) }); // Footer

            _headerGrid = BuildHeader();
            Grid.SetRow(_headerGrid, 0);
            _mainPanelGrid.Children.Add(_headerGrid);

            _machGrid = BuildMachBody();
            Grid.SetRow(_machGrid, 1);
            _mainPanelGrid.Children.Add(_machGrid);

            _footerBorder = BuildFooter();
            Grid.SetRow(_footerBorder, 2);
            _mainPanelGrid.Children.Add(_footerBorder);

            chassisLayers.Children.Add(_mainPanelGrid);

            // Layer 3: In-window Modal Overlay Veil + Sheet
            _overlayVeil = BuildOverlayLayer();
            chassisLayers.Children.Add(_overlayVeil);

            // Native Win32 resize borders are handled by WindowChrome.ResizeBorderThickness
            _chassisBorder.Child = chassisLayers;
            outerHost.Children.Add(_chassisBorder);
            Content = outerHost;

            BuildToolsSheetContent();
            BuildLogsSheetContent();

            // Initialize knob from saved user settings (never reset saved render scale percent)
            int savedPercent = _settings.GetEffectiveScalePercent();
            _knob.SetPercent(savedPercent, false, false);
            UpdateLcdResolutionReadout(savedPercent);
            UpdateModelButtonsVisual(_settings.GetEffectiveModelMode());
            UpdateGuardBadgeCount();
            ApplyWindowStateChrome();
        }

        private Grid BuildHeader()
        {
            var g = new Grid
            {
                Margin = new Thickness(40, 4, 40, 0),
                Background = Brushes.Transparent
            };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Brand + version + utility chips
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Vents
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Window controls

            g.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && e.ClickCount == 1)
                {
                    if (!IsInteractiveHeaderControl(e.OriginalSource as DependencyObject))
                    {
                        try { DragMove(); } catch { }
                    }
                }
            };

            // Left: Brand + Version + Compact Chips
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logo = TitaniumUiFactory.CreateBrandLogo(30, 30);
            logo.Margin = new Thickness(0, 0, 9, 0);
            logo.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(logo);

            var brandText = new TextBlock
            {
                Text = "NovaFSR",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 27.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(brandText);

            _btnVersionChip = TitaniumUiFactory.CreateRecessedHeaderChip("v" + DriverEngine.AppVersion, "检查更新（需网络能连通 GitHub，否则请直接下载新版覆盖安装）");
            _btnVersionChip.FontFamily = TitaniumFonts.Mono;
            _btnVersionChip.Margin = new Thickness(14, 1, 0, 0);
            _btnVersionChip.Click += async (s, e) => await CheckAndShowUpdateAsync(silent: false);
            left.Children.Add(_btnVersionChip);

            _headerChipsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 1, 0, 0) };
            _btnToolsChip = TitaniumUiFactory.CreateRecessedHeaderChip("工具", "硬件与工具（显卡切换、缓存、水印、RX 560 伪装、游戏扫描）");
            _btnToolsChip.Margin = new Thickness(0, 0, 6, 0);
            _btnToolsChip.Click += (s, e) => OpenToolsSheet();

            _btnLogsChip = TitaniumUiFactory.CreateRecessedHeaderChip("日志", "运行日志与诊断信息");
            _btnLogsChip.Margin = new Thickness(0, 0, 6, 0);
            _btnLogsChip.Click += (s, e) => OpenLogsSheet();

            _btnAppearanceChip = TitaniumUiFactory.CreateRecessedHeaderChip("外观", "外观主题与旋钮阻尼音效设置");
            _btnAppearanceChip.Margin = new Thickness(0, 0, 6, 0);
            _btnAppearanceChip.Click += (s, e) => OpenAppearanceSheet();

            _btnSponsorChip = TitaniumUiFactory.CreateRecessedHeaderChip("赞助", "请作者喝杯咖啡（微信 / 支付宝收款码）");
            _btnSponsorChip.Click += (s, e) => OpenSponsorSheet();

            _headerChipsPanel.Children.Add(_btnToolsChip);
            _headerChipsPanel.Children.Add(_btnLogsChip);
            _headerChipsPanel.Children.Add(_btnAppearanceChip);
            _headerChipsPanel.Children.Add(_btnSponsorChip);
            left.Children.Add(_headerChipsPanel);

            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            // Center: 21x4 recessed vent hole matrix
            _ventGrid = new Border
            {
                Width = 189,
                Height = 36,
                Background = TitaniumTextures.GetVentTileBrush(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(12, 0, 12, 0)
            };
            Grid.SetColumn(_ventGrid, 1);
            g.Children.Add(_ventGrid);

            // Right: Recessed twin window control well
            _winKeyWell = new Border
            {
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(4, 4, 4, 5),
                Background = TitaniumPalette.WinWellBg(),
                BorderBrush = TitaniumPalette.WinWellBorder,
                BorderThickness = new Thickness(0, 0, 0, 1),
                VerticalAlignment = VerticalAlignment.Center
            };
            var winWellInner = new StackPanel { Orientation = Orientation.Horizontal };
            _btnMinimize = TitaniumUiFactory.CreateWindowKeyButton("M4,12 L20,12", false, "最小化");
            _btnMinimize.Margin = new Thickness(0, 0, 6, 0);
            _btnMinimize.Click += (s, e) => { WindowState = WindowState.Minimized; };

            _btnClose = TitaniumUiFactory.CreateWindowKeyButton("M5.5,5.5 L18.5,18.5 M18.5,5.5 L5.5,18.5", true, "关闭");
            _btnClose.Click += (s, e) => { Close(); };

            winWellInner.Children.Add(_btnMinimize);
            winWellInner.Children.Add(_btnClose);
            _winKeyWell.Child = winWellInner;
            Grid.SetColumn(_winKeyWell, 2);
            g.Children.Add(_winKeyWell);

            return g;
        }

        private static bool IsInteractiveHeaderControl(DependencyObject source)
        {
            var cur = source;
            while (cur != null)
            {
                if (cur is ButtonBase || cur is ComboBox || cur is TextBox) return true;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return false;
        }

        private Grid BuildMachBody()
        {
            var g = new Grid { Margin = new Thickness(40, 6, 40, 14) };
            _colLeft = new ColumnDefinition { Width = new GridLength(53, GridUnitType.Star) };
            _colRight = new ColumnDefinition { Width = new GridLength(47, GridUnitType.Star) };
            g.ColumnDefinitions.Add(_colLeft);
            g.ColumnDefinitions.Add(_colRight);

            // LEFT BANK: Amber LCD + Model engraved line + 3 physical model buttons
            _leftBank = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 22, 0)
            };

            _lcdOuter = BuildAmberLcd();
            _leftBank.Children.Add(_lcdOuter);

            // Engraved divider: "升频模型 ───────── FSR 4.1.2"
            var div = new Grid { Margin = new Thickness(0, 34, 0, 14) };
            div.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            div.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            div.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var divLabel = new TextBlock
            {
                Text = "升频模型",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.InkSoft,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            var divLineHost = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            divLineHost.Children.Add(new Border { Height = 1, Background = TitaniumPalette.EngravedLine });
            divLineHost.Children.Add(new Border { Height = 1, Background = TitaniumPalette.SeamLight });

            _txtModelDividerVer = new TextBlock
            {
                Text = "FSR 4.1.2",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.LabelGray,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(divLineHost, 1);
            Grid.SetColumn(_txtModelDividerVer, 2);
            div.Children.Add(divLabel);
            div.Children.Add(divLineHost);
            div.Children.Add(_txtModelDividerVer);
            _leftBank.Children.Add(div);

            // 3 equal physical model keys
            var keyRow = new Grid();
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnModelDefault = TitaniumUiFactory.CreateModelKeyButton("原版", out _ledModelDefault, out _txtModelDefault);
            _btnModelDefault.ToolTip = "AMD 官方完整版 FSR 4.1.2 原版模型（需驱动 26.10.1+）";
            ToolTipService.SetShowOnDisabled(_btnModelDefault, true);
            _btnModelDefault.Click += (s, e) => OnModelButtonClicked(Fsr4ModelMode.Default);
            Grid.SetColumn(_btnModelDefault, 0);

            _btnModelExact = TitaniumUiFactory.CreateModelKeyButton("Exact", out _ledModelExact, out _txtModelExact);
            _btnModelExact.ToolTip = "Cyboman Exact 无损画质提帧（RX 6000 / 7000 / 9000）";
            ToolTipService.SetShowOnDisabled(_btnModelExact, true);
            _btnModelExact.Click += (s, e) => OnModelButtonClicked(Fsr4ModelMode.CybomanExact);
            Grid.SetColumn(_btnModelExact, 2);

            _btnModelLite = TitaniumUiFactory.CreateModelKeyButton("Lite", out _ledModelLite, out _txtModelLite);
            _btnModelLite.ToolTip = "FSR 4.1.2 Lite 高性能模型（仅对 RX 6000 / 7000 有效，RX 9000 不推荐）";
            ToolTipService.SetShowOnDisabled(_btnModelLite, true);
            _btnModelLite.Click += (s, e) => OnModelButtonClicked(Fsr4ModelMode.Lite);
            Grid.SetColumn(_btnModelLite, 4);

            keyRow.Children.Add(_btnModelDefault);
            keyRow.Children.Add(_btnModelExact);
            keyRow.Children.Add(_btnModelLite);
            _leftBank.Children.Add(keyRow);

            Grid.SetColumn(_leftBank, 0);
            g.Children.Add(_leftBank);

            // RIGHT BANK: Precision Titanium Knob Dial
            _knob = new TitaniumKnobControl
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 408,
                MaxHeight = 408,
                Margin = new Thickness(12, -16, 0, -4)
            };
            ToolTipService.SetShowOnDisabled(_knob, true);
            _knob.PercentChanged += OnKnobPercentChanged;
            _knob.LockedInteractionAttempted += () => OpenLockedSheet();
            _knob.UnavailableInteractionAttempted += OnKnobUnavailableAttempted;
            Grid.SetColumn(_knob, 1);
            g.Children.Add(_knob);

            return g;
        }

        private FrameworkElement BuildAmberLcd()
        {
            // Decouple DropShadowEffect into a separate sibling border so LCD text stays pure vector ClearType
            var outerHost = new Grid();
            var ringShadow = new Border
            {
                CornerRadius = new CornerRadius(17),
                Background = TitaniumPalette.LcdOuterRingBg,
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = TitaniumPalette.LcdRingShadowColor,
                    Opacity = TitaniumPalette.LcdRingShadowOpacity,
                    ShadowDepth = 2.0,
                    BlurRadius = TitaniumPalette.IsDarkTheme ? 16.0 : 1.0,
                    Direction = 270
                }
            };
            outerHost.Children.Add(ringShadow);

            var ring = new Border
            {
                CornerRadius = new CornerRadius(17),
                BorderBrush = TitaniumPalette.LcdOuterRingBorder,
                BorderThickness = new Thickness(1, 2, 1, 1),
                Background = TitaniumPalette.LcdOuterRingBg
            };

            _lcdBezel = new Border
            {
                CornerRadius = new CornerRadius(15),
                BorderBrush = TitaniumPalette.LcdBezelBorder,
                BorderThickness = new Thickness(_currentTheme == UiThemeKind.MacGlass ? 2 : 6),
                Background = TitaniumPalette.LcdBgBrush(),
                ClipToBounds = true
            };

            var layers = new Grid();

            // Subtle amber dot matrix overlay
            layers.Children.Add(new Rectangle
            {
                Fill = TitaniumTextures.GetLcdDotGridBrush(),
                IsHitTestVisible = false
            });

            // Diagonal glass reflection sheen
            var sheenGeom = new PathGeometry();
            var fig = new PathFigure { StartPoint = new Point(0, 0), IsClosed = true };
            fig.Segments.Add(new LineSegment(new Point(0.46, 0), false));
            fig.Segments.Add(new LineSegment(new Point(0.18, 1), false));
            fig.Segments.Add(new LineSegment(new Point(0, 1), false));
            sheenGeom.Figures.Add(fig);
            var sheenRect = new Border
            {
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF),
                    Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF),
                    new Point(0, 0), new Point(0.45, 0.72)),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 175,
                RenderTransform = new SkewTransform(-22, 0),
                Margin = new Thickness(-32, 0, 0, 0)
            };
            layers.Children.Add(sheenRect);

            // Inner recessed shadow vignette
            layers.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x95, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(0, 2.5, 0, 0),
                IsHitTestVisible = false
            });

            // Actual LCD Typography
            var content = new StackPanel { Margin = new Thickness(24, 21, 24, 21) };

            // Top row: status dot + text | DRV version
            var topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var stateSp = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            stateSp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            stateSp.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _lcdStateDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = TitaniumPalette.LcdAmber,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { Color = TitaniumPalette.LcdGlowColor, ShadowDepth = 0, BlurRadius = 7, Opacity = 0.9 }
            };
            _lcdStateText = new TextBlock
            {
                Text = "正在检测驱动...",
                FontFamily = TitaniumFonts.Sans,
                FontSize = 13,
                Foreground = TitaniumPalette.LcdAmber,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_lcdStateDot, 0);
            Grid.SetColumn(_lcdStateText, 1);
            stateSp.Children.Add(_lcdStateDot);
            stateSp.Children.Add(_lcdStateText);
            topRow.Children.Add(stateSp);

            _lcdDriverText = new TextBlock
            {
                Text = "DRV --",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 13,
                Foreground = TitaniumPalette.LcdAmber,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_lcdDriverText, 1);
            topRow.Children.Add(_lcdDriverText);
            content.Children.Add(topRow);

            // Middle row: GPU name + optional spoof tag + multi-GPU switch button
            var midRow = new Grid { Margin = new Thickness(0, 17, 0, 23) };
            midRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            midRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var nameVb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxHeight = 40
            };
            _lcdDeviceName = new TextBlock
            {
                Text = "AMD Radeon --",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 31,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.LcdAmberStrong
            };
            nameVb.Child = _lcdDeviceName;
            midRow.Children.Add(nameVb);

            var rightBadges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            _lcdSpoofTag = new Border
            {
                BorderBrush = TitaniumPalette.LcdDashedLine,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = "RX560",
                    FontFamily = TitaniumFonts.Mono,
                    FontSize = 9.5,
                    Foreground = TitaniumPalette.LcdAmberDim
                }
            };
            _lcdGpuCycleBtn = new Button
            {
                Content = TitaniumUiFactory.CreateVectorIcon("M6,9 L12,15 L18,9", 13, TitaniumPalette.LcdAmber, 2.2),
                Width = 22,
                Height = 22,
                Cursor = Cursors.Hand,
                Foreground = TitaniumPalette.LcdAmber,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ToolTip = "切换 AMD 显卡",
                Visibility = Visibility.Collapsed
            };
            _lcdGpuCycleBtn.Click += async (s, e) => await CycleNextGpuAsync();
            rightBadges.Children.Add(_lcdSpoofTag);
            rightBadges.Children.Add(_lcdGpuCycleBtn);
            Grid.SetColumn(rightBadges, 1);
            midRow.Children.Add(rightBadges);
            content.Children.Add(midRow);

            // Dashed separator
            var dashLine = new Line
            {
                X1 = 0, Y1 = 0, X2 = 1, Y2 = 0,
                Stretch = Stretch.Fill,
                Stroke = TitaniumPalette.LcdDashedLine,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection(new double[] { 3, 3 }),
                Margin = new Thickness(0, 0, 0, 15)
            };
            content.Children.Add(dashLine);

            // Bottom row: Internal res -> Arrows -> Output res
            var outRow = new Grid();
            outRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            outRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var internalSp = new StackPanel();
            internalSp.Children.Add(new TextBlock
            {
                Text = "内部渲染",
                FontFamily = TitaniumFonts.Sans,
                FontSize = 12,
                Foreground = TitaniumPalette.LcdAmberDim,
                Margin = new Thickness(0, 0, 0, 3)
            });
            var intVb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _lcdInternalRes = new TextBlock
            {
                Text = "1707×960",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 23,
                Foreground = TitaniumPalette.LcdAmber
            };
            intVb.Child = _lcdInternalRes;
            internalSp.Children.Add(intVb);
            outRow.Children.Add(internalSp);

            _lcdFlowArrows = TitaniumUiFactory.CreateFlowArrows(34);
            var arrowHost = new Border { Child = _lcdFlowArrows, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 12, 8, 0) };
            Grid.SetColumn(arrowHost, 1);
            outRow.Children.Add(arrowHost);

            _lcdOutputCycleBtn = new Button
            {
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Right,
                ToolTip = "点击切换预览输出分辨率（默认读取主屏真实分辨率）"
            };
            var outputSp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
            outputSp.Children.Add(new TextBlock
            {
                Text = "输出分辨率",
                FontFamily = TitaniumFonts.Sans,
                FontSize = 12,
                Foreground = TitaniumPalette.LcdAmberDim,
                Margin = new Thickness(0, 0, 0, 3),
                HorizontalAlignment = HorizontalAlignment.Left
            });
            var outVb = new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            _lcdOutputRes = new TextBlock
            {
                Text = "2560×1440",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 23,
                Foreground = TitaniumPalette.LcdAmber
            };
            outVb.Child = _lcdOutputRes;
            outputSp.Children.Add(outVb);
            _lcdOutputCycleBtn.Content = outputSp;
            var plainTpl = new ControlTemplate(typeof(Button));
            plainTpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            _lcdOutputCycleBtn.Template = plainTpl;
            _lcdOutputCycleBtn.Click += (s, e) => CycleOutputResolutionPreset();
            Grid.SetColumn(_lcdOutputCycleBtn, 2);
            outRow.Children.Add(_lcdOutputCycleBtn);

            content.Children.Add(outRow);
            layers.Children.Add(content);

            _lcdBezel.Child = layers;
            ring.Child = _lcdBezel;
            outerHost.Children.Add(ring);
            return outerHost;
        }

        private Border BuildFooter()
        {
            var outer = new Border
            {
                BorderBrush = TitaniumPalette.SeamDark,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Background = TitaniumPalette.FooterTintBg
            };

            var innerSeam = new Border
            {
                BorderBrush = TitaniumPalette.SeamLight,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(40, 0, 40, 4)
            };

            _footerGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Guard button
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Risk
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Docs
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Spacer
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // LED
            _footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Power button

            // 兼容与恢复 button with recessed badge
            var guardContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var shield = TitaniumUiFactory.CreateVectorIcon("M12,2 C14,3.7 17.2,4.95 20,5.5 L20,11.5 C20,16.9 16.26,19.97 12,21.93 C7.74,19.97 4,16.9 4,11.5 L4,5.5 C6.8,4.95 10,3.7 12,2 Z M8.8,12 L11,14.2 L15.5,9.5", 16, TitaniumPalette.Ink, 1.8);
            shield.Margin = new Thickness(0, 0, 9, 0);
            var guardLabel = new TextBlock
            {
                Text = "兼容与恢复",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtGuardCount = new TextBlock
            {
                Text = "2/2",
                FontFamily = TitaniumFonts.Mono,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.BadgeText
            };
            var countBadge = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = TitaniumPalette.BadgeBg,
                BorderBrush = TitaniumPalette.BadgeBorder,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(6, 1.5, 6, 1.5),
                Margin = new Thickness(9, 0, 0, 0),
                Child = _txtGuardCount
            };
            guardContent.Children.Add(shield);
            guardContent.Children.Add(guardLabel);
            guardContent.Children.Add(countBadge);

            _btnGuard = TitaniumUiFactory.CreateMechanicalSilverButton(guardContent, 177, 46, 9, 14);
            _btnGuard.Click += (s, e) => OpenCompatSheet();
            Grid.SetColumn(_btnGuard, 0);
            _footerGrid.Children.Add(_btnGuard);

            // Risk link
            _btnRisk = TitaniumUiFactory.CreateGhostLinkButton(
                "风险说明",
                "M12,2.5 A9.5,9.5 0 1 0 12,21.5 A9.5,9.5 0 1 0 12,2.5 Z M9.5,9.4 A2.55,2.55 0 1 1 13.3,11.61 C12.3,12.23 12,12.56 12,13.66 M12,16.7 L12,16.75");
            _btnRisk.Margin = new Thickness(24, 0, 0, 0);
            _btnRisk.Click += (s, e) => OpenRiskSheet(false);
            Grid.SetColumn(_btnRisk, 1);
            _footerGrid.Children.Add(_btnRisk);

            // Docs link
            _btnDocs = TitaniumUiFactory.CreateGhostLinkButton(
                "使用文档",
                "M6,3 L14.5,3 L19,7.5 L19,21 L6,21 Z M14,3 L14,8 L19,8 M9,12.5 L16,12.5 M9,16 L16,16");
            _btnDocs.Margin = new Thickness(14, 0, 0, 0);
            _btnDocs.Click += (s, e) => OpenDocsSheet(0);
            Grid.SetColumn(_btnDocs, 2);
            _footerGrid.Children.Add(_btnDocs);

            // Recessed LED status indicator
            _powerLed = new Border
            {
                Width = 9.5,
                Height = 9.5,
                CornerRadius = new CornerRadius(5),
                Background = TitaniumPalette.LedOffBg,
                BorderBrush = TitaniumPalette.LedOffBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 24, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_powerLed, 4);
            _footerGrid.Children.Add(_powerLed);

            // Primary Orange Power Button
            _btnPower = TitaniumUiFactory.CreateOrangePowerButton(248, 52, out _txtPowerLabel);
            ToolTipService.SetShowOnDisabled(_btnPower, true);
            _btnPower.Click += (s, e) => OnPowerButtonClicked();
            Grid.SetColumn(_btnPower, 5);
            _footerGrid.Children.Add(_btnPower);

            innerSeam.Child = _footerGrid;
            outer.Child = innerSeam;
            return outer;
        }

        private Grid BuildOverlayLayer()
        {
            var veil = new Grid
            {
                Background = TitaniumPalette.OverlayVeilBg,
                Visibility = Visibility.Collapsed
            };
            veil.MouseLeftButtonDown += (s, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, veil) && _overlayDismissible)
                {
                    CloseOverlaySheet();
                }
            };

            _overlaySheetHost = new Grid
            {
                Width = 400,
                MaxHeight = 530,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var sheetShadow = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = TitaniumPalette.SheetBgBrush(),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    Opacity = TitaniumPalette.IsDarkTheme ? 0.55 : 0.28,
                    BlurRadius = 28,
                    ShadowDepth = 10,
                    Direction = 270
                }
            };
            _overlaySheetHost.Children.Add(sheetShadow);

            _overlaySheet = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderBrush = TitaniumPalette.SheetBorder,
                BorderThickness = new Thickness(1),
                Background = TitaniumPalette.SheetBgBrush(),
                Padding = new Thickness(22, 18, 22, 20)
            };

            var sheetGrid = new Grid();
            sheetGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sheetGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var head = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _overlayTitle = new TextBlock
            {
                Text = "面板",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 17.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(_overlayTitle);

            var btnCloseSheet = new Button
            {
                Width = 32,
                Height = 32,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ToolTip = "关闭 (Esc)",
                Content = TitaniumUiFactory.CreateVectorIcon("M6,6 L18,18 M18,6 L6,18", 16, TitaniumPalette.Ink, 1.9)
            };
            var plainTpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            plainTpl.VisualTree = bd;
            var hov = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hov.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.CloseBtnHoverBg, "bd"));
            plainTpl.Triggers.Add(hov);
            btnCloseSheet.Template = plainTpl;
            _btnCloseOverlaySheet = btnCloseSheet;
            btnCloseSheet.Click += (s, e) =>
            {
                if (_overlayDismissible) CloseOverlaySheet();
            };
            Grid.SetColumn(btnCloseSheet, 1);
            head.Children.Add(btnCloseSheet);

            Grid.SetRow(head, 0);
            sheetGrid.Children.Add(head);

            _overlayBody = new ContentControl();
            Grid.SetRow(_overlayBody, 1);
            sheetGrid.Children.Add(_overlayBody);

            _overlaySheet.Child = sheetGrid;
            _overlaySheetHost.Children.Add(_overlaySheet);
            veil.Children.Add(_overlaySheetHost);
            return veil;
        }

        private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyResponsiveLayout(ActualWidth > 0 ? ActualWidth : Width);
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            ApplyWindowStateChrome();
        }

        private void ApplyWindowStateChrome()
        {
            if (_chassisBorder == null) return;
            if (WindowState == WindowState.Maximized)
            {
                _chassisBorder.Margin = new Thickness(7);
                _chassisBorder.CornerRadius = new CornerRadius(0);
            }
            else
            {
                _chassisBorder.Margin = new Thickness(0);
                _chassisBorder.CornerRadius = new CornerRadius(NativeWin32.IsWindows11OrGreater() ? 8.0 : 0.0);
            }
        }

        private void BuildThemeBackdropLayers(Grid chassisLayers, double innerRad)
        {
            BitmapSource customWp = null;
            if (!string.IsNullOrWhiteSpace(_settings.CustomWallpaperPath))
            {
                customWp = TitaniumTextures.LoadCustomWallpaper(_settings.CustomWallpaperPath);
            }

            if (customWp != null)
            {
                double wpOp = _settings.CustomWallpaperOpacity;
                if (wpOp < 0.15) wpOp = 0.15;
                if (wpOp > 0.85) wpOp = 0.85;

                var wpImg = new Image
                {
                    Source = customWp,
                    Stretch = Stretch.UniformToFill,
                    Opacity = wpOp,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(wpImg, BitmapScalingMode.HighQuality);
                chassisLayers.Children.Add(wpImg);

                if (_currentTheme == UiThemeKind.Hermes)
                {
                    var bloom = new RadialGradientBrush
                    {
                        Center = new Point(0.50, 0.05),
                        GradientOrigin = new Point(0.50, 0.05),
                        RadiusX = 0.72,
                        RadiusY = 0.65
                    };
                    bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x48, 0x00, 0x20, 0xF2), 0.0));
                    bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x07, 0x07, 0x1A), 1.0));
                    bloom.Freeze();
                    chassisLayers.Children.Add(new Rectangle { Fill = TitaniumPalette.Freeze(Color.FromArgb(0x7E, 0x07, 0x07, 0x1A)), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                    chassisLayers.Children.Add(new Rectangle { Fill = bloom, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                }
                else if (_currentTheme == UiThemeKind.Y2K)
                {
                    var cyanGlow = new RadialGradientBrush { Center = new Point(0.16, 0.14), GradientOrigin = new Point(0.16, 0.14), RadiusX = 0.58, RadiusY = 0.62 };
                    cyanGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x52, 0x68, 0xE8, 0xFF), 0.0));
                    cyanGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x68, 0xE8, 0xFF), 1.0));
                    cyanGlow.Freeze();
                    chassisLayers.Children.Add(new Rectangle { Fill = TitaniumPalette.Freeze(Color.FromArgb(0x64, 0xE2, 0xF0, 0xFF)), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                    chassisLayers.Children.Add(new Rectangle { Fill = cyanGlow, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                    chassisLayers.Children.Add(new Border
                    {
                        Height = 140,
                        VerticalAlignment = VerticalAlignment.Top,
                        CornerRadius = new CornerRadius(innerRad, innerRad, 110, 110),
                        Margin = new Thickness(4, 2, 4, 0),
                        Background = TitaniumPalette.Grad("#64FFFFFF", "#00FFFFFF", 0, 0, 0, 1),
                        IsHitTestVisible = false
                    });
                }
                else if (_currentTheme == UiThemeKind.MacGlass)
                {
                    chassisLayers.Children.Add(new Rectangle { Fill = TitaniumPalette.Freeze(Color.FromArgb(0x58, 0xF5, 0xF8, 0xFC)), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                    chassisLayers.Children.Add(new Border
                    {
                        Height = 115,
                        VerticalAlignment = VerticalAlignment.Top,
                        Background = TitaniumPalette.Grad("#44FFFFFF", "#00FFFFFF", 0, 0, 0, 1),
                        IsHitTestVisible = false
                    });
                }
                else
                {
                    chassisLayers.Children.Add(new Rectangle { Fill = TitaniumPalette.Freeze(Color.FromArgb(0x84, 0xE2, 0xE2, 0xDF)), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
                }

                chassisLayers.Children.Add(new Rectangle
                {
                    Fill = TitaniumTextures.GetBrushedMetalBrush(),
                    RadiusX = innerRad,
                    RadiusY = innerRad,
                    Opacity = _currentTheme == UiThemeKind.MacGlass ? 0.25 : 0.60,
                    IsHitTestVisible = false
                });
                return;
            }

            if (_currentTheme == UiThemeKind.Hermes)
            {
                var wp = TitaniumTextures.GetHermesBackdropImage();
                if (wp != null)
                {
                    chassisLayers.Children.Add(new Image
                    {
                        Source = wp,
                        Stretch = Stretch.UniformToFill,
                        Opacity = 0.44,
                        IsHitTestVisible = false
                    });
                }

                var bloom = new RadialGradientBrush
                {
                    Center = new Point(0.50, 0.05),
                    GradientOrigin = new Point(0.50, 0.05),
                    RadiusX = 0.72,
                    RadiusY = 0.65
                };
                bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x52, 0x00, 0x20, 0xF2), 0.0));
                bloom.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x07, 0x07, 0x1A), 1.0));
                bloom.Freeze();
                chassisLayers.Children.Add(new Rectangle { Fill = bloom, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });

                var vig = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(0x46, 0x07, 0x07, 0x1A), 0.0));
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(0x88, 0x05, 0x06, 0x16), 0.55));
                vig.GradientStops.Add(new GradientStop(Color.FromArgb(0xC8, 0x04, 0x04, 0x12), 1.0));
                vig.Freeze();
                chassisLayers.Children.Add(new Rectangle { Fill = vig, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });

                chassisLayers.Children.Add(new Rectangle { Fill = TitaniumTextures.GetBrushedMetalBrush(), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
            }
            else if (_currentTheme == UiThemeKind.Y2K)
            {
                var cyanGlow = new RadialGradientBrush
                {
                    Center = new Point(0.16, 0.14),
                    GradientOrigin = new Point(0.16, 0.14),
                    RadiusX = 0.58,
                    RadiusY = 0.62
                };
                cyanGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x78, 0x68, 0xE8, 0xFF), 0.0));
                cyanGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x68, 0xE8, 0xFF), 1.0));
                cyanGlow.Freeze();
                chassisLayers.Children.Add(new Rectangle { Fill = cyanGlow, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });

                var lilacGlow = new RadialGradientBrush
                {
                    Center = new Point(0.86, 0.84),
                    GradientOrigin = new Point(0.86, 0.84),
                    RadiusX = 0.60,
                    RadiusY = 0.60
                };
                lilacGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x64, 0xC8, 0xA6, 0xFF), 0.0));
                lilacGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xC8, 0xA6, 0xFF), 1.0));
                lilacGlow.Freeze();
                chassisLayers.Children.Add(new Rectangle { Fill = lilacGlow, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });

                var periGlow = new RadialGradientBrush
                {
                    Center = new Point(0.76, 0.16),
                    GradientOrigin = new Point(0.76, 0.16),
                    RadiusX = 0.45,
                    RadiusY = 0.48
                };
                periGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x52, 0x82, 0xB8, 0xFF), 0.0));
                periGlow.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x82, 0xB8, 0xFF), 1.0));
                periGlow.Freeze();
                chassisLayers.Children.Add(new Rectangle { Fill = periGlow, RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });

                var domeHighlight = new Border
                {
                    Height = 165,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = new CornerRadius(innerRad, innerRad, 120, 120),
                    Margin = new Thickness(6, 2, 6, 0),
                    Background = TitaniumPalette.Grad("#7CFFFFFF", "#00FFFFFF", 0, 0, 0, 1),
                    IsHitTestVisible = false
                };
                chassisLayers.Children.Add(domeHighlight);
                chassisLayers.Children.Add(new Rectangle { Fill = TitaniumTextures.GetBrushedMetalBrush(), RadiusX = innerRad, RadiusY = innerRad, IsHitTestVisible = false });
            }
            else if (_currentTheme == UiThemeKind.MacGlass)
            {
                // True hardware-accelerated transparent macOS glass over Win11 DWM Acrylic backdrop
                chassisLayers.Children.Add(new Border
                {
                    Height = 115,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = TitaniumPalette.Grad("#4CFFFFFF", "#00FFFFFF", 0, 0, 0, 1),
                    IsHitTestVisible = false
                });
                chassisLayers.Children.Add(new Rectangle
                {
                    Fill = TitaniumTextures.GetBrushedMetalBrush(),
                    RadiusX = innerRad,
                    RadiusY = innerRad,
                    Opacity = 0.22,
                    IsHitTestVisible = false
                });
            }
            else
            {
                chassisLayers.Children.Add(new Rectangle
                {
                    Fill = TitaniumTextures.GetBrushedMetalBrush(),
                    RadiusX = innerRad,
                    RadiusY = innerRad,
                    IsHitTestVisible = false
                });
            }
        }

        private void ApplyResponsiveLayout(double width)
        {
            if (_headerGrid == null || _footerGrid == null) return;

            bool compact = width < 800;
            bool veryNarrow = width < 720;

            double gut = compact ? 22 : 40;
            _headerGrid.Margin = new Thickness(gut, 4, gut, 0);
            _machGrid.Margin = new Thickness(gut, 4, gut, 10);

            var innerSeam = _footerBorder.Child as Border;
            if (innerSeam != null) innerSeam.Padding = new Thickness(gut, 0, gut, 4);

            if (_mainPanelGrid.RowDefinitions.Count == 3)
            {
                _mainPanelGrid.RowDefinitions[0].Height = new GridLength(compact ? 74 : 88);
                _mainPanelGrid.RowDefinitions[2].Height = new GridLength(compact ? 88 : 105);
            }

            if (_ventGrid != null)
            {
                if (width < 760)
                {
                    _ventGrid.Visibility = Visibility.Collapsed;
                }
                else if (width < 860)
                {
                    _ventGrid.Visibility = Visibility.Visible;
                    _ventGrid.Width = 108;
                    _ventGrid.Height = 27;
                }
                else
                {
                    _ventGrid.Visibility = Visibility.Visible;
                    _ventGrid.Width = 189;
                    _ventGrid.Height = 36;
                }
            }

            // Tighten top header chips on narrow windows so 5 chips never collide with window keys
            bool tightChips = width < 760;
            double chipGap = tightChips ? 4 : 6;
            Thickness chipPad = tightChips ? new Thickness(7, 0, 7, 0) : new Thickness(9, 0, 9, 0);
            if (_btnVersionChip != null)
            {
                _btnVersionChip.Margin = new Thickness(tightChips ? 8 : 14, 1, 0, 0);
                _btnVersionChip.Padding = chipPad;
            }
            if (_headerChipsPanel != null)
            {
                _headerChipsPanel.Margin = new Thickness(tightChips ? 6 : 10, 1, 0, 0);
            }
            if (_btnToolsChip != null) { _btnToolsChip.Padding = chipPad; _btnToolsChip.Margin = new Thickness(0, 0, chipGap, 0); }
            if (_btnLogsChip != null) { _btnLogsChip.Padding = chipPad; _btnLogsChip.Margin = new Thickness(0, 0, chipGap, 0); }
            if (_btnAppearanceChip != null) { _btnAppearanceChip.Padding = chipPad; _btnAppearanceChip.Margin = new Thickness(0, 0, chipGap, 0); }
            if (_btnSponsorChip != null) { _btnSponsorChip.Padding = chipPad; }

            if (_leftBank != null)
            {
                _leftBank.Margin = new Thickness(0, 0, compact ? 12 : 22, 0);
            }

            if (_btnGuard != null)
            {
                _btnGuard.MinWidth = compact ? 150 : 177;
                _btnGuard.Height = compact ? 42 : 46;
            }
            if (_btnDocs != null)
            {
                _btnDocs.Margin = new Thickness(compact ? 8 : 14, 0, 0, 0);
            }
            if (_btnRisk != null)
            {
                _btnRisk.Margin = new Thickness(compact ? 10 : 24, 0, 0, 0);
            }
            if (_btnPower != null)
            {
                _btnPower.MinWidth = compact ? 188 : 248;
                _btnPower.Height = compact ? 46 : 52;
            }
            if (_powerLed != null)
            {
                _powerLed.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
                _powerLed.Margin = new Thickness(0, 0, compact ? 14 : 24, 0);
            }
            // Slightly tighter LCD inner padding on compact width
            var lcdLayers = _lcdBezel != null ? _lcdBezel.Child as Grid : null;
            if (lcdLayers != null && lcdLayers.Children.Count > 3)
            {
                var lcdContent = lcdLayers.Children[3] as StackPanel;
                if (lcdContent != null) lcdContent.Margin = compact ? new Thickness(16, 17, 16, 17) : new Thickness(24, 21, 24, 21);
            }
            if (_lcdFlowArrows != null)
            {
                var vbFlow = _lcdFlowArrows as Viewbox;
                if (vbFlow != null) vbFlow.Width = compact ? 24 : 36;
            }
            if (_overlaySheetHost != null)
            {
                _overlaySheetHost.MaxHeight = Math.Max(380, (ActualHeight > 0 ? ActualHeight : Height) - 68);
            }
        }

        // ==================== Overlay Sheet Infrastructure ====================
        private void ShowOverlaySheet(string kind, string title, UIElement body, double width)
        {
            ShowOverlaySheet(kind, title, body, width, true);
        }

        private void ShowOverlaySheet(string kind, string title, UIElement body, double width, bool dismissible)
        {
            if (_overlayVeil.Visibility != Visibility.Visible)
                _overlayRestoreFocus = Keyboard.FocusedElement as UIElement;

            _activeOverlayKind = kind;
            _overlayDismissible = dismissible;
            if (_btnCloseOverlaySheet != null)
                _btnCloseOverlaySheet.Visibility = dismissible ? Visibility.Visible : Visibility.Collapsed;
            _overlayTitle.Text = title;
            if (_overlaySheetHost != null)
                _overlaySheetHost.Width = Math.Min(width, Math.Max(320, (ActualWidth > 0 ? ActualWidth : Width) - 48));
            _overlayBody.Content = body;
            _overlayVeil.Visibility = Visibility.Visible;
            if (_mainPanelGrid != null && _overlayBlur != null)
            {
                _overlayBlur.Radius = 7;
                _mainPanelGrid.Effect = _overlayBlur;
            }
        }

        private void CloseOverlaySheet()
        {
            _activeOverlayKind = "";
            _overlayDismissible = true;
            if (_btnCloseOverlaySheet != null)
                _btnCloseOverlaySheet.Visibility = Visibility.Visible;
            _overlayVeil.Visibility = Visibility.Collapsed;
            _overlayBody.Content = null;
            if (_mainPanelGrid != null) _mainPanelGrid.Effect = null;
            if (_overlayRestoreFocus != null)
            {
                try { _overlayRestoreFocus.Focus(); } catch { }
                _overlayRestoreFocus = null;
            }
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _overlayDismissible && _overlayVeil != null && _overlayVeil.Visibility == Visibility.Visible)
            {
                CloseOverlaySheet();
                e.Handled = true;
            }
        }

        // ==================== Sheet 1: 兼容与恢复 ====================
        private void OpenCompatSheet()
        {
            var sp = new StackPanel();
            bool isPatched = (!_isPreviewSnapshotMode && IsCurrentGpuPatched()) || (_isPreviewSnapshotMode && _snapPowered);
            bool safeVal = _isPreviewSnapshotMode
                ? _snapSafe
                : (isPatched ? _draftCrashFixInPatchedState : _settings.EnableDeltaForceCrashFix);
            bool recVal = _isPreviewSnapshotMode ? _snapRecover : _settings.EnableBootSelfHeal;

            sp.Children.Add(CreateCompatRow("《三角洲行动》防闪退修复", "扩展上下文封装体防止进图/切分辨率越界崩溃（推荐开启）", safeVal, (cb, isChecked) =>
            {
                if (_isPreviewSnapshotMode)
                {
                    _snapSafe = isChecked;
                }
                else if (IsCurrentGpuPatched())
                {
                    if (!_hasRecoverableBackup)
                    {
                        OpenLockedSheet();
                        return false;
                    }
                    _draftCrashFixInPatchedState = isChecked;
                    RecomputePatchedDraftFlag();
                }
                else
                {
                    _settings.EnableDeltaForceCrashFix = isChecked;
                    DriverEngine.SaveSettings(_settings);
                }
                UpdateGuardBadgeCount();
                UpdateDashboardUi();
                return true;
            }));

            TextBlock bootSubRef = null;
            Func<bool, string> getBootSub = chk => chk
                ? "开启后每次重启电脑将自动恢复为官方原版驱动"
                : "默认关闭：重启/关机后补丁持久生效，直到手动恢复或更新驱动";

            CheckBox bootCb;
            var bootRow = CreateCompatRowWithSubtitle("开机自动还原为原版驱动", getBootSub(recVal), recVal, out bootSubRef, out bootCb);
            bool suppressingBoot = false;
            Action<bool> handleBootToggle = async isChecked =>
            {
                if (_isPreviewSnapshotMode)
                {
                    _snapRecover = isChecked;
                    if (bootSubRef != null) bootSubRef.Text = getBootSub(isChecked);
                    UpdateGuardBadgeCount();
                    UpdateDashboardUi();
                    return;
                }

                if (_isBusy)
                {
                    suppressingBoot = true;
                    bootCb.IsChecked = !isChecked;
                    suppressingBoot = false;
                    return;
                }

                try
                {
                    if (IsCurrentGpuPatched())
                    {
                        bootCb.IsEnabled = false;
                        SetBusy(true);
                        OperationResult syncRes;
                        try
                        {
                            syncRes = await Task.Run(() => DriverEngine.SyncBootRecoveryTaskForCurrentState(isChecked));
                        }
                        finally
                        {
                            bootCb.IsEnabled = true;
                            SetBusy(false);
                        }
                        if (!syncRes.Success)
                        {
                            Log("切换开机自动还原失败：" + syncRes.Message);
                            MessageBox.Show(this, syncRes.Message, "开机自动还原 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                            suppressingBoot = true;
                            bootCb.IsChecked = !isChecked;
                            suppressingBoot = false;
                            return;
                        }
                        Log(syncRes.Message);
                    }

                    _settings.EnableBootSelfHeal = isChecked;
                    DriverEngine.SaveSettings(_settings);
                    if (bootSubRef != null) bootSubRef.Text = getBootSub(isChecked);
                    UpdateGuardBadgeCount();
                    UpdateDashboardUi();
                }
                catch (Exception ex)
                {
                    Log("切换开机自动还原异常：" + ex.Message);
                    MessageBox.Show(this, "切换开机自动还原时发生异常：\n" + ex.Message, "开机自动还原 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                    suppressingBoot = true;
                    bootCb.IsChecked = !isChecked;
                    suppressingBoot = false;
                }
            };
            bootCb.Checked += (s, e) => { if (!suppressingBoot) handleBootToggle(true); };
            bootCb.Unchecked += (s, e) => { if (!suppressingBoot) handleBootToggle(false); };
            sp.Children.Add(bootRow);

            // Surface recovery state notice cleanly inside Compatibility sheet when needed
            var state = DriverEngine.LoadState();
            if (!_isPreviewSnapshotMode && _selectedGpu != null && _selectedGpu.Scan != null)
            {
                bool gpuPatched = (_selectedGpu.Scan.State == PatchScanState.Patched);
                bool hasPending = (state != null && state.PendingRecovery);
                if (gpuPatched && !_hasRecoverableBackup)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "提示：当前驱动处于补丁态但未自动找到原版备份，恢复时可手动选择备份 DLL 或重装官方驱动。",
                        FontSize = 12,
                        Foreground = TitaniumPalette.PopOrangeDark,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 12, 0, 0)
                    });
                }
                else if (hasPending && !gpuPatched)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "提示：检测到官方驱动已恢复原版，点击主按钮可清理残留守护状态。",
                        FontSize = 12,
                        Foreground = TitaniumPalette.Muted,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 12, 0, 0)
                    });
                }
            }

            if (isPatched && _hasDraftChangesInPatchedState)
            {
                var restoreBtn = TitaniumUiFactory.CreateMechanicalSilverButton("恢复原版驱动", 148, 36, 7, 12.5);
                restoreBtn.HorizontalAlignment = HorizontalAlignment.Left;
                restoreBtn.Margin = new Thickness(0, 14, 0, 0);
                restoreBtn.Click += (s, e) => OpenRestoreConfirmSheet(false);
                sp.Children.Add(restoreBtn);
            }

            var riskBtn = new Button
            {
                Content = new TextBlock
                {
                    Text = "查看风险说明",
                    FontSize = 12.5,
                    Foreground = TitaniumPalette.Muted,
                    TextDecorations = TextDecorations.Underline
                },
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 14, 0, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
            var plain = new ControlTemplate(typeof(Button));
            plain.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            riskBtn.Template = plain;
            riskBtn.Click += (s, e) => OpenRiskSheet(false);
            sp.Children.Add(riskBtn);

            ShowOverlaySheet("compat", "兼容与恢复", sp, 430);
        }

        private Border CreateCompatRow(string title, string subtitle, bool isChecked, Func<CheckBox, bool, bool> onChanged)
        {
            TextBlock unused;
            CheckBox cb;
            var row = CreateCompatRowWithSubtitle(title, subtitle, isChecked, out unused, out cb);
            bool suppressing = false;
            cb.Checked += (s, e) =>
            {
                if (suppressing) return;
                if (!onChanged(cb, true))
                {
                    suppressing = true;
                    cb.IsChecked = false;
                    suppressing = false;
                }
            };
            cb.Unchecked += (s, e) =>
            {
                if (suppressing) return;
                if (!onChanged(cb, false))
                {
                    suppressing = true;
                    cb.IsChecked = true;
                    suppressing = false;
                }
            };
            return row;
        }

        private Border CreateCompatRowWithSubtitle(string title, string subtitle, bool isChecked, out TextBlock subtitleTb, out CheckBox checkBox)
        {
            var bd = new Border
            {
                BorderBrush = TitaniumPalette.RowDivider,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 13, 0, 13)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var textStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                Foreground = TitaniumPalette.Ink,
                TextWrapping = TextWrapping.Wrap
            });
            subtitleTb = null;
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                subtitleTb = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11.5,
                    LineHeight = 16.5,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                textStack.Children.Add(subtitleTb);
            }
            g.Children.Add(textStack);

            checkBox = TitaniumUiFactory.CreateOrangeCheckBox(isChecked);
            Grid.SetColumn(checkBox, 1);
            g.Children.Add(checkBox);
            bd.Child = g;
            return bd;
        }

        // ==================== Sheet 2: 风险说明 ====================
        private void OpenRiskSheet(bool requireExitIfDeclined)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text =
                    "启用期间驱动数字签名会临时失效，联网反作弊游戏并非零风险；游玩结束后请及时恢复原版驱动。\n\n" +
                    "NovaFSR 基于 GPL-3.0 完全免费开源（作者：时一Five），从未收费售卖。如花钱购买请立即申请退款并举报倒卖商。",
                FontFamily = TitaniumFonts.Serif,
                FontSize = 13.5,
                LineHeight = 22,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var qqBtn = TitaniumUiFactory.CreateMechanicalSilverButton("复制交流 QQ 群：1132943188", 0, 36, 7, 12.5);
            qqBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            qqBtn.Margin = new Thickness(0, 0, 0, 12);
            qqBtn.Click += async (s, e) =>
            {
                if (TryCopyToClipboard("1132943188"))
                {
                    qqBtn.Content = "已复制群号：1132943188 ✓";
                    Log("已复制交流 QQ 群号：1132943188");
                    await Task.Delay(1400);
                    qqBtn.Content = "复制交流 QQ 群：1132943188";
                }
            };
            sp.Children.Add(qqBtn);

            if (requireExitIfDeclined)
            {
                var agreeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
                var cb = TitaniumUiFactory.CreateOrangeCheckBox(_settings.RiskAcknowledged);
                cb.Margin = new Thickness(0, 0, 10, 0);
                agreeRow.Children.Add(cb);
                agreeRow.Children.Add(new TextBlock
                {
                    Text = "我已了解风险，自愿承担使用后果",
                    FontSize = 13,
                    Foreground = TitaniumPalette.Ink,
                    VerticalAlignment = VerticalAlignment.Center
                });
                sp.Children.Add(agreeRow);

                var btnRow = new Grid();
                btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });

                var btnExit = TitaniumUiFactory.CreateMechanicalSilverButton("退出软件", 0, 42, 7, 13.5);
                btnExit.Click += (s, e) => { Close(); };

                TextBlock okLbl;
                var btnOk = CreateSheetPrimaryOrangeButton("同意并继续", 42, out okLbl);
                btnOk.IsEnabled = cb.IsChecked == true;
                cb.Checked += (s, e) => btnOk.IsEnabled = true;
                cb.Unchecked += (s, e) => btnOk.IsEnabled = false;
                btnOk.Click += (s, e) =>
                {
                    _settings.RiskAcknowledged = true;
                    DriverEngine.SaveSettings(_settings);
                    CloseOverlaySheet();
                };
                Grid.SetColumn(btnOk, 2);
                btnRow.Children.Add(btnExit);
                btnRow.Children.Add(btnOk);
                sp.Children.Add(btnRow);
            }
            else
            {
                TextBlock lbl;
                var btnOk = CreateSheetPrimaryOrangeButton("知道了", 44, out lbl);
                btnOk.Click += (s, e) =>
                {
                    if (!_isPreviewSnapshotMode && !_settings.RiskAcknowledged)
                    {
                        _settings.RiskAcknowledged = true;
                        DriverEngine.SaveSettings(_settings);
                    }
                    CloseOverlaySheet();
                };
                sp.Children.Add(btnOk);
            }

            ShowOverlaySheet("risk", "启用风险", sp, 408, !requireExitIfDeclined);
        }

        // ==================== Sheet 3: 启用 / 恢复 确认 & 运行锁定 ====================
        private void OpenApplyConfirmSheet(bool isHotRepatch = false)
        {
            Fsr4ModelMode mode = _isPreviewSnapshotMode ? _snapModel : (IsCurrentGpuPatched() ? _draftModelInPatchedState : _settings.GetEffectiveModelMode());
            int pct = _knob.Percent;
            float ratio = DriverEngine.PercentToScaleRatio(pct);
            string modeShort = GetShortModelLabel(mode);
            bool crashFix = _isPreviewSnapshotMode ? _snapSafe : (IsCurrentGpuPatched() ? _draftCrashFixInPatchedState : _settings.EnableDeltaForceCrashFix);
            bool bootHeal = _isPreviewSnapshotMode ? _snapRecover : _settings.EnableBootSelfHeal;

            SmartAppControlState sac = _isPreviewSnapshotMode
                ? SmartAppControlState.NotApplicable
                : DriverEngine.GetSmartAppControlState();
            string dummyUmd;
            FsrOverrideState fsrOvr = (!_isPreviewSnapshotMode && _selectedGpu != null)
                ? DriverEngine.GetGpuFsrOverrideState(_selectedGpu, out dummyUmd)
                : FsrOverrideState.Unknown;
            bool showSacWarn = (sac == SmartAppControlState.On);
            bool showFsrOvrOption = !_isPreviewSnapshotMode &&
                _selectedGpu != null &&
                !_selectedGpu.IsLikelyIntegrated &&
                (fsrOvr == FsrOverrideState.Missing || fsrOvr == FsrOverrideState.Disabled);
            UserBlbInspectionResult blbRes = _isPreviewSnapshotMode ? null : _userBlbInspection;
            bool showBlbWarn = blbRes != null && blbRes.DisabledProfiles != null && blbRes.DisabledProfiles.Count > 0;

            string persistNote = bootHeal
                ? "所有游戏档位将统一按该比例渲染；已开启开机自动还原，下次重启电脑后将自动恢复官方原版驱动。"
                : "所有游戏档位将统一按该比例渲染；重启/关机后补丁将持续生效，直到你手动恢复或更新驱动。";

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = string.Format("{0} · 全档统一 {1}%（{2:0.00}×）。防闪退：{3}，开机自动还原：{4}。\n{5}",
                    modeShort, pct, ratio, crashFix ? "开" : "关", bootHeal ? "开" : "关", persistNote),
                FontSize = 13.5,
                LineHeight = 22,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            if (showSacWarn)
            {
                var sacCard = new Border
                {
                    Background = TitaniumPalette.WarnCardBg,
                    BorderBrush = TitaniumPalette.WarnCardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 12)
                };
                var sacSp = new StackPanel();
                sacSp.Children.Add(new TextBlock
                {
                    Text = "检测到 Windows 11「智能应用控制」已开启",
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TitaniumPalette.PopOrangeDark,
                    TextWrapping = TextWrapping.Wrap
                });
                sacSp.Children.Add(new TextBlock
                {
                    Text = "该系统策略会直接阻止游戏加载修补后的 amdxcffx64.dll（加杀软白名单无效），导致 FSR 4 升频无法激活。请先关闭：设置 → 隐私和安全性 → Windows 安全中心 → 应用和浏览器控制 → 智能应用控制设置。",
                    FontSize = 11.5,
                    LineHeight = 18,
                    Foreground = TitaniumPalette.Ink,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8)
                });
                var openSecBtn = TitaniumUiFactory.CreateMechanicalSilverButton("打开 Windows 安全中心", 168, 30, 6, 12);
                openSecBtn.HorizontalAlignment = HorizontalAlignment.Left;
                openSecBtn.Click += (s, e) =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("windowsdefender://appbrowser") { UseShellExecute = true });
                    }
                    catch
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo("ms-settings:windowsdefender") { UseShellExecute = true });
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(this, "无法自动打开 Windows 安全中心，请手动前往：设置 → 隐私和安全性 → Windows 安全中心 → 应用和浏览器控制。\n\n" + ex.Message,
                                "提示 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                };
                sacSp.Children.Add(openSecBtn);
                sacCard.Child = sacSp;
                sp.Children.Add(sacCard);
            }

            CheckBox chkFsrOvr = null;
            if (showFsrOvrOption)
            {
                var ovrCard = new Border
                {
                    Background = TitaniumPalette.CardBg,
                    BorderBrush = TitaniumPalette.CardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 14)
                };
                var ovrSp = new StackPanel();
                chkFsrOvr = new CheckBox
                {
                    Content = new TextBlock
                    {
                        Text = "同步开启驱动级 FSR 4 开关（UMD\\FsrOverride）",
                        FontSize = 12.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = TitaniumPalette.Ink,
                        TextWrapping = TextWrapping.Wrap
                    },
                    IsChecked = true,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                ovrSp.Children.Add(chkFsrOvr);
                ovrSp.Children.Add(new TextBlock
                {
                    Text = "检测到该显卡未开启驱动级 FSR 4 升级开关（常见于 AMD 最小化/仅驱动安装），勾选后将自动开启以确保游戏内生效。",
                    FontSize = 11.5,
                    LineHeight = 17,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(22, 4, 0, 0)
                });
                ovrCard.Child = ovrSp;
                sp.Children.Add(ovrCard);
            }

            Button btnApply = null;
            if (showBlbWarn)
            {
                var blbCard = new Border
                {
                    Background = TitaniumPalette.WarnCardBg,
                    BorderBrush = TitaniumPalette.WarnCardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 12)
                };
                var blbSp = new StackPanel();
                blbSp.Children.Add(new TextBlock
                {
                    Text = string.Format("检测到 Adrenalin 单游戏配置覆盖（{0} 项 FsrOverride=0）", blbRes.DisabledProfiles.Count),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TitaniumPalette.PopOrangeDark,
                    TextWrapping = TextWrapping.Wrap
                });
                blbSp.Children.Add(new TextBlock
                {
                    Text = "User.blb 中的单游戏 FsrOverride=0 会静默覆盖全局驱动开关，导致游戏内 FSR 4 未生效。建议先备份并重置 User.blb（或到 Adrenalin 中重置对应游戏配置文件）。",
                    FontSize = 11.5,
                    LineHeight = 18,
                    Foreground = TitaniumPalette.Ink,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8)
                });
                var resetBlbBtn = TitaniumUiFactory.CreateMechanicalSilverButton("备份并重置 User.blb", 154, 30, 6, 12);
                resetBlbBtn.HorizontalAlignment = HorizontalAlignment.Left;
                resetBlbBtn.Click += async (s, e) =>
                {
                    if (_isBusy) return;
                    resetBlbBtn.IsEnabled = false;
                    if (btnApply != null) btnApply.IsEnabled = false;
                    bool ok = false;
                    try
                    {
                        ok = await ResetUserBlbAsync();
                    }
                    finally
                    {
                        if (btnApply != null) btnApply.IsEnabled = true;
                        if (ok) blbCard.Visibility = Visibility.Collapsed;
                        else resetBlbBtn.IsEnabled = true;
                    }
                };
                blbSp.Children.Add(resetBlbBtn);
                blbCard.Child = blbSp;
                sp.Children.Add(blbCard);
            }

            TextBlock okLbl;
            btnApply = CreateSheetPrimaryOrangeButton(isHotRepatch ? "应用新配置" : "确认启用", 44, out okLbl);
            btnApply.Click += async (s, e) =>
            {
                if (_isBusy) return;
                btnApply.IsEnabled = false;
                bool autoEnableFsrOvr = (chkFsrOvr != null && chkFsrOvr.IsChecked == true);
                CloseOverlaySheet();
                if (!_isPreviewSnapshotMode)
                {
                    if (!_settings.RiskAcknowledged)
                    {
                        _settings.RiskAcknowledged = true;
                        DriverEngine.SaveSettings(_settings);
                    }
                    await ExecuteApplyAsync(autoEnableFsrOvr);
                }
            };
            sp.Children.Add(btnApply);

            string applyTitle = isHotRepatch ? "切换超分配置" : "应用超分设置";
            if (showSacWarn || showFsrOvrOption || showBlbWarn)
            {
                var sv = new ScrollViewer
                {
                    MaxHeight = 460,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = sp
                };
                ShowOverlaySheet("confirm", applyTitle, sv, 430);
            }
            else
            {
                ShowOverlaySheet("confirm", applyTitle, sp, 396);
            }
        }

        private void OpenRestoreConfirmSheet(bool cleanupOnly)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = cleanupOnly
                    ? "将清理残留的守护与开机自愈状态，不会改动当前官方驱动文件。"
                    : "将恢复官方原版 amdxcffx64.dll 驱动，并自动校验 SHA256 与数字签名。",
                FontSize = 13.5,
                LineHeight = 22,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            TextBlock okLbl;
            var btnRestore = CreateSheetPrimaryOrangeButton(cleanupOnly ? "确认清理" : "确认恢复", 44, out okLbl);
            btnRestore.Click += async (s, e) =>
            {
                btnRestore.IsEnabled = false;
                CloseOverlaySheet();
                if (!_isPreviewSnapshotMode)
                {
                    await ExecuteRestoreAsync();
                }
            };
            sp.Children.Add(btnRestore);

            ShowOverlaySheet("restore", cleanupOnly ? "清理保护状态" : "恢复原版驱动", sp, 396);
        }

        private void OpenLockedSheet()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "当前驱动处于补丁态，但未找到经过签名校验的原版备份文件，无法直接切换配置。请先找回备份目录或重装官方 AMD 驱动。",
                FontSize = 13.5,
                LineHeight = 22,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            TextBlock okLbl;
            var btn = CreateSheetPrimaryOrangeButton("知道了", 42, out okLbl);
            btn.Click += (s, e) => CloseOverlaySheet();
            sp.Children.Add(btn);

            ShowOverlaySheet("lock", "无法直接切换", sp, 380);
        }

        private void OpenRepairCorruptedSheet()
        {
            string dllSizeText = "未知";
            string corruptDetail = "检测到 amdxcffx64.dll 尾部截断、缺少版本资源或关键节区损坏。";
            if (_isPreviewSnapshotMode)
            {
                dllSizeText = "12.40 MB";
                corruptDetail = "驱动文件被截断：节区 .rdata 预期结束于 0x4F78800，实际文件仅 0xC66666 字节（12.4 MB）";
            }
            else if (_selectedGpu != null)
            {
                dllSizeText = string.Format("{0:0.00} MB", _selectedGpu.FileSize / (1024.0 * 1024.0));
                if (_selectedGpu.Scan != null && !string.IsNullOrWhiteSpace(_selectedGpu.Scan.Message))
                    corruptDetail = _selectedGpu.Scan.Message;
            }

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "检测到当前显卡驱动文件 amdxcffx64.dll 不完整或已损坏，这会导致 Exact / Lite / 倍率旋钮全部不可用。",
                FontSize = 13.5,
                LineHeight = 21,
                Foreground = TitaniumPalette.Ink,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var detailBox = new Border
            {
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var detailSp = new StackPanel();
            detailSp.Children.Add(new TextBlock
            {
                Text = string.Format("当前大小：{0}\n异常详情：{1}", dllSizeText, corruptDetail),
                FontSize = 12,
                LineHeight = 19,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap
            });
            if (_hasRepairableBackup && !string.IsNullOrWhiteSpace(_repairableBackupPath))
            {
                string bName = System.IO.Path.GetFileName(_repairableBackupPath);
                string bSrc = _repairableBackupPath.StartsWith(@"C:\AMD", StringComparison.OrdinalIgnoreCase)
                    ? "C:\\AMD 官方安装缓存"
                    : "本地 WHQL 签名原版备份";
                detailSp.Children.Add(new TextBlock
                {
                    Text = string.Format("已自动匹配到可用原版：{0}（{1}）", bName, bSrc),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TitaniumPalette.PopOrangeDark,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 0)
                });
            }
            detailBox.Child = detailSp;
            sp.Children.Add(detailBox);

            if (_hasRepairableBackup)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = "点击下方按钮将先写入临时文件并核验 SHA256，校验通过后再安全替换回官方原版，并自动清理已损坏的旧备份。",
                    FontSize = 12,
                    LineHeight = 19,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 14)
                });
                TextBlock okLbl;
                var btnRepair = CreateSheetPrimaryOrangeButton("一键修复原版驱动", 44, out okLbl);
                btnRepair.Click += async (s, e) =>
                {
                    btnRepair.IsEnabled = false;
                    CloseOverlaySheet();
                    if (!_isPreviewSnapshotMode) await ExecuteRepairCorruptedAsync();
                };
                sp.Children.Add(btnRepair);

                var btnManual = TitaniumUiFactory.CreateMechanicalSilverButton("手动选择其他原版备份", 0, 36, 6, 12.5);
                btnManual.HorizontalAlignment = HorizontalAlignment.Stretch;
                btnManual.Margin = new Thickness(0, 10, 0, 0);
                btnManual.Click += async (s, e) =>
                {
                    CloseOverlaySheet();
                    if (!_isPreviewSnapshotMode) await ExecuteManualRepairBackupAsync();
                };
                sp.Children.Add(btnManual);
            }
            else
            {
                sp.Children.Add(new TextBlock
                {
                    Text = "暂未在本机备份目录或 C:\\AMD 缓存中找到匹配的 WHQL 签名原版。\n建议重新运行一次 AMD 官方驱动安装包覆盖/修复安装，或手动选择一份完整原版 amdxcffx64.dll 写回。",
                    FontSize = 12.5,
                    LineHeight = 20,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 14)
                });
                TextBlock okLbl;
                var btnManual = CreateSheetPrimaryOrangeButton("手动选择原版备份修复", 44, out okLbl);
                btnManual.Click += async (s, e) =>
                {
                    btnManual.IsEnabled = false;
                    CloseOverlaySheet();
                    if (!_isPreviewSnapshotMode) await ExecuteManualRepairBackupAsync();
                };
                sp.Children.Add(btnManual);
            }

            ShowOverlaySheet("corrupted", "驱动文件损坏 · 需要修复", sp, 448);
        }

        private void OpenModelUnavailableSheet(string modelName, string reason, bool isMissingPak)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = string.Format("「{0}」当前在您的系统上暂不可用。", modelName),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var box = new Border
            {
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 14)
            };
            box.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(reason) ? "当前显卡架构或驱动文件暂不支持该功能。" : reason,
                FontSize = 12.5,
                LineHeight = 20,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(box);

            if (isMissingPak)
            {
                TextBlock dlLbl;
                var btnDl = CreateSheetPrimaryOrangeButton("立即检查并补全 cyboman_exact.pak", 42, out dlLbl);
                btnDl.Click += async (s, e) =>
                {
                    btnDl.IsEnabled = false;
                    CloseOverlaySheet();
                    if (!_isPreviewSnapshotMode) await CheckAndShowUpdateAsync(silent: false);
                };
                sp.Children.Add(btnDl);
            }
            else
            {
                TextBlock okLbl;
                var btnOk = CreateSheetPrimaryOrangeButton("知道了", 42, out okLbl);
                btnOk.Click += (s, e) => CloseOverlaySheet();
                sp.Children.Add(btnOk);
            }

            ShowOverlaySheet("unavailable", modelName + " 暂不可用", sp, 412);
        }

        private Button CreateSheetPrimaryOrangeButton(string text, double height, out TextBlock lbl)
        {
            var btn = new Button
            {
                Height = height,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Cursor = Cursors.Hand,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.SheetPrimaryText
            };
            lbl = new TextBlock
            {
                Text = text,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.SheetPrimaryText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            btn.Content = lbl;

            var tpl = new ControlTemplate(typeof(Button));
            var root = new FrameworkElementFactory(typeof(Grid));
            root.Name = "root";
            var rim = new FrameworkElementFactory(typeof(Border));
            rim.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            rim.SetValue(Border.BackgroundProperty, TitaniumPalette.SheetPrimaryRim);
            rim.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 3, 0, 0));

            var cap = new FrameworkElementFactory(typeof(Border));
            cap.Name = "cap";
            cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            cap.SetValue(Border.BackgroundProperty, TitaniumPalette.SheetPrimaryOrangeBrush());
            cap.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 2));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cap.AppendChild(cp);

            root.AppendChild(rim);
            root.AppendChild(cap);
            tpl.VisualTree = root;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, TitaniumPalette.SheetPrimaryOrangeHoverBrush(), "cap"));
            tpl.Triggers.Add(hover);

            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0, 2, 0, 0), "cap"));
            tpl.Triggers.Add(pressed);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "root"));
            tpl.Triggers.Add(disabled);

            btn.Template = tpl;
            return btn;
        }

        // ==================== Sheet 4: 硬件与工具 ====================
        private void BuildToolsSheetContent()
        {
            var host = new StackPanel();

            // GPU select row
            var gpuRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            gpuRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gpuRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            gpuRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _cmbGpu = TitaniumUiFactory.CreateLightSilverComboBox();
            _cmbGpu.SelectionChanged += async (s, e) =>
            {
                if (_suppressGpuComboEvent || _isPreviewSnapshotMode) return;
                var g = _cmbGpu.SelectedItem as AmdGpuInfo;
                if (g != null)
                {
                    _selectedGpu = g;
                    _settings.SelectedPnpDeviceId = g.PnpDeviceId;
                    DriverEngine.SaveSettings(_settings);
                    var spoofSt = await Task.Run(() => GpuSpoofEngine.InspectGpu(g));
                    bool isGPatched = g.Scan != null && g.Scan.State == PatchScanState.Patched;
                    bool isGCorrupted = g.Scan != null && g.Scan.State == PatchScanState.Corrupted;
                    bool hasBk = isGPatched && await Task.Run(() => DriverEngine.HasRecoverableBackupFor(g));
                    string repairPath = isGCorrupted ? await Task.Run(() => DriverEngine.FindRepairableBackupFor(g)) : "";
                    FsrOverrideState fsrOvr = await Task.Run(() =>
                    {
                        string umdDummy;
                        return DriverEngine.GetGpuFsrOverrideState(g, out umdDummy);
                    });
                    if (!ReferenceEquals(_selectedGpu, g)) return;
                    _spoofStatus = spoofSt;
                    _hasRecoverableBackup = hasBk;
                    _repairableBackupPath = repairPath ?? "";
                    _hasRepairableBackup = !string.IsNullOrEmpty(_repairableBackupPath);
                    _fsrOverrideState = fsrOvr;
                    UpdateFsrOverrideUi(_fsrOverrideState);
                    UpdateDashboardUi();
                    UpdateSpoofUi();
                }
            };
            _btnRefreshEnv = TitaniumUiFactory.CreateMechanicalSilverButton("刷新", 68, 34, 6, 12);
            _btnRefreshEnv.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await RefreshAllAsync(); };
            Grid.SetColumn(_btnRefreshEnv, 2);
            gpuRow.Children.Add(_cmbGpu);
            gpuRow.Children.Add(_btnRefreshEnv);
            host.Children.Add(gpuRow);

            // Maintenance rows container
            var rows = new StackPanel();

            _btnCleanCache = TitaniumUiFactory.CreateMechanicalSilverButton("立即清理", 90, 32, 6, 12);
            _btnCleanCache.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await CleanShaderCachesAsync(); };
            rows.Children.Add(CreateToolRow("AMD 着色器缓存", _btnCleanCache, null));

            _txtTdrStatus = new TextBlock { Text = _cachedTdrText, FontSize = 13, Foreground = TitaniumPalette.Ink, VerticalAlignment = VerticalAlignment.Center };
            _btnToggleTdr = TitaniumUiFactory.CreateMechanicalSilverButton(_cachedTdrExtended ? "恢复默认" : "放宽至 8s", 90, 32, 6, 12);
            _btnToggleTdr.Tag = _cachedTdrExtended;
            _btnToggleTdr.Click += (s, e) => { if (!_isPreviewSnapshotMode) ToggleTdrDelay(); };
            rows.Children.Add(CreateToolRowCustom(_txtTdrStatus, _btnToggleTdr));

            _txtWatermarkStatus = new TextBlock { Text = _cachedWatermarkText, FontSize = 13, Foreground = TitaniumPalette.Ink, VerticalAlignment = VerticalAlignment.Center };
            _btnToggleWatermark = TitaniumUiFactory.CreateMechanicalSilverButton(_cachedWatermarkEnabled ? "关闭水印" : "开启水印", 90, 32, 6, 12);
            _btnToggleWatermark.Tag = _cachedWatermarkEnabled;
            _btnToggleWatermark.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await ToggleWatermarkAsync(); };
            rows.Children.Add(CreateToolRowCustom(_txtWatermarkStatus, _btnToggleWatermark));

            var ovrLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _txtFsrOverrideStatus = new TextBlock { Text = "驱动级 FSR 4 开关：检测中", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TitaniumPalette.Ink, TextWrapping = TextWrapping.Wrap };
            ovrLeft.Children.Add(_txtFsrOverrideStatus);
            ovrLeft.Children.Add(new TextBlock
            {
                Text = "控制 UMD\\FsrOverride；AMD 最小化或仅驱动安装时需开启",
                FontSize = 11,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 8, 0)
            });
            _btnToggleFsrOverride = TitaniumUiFactory.CreateMechanicalSilverButton("开启开关", 90, 32, 6, 12);
            _btnToggleFsrOverride.VerticalAlignment = VerticalAlignment.Center;
            _btnToggleFsrOverride.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await ToggleFsrOverrideAsync(); };
            rows.Children.Add(CreateToolRowCustom(ovrLeft, _btnToggleFsrOverride));

            // Adrenalin User.blb per-game FsrOverride=0 conflict warning row (shown when detected)
            var blbGrid = new Grid();
            blbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            blbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtUserBlbWarn = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                LineHeight = 17,
                Foreground = TitaniumPalette.PopOrangeDark,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _btnResetUserBlb = TitaniumUiFactory.CreateMechanicalSilverButton("备份并重置", 90, 28, 6, 11.5);
            _btnResetUserBlb.VerticalAlignment = VerticalAlignment.Center;
            _btnResetUserBlb.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await ResetUserBlbAsync(); };
            Grid.SetColumn(_btnResetUserBlb, 1);
            blbGrid.Children.Add(_txtUserBlbWarn);
            blbGrid.Children.Add(_btnResetUserBlb);
            _userBlbWarnCard = new Border
            {
                Background = TitaniumPalette.WarnCardBg,
                BorderBrush = TitaniumPalette.WarnCardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 6, 0, 2),
                Visibility = Visibility.Collapsed,
                Child = blbGrid
            };
            rows.Children.Add(_userBlbWarnCard);
            UpdateUserBlbUi(_userBlbInspection);

            _txtWuStatus = new TextBlock { Text = _cachedWuText, FontSize = 13, Foreground = TitaniumPalette.Ink, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            _btnToggleWu = TitaniumUiFactory.CreateMechanicalSilverButton(_cachedWuBlocked ? "恢复默认" : "禁止更新", 90, 32, 6, 12);
            _btnToggleWu.Tag = _cachedWuBlocked;
            _btnToggleWu.Click += (s, e) => { if (!_isPreviewSnapshotMode) ToggleWuDriverUpdate(); };
            rows.Children.Add(CreateToolRowCustom(_txtWuStatus, _btnToggleWu));

            // RX 560 spoof row
            var spoofLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            spoofLeft.Children.Add(new TextBlock { Text = "独显型号伪装（RX 560）", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TitaniumPalette.Ink });
            _txtSpoofStatus = new TextBlock { Text = "正在读取独显原型号...", FontSize = 11.5, Foreground = TitaniumPalette.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 8, 0) };
            spoofLeft.Children.Add(_txtSpoofStatus);
            var spoofBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnSpoofApply = TitaniumUiFactory.CreateMechanicalSilverButton("改为 RX 560", 98, 32, 6, 12);
            _btnSpoofApply.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await ExecuteApplySpoofAsync(); };
            _btnSpoofRestore = TitaniumUiFactory.CreateMechanicalSilverButton("还原型号", 90, 32, 6, 12);
            _btnSpoofRestore.Visibility = Visibility.Collapsed;
            _btnSpoofRestore.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await ExecuteRestoreSpoofAsync(); };
            spoofBtns.Children.Add(_btnSpoofApply);
            spoofBtns.Children.Add(_btnSpoofRestore);
            rows.Children.Add(CreateToolRowCustom(spoofLeft, spoofBtns));

            host.Children.Add(rows);

            // Game FSR scanner
            var diagHead = new Grid { Margin = new Thickness(0, 12, 0, 4) };
            diagHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            diagHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var diagInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            diagInfo.Children.Add(new TextBlock { Text = "游戏 FSR 3.1 签名诊断", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TitaniumPalette.Ink });
            _txtDiagHint = new TextBlock { Text = _cachedDiagHint, FontSize = 11.5, Foreground = TitaniumPalette.Muted, Margin = new Thickness(0, 2, 8, 0), TextWrapping = TextWrapping.Wrap };
            diagInfo.Children.Add(_txtDiagHint);
            diagHead.Children.Add(diagInfo);

            var btnScan = TitaniumUiFactory.CreateMechanicalSilverButton("选择目录", 90, 32, 6, 12);
            btnScan.Click += async (s, e) =>
            {
                if (_isPreviewSnapshotMode) return;
                using (var dlg = new Forms.FolderBrowserDialog { Description = "选择游戏安装目录" })
                {
                    if (dlg.ShowDialog() == Forms.DialogResult.OK)
                        await RunGameScanAsync(dlg.SelectedPath);
                }
            };
            Grid.SetColumn(btnScan, 1);
            diagHead.Children.Add(btnScan);
            host.Children.Add(diagHead);

            _diagResultPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            if (_lastDiagReports != null && _lastDiagReports.Count > 0)
            {
                RenderGameScanReports(_lastDiagReports);
            }
            host.Children.Add(_diagResultPanel);

            _toolsContentHost = host;
            _toolsScrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 430,
                Content = _toolsContentHost
            };
        }

        private Border CreateToolRow(string label, UIElement right, string sub)
        {
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = TitaniumPalette.Ink });
            if (!string.IsNullOrEmpty(sub))
                left.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = TitaniumPalette.Muted });
            return CreateToolRowCustom(left, right);
        }

        private Border CreateToolRowCustom(UIElement left, UIElement right)
        {
            var bd = new Border
            {
                BorderBrush = TitaniumPalette.RowDivider,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 9, 0, 9)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(left);
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            bd.Child = g;
            return bd;
        }

        private void OpenToolsSheet()
        {
            if (_toolsScrollViewer == null) BuildToolsSheetContent();
            _toolsScrollViewer.ScrollToTop();
            ShowOverlaySheet("tools", "硬件与工具", _toolsScrollViewer, 540);
        }

        // ==================== Sheet 5: 运行日志 ====================
        private void BuildLogsSheetContent()
        {
            var g = new Grid { Height = 360 };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var frame = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = TitaniumPalette.LcdBezelBorder,
                BorderThickness = new Thickness(3),
                Background = TitaniumPalette.LcdBgBrush(),
                Margin = new Thickness(0, 0, 0, 12)
            };
            _txtLog = new TextBox
            {
                IsReadOnly = true,
                Padding = new Thickness(12, 10, 12, 10),
                FontFamily = TitaniumFonts.Mono,
                FontSize = 11.5,
                Background = Brushes.Transparent,
                Foreground = TitaniumPalette.LcdAmberDim,
                BorderThickness = new Thickness(0),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                TextWrapping = TextWrapping.Wrap,
                Text = _logBuffer.ToString()
            };
            frame.Child = _txtLog;
            Grid.SetRow(frame, 0);
            g.Children.Add(frame);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnBackups = TitaniumUiFactory.CreateMechanicalSilverButton("备份目录", 86, 32, 6, 12);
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

            var btnShortcut = TitaniumUiFactory.CreateMechanicalSilverButton("桌面快捷方式", 104, 32, 6, 12);
            btnShortcut.Margin = new Thickness(0, 0, 8, 0);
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

            var btnDiag = TitaniumUiFactory.CreateMechanicalSilverButton("复制诊断信息", 106, 32, 6, 12);
            btnDiag.Margin = new Thickness(0, 0, 8, 0);
            btnDiag.Click += async (s, e) =>
            {
                try
                {
                    string report = await Task.Run(() => DriverEngine.BuildDiagnosticReport(_gpus));
                    if (TryCopyToClipboard(report))
                    {
                        btnDiag.Content = "已复制 ✓";
                        Log("已复制完整诊断信息到剪贴板，可直接发群排查。");
                        await Task.Delay(1500);
                        btnDiag.Content = "复制诊断信息";
                    }
                    else
                    {
                        Directory.CreateDirectory(DriverEngine.LogsDir);
                        string fallbackFile = System.IO.Path.Combine(DriverEngine.LogsDir, "diagnostic_report.txt");
                        File.WriteAllText(fallbackFile, report, Encoding.UTF8);
                        Log("剪贴板被占用，已导出诊断文件：" + fallbackFile);
                        try { Process.Start("notepad.exe", fallbackFile); } catch { }
                    }
                }
                catch (Exception ex)
                {
                    Log("复制诊断信息失败：" + ex.Message);
                }
            };

            var btnUpdate = TitaniumUiFactory.CreateMechanicalSilverButton("检查更新", 86, 32, 6, 12);
            btnUpdate.ToolTip = "检查更新（需网络能连通 GitHub，否则请直接下载新版覆盖安装）";
            btnUpdate.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await CheckAndShowUpdateAsync(silent: false); };

            actions.Children.Add(btnBackups);
            actions.Children.Add(btnShortcut);
            actions.Children.Add(btnDiag);
            actions.Children.Add(btnUpdate);
            Grid.SetRow(actions, 1);
            g.Children.Add(actions);

            _logsContentHost = g;
        }

        private void OpenLogsSheet()
        {
            if (_logsContentHost == null) BuildLogsSheetContent();
            if (_txtLog != null)
            {
                _txtLog.Text = _logBuffer.ToString();
                _txtLog.ScrollToEnd();
            }
            ShowOverlaySheet("logs", "运行日志与诊断", _logsContentHost, 580);
        }

        // ==================== Sheet 7: 外观与交互 ====================
        private void OpenAppearanceSheet()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "先选主题风格，再按喜好切换强调色或叠加自定义背景壁纸（实时生效并自动保存）。",
                FontSize = 11.5,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            // Block 1: 2x2 Theme Cards
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var c0 = CreateThemePreviewCard(UiThemeKind.Default, "默认", "钛银工业 · 琥珀液晶");
            var c1 = CreateThemePreviewCard(UiThemeKind.Hermes, "Hermes Agent", "苍穹王座 · 深靛电蓝");
            var c2 = CreateThemePreviewCard(UiThemeKind.Y2K, "千禧年 Y2K", "液态玻璃 · 珠光水蓝");
            var c3 = CreateThemePreviewCard(UiThemeKind.MacGlass, "Mac 毛玻璃", "原生透明 · 霜雾磨砂");

            Grid.SetRow(c0, 0); Grid.SetColumn(c0, 0);
            Grid.SetRow(c1, 0); Grid.SetColumn(c1, 2);
            Grid.SetRow(c2, 2); Grid.SetColumn(c2, 0);
            Grid.SetRow(c3, 2); Grid.SetColumn(c3, 2);
            grid.Children.Add(c0);
            grid.Children.Add(c1);
            grid.Children.Add(c2);
            grid.Children.Add(c3);
            sp.Children.Add(grid);

            // Block 2: Preset Accent Color Swatches (no complex picker)
            var curAccent = TitaniumPalette.FindAccentOption(_currentAccentKey);
            var accentCard = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var accentSp = new StackPanel();
            var accentHead = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            accentHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            accentHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            accentHead.Children.Add(new TextBlock
            {
                Text = "强调色",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                VerticalAlignment = VerticalAlignment.Center
            });
            var accentValTxt = new TextBlock
            {
                Text = curAccent.Label,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.PopOrangeDark,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(accentValTxt, 1);
            accentHead.Children.Add(accentValTxt);
            accentSp.Children.Add(accentHead);

            var swatchRow = new WrapPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < TitaniumPalette.AccentPresets.Length; i++)
            {
                var opt = TitaniumPalette.AccentPresets[i];
                bool isSel = string.Equals(opt.Key, curAccent.Key, StringComparison.OrdinalIgnoreCase);

                var ring = new Border
                {
                    Width = 26,
                    Height = 26,
                    CornerRadius = new CornerRadius(13),
                    BorderBrush = isSel ? (Brush)TitaniumPalette.Ink : Brushes.Transparent,
                    BorderThickness = new Thickness(isSel ? 2.0 : 0.0),
                    Margin = new Thickness(0, 0, 8, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = opt.Label
                };

                Brush dotFill;
                if (opt.Key == "Auto")
                {
                    var autoGrad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                    autoGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0xF5, 0x5B, 0x19), 0.0));
                    autoGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0x00, 0x7A, 0xFF), 0.52));
                    autoGrad.GradientStops.Add(new GradientStop(Color.FromRgb(0x3B, 0x5B, 0xFF), 1.0));
                    autoGrad.Freeze();
                    dotFill = autoGrad;
                }
                else
                {
                    dotFill = TitaniumPalette.Hex(opt.HexMain);
                }

                var dot = new Border
                {
                    Width = 19,
                    Height = 19,
                    CornerRadius = new CornerRadius(9.5),
                    Background = dotFill,
                    BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)),
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (isSel)
                {
                    Color fillCheck = opt.Key == "Amber" ? Color.FromRgb(0x1A, 0x16, 0x10) : Colors.White;
                    dot.Child = new Ellipse
                    {
                        Width = 6,
                        Height = 6,
                        Fill = TitaniumPalette.Freeze(fillCheck),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                ring.Child = dot;
                var capKey = opt.Key;
                ring.MouseLeftButtonDown += (s, e) =>
                {
                    if (!string.Equals(_currentAccentKey, capKey, StringComparison.OrdinalIgnoreCase))
                    {
                        ApplyAppearanceChange(_currentTheme, capKey, !_isPreviewSnapshotMode, true);
                    }
                };
                swatchRow.Children.Add(ring);
            }
            accentSp.Children.Add(swatchRow);
            accentCard.Child = accentSp;
            sp.Children.Add(accentCard);

            // Block 3: Custom Background Wallpaper
            bool hasWp = !string.IsNullOrWhiteSpace(_settings.CustomWallpaperPath) && File.Exists(_settings.CustomWallpaperPath);
            var wpCard = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 7, 11, 7),
                Margin = new Thickness(0, 0, 0, 9)
            };
            var wpSp = new StackPanel();
            var wpTop = new Grid();
            wpTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            wpTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var wpTextSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            wpTextSp.Children.Add(new TextBlock
            {
                Text = "自定义背景壁纸",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink
            });
            wpTextSp.Children.Add(new TextBlock
            {
                Text = hasWp ? ("当前：" + System.IO.Path.GetFileName(_settings.CustomWallpaperPath)) : "未设置（使用主题默认背景）",
                FontSize = 10.5,
                Foreground = TitaniumPalette.Muted,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0)
            });
            wpTop.Children.Add(wpTextSp);

            var wpBtnRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnPickWp = TitaniumUiFactory.CreateMechanicalSilverButton("选择图片", 74, 28, 6, 11.5);
            btnPickWp.Margin = new Thickness(0, 0, 6, 0);
            btnPickWp.Click += (s, e) =>
            {
                if (_isPreviewSnapshotMode) return;
                PickCustomWallpaper();
            };
            var btnClearWp = TitaniumUiFactory.CreateMechanicalSilverButton("清除", 54, 28, 6, 11.5);
            btnClearWp.IsEnabled = hasWp;
            btnClearWp.Click += (s, e) =>
            {
                if (_isPreviewSnapshotMode) return;
                _settings.CustomWallpaperPath = "";
                DriverEngine.SaveSettings(_settings);
                Log("已清除自定义背景壁纸。");
                ApplyAppearanceChange(_currentTheme, _currentAccentKey, false, true);
            };
            wpBtnRow.Children.Add(btnPickWp);
            wpBtnRow.Children.Add(btnClearWp);
            Grid.SetColumn(wpBtnRow, 1);
            wpTop.Children.Add(wpBtnRow);
            wpSp.Children.Add(wpTop);

            // 3 opacity stops: 柔雾 (0.28) / 均衡 (0.45) / 清晰 (0.68)
            var opRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            opRow.Children.Add(new TextBlock
            {
                Text = "壁纸显色：",
                FontSize = 11,
                Foreground = TitaniumPalette.Muted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            string[] opLabels = new string[] { "柔雾", "均衡", "清晰" };
            double[] opVals = new double[] { 0.28, 0.45, 0.68 };
            for (int i = 0; i < 3; i++)
            {
                string lbl = opLabels[i];
                double val = opVals[i];
                bool isOpAct = Math.Abs(_settings.CustomWallpaperOpacity - val) < 0.08;
                var pillBtn = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Background = isOpAct ? (Brush)TitaniumPalette.PopOrange : TitaniumPalette.ChipBg,
                    BorderBrush = isOpAct ? (Brush)TitaniumPalette.SheetPrimaryRim : TitaniumPalette.CardBorder,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 2, 9, 2),
                    Margin = new Thickness(0, 0, 6, 0),
                    Cursor = hasWp ? Cursors.Hand : Cursors.Arrow,
                    Opacity = hasWp ? 1.0 : 0.55,
                    Child = new TextBlock
                    {
                        Text = lbl,
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = isOpAct ? TitaniumPalette.SheetPrimaryText : TitaniumPalette.Ink
                    }
                };
                if (hasWp)
                {
                    pillBtn.MouseLeftButtonDown += (s, e) =>
                    {
                        _settings.CustomWallpaperOpacity = val;
                        if (!_isPreviewSnapshotMode) DriverEngine.SaveSettings(_settings);
                        ApplyAppearanceChange(_currentTheme, _currentAccentKey, false, true);
                    };
                }
                opRow.Children.Add(pillBtn);
            }
            wpSp.Children.Add(opRow);
            wpCard.Child = wpSp;
            sp.Children.Add(wpCard);

            // Block 4: Knob Acoustic Toggle
            var soundRow = new Grid();
            soundRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            soundRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cbPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var cbSound = TitaniumUiFactory.CreateOrangeCheckBox(!_settings.MuteKnobSound);
            cbSound.Margin = new Thickness(0, 0, 9, 0);
            cbSound.Checked += (s, e) =>
            {
                _settings.MuteKnobSound = false;
                KnobAcousticEngine.IsMuted = false;
                if (!_isPreviewSnapshotMode) DriverEngine.SaveSettings(_settings);
            };
            cbSound.Unchecked += (s, e) =>
            {
                _settings.MuteKnobSound = true;
                KnobAcousticEngine.IsMuted = true;
                if (!_isPreviewSnapshotMode) DriverEngine.SaveSettings(_settings);
            };
            var lblSp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            lblSp.Children.Add(new TextBlock
            {
                Text = "旋钮机械刻度阻尼音效（表冠滴答声）",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink
            });
            lblSp.Children.Add(new TextBlock
            {
                Text = "拖动或拨动右侧旋钮时播放模拟表冠阻尼与定位咔哒声",
                FontSize = 10.5,
                Foreground = TitaniumPalette.Muted,
                Margin = new Thickness(0, 1, 8, 0)
            });
            cbPanel.Children.Add(cbSound);
            cbPanel.Children.Add(lblSp);
            soundRow.Children.Add(cbPanel);

            var btnTest = TitaniumUiFactory.CreateMechanicalSilverButton("试听", 64, 28, 6, 11.5);
            btnTest.VerticalAlignment = VerticalAlignment.Center;
            btnTest.Click += (s, e) => KnobAcousticEngine.PlayPreviewSequence();
            Grid.SetColumn(btnTest, 1);
            soundRow.Children.Add(btnTest);
            sp.Children.Add(soundRow);

            var sv = new ScrollViewer
            {
                MaxHeight = 490,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = sp
            };
            ShowOverlaySheet("appearance", "外观与交互", sv, 536);
        }

        private void PickCustomWallpaper()
        {
            using (var ofd = new Forms.OpenFileDialog
            {
                Title = "选择自定义背景壁纸",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
            })
            {
                if (ofd.ShowDialog() != Forms.DialogResult.OK) return;
                try
                {
                    string srcPath = ofd.FileName;
                    if (TitaniumTextures.LoadCustomWallpaper(srcPath) == null)
                    {
                        MessageBox.Show(this, "无法解码所选图片，建议使用 PNG / JPG / BMP 格式。", "壁纸格式不支持 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    string ext = (System.IO.Path.GetExtension(srcPath) ?? ".png").ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".webp" && ext != ".bmp")
                        ext = ".png";

                    Directory.CreateDirectory(DriverEngine.WallpaperDir);
                    string dstPath = System.IO.Path.Combine(DriverEngine.WallpaperDir, "user_bg" + ext);
                    File.Copy(srcPath, dstPath, true);
                    try { File.SetLastWriteTimeUtc(dstPath, DateTime.UtcNow); } catch { }

                    _settings.CustomWallpaperPath = dstPath;
                    DriverEngine.SaveSettings(_settings);
                    Log("已设置自定义背景壁纸：" + System.IO.Path.GetFileName(srcPath));
                    ApplyAppearanceChange(_currentTheme, _currentAccentKey, false, true);
                }
                catch (Exception ex)
                {
                    Log("设置背景壁纸失败：" + ex.Message);
                    MessageBox.Show(this, "无法读取或保存所选图片：\n" + ex.Message, "壁纸设置失败 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private Border CreateThemePreviewCard(UiThemeKind kind, string title, string subtitle)
        {
            bool active = (_currentTheme == kind);
            var card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = active ? (Brush)TitaniumPalette.PopOrange : TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(active ? 2.0 : 1.0),
                Background = TitaniumPalette.CardBg,
                Padding = new Thickness(8, 7, 8, 7),
                Cursor = Cursors.Hand
            };

            var sp = new StackPanel();

            var swatch = new Border
            {
                Height = 44,
                CornerRadius = new CornerRadius(6),
                ClipToBounds = true,
                BorderThickness = new Thickness(1),
                BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x40, 0x80, 0x80, 0x80)),
                Margin = new Thickness(0, 0, 0, 5)
            };
            var swGrid = new Grid();
            Color accentColor;
            Color miniLcdBg;
            Color miniLcdFg;
            if (kind == UiThemeKind.Hermes)
            {
                swatch.Background = TitaniumPalette.Grad("#0D0F29", "#040412", 0, 0, 1, 1);
                var art = TitaniumTextures.GetHermesBackdropImage();
                if (art != null)
                    swGrid.Children.Add(new Image { Source = art, Stretch = Stretch.UniformToFill, Opacity = 0.65 });
                accentColor = Color.FromRgb(0x3B, 0x5B, 0xFF);
                miniLcdBg = Color.FromArgb(0xD8, 0x0A, 0x0B, 0x22);
                miniLcdFg = Color.FromRgb(0xA5, 0xD6, 0xFF);
            }
            else if (kind == UiThemeKind.Y2K)
            {
                var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xDF, 0xF5, 0xFF), 0.0));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xBE, 0xDA, 0xFC), 0.55));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xDF, 0xD2, 0xFF), 1.0));
                bg.Freeze();
                swatch.Background = bg;
                swGrid.Children.Add(new Border
                {
                    Height = 25,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = new CornerRadius(6, 6, 40, 40),
                    Background = TitaniumPalette.Grad("#A8FFFFFF", "#00FFFFFF", 0, 0, 0, 1)
                });
                accentColor = Color.FromRgb(0x00, 0x88, 0xFF);
                miniLcdBg = Color.FromRgb(0x09, 0x1E, 0x3C);
                miniLcdFg = Color.FromRgb(0x5C, 0xF2, 0xFF);
            }
            else if (kind == UiThemeKind.MacGlass)
            {
                // Represent true DWM Acrylic transparency over soft colorful backdrop dots
                var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x58, 0xA8, 0xFF), 0.0));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xB8, 0x86, 0xFF), 0.50));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x9C, 0xA8), 1.0));
                bg.Freeze();
                swatch.Background = bg;
                swGrid.Children.Add(new Rectangle { Fill = TitaniumPalette.Freeze(Color.FromArgb(0x88, 0xFA, 0xFC, 0xFF)) });
                accentColor = Color.FromRgb(0x00, 0x7A, 0xFF);
                miniLcdBg = Color.FromArgb(0xB8, 0x18, 0x1C, 0x26);
                miniLcdFg = Color.FromRgb(0x64, 0xD2, 0xFF);
            }
            else
            {
                swatch.Background = TitaniumPalette.Grad("#EDEDEB", "#CDCECA", 0, 0, 1, 1);
                accentColor = Color.FromRgb(0xF5, 0x5B, 0x19);
                miniLcdBg = Color.FromRgb(0x18, 0x19, 0x16);
                miniLcdFg = Color.FromRgb(0xFF, 0xB8, 0x60);
            }

            swGrid.Children.Add(new Border
            {
                Width = 86,
                Height = 30,
                CornerRadius = new CornerRadius(5),
                Background = TitaniumPalette.Freeze(miniLcdBg),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = "RX 6800",
                    FontFamily = TitaniumFonts.Mono,
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = TitaniumPalette.Freeze(miniLcdFg),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            swGrid.Children.Add(new Ellipse
            {
                Width = 28,
                Height = 28,
                Fill = TitaniumPalette.Freeze(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF)),
                Stroke = TitaniumPalette.Freeze(accentColor),
                StrokeThickness = 2.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            });
            swGrid.Children.Add(new Border
            {
                Width = 4,
                Height = 9,
                CornerRadius = new CornerRadius(2),
                Background = TitaniumPalette.Freeze(accentColor),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -13, 28, 0)
            });
            swatch.Child = swGrid;
            sp.Children.Add(swatch);

            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (active)
            {
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = TitaniumPalette.PopOrange,
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Child = new TextBlock
                    {
                        Text = "当前使用",
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = TitaniumPalette.SheetPrimaryText
                    }
                };
                Grid.SetColumn(pill, 1);
                titleRow.Children.Add(pill);
            }
            sp.Children.Add(titleRow);

            sp.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 11,
                Foreground = TitaniumPalette.Muted,
                Margin = new Thickness(0, 2, 0, 0)
            });

            card.Child = sp;
            card.MouseLeftButtonDown += (s, e) =>
            {
                if (_currentTheme != kind)
                {
                    ApplyAppearanceChange(kind, _currentAccentKey, !_isPreviewSnapshotMode, true);
                }
            };
            return card;
        }

        internal void ApplyThemeForVerification(UiThemeKind kind)
        {
            ApplyThemeForVerification(kind, "Auto", null, 0.45);
        }

        internal void ApplyThemeForVerification(UiThemeKind kind, string accentKey, string customWallpaperPath, double customWallpaperOpacity)
        {
            if (customWallpaperPath != null)
            {
                _settings.CustomWallpaperPath = customWallpaperPath;
                _settings.CustomWallpaperOpacity = customWallpaperOpacity;
            }
            ApplyAppearanceChange(kind, accentKey ?? "Auto", false, false);
        }

        private void ApplyAppearanceChange(UiThemeKind kind, string accentKey, bool save, bool reopenAppearanceSheet)
        {
            int savedPct = _knob != null ? _knob.Percent : _settings.GetEffectiveScalePercent();
            string savedDevName = _lcdDeviceName != null ? _lcdDeviceName.Text : "AMD Radeon --";
            string savedDrvText = _lcdDriverText != null ? _lcdDriverText.Text : "DRV --";
            string savedStateText = _lcdStateText != null ? _lcdStateText.Text : "正在检测驱动...";
            string savedVerText = _btnVersionChip != null && _btnVersionChip.Content != null ? _btnVersionChip.Content.ToString() : ("v" + DriverEngine.AppVersion);
            bool hasUpdateHighlight = _cachedUpdate != null && _cachedUpdate.HasUpdate;

            _currentTheme = kind;
            _currentAccentKey = TitaniumPalette.FindAccentOption(accentKey).Key;
            TitaniumPalette.ApplyTheme(kind, _currentAccentKey);
            ApplyWindowSurfaceAndTextMode();
            ApplyNativeWindowBackdrop();

            if (save)
            {
                _settings.UiTheme = kind.ToString();
                _settings.AccentColorKey = _currentAccentKey;
                DriverEngine.SaveSettings(_settings);
                Log(string.Format("已切换外观：{0}（强调色：{1}）",
                    TitaniumPalette.GetThemeDisplayName(kind),
                    TitaniumPalette.FindAccentOption(_currentAccentKey).Label));
            }

            Foreground = TitaniumPalette.Ink;
            _activeOverlayKind = "";
            BuildUi();

            if (_knob != null) _knob.SetPercent(savedPct, false, false);
            UpdateLcdResolutionReadout(savedPct);

            if (_lcdDeviceName != null) _lcdDeviceName.Text = savedDevName;
            if (_lcdDriverText != null) _lcdDriverText.Text = savedDrvText;
            if (_lcdStateText != null) _lcdStateText.Text = savedStateText;
            if (_btnVersionChip != null)
            {
                _btnVersionChip.Content = savedVerText;
                if (hasUpdateHighlight) _btnVersionChip.Foreground = TitaniumPalette.PopOrangeDark;
            }

            if (_cmbGpu != null && _gpus != null && _gpus.Count > 0)
            {
                _suppressGpuComboEvent = true;
                try
                {
                    _cmbGpu.ItemsSource = null;
                    _cmbGpu.ItemsSource = _gpus;
                    if (_selectedGpu != null) _cmbGpu.SelectedItem = _selectedGpu;
                }
                finally { _suppressGpuComboEvent = false; }
            }

            UpdateFsrOverrideUi(_fsrOverrideState);
            UpdateUserBlbUi(_userBlbInspection);
            UpdateDashboardUi();
            UpdateSpoofUi();
            if (_isBusy)
            {
                if (_btnPower != null) _btnPower.IsEnabled = false;
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = false;
                if (_btnToggleWatermark != null) _btnToggleWatermark.IsEnabled = false;
                if (_btnToggleFsrOverride != null) _btnToggleFsrOverride.IsEnabled = false;
                if (_btnResetUserBlb != null) _btnResetUserBlb.IsEnabled = false;
                if (_btnSpoofApply != null) _btnSpoofApply.IsEnabled = false;
                if (_btnSpoofRestore != null) _btnSpoofRestore.IsEnabled = false;
            }
            ApplyResponsiveLayout(ActualWidth > 0 ? ActualWidth : Width);

            if (reopenAppearanceSheet)
            {
                OpenAppearanceSheet();
            }
        }

        // ==================== Sheet 8: 赞助支持 ====================
        private const string AuthorBilibiliUrl = "https://space.bilibili.com/516721684";
        private const string AuthorDouyinUrl = "https://www.douyin.com/user/MS4wLjABAAAAG1rOjFCUH9yeFOqi-tae6KP5A46-7014psZNV7uI12vyTId3JuBAJPKb180ujvax";

        private void OpenExternalUrl(string url, string label)
        {
            try
            {
                // Prefer explorer.exe so the browser opens unelevated when NovaFSR runs as administrator
                Process.Start("explorer.exe", url);
                return;
            }
            catch { }

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                var copyAsk = MessageBox.Show(this,
                    string.Format("无法自动打开{0}：\n{1}\n\n是否复制链接到剪贴板？", label, ex.Message),
                    "打开链接失败 · NovaFSR",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (copyAsk == MessageBoxResult.Yes)
                {
                    TryCopyToClipboard(url);
                }
            }
        }

        private void OpenSponsorSheet()
        {
            var sp = new StackPanel();

            var noteCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var noteSp = new StackPanel();
            noteSp.Children.Add(new TextBlock
            {
                Text = "NovaFSR 基于 GPL-3.0 协议完全免费开源（作者：时一Five）",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                TextWrapping = TextWrapping.Wrap
            });
            noteSp.Children.Add(new TextBlock
            {
                Text = "所有功能永久免费，赞助纯属自愿，用于支持后续维护与驱动适配更新。如遇问题欢迎加入交流 QQ 群：1132943188。",
                FontSize = 11.5,
                LineHeight = 18,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });
            noteCard.Child = noteSp;
            sp.Children.Add(noteCard);

            var qrGrid = new Grid();
            qrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            qrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var wechatCard = CreateSponsorQrCard(
                "微信赞助",
                "请使用微信扫一扫",
                "Velours étincelant(**生)",
                Color.FromRgb(0x07, 0xC1, 0x60),
                TitaniumTextures.GetSponsorWechatQrImage());

            var alipayCard = CreateSponsorQrCard(
                "支付宝赞助",
                "请使用支付宝扫一扫",
                "西条拓巳(**生)",
                Color.FromRgb(0x16, 0x78, 0xFF),
                TitaniumTextures.GetSponsorAlipayQrImage());

            Grid.SetColumn(wechatCard, 0);
            Grid.SetColumn(alipayCard, 2);
            qrGrid.Children.Add(wechatCard);
            qrGrid.Children.Add(alipayCard);
            sp.Children.Add(qrGrid);

            var socialRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0)
            };
            var biliBtn = TitaniumUiFactory.CreateMechanicalSilverButton("B 站主页", 122, 32, 7, 12.5);
            biliBtn.ToolTip = "打开作者 B 站主页（space.bilibili.com/516721684）";
            biliBtn.Click += (s, e) => OpenExternalUrl(AuthorBilibiliUrl, "B 站主页");

            var douyinBtn = TitaniumUiFactory.CreateMechanicalSilverButton("抖音主页", 122, 32, 7, 12.5);
            douyinBtn.ToolTip = "打开作者抖音主页";
            douyinBtn.Margin = new Thickness(12, 0, 0, 0);
            douyinBtn.Click += (s, e) => OpenExternalUrl(AuthorDouyinUrl, "抖音主页");

            socialRow.Children.Add(biliBtn);
            socialRow.Children.Add(douyinBtn);
            sp.Children.Add(socialRow);

            var footerSp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };
            var lblThanks = new TextBlock
            {
                Text = "感谢每一位支持与反馈的玩家朋友",
                FontSize = 11.5,
                Foreground = TitaniumPalette.Muted,
                VerticalAlignment = VerticalAlignment.Center
            };
            footerSp.Children.Add(lblThanks);
            sp.Children.Add(footerSp);

            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = sp
            };
            ShowOverlaySheet("sponsor", "赞助支持 · 请作者喝杯咖啡", sv, 560);
        }

        private Border CreateSponsorQrCard(string title, string subHint, string accountName, Color brandColor, BitmapSource qrImg)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 10, 11, 10)
            };
            var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };

            var headerPill = new Border
            {
                Height = 32,
                CornerRadius = new CornerRadius(8),
                Background = TitaniumPalette.Freeze(brandColor),
                Margin = new Thickness(0, 0, 0, 8),
                Child = new TextBlock
                {
                    Text = title,
                    FontFamily = TitaniumFonts.Serif,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            body.Children.Add(headerPill);

            // Fixed identical 186x186 pure-white container with 178x178 centered QR matrix for exact alignment
            var qrFrame = new Border
            {
                Width = 186,
                Height = 186,
                CornerRadius = new CornerRadius(10),
                Background = Brushes.White,
                BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x28, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Center,
                SnapsToDevicePixels = true
            };
            if (qrImg != null)
            {
                var img = new Image
                {
                    Source = qrImg,
                    Width = 178,
                    Height = 178,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    SnapsToDevicePixels = true
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                qrFrame.Child = img;
            }
            else
            {
                qrFrame.Child = new TextBlock
                {
                    Text = "收款码资源缺失",
                    FontSize = 12,
                    Foreground = Brushes.Gray,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            body.Children.Add(qrFrame);

            var accStack = new StackPanel
            {
                Height = 36,
                Margin = new Thickness(0, 7, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            accStack.Children.Add(new TextBlock
            {
                Text = accountName,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            accStack.Children.Add(new TextBlock
            {
                Text = subHint,
                FontSize = 11,
                Foreground = TitaniumPalette.Muted,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
            body.Children.Add(accStack);

            card.Child = body;
            return card;
        }

        // ==================== Sheet 6: 内置使用文档 ====================
        private void OpenDocsSheet(int initialTab)
        {
            var root = new Grid { Height = 385 };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            string[] tabTitles = new string[] { "快速上手", "模型与倍率", "水印与排障", "关于与开源" };
            Button[] tabBtns = new Button[4];
            var bodyScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(14, 12, 14, 12)
            };
            var bodyBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = TitaniumPalette.DocsPaperBg,
                BorderBrush = TitaniumPalette.DocsPaperBorder,
                BorderThickness = new Thickness(1),
                Child = bodyScroll
            };

            Action<int> selectTab = idx =>
            {
                for (int i = 0; i < 4; i++)
                {
                    bool act = (i == idx);
                    tabBtns[i].Background = act ? (Brush)TitaniumPalette.KeySelectedBg() : TitaniumPalette.KeycapBrush();
                    tabBtns[i].Foreground = act ? TitaniumPalette.KeySelectedText : TitaniumPalette.Ink;
                    tabBtns[i].BorderBrush = act ? TitaniumPalette.KeySelectedBorder : TitaniumPalette.KeyBorder;
                }
                bodyScroll.Content = BuildDocsTabContent(idx);
                bodyScroll.ScrollToTop();
            };

            var tabRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            for (int i = 0; i < 4; i++)
            {
                tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (i < 3) tabRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            }
            for (int i = 0; i < 4; i++)
            {
                int capIdx = i;
                var b = new Button
                {
                    Content = tabTitles[i],
                    Height = 32,
                    Cursor = Cursors.Hand,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    BorderBrush = TitaniumPalette.KeyBorder,
                    BorderThickness = new Thickness(1)
                };
                var tpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
                bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
                bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
                bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                bd.AppendChild(cp);
                tpl.VisualTree = bd;
                b.Template = tpl;
                b.Click += (s, e) => selectTab(capIdx);
                Grid.SetColumn(b, i * 2);
                tabRow.Children.Add(b);
                tabBtns[i] = b;
            }

            Grid.SetRow(tabRow, 0);
            Grid.SetRow(bodyBox, 1);
            root.Children.Add(tabRow);
            root.Children.Add(bodyBox);

            selectTab(Math.Max(0, Math.Min(3, initialTab)));
            ShowOverlaySheet("docs", "NovaFSR 使用文档", root, 580);
        }

        private UIElement BuildDocsTabContent(int tabIndex)
        {
            var sp = new StackPanel();
            if (tabIndex == 0)
            {
                AddDocHeading(sp, "环境要求");
                AddDocPara(sp, "需安装 AMD Adrenalin 26.10.1 及以上驱动，仅支持 AMD RX 6000 / RX 7000 / RX 9000 系列独立显卡（不支持 RX 5000 / RDNA 1，已自动屏蔽 CPU 核显防双卡错位）。支持完整 / 最小化 / 仅驱动安装（最小化或仅驱动下需开启「驱动级 FSR 4 开关」）。压缩包务必完整解压到固定文件夹后再运行，切勿在压缩包预览中直接启动。");
                AddDocHeading(sp, "三步使用流程");
                AddDocPara(sp,
                    "1. 检查主屏读数与驱动版本，建议先在顶部「工具」中禁止 Windows 自动更新驱动。\n" +
                    "2. 选择升频模型（推荐 Exact），旋转右盘设定全档位渲染比例（33%–100%，100% 等效 Native AA）。\n" +
                    "3. 点击右下角橙色电源键启用；默认关闭「开机自动还原」，重启/关机后补丁持久生效，直到手动恢复或更新驱动。");
                AddDocHeading(sp, "实用交互");
                AddDocPara(sp,
                    "• 点击琥珀屏右下「输出分辨率」可切换 2K / 1080P / 4K 内部渲染预览值。\n" +
                    "• 点击顶部「外观」可切换四套界面风格（默认钛银 / Hermes Agent / 千禧年 Y2K / Win11 原生透明 Mac 毛玻璃）、9 种强调色、自定义背景壁纸与旋钮表冠阻尼音效。\n" +
                    "• 将游戏文件夹直接拖入窗口任意位置，可自动检测其中的 FidelityFX DLL 签名。\n" +
                    "• v1.5.0 起点击右上角「×」直接退出软件，不再驻留系统托盘。");
            }
            else if (tabIndex == 1)
            {
                AddDocHeading(sp, "三档 FSR 4.1.2 模型（互斥）");
                AddDocPara(sp,
                    "• 原版：保持 AMD 官方完整版模型，兼容性最稳。\n" +
                    "• Exact（推荐）：Cyboman Exact 离线 DXIL 重写无损加速，画质与官方逐字节一致，覆盖 RX 6000 / 7000 / 9000 全系独显。Exact 不按 Adrenalin 小版本号锁定，26.10.1+ 只要驱动内 FSR 4.1.2 着色器哈希一致即可使用。\n" +
                    "• Lite：解除掌机/核显 SM 6.4 轻量模型白名单（仅对 RX 6000 / 7000 有效）。RX 9000 原生 FP8 更快更清晰，切 Lite 会变糊且无提帧。\n" +
                    "• 若某按钮变灰，直接悬停或点击即可查看具体原因与处理入口。");
                AddDocHeading(sp, "全档位渲染比例（P6 · v1.5.3）");
                AddDocPara(sp,
                    "动态改写驱动 GetUpscaleRatioFromQualityMode 全部 5 个档位分支，与 NVIDIA App 超分自定义一致：支持 33%–100% 任意整数百分比（1% 步进，外圈 preset 为 33% / 50% / 67% / 75% / 90% / 100%，100% 等效 Native AA）。补丁态下可直接切换模型、比例与防闪退开关，点击「应用新配置」免恢复热重打（基于签名原版备份安全生成临时文件后原子替换）。");
                AddDocHeading(sp, "安全写入与损坏驱动自愈（v1.5.1）");
                AddDocPara(sp,
                    "自 v1.5.1 起，补丁与恢复均改为「同目录临时文件写入 → 完整性与 SHA256 校验 → 安全替换」，避免中途异常留下残缺 DLL。若旧版本曾导致驱动截断损坏，启动后会自动通过 PE 头指纹匹配历史 WHQL 签名原版备份并引导一键修复。");
                AddDocHeading(sp, "《三角洲行动》防闪退（P3）");
                AddDocPara(sp,
                    "扩展驱动返回给游戏的上下文封装体至 0x6B200，并通过 23 字节跳板初始化安全标志，解决进图/切分辨率/全屏切换越界崩溃。可在底部「兼容与恢复」中开关。");
            }
            else if (tabIndex == 2)
            {
                AddDocHeading(sp, "超分模型水印代码（MLSR-WATERMARK）");
                AddDocPara(sp,
                    "在「工具」中开启水印并重启游戏，可直观核验生效模型：\n" +
                    "• 标准原版：FSR4 (9000 FP8) / FSR4-i8 (7000) / FSR4-i8-2 (6000)\n" +
                    "• Exact 加速：FS4C (9000) / FSR4-C8 (7000) / FSR4-C8-2 (6000)\n" +
                    "• 4.1.2 Lite：FSR4L-i8\n" +
                    "• 1.0× 质量档：实时显示 NATIVE-AA 1.00x");
                AddDocHeading(sp, "常见维护与急救");
                AddDocPara(sp,
                    "• AMD 最小化 / 仅驱动安装：需在「工具」确认「驱动级 FSR 4 开关（FsrOverride）」已开启，否则游戏内不会触发 FSR 4 升级。\n" +
                    "• 全局开关已开但单游戏仍不生效：可能是 Adrenalin 的 %LOCALAPPDATA%\\ATI\\ACE\\APL\\User.blb 中保存了该游戏的 FsrOverride=0 覆盖（软件会自动检测并提示一键备份重置），或存在旧驱动残留；建议在 Adrenalin 重置该游戏配置，或用 AMD Cleanup Utility / DDU 彻底清理后重装驱动。\n" +
                    "• Win11 弹窗「此应用的一部分已被阻止 / 无法确认谁发布了 amdxcffx64.dll」：请前往 Windows 安全中心 → 应用和浏览器控制 → 关闭「智能应用控制」（加杀软白名单无效）。\n" +
                    "• 杀软拦截开机自愈计划任务：可点击「跳过自愈并继续启用」，或将 NovaFSR.exe 加入杀软信任区（火绒/360/电脑管家等）。\n" +
                    "• 首次切 Exact 或 Lite 后建议清理一次 AMD 着色器缓存，进游戏重新预热。\n" +
                    "• 掉驱动频繁可将驱动超时 (TDR) 放宽至 8s。\n" +
                    "• 独显伪装 RX 560 后优先重启电脑生效；若尝试热重载导致黑屏，按 Win+Ctrl+Shift+B 唤醒显卡驱动。\n" +
                    "• 备份永久存放于 C:\\ProgramData\\NovaFSR\\backups\\，支持手动选择旧备份恢复。");
            }
            else
            {
                AddDocHeading(sp, "NovaFSR v" + DriverEngine.AppVersion);
                AddDocPara(sp,
                    "作者：时一Five · 开源协议：GPL-3.0\n" +
                    "仓库：https://github.com/Veloursfive/NovaFSR\n" +
                    "反馈 / 交流 QQ 群：1132943188");
                AddDocHeading(sp, "免费开源 · 严禁倒卖声明");
                AddDocPara(sp,
                    "本工具完全免费开源，从未在任何平台收费售卖或授权代售。如果您是花钱购买获得，请立即申请退款并举报无良倒卖商！");

                var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                var qqBtn = TitaniumUiFactory.CreateMechanicalSilverButton("复制 QQ 群号", 118, 34, 6, 12);
                qqBtn.Margin = new Thickness(0, 0, 10, 0);
                qqBtn.Click += async (s, e) =>
                {
                    if (TryCopyToClipboard("1132943188"))
                    {
                        qqBtn.Content = "已复制 ✓";
                        await Task.Delay(1400);
                        qqBtn.Content = "复制 QQ 群号";
                    }
                };
                var updBtn = TitaniumUiFactory.CreateMechanicalSilverButton("检查更新", 96, 34, 6, 12);
                updBtn.ToolTip = "检查更新（需网络能连通 GitHub，否则请直接下载新版覆盖安装）";
                updBtn.Click += async (s, e) => { if (!_isPreviewSnapshotMode) await CheckAndShowUpdateAsync(silent: false); };
                btnRow.Children.Add(qqBtn);
                btnRow.Children.Add(updBtn);
                sp.Children.Add(btnRow);
                sp.Children.Add(new TextBlock
                {
                    Text = "在线检查更新需要网络能连通 GitHub；如无法访问，请直接下载最新版压缩包覆盖安装。",
                    FontSize = 11.5,
                    LineHeight = 18,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0)
                });
            }
            return sp;
        }

        private static void AddDocHeading(StackPanel sp, string text)
        {
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink,
                Margin = new Thickness(0, sp.Children.Count == 0 ? 0 : 12, 0, 4)
            });
        }

        private static void AddDocPara(StackPanel sp, string text)
        {
            sp.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = TitaniumFonts.Serif,
                FontSize = 12.5,
                LineHeight = 20.5,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap
            });
        }

        // ==================== Primary Panel Interaction Handlers ====================
        private void ScheduleDebouncedSettingsSave()
        {
            if (_knobSaveDebounceTimer == null)
            {
                _knobSaveDebounceTimer = new System.Windows.Threading.DispatcherTimer();
                _knobSaveDebounceTimer.Interval = TimeSpan.FromMilliseconds(220);
                _knobSaveDebounceTimer.Tick += (s, e) =>
                {
                    _knobSaveDebounceTimer.Stop();
                    DriverEngine.SaveSettings(_settings);
                };
            }
            _knobSaveDebounceTimer.Stop();
            _knobSaveDebounceTimer.Start();
        }

        private void OnKnobPercentChanged(int pct)
        {
            UpdateLcdResolutionReadout(pct);
            if (_isPreviewSnapshotMode)
            {
                if (_snapPowered)
                {
                    bool prevDraft = _hasDraftChangesInPatchedState;
                    _draftPercentInPatchedState = pct;
                    _hasDraftChangesInPatchedState = true;
                    if (!prevDraft) UpdateDashboardUi();
                }
                return;
            }

            if (IsCurrentGpuPatched())
            {
                bool prevDraft = _hasDraftChangesInPatchedState;
                _draftPercentInPatchedState = pct;
                RecomputePatchedDraftFlag();
                if (prevDraft != _hasDraftChangesInPatchedState)
                    UpdateDashboardUi();
            }
            else
            {
                _settings.SetEffectiveScalePercent(pct);
                ScheduleDebouncedSettingsSave();
            }
        }

        private void OnKnobUnavailableAttempted()
        {
            if (!_isPreviewSnapshotMode && _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Corrupted)
            {
                OpenRepairCorruptedSheet();
                return;
            }
            if (_isPreviewSnapshotMode && _snapCorrupted)
            {
                OpenRepairCorruptedSheet();
                return;
            }
            OpenModelUnavailableSheet("全档位渲染比例", _knobUnavailableReason, false);
        }

        private void OnModelButtonClicked(Fsr4ModelMode mode)
        {
            if (!_isPreviewSnapshotMode && _selectedGpu == null)
            {
                OpenModelUnavailableSheet(GetShortModelLabel(mode),
                    string.IsNullOrWhiteSpace(_exactUnavailableReason) ? "未检测到可用的 AMD 独立显卡。" : _exactUnavailableReason,
                    false);
                return;
            }
            if (!_isPreviewSnapshotMode && _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Corrupted)
            {
                OpenRepairCorruptedSheet();
                return;
            }
            if (_isPreviewSnapshotMode && _snapCorrupted)
            {
                OpenRepairCorruptedSheet();
                return;
            }
            if (!_isPreviewSnapshotMode && IsCurrentGpuPatched() && !_hasRecoverableBackup)
            {
                OpenLockedSheet();
                return;
            }

            if (mode == Fsr4ModelMode.CybomanExact && !_exactAvailable)
            {
                OpenModelUnavailableSheet("Exact", _exactUnavailableReason, _exactMissingPak);
                return;
            }
            if (mode == Fsr4ModelMode.Lite && !_liteAvailable)
            {
                OpenModelUnavailableSheet("Lite", _liteUnavailableReason, false);
                return;
            }

            if (_isPreviewSnapshotMode)
            {
                _snapModel = mode;
                if (_snapPowered)
                {
                    _draftModelInPatchedState = mode;
                    _hasDraftChangesInPatchedState = true;
                }
                UpdateModelButtonsVisual(mode);
                UpdateDashboardUi();
                return;
            }

            if (mode == Fsr4ModelMode.Lite && DriverEngine.IsRdna4Rx9000Gpu(_selectedGpu))
                Log("提醒：检测到 RX 9000 (RDNA 4) 显卡。原生 FP8 已是最优解，切 Lite 无提帧且画面变糊。");

            if (IsCurrentGpuPatched())
            {
                _draftModelInPatchedState = mode;
                RecomputePatchedDraftFlag();
            }
            else
            {
                _settings.SetEffectiveModelMode(mode);
                DriverEngine.SaveSettings(_settings);
            }
            UpdateModelButtonsVisual(mode, true, _exactAvailable, _liteAvailable);
            UpdateDashboardUi();
        }

        private void OnPowerButtonClicked()
        {
            if (_isBusy) return;
            if (_isPreviewSnapshotMode)
            {
                if (_snapCorrupted) OpenRepairCorruptedSheet();
                else if (_snapPowered)
                {
                    if (_hasDraftChangesInPatchedState) OpenApplyConfirmSheet(true);
                    else OpenRestoreConfirmSheet(false);
                }
                else OpenApplyConfirmSheet(false);
                return;
            }

            if (_selectedGpu == null)
            {
                var stNull = DriverEngine.LoadState();
                bool pendingNull = stNull != null && stNull.PendingRecovery;
                bool bootNull = DriverEngine.IsBootRecoveryTaskArmed();
                if (_filteredIgpuNeedsRestore)
                    OpenRestoreConfirmSheet(false);
                else if (pendingNull || bootNull)
                    OpenRestoreConfirmSheet(true);
                else
                {
                    var _ = RefreshAllAsync();
                }
                return;
            }

            bool isCorrupted = _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Corrupted;
            bool isPatched = IsCurrentGpuPatched();
            bool isPatchable = _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.OriginalPatchable;
            var state = DriverEngine.LoadState();
            bool hasPending = state != null && state.PendingRecovery;
            bool bootArmed = DriverEngine.IsBootRecoveryTaskArmed();

            if (isCorrupted)
                OpenRepairCorruptedSheet();
            else if (isPatched)
            {
                if (_hasDraftChangesInPatchedState && _hasRecoverableBackup)
                    OpenApplyConfirmSheet(true);
                else
                    OpenRestoreConfirmSheet(false);
            }
            else if (isPatchable)
                OpenApplyConfirmSheet(false);
            else if (hasPending || bootArmed)
                OpenRestoreConfirmSheet(true);
        }

        private void SyncDraftStateFromSelectedGpu()
        {
            if (_selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Patched)
            {
                var sc = _selectedGpu.Scan;
                bool cyboActive = sc.CybomanExact != null && sc.CybomanExact.AlreadyPatched;
                bool liteActive = sc.LiteModel != null && sc.LiteModel.AlreadyPatched;
                Fsr4ModelMode activeMode = cyboActive ? Fsr4ModelMode.CybomanExact : (liteActive ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);
                int activePct = (sc.QualityNativeAa != null && sc.QualityNativeAa.AlreadyPatched)
                    ? (sc.QualityNativeAa.ActivePercent > 0 ? sc.QualityNativeAa.ActivePercent : DriverEngine.ScaleRatioToPercent(sc.QualityNativeAa.ActiveRatio > 0f ? sc.QualityNativeAa.ActiveRatio : 1.5f))
                    : DriverEngine.DefaultScalePercent;
                bool activeCrashFix = sc.CrashFix != null && sc.CrashFix.AlreadyPatched;

                _draftModelInPatchedState = activeMode;
                _draftPercentInPatchedState = activePct;
                _draftCrashFixInPatchedState = activeCrashFix;
                _hasDraftChangesInPatchedState = false;
                if (_knob != null)
                {
                    _knob.SetPercent(activePct, false, false);
                    UpdateLcdResolutionReadout(activePct);
                }
            }
            else
            {
                _hasDraftChangesInPatchedState = false;
                if (_knob != null)
                {
                    int savedPct = _settings.GetEffectiveScalePercent();
                    _knob.SetPercent(savedPct, false, false);
                    UpdateLcdResolutionReadout(savedPct);
                }
            }
        }

        private void RecomputePatchedDraftFlag()
        {
            if (!IsCurrentGpuPatched() || _selectedGpu == null || _selectedGpu.Scan == null)
            {
                _hasDraftChangesInPatchedState = false;
                return;
            }
            var sc = _selectedGpu.Scan;
            bool cyboActive = sc.CybomanExact != null && sc.CybomanExact.AlreadyPatched;
            bool liteActive = sc.LiteModel != null && sc.LiteModel.AlreadyPatched;
            Fsr4ModelMode activeMode = cyboActive ? Fsr4ModelMode.CybomanExact : (liteActive ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);
            int activePct = (sc.QualityNativeAa != null && sc.QualityNativeAa.AlreadyPatched)
                ? (sc.QualityNativeAa.ActivePercent > 0 ? sc.QualityNativeAa.ActivePercent : DriverEngine.ScaleRatioToPercent(sc.QualityNativeAa.ActiveRatio > 0f ? sc.QualityNativeAa.ActiveRatio : 1.5f))
                : DriverEngine.DefaultScalePercent;
            bool activeCrashFix = sc.CrashFix != null && sc.CrashFix.AlreadyPatched;

            _hasDraftChangesInPatchedState =
                (_draftModelInPatchedState != activeMode) ||
                (_draftPercentInPatchedState != activePct) ||
                (_draftCrashFixInPatchedState != activeCrashFix);
        }

        private async Task CycleNextGpuAsync()
        {
            if (_gpus == null || _gpus.Count <= 1 || _isPreviewSnapshotMode) return;
            int idx = _gpus.IndexOf(_selectedGpu);
            int next = (idx + 1) % _gpus.Count;
            _selectedGpu = _gpus[next];
            _settings.SelectedPnpDeviceId = _selectedGpu.PnpDeviceId;
            DriverEngine.SaveSettings(_settings);
            if (_cmbGpu != null)
            {
                _suppressGpuComboEvent = true;
                try { _cmbGpu.SelectedItem = _selectedGpu; } finally { _suppressGpuComboEvent = false; }
            }
            var cur = _selectedGpu;
            var spoofSt = await Task.Run(() => GpuSpoofEngine.InspectGpu(cur));
            bool isGPatched = cur.Scan != null && cur.Scan.State == PatchScanState.Patched;
            bool isGCorrupted = cur.Scan != null && cur.Scan.State == PatchScanState.Corrupted;
            bool hasBk = isGPatched && await Task.Run(() => DriverEngine.HasRecoverableBackupFor(cur));
            string repairPath = isGCorrupted ? await Task.Run(() => DriverEngine.FindRepairableBackupFor(cur)) : "";
            FsrOverrideState fsrOvr = await Task.Run(() =>
            {
                string umdDummy;
                return DriverEngine.GetGpuFsrOverrideState(cur, out umdDummy);
            });
            if (!ReferenceEquals(_selectedGpu, cur)) return;
            _hasRecoverableBackup = hasBk;
            _repairableBackupPath = repairPath ?? "";
            _hasRepairableBackup = !string.IsNullOrEmpty(_repairableBackupPath);
            _spoofStatus = spoofSt;
            _fsrOverrideState = fsrOvr;
            SyncDraftStateFromSelectedGpu();
            UpdateFsrOverrideUi(_fsrOverrideState);
            UpdateDashboardUi();
            UpdateSpoofUi();
        }

        private void CycleOutputResolutionPreset()
        {
            _outPresetIdx = (_outPresetIdx + 1) % OutputPresets.Length;
            _outWidth = OutputPresets[_outPresetIdx][0];
            _outHeight = OutputPresets[_outPresetIdx][1];
            UpdateLcdResolutionReadout(_knob.Percent);
        }

        private void UpdateLcdResolutionReadout(int percent)
        {
            double ratio = DriverEngine.PercentToScaleRatio(percent);
            int inW = (int)Math.Round(_outWidth / ratio);
            int inH = (int)Math.Round(_outHeight / ratio);
            if (_lcdInternalRes != null) _lcdInternalRes.Text = string.Format("{0}×{1}", inW, inH);
            if (_lcdOutputRes != null) _lcdOutputRes.Text = string.Format("{0}×{1}", _outWidth, _outHeight);
        }

        private void UpdateModelButtonsVisual(Fsr4ModelMode mode, bool defaultAvail = true, bool exactAvail = true, bool liteAvail = true)
        {
            TitaniumUiFactory.ApplyModelKeyVisual(_btnModelDefault, _ledModelDefault, _txtModelDefault, defaultAvail && mode == Fsr4ModelMode.Default, defaultAvail);
            TitaniumUiFactory.ApplyModelKeyVisual(_btnModelExact, _ledModelExact, _txtModelExact, exactAvail && mode == Fsr4ModelMode.CybomanExact, exactAvail);
            TitaniumUiFactory.ApplyModelKeyVisual(_btnModelLite, _ledModelLite, _txtModelLite, liteAvail && mode == Fsr4ModelMode.Lite, liteAvail);
        }

        private void UpdateGuardBadgeCount()
        {
            if (_txtGuardCount == null) return;
            bool safe = _isPreviewSnapshotMode ? _snapSafe : _settings.EnableDeltaForceCrashFix;
            bool rec = _isPreviewSnapshotMode ? _snapRecover : _settings.EnableBootSelfHeal;
            int cnt = (safe ? 1 : 0) + (rec ? 1 : 0);
            _txtGuardCount.Text = cnt + "/2";
        }

        private static string GetShortModelLabel(Fsr4ModelMode mode)
        {
            if (mode == Fsr4ModelMode.CybomanExact) return "Exact";
            if (mode == Fsr4ModelMode.Lite) return "Lite";
            return "原版";
        }

        private static string GetModelModeLabel(Fsr4ModelMode mode)
        {
            if (mode == Fsr4ModelMode.CybomanExact) return "Cyboman Exact 加速";
            if (mode == Fsr4ModelMode.Lite) return "FSR 4.1.2 Lite 高性能模型";
            return "标准 FSR 4.1.2 完整模型";
        }

        private static int RatioToStep(float ratio)
        {
            int s = (int)Math.Round(ratio * 10.0f);
            if (s < 10) return 10;
            if (s > 15) return 15;
            return s;
        }

        private void SetPowerLed(bool lit)
        {
            if (_powerLed == null) return;
            if (lit)
            {
                _powerLed.Background = TitaniumPalette.LedOnBg;
                _powerLed.BorderBrush = TitaniumPalette.PopOrange;
                _powerLed.BorderThickness = new Thickness(1.8);
                _powerLed.Effect = new DropShadowEffect
                {
                    Color = TitaniumPalette.LedOnGlowColor,
                    Opacity = 0.95,
                    ShadowDepth = 0,
                    BlurRadius = 11
                };
            }
            else
            {
                _powerLed.Background = TitaniumPalette.LedOffBg;
                _powerLed.BorderBrush = TitaniumPalette.LedOffBorder;
                _powerLed.BorderThickness = new Thickness(1);
                _powerLed.Effect = null;
            }
        }

        private void UpdateDashboardUi()
        {
            if (_isPreviewSnapshotMode)
            {
                if (_snapCorrupted)
                {
                    if (_txtModelDividerVer != null)
                    {
                        _txtModelDividerVer.Text = "DLL 损坏";
                        _txtModelDividerVer.Foreground = TitaniumPalette.LcdRed;
                    }
                    UpdateModelButtonsVisual(_snapModel, false, false, false);
                    UpdateGuardBadgeCount();
                    _knob.SetStateFlags(false, false, false);
                    _knob.SetPercent(DriverEngine.DefaultScalePercent, false, false);
                    UpdateLcdResolutionReadout(DriverEngine.DefaultScalePercent);
                    _lcdStateDot.Fill = TitaniumPalette.LcdRed;
                    _lcdStateText.Text = _hasRepairableBackup ? "驱动文件损坏 · 可一键修复" : "驱动文件已损坏 · 需重装驱动";
                    SetPowerLed(false);
                    _txtPowerLabel.Text = _hasRepairableBackup ? "一键修复损坏驱动" : "手动选择原版修复";
                    _btnPower.IsEnabled = true;
                    return;
                }
                if (_txtModelDividerVer != null)
                {
                    _txtModelDividerVer.Text = "FSR 4.1.2";
                    _txtModelDividerVer.Foreground = TitaniumPalette.LabelGray;
                }
                UpdateModelButtonsVisual(_snapModel, true, _exactAvailable, _liteAvailable);
                UpdateGuardBadgeCount();
                UpdateLcdResolutionReadout(_knob.Percent);
                if (_snapPowered && _hasDraftChangesInPatchedState)
                {
                    _lcdStateText.Text = "已修改配置 · 点击应用新配置";
                    _lcdStateDot.Fill = TitaniumPalette.PopOrange;
                    SetPowerLed(true);
                    _txtPowerLabel.Text = "应用新配置";
                }
                else if (_snapPowered)
                {
                    _lcdStateText.Text = string.Format("{0} · 全档 {1}% · 补丁已生效", GetShortModelLabel(_snapModel), _knob.Percent);
                    _lcdStateDot.Fill = TitaniumPalette.PopOrange;
                    SetPowerLed(true);
                    _txtPowerLabel.Text = "恢复原版驱动";
                }
                else
                {
                    _lcdStateText.Text = _lastAutoRecoveredBanner ? "上次重启已自动还原为原版" : "原版驱动 · 签名完整";
                    _lcdStateDot.Fill = TitaniumPalette.LcdAmber;
                    SetPowerLed(false);
                    _txtPowerLabel.Text = "开启FSR4";
                }
                _btnPower.IsEnabled = true;
                return;
            }

            var state = DriverEngine.LoadState();
            bool bootTaskArmed = DriverEngine.IsBootRecoveryTaskArmed();
            UpdateGuardBadgeCount();

            if (_selectedGpu == null)
            {
                if (_txtModelDividerVer != null)
                {
                    _txtModelDividerVer.Text = "FSR 4.1.2";
                    _txtModelDividerVer.Foreground = TitaniumPalette.LabelGray;
                }
                string noGpuMsg = _filteredIgpuCount > 0
                    ? "未检测到 AMD 独显（核显已自动屏蔽）"
                    : "未检测到 AMD 独立显卡";
                _exactAvailable = false;
                _exactUnavailableReason = noGpuMsg;
                _exactMissingPak = false;
                _liteAvailable = false;
                _liteUnavailableReason = noGpuMsg;
                _knobUnavailableReason = noGpuMsg;
                UpdateModelButtonsVisual(_settings.GetEffectiveModelMode(), false, false, false);
                _btnModelDefault.IsEnabled = true;
                _btnModelExact.IsEnabled = true;
                _btnModelLite.IsEnabled = true;
                _btnModelDefault.ToolTip = noGpuMsg;
                _btnModelExact.ToolTip = noGpuMsg;
                _btnModelLite.ToolTip = noGpuMsg;

                bool pendingNoGpu = state != null && state.PendingRecovery;
                _lcdDriverText.Text = "DRV --";
                _lcdSpoofTag.Visibility = Visibility.Collapsed;
                _lcdGpuCycleBtn.Visibility = Visibility.Collapsed;
                _knob.SetStateFlags(false, false, true);

                if (_filteredIgpuNeedsRestore)
                {
                    _lcdStateDot.Fill = TitaniumPalette.PopOrange;
                    _lcdStateText.Text = "检测到旧版核显补丁残留 · 可一键恢复";
                    _lcdDeviceName.Text = "点击右下角恢复原版驱动";
                    _lcdDeviceName.ToolTip = "检测到已屏蔽的 AMD 核显存在旧版本遗留补丁状态，点击主按钮可一键恢复官方原版驱动";
                    SetPowerLed(true);
                    _txtPowerLabel.Text = "恢复原版驱动";
                }
                else if (pendingNoGpu || bootTaskArmed)
                {
                    _lcdStateDot.Fill = TitaniumPalette.LcdAmber;
                    _lcdStateText.Text = noGpuMsg;
                    _lcdDeviceName.Text = "点击右下角清理保护状态";
                    _lcdDeviceName.ToolTip = noGpuMsg;
                    SetPowerLed(false);
                    _txtPowerLabel.Text = "清理保护状态";
                }
                else
                {
                    _lcdStateDot.Fill = TitaniumPalette.LcdRed;
                    _lcdStateText.Text = noGpuMsg;
                    _lcdDeviceName.Text = "点击右侧重试检测";
                    _lcdDeviceName.ToolTip = noGpuMsg;
                    SetPowerLed(false);
                    _txtPowerLabel.Text = "重新检测显卡";
                }
                _btnPower.IsEnabled = !_isBusy;
                return;
            }

            var g = _selectedGpu;
            bool isCorrupted = g.Scan != null && g.Scan.State == PatchScanState.Corrupted;
            bool isPatched = g.Scan != null && g.Scan.State == PatchScanState.Patched;
            bool isPatchable = g.Scan != null && g.Scan.State == PatchScanState.OriginalPatchable;
            bool sigValid = g.Signature != null && g.Signature.IsValid;
            bool hasPending = state != null && state.PendingRecovery;

            bool liteAvail = !isCorrupted && g.Scan != null && g.Scan.LiteModel != null && g.Scan.LiteModel.Available;
            bool liteActive = !isCorrupted && g.Scan != null && g.Scan.LiteModel != null && g.Scan.LiteModel.AlreadyPatched;
            bool cyboAvail = !isCorrupted && g.Scan != null && g.Scan.CybomanExact != null && g.Scan.CybomanExact.Available;
            bool cyboActive = !isCorrupted && g.Scan != null && g.Scan.CybomanExact != null && g.Scan.CybomanExact.AlreadyPatched;
            bool naaAvail = !isCorrupted && g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.Available;
            bool naaCustom = !isCorrupted && g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.SupportsCustomRatios;
            bool naaActive = !isCorrupted && g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.AlreadyPatched;
            float activeRatio = (g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.ActiveRatio > 0f)
                ? g.Scan.QualityNativeAa.ActiveRatio : 1.5f;
            int activePct = (g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.ActivePercent > 0)
                ? g.Scan.QualityNativeAa.ActivePercent
                : DriverEngine.ScaleRatioToPercent(activeRatio);

            Fsr4ModelMode selectedMode = _settings.GetEffectiveModelMode();
            Fsr4ModelMode activeMode = cyboActive ? Fsr4ModelMode.CybomanExact : (liteActive ? Fsr4ModelMode.Lite : Fsr4ModelMode.Default);

            // Divider status label
            if (_txtModelDividerVer != null)
            {
                if (isCorrupted)
                {
                    _txtModelDividerVer.Text = "DLL 损坏";
                    _txtModelDividerVer.Foreground = TitaniumPalette.LcdRed;
                }
                else
                {
                    _txtModelDividerVer.Text = "FSR 4.1.2";
                    _txtModelDividerVer.Foreground = TitaniumPalette.LabelGray;
                }
            }

            // Keep model buttons clickable so disabled/unavailable keys always explain why on hover & click
            _btnModelDefault.IsEnabled = true;
            _btnModelExact.IsEnabled = true;
            _btnModelLite.IsEnabled = true;

            if (isCorrupted)
            {
                string corruptMsg = (g.Scan != null && !string.IsNullOrWhiteSpace(g.Scan.Message))
                    ? g.Scan.Message
                    : "驱动文件 amdxcffx64.dll 不完整或已损坏";
                _exactAvailable = false;
                _exactMissingPak = false;
                _exactUnavailableReason = corruptMsg;
                _liteAvailable = false;
                _liteUnavailableReason = corruptMsg;
                _knobUnavailableReason = corruptMsg;
                _btnModelDefault.ToolTip = "驱动文件已损坏，点击查看修复方案";
                _btnModelExact.ToolTip = "驱动文件已损坏，点击查看修复方案";
                _btnModelLite.ToolTip = "驱动文件已损坏，点击查看修复方案";
            }
            else
            {
                _btnModelDefault.ToolTip = "AMD 官方完整版 FSR 4.1.2 原版模型（需驱动 26.10.1+）";

                bool cyboSelectable = cyboAvail || cyboActive;
                _exactAvailable = cyboSelectable;
                _exactMissingPak = (!cyboSelectable && g.Scan != null && g.Scan.CybomanExact != null && !g.Scan.CybomanExact.PakPresent);
                if (cyboSelectable)
                {
                    _exactUnavailableReason = "";
                    _btnModelExact.ToolTip = "Cyboman Exact 无损画质提帧（RX 6000 / 7000 / 9000）";
                }
                else if (_exactMissingPak)
                {
                    _exactUnavailableReason = "未检测到 cyboman_exact.pak 差量包\n（程序目录与 C:\\ProgramData\\NovaFSR 缓存均缺失）。\n\n点击下方按钮可在线补全（需网络能连通 GitHub）；若无法访问，请直接解压最新完整版压缩包覆盖安装。";
                    _btnModelExact.ToolTip = "缺少 cyboman_exact.pak（点击可在线补全或查看说明）";
                }
                else if (g.Scan != null && g.Scan.CybomanExact != null && !string.IsNullOrWhiteSpace(g.Scan.CybomanExact.StatusSummary))
                {
                    _exactUnavailableReason = g.Scan.CybomanExact.StatusSummary +
                        "\n\n注：Exact 按驱动内 FSR 4.1.2 着色器哈希匹配，不按 Adrenalin 小版本号锁定；若驱动过旧或被第三方替换，建议安装官方 26.10.1+ 原版驱动。";
                    _btnModelExact.ToolTip = g.Scan.CybomanExact.StatusSummary + "（点击查看详情）";
                }
                else
                {
                    _exactUnavailableReason = "当前显卡或驱动暂不支持 Exact。";
                    _btnModelExact.ToolTip = "当前显卡/驱动不支持 Exact（点击查看详情）";
                }

                if (!cyboSelectable && selectedMode == Fsr4ModelMode.CybomanExact && !isPatched)
                {
                    selectedMode = Fsr4ModelMode.Default;
                    _settings.SetEffectiveModelMode(selectedMode);
                }

                bool liteSelectable = liteAvail || liteActive;
                _liteAvailable = liteSelectable;
                if (!liteSelectable)
                {
                    _liteUnavailableReason = (g.Scan != null && g.Scan.LiteModel != null && !string.IsNullOrWhiteSpace(g.Scan.LiteModel.StatusSummary))
                        ? g.Scan.LiteModel.StatusSummary + "\n\n注：Lite 需使用包含 FSR4L-i8 模型的官方 AMD 26.10.1+ 驱动。"
                        : "当前驱动未包含 FSR 4.1.2 Lite 模型。";
                    _btnModelLite.ToolTip = "当前驱动未包含 FSR 4.1.2 Lite 模型（点击查看详情）";
                }
                else if (DriverEngine.IsRdna4Rx9000Gpu(g))
                {
                    _liteUnavailableReason = "";
                    _btnModelLite.ToolTip = "RX 9000 原生 FP8 更快更清晰，切 Lite 会变糊且无提帧，建议使用 Exact";
                }
                else
                {
                    _liteUnavailableReason = "";
                    _btnModelLite.ToolTip = "FSR 4.1.2 Lite 高性能模型（仅对 RX 6000 / 7000 有效，RX 9000 不推荐）";
                }

                if (!liteSelectable && selectedMode == Fsr4ModelMode.Lite && !isPatched)
                {
                    selectedMode = Fsr4ModelMode.Default;
                    _settings.SetEffectiveModelMode(selectedMode);
                }

                _knobUnavailableReason = (!naaAvail && g.Scan != null && g.Scan.QualityNativeAa != null && !string.IsNullOrWhiteSpace(g.Scan.QualityNativeAa.StatusSummary))
                    ? g.Scan.QualityNativeAa.StatusSummary
                    : "当前驱动未适配全档位渲染比例覆写。";
            }

            UpdateModelButtonsVisual(
                isPatched ? _draftModelInPatchedState : selectedMode,
                !isCorrupted,
                _exactAvailable,
                _liteAvailable);

            bool belowMin = IsAdrenalinBelowMin(g.FriendlyDriverVersion);
            _lcdDriverText.Text = string.Format("DRV {0}{1}", g.ShownDriverVersion, belowMin ? "!" : "");
            _lcdDriverText.ToolTip = belowMin
                ? "当前驱动低于 26.10.1，建议升级 AMD Adrenalin 驱动"
                : string.Format("amdxcffx64 v{0} ({1:0.00} MB)", g.FileVersion, g.FileSize / (1024.0 * 1024.0));

            _lcdDeviceName.Text = g.DisplayName;
            _lcdDeviceName.ToolTip = string.Format("{0}\namdxcffx64 v{1} · {2:0.00} MB\n{3}", g.DisplayName, g.FileVersion, g.FileSize / (1024.0 * 1024.0), g.AmdxcffxPath ?? "");
            _lcdSpoofTag.Visibility = (_spoofStatus != null && _spoofStatus.State == GpuSpoofState.SpoofedByNovaFsr)
                ? Visibility.Visible : Visibility.Collapsed;
            _lcdGpuCycleBtn.Visibility = (_gpus != null && _gpus.Count > 1) ? Visibility.Visible : Visibility.Collapsed;

            // Knob state (allow hot-adjusting in patched state whenever a verified backup exists)
            bool knobFeatureAvail = !isCorrupted && !((isPatched || isPatchable) && !naaAvail);
            bool knobLocked = isPatched && !_hasRecoverableBackup;
            _knob.SetStateFlags(knobLocked, knobFeatureAvail, naaCustom || (!isCorrupted && !isPatchable));
            _knob.ToolTip = knobFeatureAvail
                ? "拖动、滚轮或点击刻度调节全档位渲染比例（33%–100%，100% = Native AA，Shift+滚轮按预设跳转）"
                : (_knobUnavailableReason + "（点击查看详情）");

            if (isCorrupted || (!naaAvail && !isPatched))
            {
                // Avoid displaying stale saved ratio (e.g. 100%) when P6 is unavailable or DLL is corrupted
                _knob.SetPercent(DriverEngine.DefaultScalePercent, false, false);
                UpdateLcdResolutionReadout(DriverEngine.DefaultScalePercent);
            }
            else if (isPatched)
            {
                UpdateLcdResolutionReadout(_knob.Percent);
            }
            else
            {
                int savedPct = _settings.GetEffectiveScalePercent();
                if (_knob.Percent != savedPct)
                    _knob.SetPercent(savedPct, false, false);
                UpdateLcdResolutionReadout(savedPct);
            }

            if (isCorrupted)
            {
                _lcdStateDot.Fill = TitaniumPalette.LcdRed;
                _lcdStateText.Text = _hasRepairableBackup ? "驱动文件损坏 · 可一键修复" : "驱动文件已损坏 · 需重装驱动";
                SetPowerLed(false);
                _txtPowerLabel.Text = _hasRepairableBackup ? "一键修复损坏驱动" : "手动选择原版修复";
                _btnPower.IsEnabled = !_isBusy;
            }
            else if (isPatched && _hasDraftChangesInPatchedState && _hasRecoverableBackup)
            {
                _lcdStateDot.Fill = TitaniumPalette.PopOrange;
                _lcdStateText.Text = "已修改配置 · 点击应用新配置";
                SetPowerLed(true);
                _txtPowerLabel.Text = "应用新配置";
                _btnPower.IsEnabled = !_isBusy;
            }
            else if (isPatched)
            {
                bool naaAllModes = g.Scan != null && g.Scan.QualityNativeAa != null && g.Scan.QualityNativeAa.AllModesPatched;
                _lcdStateDot.Fill = TitaniumPalette.PopOrange;
                _lcdStateText.Text = naaActive
                    ? string.Format("{0} · {1} {2}% · 补丁已生效", GetShortModelLabel(activeMode), naaAllModes ? "全档" : "质量档", activePct)
                    : (GetShortModelLabel(activeMode) + " · 补丁已生效");
                SetPowerLed(true);
                _txtPowerLabel.Text = "恢复原版驱动";
                _btnPower.IsEnabled = !_isBusy;
            }
            else if (isPatchable)
            {
                _lcdStateDot.Fill = TitaniumPalette.LcdAmber;
                _lcdStateText.Text = _lastAutoRecoveredBanner
                    ? "上次重启已自动还原为原版"
                    : (sigValid ? "原版驱动 · 签名完整" : "原版驱动 · 待就绪");
                SetPowerLed(false);
                _txtPowerLabel.Text = "开启FSR4";
                _btnPower.IsEnabled = !_isBusy;
            }
            else
            {
                _lcdStateDot.Fill = TitaniumPalette.LcdRed;
                _lcdStateText.Text = "当前驱动暂未适配";
                SetPowerLed(false);
                if (hasPending || bootTaskArmed)
                {
                    _txtPowerLabel.Text = "清理保护状态";
                    _btnPower.IsEnabled = !_isBusy;
                }
                else
                {
                    _txtPowerLabel.Text = "暂不可启用";
                    _btnPower.IsEnabled = false;
                }
            }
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

        // ==================== Read-only Snapshot Hook for Visual Verification ====================
        internal void ApplyVisualVerificationSnapshot(string gpuName, string driverVer, int outputW, int outputH, Fsr4ModelMode model, int step, bool powered, bool safeFix, bool bootRecover, string overlayKind)
        {
            _isPreviewSnapshotMode = true;
            _snapPowered = powered;
            _snapModel = model;
            _snapSafe = safeFix;
            _snapRecover = bootRecover;
            _snapCorrupted = (overlayKind == "corrupted");
            _outWidth = outputW;
            _outHeight = outputH;
            _exactAvailable = (overlayKind != "unavailable" && !_snapCorrupted);
            _liteAvailable = !_snapCorrupted;
            _hasRepairableBackup = _snapCorrupted;
            _repairableBackupPath = _snapCorrupted ? @"C:\ProgramData\NovaFSR\backups\amdxcffx64.2.4.0.4541.3F5B6386D0A3AB80.orig.dll" : "";

            _lcdDeviceName.Text = gpuName;
            _lcdDriverText.Text = "DRV " + driverVer;
            _lcdSpoofTag.Visibility = Visibility.Collapsed;
            _lcdGpuCycleBtn.Visibility = Visibility.Collapsed;
            _btnModelExact.IsEnabled = true;
            _btnModelLite.IsEnabled = true;
            _btnModelDefault.IsEnabled = true;
            _knob.SetStateFlags(false, !_snapCorrupted, !_snapCorrupted);
            _knob.SetPercent(_snapCorrupted ? DriverEngine.DefaultScalePercent : DriverEngine.ClampScalePercent(step), false, false);
            _draftModelInPatchedState = model;
            _draftPercentInPatchedState = DriverEngine.ClampScalePercent(step);
            _hasDraftChangesInPatchedState = false;
            UpdateDashboardUi();

            if (_txtTdrStatus != null) _txtTdrStatus.Text = "驱动超时：2s（默认）";
            if (_txtWatermarkStatus != null) _txtWatermarkStatus.Text = "超分模型水印：已关闭";
            if (_txtWuStatus != null) _txtWuStatus.Text = "Win 驱动自动更新：已拦截";
            if (_btnToggleWu != null) _btnToggleWu.Content = "恢复默认";
            if (_txtSpoofStatus != null) _txtSpoofStatus.Text = "原版 · " + gpuName;
            if (_cmbGpu != null)
            {
                _suppressGpuComboEvent = true;
                try
                {
                    _cmbGpu.ItemsSource = new List<AmdGpuInfo>
                    {
                        new AmdGpuInfo { DisplayName = gpuName, FriendlyDriverVersion = driverVer, IsLikelyIntegrated = false, Status = "OK" }
                    };
                    _cmbGpu.SelectedIndex = 0;
                }
                finally { _suppressGpuComboEvent = false; }
            }

            if (string.IsNullOrEmpty(overlayKind)) CloseOverlaySheet();
            else if (overlayKind == "compat") OpenCompatSheet();
            else if (overlayKind == "confirm") OpenApplyConfirmSheet();
            else if (overlayKind == "risk") OpenRiskSheet(false);
            else if (overlayKind == "tools") OpenToolsSheet();
            else if (overlayKind == "logs") OpenLogsSheet();
            else if (overlayKind == "appearance") OpenAppearanceSheet();
            else if (overlayKind == "sponsor") OpenSponsorSheet();
            else if (overlayKind == "docs") OpenDocsSheet(1);
            else if (overlayKind == "corrupted") OpenRepairCorruptedSheet();
            else if (overlayKind == "unavailable") OpenModelUnavailableSheet("Exact", "未检测到 cyboman_exact.pak 差量包\n（程序目录与 C:\\ProgramData\\NovaFSR 缓存均缺失）。\n\n点击下方按钮可在线补全（需网络能连通 GitHub）；若无法访问，请直接解压最新完整版压缩包覆盖安装。", true);
            else if (overlayKind == "update_hint") OpenUpdateNetworkHintSheet("无法连接 GitHub 检查更新（操作超时）。\n在线检查与升级需要网络能连通 GitHub，否则请直接获取最新版压缩包覆盖安装。", SelfUpdater.ReleasesPageUrl);
        }

        // ==================== Lifecycle & Core Engine Integration ====================
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_isPreviewSnapshotMode) return;

            SelfUpdater.CleanupOldExecutable();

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
                OpenRiskSheet(true);
            }
            else if (_selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Corrupted && !_autoRepairPromptShown)
            {
                _autoRepairPromptShown = true;
                OpenRepairCorruptedSheet();
            }

            var _ = CheckAndShowUpdateAsync(silent: true);
        }

        private void InitSingleInstanceListener()
        {
            try
            {
                _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ActivateEventName);
                _activateWaitReg = ThreadPool.RegisterWaitForSingleObject(
                    _activateEvent,
                    (state, timedOut) => Dispatcher.BeginInvoke(new Action(BringToFront)),
                    null, -1, false);
            }
            catch { }
        }

        private bool IsCurrentGpuPatched()
        {
            return _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Patched;
        }

        private void BringToFront()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            try
            {
                if (_knobSaveDebounceTimer != null && _knobSaveDebounceTimer.IsEnabled)
                {
                    _knobSaveDebounceTimer.Stop();
                    DriverEngine.SaveSettings(_settings);
                }
                if (_activateWaitReg != null) { _activateWaitReg.Unregister(null); _activateWaitReg = null; }
                if (_activateEvent != null) { _activateEvent.Dispose(); _activateEvent = null; }
            }
            catch { }
        }

        private async Task RefreshAllAsync()
        {
            SetBusy(true);
            try
            {
                if (DriverEngine.PendingDisarmMigratedBootTask)
                {
                    DriverEngine.PendingDisarmMigratedBootTask = false;
                    bool disarmed = await Task.Run(() =>
                    {
                        if (!DriverEngine.IsBootRecoveryTaskArmed()) return false;
                        DriverEngine.DisarmBootRecoveryTask();
                        var stMig = DriverEngine.LoadState();
                        if (stMig != null && stMig.BootTaskArmed)
                        {
                            stMig.BootTaskArmed = false;
                            DriverEngine.SaveState(stMig);
                        }
                        return true;
                    });
                    if (disarmed)
                        Log("已按 v1.5.3 持久化策略自动清理旧版开机自动还原计划任务。");
                }

                var gpus = await Task.Run(() => DriverEngine.DiscoverAmdGpus());
                string driverUpdateNotice = "";
                bool driverReconciled = await Task.Run(() => DriverEngine.ReconcileDriverUpdateState(gpus, out driverUpdateNotice));
                if (driverReconciled && !string.IsNullOrEmpty(driverUpdateNotice))
                    Log(driverUpdateNotice);
                var wu = await Task.Run(() => DriverEngine.CheckDriverAutoUpdateStatus());
                int tdr = await Task.Run(() => DriverEngine.GetTdrDelaySeconds());
                bool wmEnabled = await Task.Run(() => DriverEngine.IsFsr4WatermarkEnabled());
                SmartAppControlState sacSt = await Task.Run(() => DriverEngine.GetSmartAppControlState());
                UserBlbInspectionResult blbSt = await Task.Run(() => DriverEngine.InspectAdrenalinUserBlb());

                int igpuCnt = 0;
                bool igpuNeedsRestore = false;
                if (gpus.Count == 0)
                {
                    await Task.Run(() => DriverEngine.InspectFilteredIntegratedGpus(out igpuCnt, out igpuNeedsRestore));
                }
                _filteredIgpuCount = igpuCnt;
                _filteredIgpuNeedsRestore = igpuNeedsRestore;

                _gpus = gpus;
                _sacState = sacSt;
                _userBlbInspection = blbSt;
                _suppressGpuComboEvent = true;
                try
                {
                    if (_cmbGpu != null)
                    {
                        _cmbGpu.ItemsSource = null;
                        _cmbGpu.ItemsSource = _gpus;
                    }
                    AmdGpuInfo pick = null;
                    if (!string.IsNullOrEmpty(_settings.SelectedPnpDeviceId))
                        pick = _gpus.FirstOrDefault(g => string.Equals(g.PnpDeviceId, _settings.SelectedPnpDeviceId, StringComparison.OrdinalIgnoreCase));
                    if (pick == null && _gpus.Count > 0)
                        pick = _gpus[0];
                    _selectedGpu = pick;
                    if (_cmbGpu != null && pick != null) _cmbGpu.SelectedItem = pick;
                }
                finally { _suppressGpuComboEvent = false; }

                bool isSelPatched = _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Patched;
                bool isSelCorrupted = _selectedGpu != null && _selectedGpu.Scan != null && _selectedGpu.Scan.State == PatchScanState.Corrupted;
                _hasRecoverableBackup = isSelPatched && await Task.Run(() => DriverEngine.HasRecoverableBackupFor(_selectedGpu));
                _repairableBackupPath = isSelCorrupted ? await Task.Run(() => DriverEngine.FindRepairableBackupFor(_selectedGpu)) : "";
                _hasRepairableBackup = !string.IsNullOrEmpty(_repairableBackupPath);
                var guardStateNow = DriverEngine.LoadState();
                bool showAutoRecBanner = false;
                if (_selectedGpu != null && _selectedGpu.Scan != null &&
                    _selectedGpu.Scan.State == PatchScanState.OriginalPatchable &&
                    guardStateNow != null && !string.IsNullOrEmpty(guardStateNow.LastAutoRecoveredUtc))
                {
                    bool pnpMatch = string.IsNullOrEmpty(guardStateNow.PnpDeviceId) ||
                        string.Equals(guardStateNow.PnpDeviceId, _selectedGpu.PnpDeviceId, StringComparison.OrdinalIgnoreCase);
                    DateTime recUtc;
                    bool validTimestamp = DateTime.TryParse(guardStateNow.LastAutoRecoveredUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out recUtc);
                    double ageHours = validTimestamp ? (DateTime.UtcNow - recUtc.ToUniversalTime()).TotalHours : double.MaxValue;
                    bool inWindow = validTimestamp && ageHours >= -1.0 && ageHours <= 24.0;
                    if (pnpMatch && inWindow)
                        showAutoRecBanner = true;

                    if (pnpMatch || !inWindow)
                    {
                        var stClear = guardStateNow;
                        stClear.LastAutoRecoveredUtc = "";
                        await Task.Run(() => DriverEngine.SaveState(stClear));
                    }
                }
                _lastAutoRecoveredBanner = showAutoRecBanner;
                SyncDraftStateFromSelectedGpu();
                _spoofStatus = _selectedGpu != null ? await Task.Run(() => GpuSpoofEngine.InspectGpu(_selectedGpu)) : null;
                _fsrOverrideState = _selectedGpu != null
                    ? await Task.Run(() =>
                    {
                        string umdDummy;
                        return DriverEngine.GetGpuFsrOverrideState(_selectedGpu, out umdDummy);
                    })
                    : FsrOverrideState.Unknown;

                if (_txtWuStatus != null)
                {
                    _cachedWuBlocked = wu.WuDriverUpdatesBlocked;
                    _cachedWuText = wu.WuDriverUpdatesBlocked
                        ? "Win 驱动自动更新：已拦截"
                        : "Win 驱动自动更新：未拦截";
                    _txtWuStatus.Text = _cachedWuText;
                    _btnToggleWu.Content = wu.WuDriverUpdatesBlocked ? "恢复默认" : "禁止更新";
                    _btnToggleWu.Tag = wu.WuDriverUpdatesBlocked;
                }

                if (_txtTdrStatus != null)
                {
                    bool tdrExtended = tdr >= 8;
                    _cachedTdrExtended = tdrExtended;
                    _cachedTdrSeconds = tdr;
                    _cachedTdrText = string.Format("驱动超时：{0}s", tdr);
                    _txtTdrStatus.Text = _cachedTdrText;
                    _btnToggleTdr.Content = tdrExtended ? "恢复默认" : "放宽至 8s";
                    _btnToggleTdr.Tag = tdrExtended;
                }

                UpdateWatermarkUi(wmEnabled);
                UpdateFsrOverrideUi(_fsrOverrideState);
                UpdateUserBlbUi(_userBlbInspection);
                UpdateDashboardUi();
                UpdateSpoofUi();
                if (_sacState == SmartAppControlState.On)
                    Log("警告：检测到 Windows 11「智能应用控制」已开启，将阻止游戏加载修补后的 amdxcffx64.dll，请在 Windows 安全中心关闭。");
                if (_userBlbInspection != null && _userBlbInspection.DisabledProfiles != null && _userBlbInspection.DisabledProfiles.Count > 0)
                    Log("警告：" + _userBlbInspection.Summary + "，可在「工具」页或启用确认页一键备份并重置 User.blb。");
                Log(string.Format("环境刷新完成：检测到 {0} 张 AMD 独立显卡（核显已自动屏蔽）。", _gpus.Count));
                if (_selectedGpu != null)
                {
                    var sg = _selectedGpu;
                    Log(string.Format("当前显卡：{0} | 驱动 {1} | amdxcffx64 v{2} ({3:0.00} MB) | 签名：{4}",
                        sg.DisplayName,
                        sg.ShownDriverVersion,
                        sg.FileVersion,
                        sg.FileSize / (1024.0 * 1024.0),
                        (sg.Signature != null && sg.Signature.IsValid) ? "有效" : (sg.Signature != null ? sg.Signature.StatusText : "无效")));
                    if (sg.Scan != null)
                    {
                        Log(string.Format("扫描状态：{0} | {1}", sg.Scan.State, sg.Scan.Message));
                        if (sg.Scan.State == PatchScanState.Corrupted)
                        {
                            Log(_hasRepairableBackup
                                ? ("已自动匹配到可用原版备份：" + _repairableBackupPath)
                                : "警告：未找到匹配的 WHQL 签名原版备份，请手动选择备份或重装官方 AMD 驱动。");
                        }
                        else
                        {
                            if (sg.Scan.CybomanExact != null)
                                Log("  Exact: " + sg.Scan.CybomanExact.StatusSummary);
                            if (sg.Scan.LiteModel != null)
                                Log("  Lite: " + sg.Scan.LiteModel.StatusSummary);
                            if (sg.Scan.QualityNativeAa != null)
                                Log("  P6 倍率: " + sg.Scan.QualityNativeAa.StatusSummary);
                        }
                    }
                }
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
            if (_txtSpoofStatus == null) return;
            var st = _spoofStatus;
            if (st == null)
            {
                _txtSpoofStatus.Text = "未检测到可修改的 AMD 独立显卡";
                _btnSpoofApply.Visibility = Visibility.Visible;
                _btnSpoofApply.IsEnabled = false;
                _btnSpoofRestore.Visibility = Visibility.Collapsed;
                return;
            }
            _txtSpoofStatus.Text = st.Summary;
            switch (st.State)
            {
                case GpuSpoofState.Original:
                    _btnSpoofApply.Visibility = Visibility.Visible;
                    _btnSpoofApply.IsEnabled = !_isBusy && st.CanSpoof;
                    _btnSpoofRestore.Visibility = Visibility.Collapsed;
                    break;
                case GpuSpoofState.SpoofedByNovaFsr:
                    _btnSpoofApply.Visibility = Visibility.Collapsed;
                    _btnSpoofRestore.Visibility = Visibility.Visible;
                    _btnSpoofRestore.IsEnabled = !_isBusy && st.CanRestore;
                    break;
                default:
                    _btnSpoofApply.Visibility = Visibility.Visible;
                    _btnSpoofApply.IsEnabled = false;
                    _btnSpoofRestore.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        private async Task ExecuteRepairCorruptedAsync()
        {
            if (_selectedGpu == null) return;
            SetBusy(true);
            try
            {
                var gpu = _selectedGpu;
                Log("正在通过 WHQL 签名原版备份修复损坏的 amdxcffx64.dll ...");
                var res = await Task.Run(() => DriverEngine.RepairCorruptedDriver(gpu, 3));
                if (!res.Success)
                {
                    ShowOperationError("修复失败", res);
                }
                else
                {
                    Log(res.Message.Replace("\n", " "));
                    MessageBox.Show(this, res.Message, "NovaFSR · 修复成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateDashboardUi();
            }
        }

        private async Task ExecuteManualRepairBackupAsync()
        {
            if (_selectedGpu == null) return;
            using (var ofd = new Forms.OpenFileDialog
            {
                Title = "选择官方原版 amdxcffx64.dll 或旧版备份文件",
                Filter = "AMD FSR 原版备份|amdxcffx64*.dll|所有 DLL 文件|*.dll"
            })
            {
                if (ofd.ShowDialog() != Forms.DialogResult.OK) return;
                SetBusy(true);
                try
                {
                    var gpu = _selectedGpu;
                    string chosen = ofd.FileName;
                    Log("正在通过手动选定备份修复：" + chosen);
                    var manualRes = await Task.Run(() => DriverEngine.RestoreFromManualBackupFile(gpu, chosen, 3));
                    if (!manualRes.Success)
                    {
                        ShowOperationError("手动修复失败", manualRes);
                    }
                    else
                    {
                        Log(manualRes.Message);
                        MessageBox.Show(this, manualRes.Message, "NovaFSR · 修复成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    await RefreshAllAsync();
                }
                finally
                {
                    SetBusy(false);
                    UpdateDashboardUi();
                }
            }
        }

        private async Task ExecuteApplyAsync(bool autoEnableFsrOverride = false)
        {
            if (_selectedGpu == null) return;
            SetBusy(true);
            try
            {
                bool enableBoot = _settings.EnableBootSelfHeal;
                bool enableCrashFix = IsCurrentGpuPatched() ? _draftCrashFixInPatchedState : _settings.EnableDeltaForceCrashFix;
                int scalePercent = _knob.Percent;
                float qualityRatio = DriverEngine.PercentToScaleRatio(scalePercent);
                bool enableQualityNativeAa = scalePercent >= 100;
                Fsr4ModelMode modelMode = IsCurrentGpuPatched() ? _draftModelInPatchedState : _settings.GetEffectiveModelMode();
                var gpu = _selectedGpu;

                if (_knobSaveDebounceTimer != null && _knobSaveDebounceTimer.IsEnabled)
                    _knobSaveDebounceTimer.Stop();
                _settings.SetEffectiveModelMode(modelMode);
                _settings.SetEffectiveScalePercent(scalePercent);
                _settings.EnableDeltaForceCrashFix = enableCrashFix;
                DriverEngine.SaveSettings(_settings);

                if (autoEnableFsrOverride)
                {
                    var ovrRes = await Task.Run(() => DriverEngine.SetGpuFsrOverrideEnabled(gpu, true));
                    Log(ovrRes.Message);
                    string umdDummy;
                    _fsrOverrideState = DriverEngine.GetGpuFsrOverrideState(gpu, out umdDummy);
                    UpdateFsrOverrideUi(_fsrOverrideState);
                }

                Log(string.Format("正在{0} {1} · 全档 {2}%（{3:0.00}×，防闪退={4}，开机自动还原={5}）...",
                    IsCurrentGpuPatched() ? "热切换至" : "备份原版驱动并应用",
                    GetShortModelLabel(modelMode), scalePercent, qualityRatio, enableCrashFix, enableBoot));
                var res = await Task.Run(() => DriverEngine.ApplyPatch(gpu, enableBoot, enableCrashFix, modelMode == Fsr4ModelMode.Lite, modelMode, enableQualityNativeAa, qualityRatio, scalePercent));
                if (!res.Success && res.IsBootTaskBlocked)
                {
                    Log("开机自动还原计划任务注册被拦截：" + res.Message);
                    var skipAsk = MessageBox.Show(this,
                        res.Message + "\n\n常见原因：安全软件（火绒 / 360 / 电脑管家等）拦截了创建开机计划任务。\n\n是否「跳过开机自动还原并继续启用」补丁？（跳过后重启补丁持久生效，仍完整保留原版备份，可随时手动恢复。）",
                        "开机自动还原被拦截 · NovaFSR",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (skipAsk != MessageBoxResult.Yes)
                        return;

                    _settings.EnableBootSelfHeal = false;
                    DriverEngine.SaveSettings(_settings);
                    UpdateGuardBadgeCount();
                    Log("用户选择跳过开机自动还原并继续启用补丁...");
                    res = await Task.Run(() => DriverEngine.ApplyPatch(gpu, false, enableCrashFix, modelMode == Fsr4ModelMode.Lite, modelMode, enableQualityNativeAa, qualityRatio, scalePercent));
                }

                if (!res.Success)
                {
                    ShowOperationError("启用失败", res);
                }
                else
                {
                    Log(res.Message);
                    string hint = "";
                    if (modelMode == Fsr4ModelMode.CybomanExact || modelMode == Fsr4ModelMode.Lite)
                        hint += "\n\n首次切换建议在「工具」中清理 AMD 着色器缓存后进游戏。";
                    if (res.Message != null && res.Message.Contains("全档统一"))
                        hint += string.Format("\n\n游戏内任意档位（质量 / 平衡 / 性能等）均统一按 {0}%（{1:0.00}×）渲染；可开启水印核验。", scalePercent, qualityRatio);
                    MessageBox.Show(this, res.Message + hint, "NovaFSR · 应用成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                await RefreshAllAsync();
            }
            finally
            {
                SetBusy(false);
                UpdateDashboardUi();
            }
        }

        private async Task ExecuteRestoreAsync()
        {
            SetBusy(true);
            try
            {
                var targetGpu = _selectedGpu;
                Log("正在恢复官方原版驱动与原始系统权限...");
                var res = await Task.Run(() => DriverEngine.RestoreOriginal(false, 3, targetGpu));
                if (!res.Success)
                {
                    if (_selectedGpu != null && res.Message != null && res.Message.Contains("原版备份文件"))
                    {
                        Log("错误：" + res.Message.Replace("\n", " "));
                        var pickAsk = MessageBox.Show(this,
                            res.Message + "\n\n是否手动选择一个原版 amdxcffx64.dll 备份文件进行恢复？",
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
                                    if (!manualRes.Success) ShowOperationError("手动恢复失败", manualRes);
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
                UpdateDashboardUi();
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
                string.Format("将把当前独显「{0}」修改为「{1}」。\n\n仅修改所选 AMD 独显，不影响核显或虚拟显卡。是否继续？",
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
                        var rb = MessageBox.Show(this, "即将重启电脑使显卡型号修改生效，请确认已保存工作。\n\n是否立即重启？",
                            "确认重启 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (rb == MessageBoxResult.Yes) GpuSpoofEngine.RebootComputer();
                    }
                    else if (action == "hotreload")
                    {
                        await ExecuteRestartGpuCoreAsync(gpu.PnpDeviceId);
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
                        var rb = MessageBox.Show(this, "即将重启电脑使显卡型号还原生效，请确认已保存工作。\n\n是否立即重启？",
                            "确认重启 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (rb == MessageBoxResult.Yes) GpuSpoofEngine.RebootComputer();
                    }
                    else if (action == "hotreload" && !string.IsNullOrEmpty(pnpId))
                    {
                        await ExecuteRestartGpuCoreAsync(pnpId);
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

        private async Task ExecuteRestartGpuCoreAsync(string pnpDeviceId)
        {
            Log("正在重载 AMD 独显驱动...");
            var res = await Task.Run(() => GpuSpoofEngine.RestartGpuDriver(pnpDeviceId));
            Log(res.Message);
            if (!res.Success || res.Message.Contains("重启电脑"))
            {
                var rb = MessageBox.Show(this, res.Message + "\n\n是否立即重启电脑？",
                    "显卡驱动重载提示 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (rb == MessageBoxResult.Yes) GpuSpoofEngine.RebootComputer();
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
                MessageBox.Show(this, res.Summary + "\n\n下次进游戏时请等待着色器重新编译。", "着色器缓存清理", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally { SetBusy(false); }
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
            _cachedTdrExtended = nowExt;
            _cachedTdrSeconds = tdr;
            _cachedTdrText = string.Format("驱动超时：{0}s", tdr);
            _txtTdrStatus.Text = _cachedTdrText;
            _btnToggleTdr.Content = nowExt ? "恢复默认" : "放宽至 8s";
            _btnToggleTdr.Tag = nowExt;
        }

        private void UpdateWatermarkUi(bool enabled)
        {
            _cachedWatermarkEnabled = enabled;
            _cachedWatermarkText = enabled ? "超分模型水印：已开启" : "超分模型水印：已关闭";
            if (_txtWatermarkStatus == null || _btnToggleWatermark == null) return;
            _txtWatermarkStatus.Text = _cachedWatermarkText;
            _btnToggleWatermark.Content = enabled ? "关闭水印" : "开启水印";
            _btnToggleWatermark.Tag = enabled;
        }

        private async Task ToggleWatermarkAsync()
        {
            bool currentlyEnabled = _btnToggleWatermark.Tag is bool && (bool)_btnToggleWatermark.Tag;
            SetBusy(true);
            try
            {
                var res = await Task.Run(() => DriverEngine.SetFsr4WatermarkEnabled(!currentlyEnabled));
                Log(res.Message);
                bool actual = await Task.Run(() => DriverEngine.IsFsr4WatermarkEnabled());
                UpdateWatermarkUi(actual);
                MessageBox.Show(this, res.Message, "FSR 4 超分模型水印", MessageBoxButton.OK,
                    res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            finally { SetBusy(false); }
        }

        private void UpdateFsrOverrideUi(FsrOverrideState st)
        {
            if (_txtFsrOverrideStatus == null || _btnToggleFsrOverride == null) return;
            bool gpuUsable = _selectedGpu != null && !_selectedGpu.IsLikelyIntegrated && st != FsrOverrideState.Unknown;
            if (_selectedGpu == null)
            {
                _txtFsrOverrideStatus.Text = "驱动级 FSR 4 开关：未检测到显卡";
                _btnToggleFsrOverride.Content = "不可用";
                _btnToggleFsrOverride.IsEnabled = false;
                _btnToggleFsrOverride.Tag = false;
                return;
            }
            if (_selectedGpu.IsLikelyIntegrated)
            {
                _txtFsrOverrideStatus.Text = "驱动级 FSR 4 开关：核显不适用";
                _btnToggleFsrOverride.Content = "不可用";
                _btnToggleFsrOverride.IsEnabled = false;
                _btnToggleFsrOverride.Tag = false;
                return;
            }
            if (!gpuUsable)
            {
                _txtFsrOverrideStatus.Text = "驱动级 FSR 4 开关：状态未知";
                _btnToggleFsrOverride.Content = "不可用";
                _btnToggleFsrOverride.IsEnabled = false;
                _btnToggleFsrOverride.Tag = false;
                return;
            }

            bool enabled = (st == FsrOverrideState.Enabled);
            _txtFsrOverrideStatus.Text = enabled
                ? "驱动级 FSR 4 开关：已开启"
                : "驱动级 FSR 4 开关：未开启（最小化安装可能不生效）";
            _btnToggleFsrOverride.Content = enabled ? "关闭开关" : "开启开关";
            _btnToggleFsrOverride.Tag = enabled;
            _btnToggleFsrOverride.IsEnabled = !_isBusy;
        }

        private async Task ToggleFsrOverrideAsync()
        {
            if (_selectedGpu == null || _selectedGpu.IsLikelyIntegrated) return;
            bool currentlyEnabled = _btnToggleFsrOverride.Tag is bool && (bool)_btnToggleFsrOverride.Tag;
            var gpu = _selectedGpu;
            SetBusy(true);
            try
            {
                var res = await Task.Run(() => DriverEngine.SetGpuFsrOverrideEnabled(gpu, !currentlyEnabled));
                Log(res.Message);
                FsrOverrideState actual = await Task.Run(() =>
                {
                    string umdDummy;
                    return DriverEngine.GetGpuFsrOverrideState(gpu, out umdDummy);
                });
                _fsrOverrideState = actual;
                UpdateFsrOverrideUi(actual);
                MessageBox.Show(this, res.Message, "驱动级 FSR 4 开关", MessageBoxButton.OK,
                    res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            finally { SetBusy(false); }
        }

        private void UpdateUserBlbUi(UserBlbInspectionResult blb)
        {
            if (_userBlbWarnCard == null || _txtUserBlbWarn == null || _btnResetUserBlb == null) return;
            if (blb != null && blb.DisabledProfiles != null && blb.DisabledProfiles.Count > 0)
            {
                _txtUserBlbWarn.Text = string.Format("⚠ {0}", blb.Summary);
                _userBlbWarnCard.Visibility = Visibility.Visible;
                _btnResetUserBlb.IsEnabled = !_isBusy;
            }
            else
            {
                _userBlbWarnCard.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<bool> ResetUserBlbAsync()
        {
            if (_isBusy) return false;
            SetBusy(true);
            try
            {
                var res = await Task.Run(() => DriverEngine.BackupAndResetAdrenalinUserBlb());
                Log(res.Message.Replace("\n", " "));
                _userBlbInspection = await Task.Run(() => DriverEngine.InspectAdrenalinUserBlb());
                UpdateUserBlbUi(_userBlbInspection);
                MessageBox.Show(this, res.Message, "Adrenalin 单游戏配置重置 · NovaFSR", MessageBoxButton.OK,
                    res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
                return res.Success;
            }
            finally { SetBusy(false); }
        }

        private void ToggleWuDriverUpdate()
        {
            bool blocked = _btnToggleWu.Tag is bool && (bool)_btnToggleWu.Tag;
            var res = DriverEngine.SetWuDriverUpdatesBlocked(!blocked);
            Log(res.Message);
            MessageBox.Show(this, res.Message, "驱动更新防护", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            var wu = DriverEngine.CheckDriverAutoUpdateStatus();
            _cachedWuBlocked = wu.WuDriverUpdatesBlocked;
            _cachedWuText = wu.WuDriverUpdatesBlocked ? "Win 驱动自动更新：已拦截" : "Win 驱动自动更新：未拦截";
            _txtWuStatus.Text = _cachedWuText;
            _btnToggleWu.Content = wu.WuDriverUpdatesBlocked ? "恢复默认" : "禁止更新";
            _btnToggleWu.Tag = wu.WuDriverUpdatesBlocked;
        }

        // ==================== Secondary Titanium Styled Dialogs ====================
        private Window CreateTitaniumModalWindow(string title, double width)
        {
            var dlg = new Window
            {
                Title = title,
                Owner = this,
                Width = width + 40,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Foreground = TitaniumPalette.Ink,
                FontFamily = FontFamily,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };
            TextOptions.SetTextFormattingMode(dlg, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(dlg, TextRenderingMode.Grayscale);
            dlg.KeyDown += (s, e) => { if (e.Key == Key.Escape) dlg.Close(); };
            dlg.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && !IsInteractiveHeaderControl(e.OriginalSource as DependencyObject))
                {
                    try { dlg.DragMove(); } catch { }
                }
            };
            return dlg;
        }

        private static UIElement WrapTitaniumModalChrome(UIElement inner)
        {
            var host = new Grid
            {
                Margin = new Thickness(20, 14, 20, 26)
            };
            var shadow = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = TitaniumPalette.SheetBgBrush(),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = Colors.Black, Opacity = TitaniumPalette.IsDarkTheme ? 0.55 : 0.25, BlurRadius = 22, ShadowDepth = 8, Direction = 270 }
            };
            var contentBorder = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderBrush = TitaniumPalette.SheetBorder,
                BorderThickness = new Thickness(1),
                Background = TitaniumPalette.SheetBgBrush(),
                Padding = new Thickness(24, 20, 24, 22),
                Child = inner
            };
            host.Children.Add(shadow);
            host.Children.Add(contentBorder);
            return host;
        }

        private string ShowGpuSpoofEffectModal(string title, string resultMessage, List<string> heavyProcs)
        {
            string chosen = "later";
            var dlg = CreateTitaniumModalWindow(title, 500);
            var root = new StackPanel();
            root.Children.Add(new TextBlock { Text = resultMessage, FontFamily = TitaniumFonts.Serif, FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = TitaniumPalette.Ink, TextWrapping = TextWrapping.Wrap });
            root.Children.Add(new TextBlock
            {
                Text = "推荐重启电脑生效（最稳定）。热重载可能黑屏 10~30 秒，如无反应可按 Win+Ctrl+Shift+B 唤醒。",
                FontSize = 12.5,
                LineHeight = 19,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });

            if (heavyProcs != null && heavyProcs.Count > 0)
            {
                root.Children.Add(new Border
                {
                    Background = TitaniumPalette.Freeze(Color.FromArgb(0x28, 0xF5, 0x5B, 0x19)),
                    BorderBrush = TitaniumPalette.Freeze(Color.FromArgb(0x66, 0xF5, 0x5B, 0x19)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 10, 0, 0),
                    Child = new TextBlock
                    {
                        Text = "高占用 GPU 程序：" + string.Join("、", heavyProcs.ToArray()),
                        FontSize = 12,
                        Foreground = TitaniumPalette.PopOrangeDark,
                        TextWrapping = TextWrapping.Wrap
                    }
                });
            }

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var btnHot = TitaniumUiFactory.CreateMechanicalSilverButton("热重载驱动", 104, 34, 7, 12.5);
            btnHot.Margin = new Thickness(0, 0, 8, 0);
            btnHot.Click += (s, e) => { chosen = "hotreload"; dlg.Close(); };

            var btnReboot = TitaniumUiFactory.CreateMechanicalSilverButton("立即重启", 88, 34, 7, 12.5);
            btnReboot.Margin = new Thickness(0, 0, 8, 0);
            btnReboot.Click += (s, e) => { chosen = "reboot"; dlg.Close(); };

            TextBlock lblLater;
            var btnLater = CreateSheetPrimaryOrangeButton("稍后手动重启（推荐）", 34, out lblLater);
            btnLater.Width = 154;
            btnLater.Click += (s, e) => { chosen = "later"; dlg.Close(); };

            btnRow.Children.Add(btnHot);
            btnRow.Children.Add(btnReboot);
            btnRow.Children.Add(btnLater);
            root.Children.Add(btnRow);

            dlg.Content = WrapTitaniumModalChrome(root);
            dlg.ShowDialog();
            return chosen;
        }

        private bool ShowMigrateOldVersionModal(ExistingInstallInfo olderInstall)
        {
            bool startedMigration = false;
            var dlg = CreateTitaniumModalWindow("检测到旧版本 · NovaFSR", 500);
            var root = new StackPanel();
            root.Children.Add(new TextBlock
            {
                Text = string.Format("检测到旧版本：v{0} → v{1}", olderInstall.Version, DriverEngine.AppVersion),
                FontFamily = TitaniumFonts.Serif,
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink
            });
            root.Children.Add(new TextBlock
            {
                Text = string.Format("位置：{0}\n是否用当前新版覆盖旧目录（保留备份并同步 cyboman_exact.pak）并重启？", olderInstall.ExePath),
                FontSize = 12.5,
                LineHeight = 19,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 12)
            });

            var scRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            var chkShortcut = TitaniumUiFactory.CreateOrangeCheckBox(true);
            chkShortcut.Margin = new Thickness(0, 0, 8, 0);
            scRow.Children.Add(chkShortcut);
            scRow.Children.Add(new TextBlock { Text = "覆盖后创建/更新桌面快捷方式", FontSize = 12.5, Foreground = TitaniumPalette.Ink, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(scRow);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnKeep = TitaniumUiFactory.CreateMechanicalSilverButton("仅在当前目录运行", 128, 34, 7, 12.5);
            btnKeep.Margin = new Thickness(0, 0, 8, 0);
            btnKeep.Click += (s, e) => dlg.Close();

            TextBlock lblOw;
            var btnOverwrite = CreateSheetPrimaryOrangeButton("覆盖旧版并重启（推荐）", 34, out lblOw);
            btnOverwrite.Width = 176;
            btnOverwrite.Click += (s, e) =>
            {
                var res = SelfUpdater.LaunchOverwriteExistingInstall(olderInstall.ExePath, chkShortcut.IsChecked == true);
                if (!res.Success)
                {
                    MessageBox.Show(dlg, res.Message, "覆盖升级失败 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Log(res.Message);
                startedMigration = true;
                dlg.Close();
                Application.Current.Shutdown();
            };

            btnRow.Children.Add(btnKeep);
            btnRow.Children.Add(btnOverwrite);
            root.Children.Add(btnRow);

            dlg.Content = WrapTitaniumModalChrome(root);
            dlg.ShowDialog();
            return startedMigration;
        }

        private async Task CheckAndShowUpdateAsync(bool silent)
        {
            if (!silent && _btnVersionChip != null)
            {
                _btnVersionChip.IsEnabled = false;
                _btnVersionChip.Content = "检查中...";
            }

            try
            {
                var info = await Task.Run(() => SelfUpdater.CheckForUpdates());
                if (info.Success)
                {
                    _cachedUpdate = info;
                    if (info.HasUpdate)
                    {
                        _btnVersionChip.Content = "v" + info.LatestVersion + " ↑";
                        _btnVersionChip.Foreground = TitaniumPalette.PopOrangeDark;
                        Log("发现新版本：NovaFSR v" + info.LatestVersion + "（点击顶部版本牌可一键升级）。");
                    }
                    else
                    {
                        _btnVersionChip.Content = "v" + DriverEngine.AppVersion;
                        _btnVersionChip.Foreground = TitaniumPalette.ChipText;
                    }
                }

                if (silent) return;

                if (!info.Success)
                {
                    Log("检查更新失败：" + (info.ErrorMessage ?? "").Replace("\n", " "));
                    OpenUpdateNetworkHintSheet(info.ErrorMessage, info.ReleasePageUrl);
                    return;
                }

                if (!info.HasUpdate)
                {
                    if (!DriverEngine.IsValidCybomanPakFile(DriverEngine.CybomanExactPakPath))
                    {
                        var dl = MessageBox.Show(this,
                            "当前已是最新版本（v" + DriverEngine.AppVersion + "），但缺少 cyboman_exact.pak 差量包，是否立即自动下载补全？",
                            "补全加速差量包 · NovaFSR", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (dl == MessageBoxResult.Yes)
                        {
                            _btnVersionChip.Content = "补全中...";
                            var pakRes = await Task.Run(() => SelfUpdater.DownloadMissingPak(info, pct =>
                                Dispatcher.BeginInvoke(new Action(() => _btnVersionChip.Content = "补全 " + pct + "%"))));
                            if (pakRes.Success)
                            {
                                Log(pakRes.Message);
                                await RefreshAllAsync();
                                MessageBox.Show(this, pakRes.Message, "补全成功 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                            }
                            else
                            {
                                Log("补全失败：" + pakRes.Message);
                                MessageBox.Show(this, pakRes.Message, "补全失败 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Warning);
                            }
                        }
                        return;
                    }
                    MessageBox.Show(this, "当前已是最新版本（v" + DriverEngine.AppVersion + "）。", "检查更新 · NovaFSR", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                ShowUpdateModal(info);
            }
            finally
            {
                if (!silent && _btnVersionChip != null)
                {
                    _btnVersionChip.IsEnabled = true;
                    if (_cachedUpdate == null || !_cachedUpdate.HasUpdate)
                        _btnVersionChip.Content = "v" + DriverEngine.AppVersion;
                }
            }
        }

        private void OpenUpdateNetworkHintSheet(string errorDetail, string releaseUrl)
        {
            string targetUrl = string.IsNullOrWhiteSpace(releaseUrl) ? SelfUpdater.ReleasesPageUrl : releaseUrl;
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "在线检查更新与一键升级需要当前网络能正常连通 GitHub。\n如果无法访问 GitHub，请直接获取最新完整版压缩包，解压运行新版即可自动覆盖安装（原版备份与配置完整保留）。",
                FontSize = 13,
                LineHeight = 21,
                Foreground = TitaniumPalette.Ink,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var box = new Border
            {
                Background = TitaniumPalette.CardBg,
                BorderBrush = TitaniumPalette.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 14)
            };
            string cleanDetail = string.IsNullOrWhiteSpace(errorDetail) ? "未能连接到 GitHub Releases 接口。" : errorDetail.Trim();
            int nl = cleanDetail.IndexOf('\n');
            if (nl > 0 && cleanDetail.IndexOf("在线检查与升级需要", StringComparison.Ordinal) > nl)
                cleanDetail = cleanDetail.Substring(0, nl).Trim();

            box.Child = new TextBlock
            {
                Text = cleanDetail,
                FontSize = 12,
                LineHeight = 19,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(box);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var qqBtn = TitaniumUiFactory.CreateMechanicalSilverButton("复制 QQ 群号", 112, 36, 7, 12);
            qqBtn.Margin = new Thickness(0, 0, 8, 0);
            qqBtn.ToolTip = "QQ 群：1132943188";
            qqBtn.Click += async (s, e) =>
            {
                if (TryCopyToClipboard("1132943188"))
                {
                    qqBtn.Content = "已复制 ✓";
                    await Task.Delay(1400);
                    qqBtn.Content = "复制 QQ 群号";
                }
            };

            var openBtn = TitaniumUiFactory.CreateMechanicalSilverButton("打开 GitHub 发布页", 136, 36, 7, 12);
            openBtn.Margin = new Thickness(0, 0, 8, 0);
            openBtn.Click += (s, e) => { try { Process.Start(targetUrl); } catch { } };

            TextBlock okLbl;
            var okBtn = CreateSheetPrimaryOrangeButton("知道了", 36, out okLbl);
            okBtn.Width = 92;
            okBtn.Click += (s, e) => CloseOverlaySheet();

            btnRow.Children.Add(qqBtn);
            btnRow.Children.Add(openBtn);
            btnRow.Children.Add(okBtn);
            sp.Children.Add(btnRow);

            ShowOverlaySheet("update_hint", "在线更新需连通 GitHub", sp, 456);
        }

        private void ShowUpdateModal(UpdateCheckResult info)
        {
            var dlg = CreateTitaniumModalWindow("发现新版本 · NovaFSR", 480);
            var root = new StackPanel();
            root.Children.Add(new TextBlock
            {
                Text = string.Format("NovaFSR v{0} → v{1}", DriverEngine.AppVersion, info.LatestVersion),
                FontFamily = TitaniumFonts.Serif,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitaniumPalette.Ink
            });
            root.Children.Add(new TextBlock
            {
                Text = "原地一键升级，原版驱动备份与配置完整保留。\n提示：在线升级需要网络能连通 GitHub，若下载失败请直接获取新版压缩包覆盖安装。",
                FontSize = 12.5,
                LineHeight = 19,
                Foreground = TitaniumPalette.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 12)
            });

            string notes = info.ReleaseNotes ?? "";
            if (notes.Length > 900) notes = notes.Substring(0, 900) + "...";
            root.Children.Add(new TextBox
            {
                Text = notes,
                IsReadOnly = true,
                Height = 140,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = TitaniumPalette.InputBg,
                Foreground = TitaniumPalette.Ink,
                BorderBrush = TitaniumPalette.InputBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12
            });

            var scRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var chkShortcut = TitaniumUiFactory.CreateOrangeCheckBox(true);
            chkShortcut.Margin = new Thickness(0, 0, 8, 0);
            scRow.Children.Add(chkShortcut);
            scRow.Children.Add(new TextBlock { Text = "升级后创建/更新桌面快捷方式", FontSize = 12.5, Foreground = TitaniumPalette.Ink, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(scRow);

            var txtProg = new TextBlock { Text = "", FontSize = 12, Foreground = TitaniumPalette.PopOrangeDark, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            root.Children.Add(txtProg);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var btnWeb = TitaniumUiFactory.CreateMechanicalSilverButton("发布页", 80, 34, 7, 12.5);
            btnWeb.Margin = new Thickness(0, 0, 8, 0);
            btnWeb.Click += (s, e) => { try { Process.Start(info.ReleasePageUrl); } catch { } };

            var btnCancel = TitaniumUiFactory.CreateMechanicalSilverButton("稍后", 70, 34, 7, 12.5);
            btnCancel.Margin = new Thickness(0, 0, 8, 0);
            btnCancel.Click += (s, e) => dlg.Close();

            TextBlock lblUp;
            var btnUpgrade = CreateSheetPrimaryOrangeButton("立即一键升级", 34, out lblUp);
            btnUpgrade.Width = 126;
            btnUpgrade.Click += async (s, e) =>
            {
                bool ensureSc = chkShortcut.IsChecked == true;
                chkShortcut.IsEnabled = false;
                btnUpgrade.IsEnabled = false;
                btnCancel.IsEnabled = false;
                btnWeb.IsEnabled = false;
                txtProg.Visibility = Visibility.Visible;
                txtProg.Text = "正在下载安装包 (0%)...";

                var res = await Task.Run(() => SelfUpdater.DownloadAndLaunchUpgrade(info, pct =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        txtProg.Text = pct < 100
                            ? string.Format("正在下载安装包 ({0}%)...", pct)
                            : "下载完成，正在启动原地替换...";
                    }));
                }, ensureSc));

                if (!res.Success)
                {
                    txtProg.Text = res.Message;
                    chkShortcut.IsEnabled = true;
                    btnUpgrade.IsEnabled = true;
                    btnCancel.IsEnabled = true;
                    btnWeb.IsEnabled = true;
                }
                else
                {
                    Log(res.Message);
                    dlg.Close();
                    Application.Current.Shutdown();
                }
            };

            btnRow.Children.Add(btnWeb);
            btnRow.Children.Add(btnCancel);
            btnRow.Children.Add(btnUpgrade);
            root.Children.Add(btnRow);

            dlg.Content = WrapTitaniumModalChrome(root);
            dlg.ShowDialog();
        }

        // ==================== Drag-and-Drop Game FSR Scanner ====================
        private void OnWindowDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private async void OnWindowDrop(object sender, DragEventArgs e)
        {
            if (_isPreviewSnapshotMode || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;

            string p = paths[0];
            string dir = Directory.Exists(p) ? p : System.IO.Path.GetDirectoryName(p);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                OpenToolsSheet();
                await RunGameScanAsync(dir);
            }
        }

        private async Task RunGameScanAsync(string dir)
        {
            _txtDiagHint.Text = "正在扫描：" + System.IO.Path.GetFileName(dir) + " ...";
            _diagResultPanel.Children.Clear();
            Log("扫描游戏目录：" + dir);

            var reports = await Task.Run(() => DriverEngine.ScanGameDirectoryForFsr(dir));
            _lastDiagReports = reports;
            if (reports.Count == 0)
            {
                _cachedDiagHint = "未发现独立 FidelityFX DLL。";
                _txtDiagHint.Text = _cachedDiagHint;
                Log("扫描完成：未找到 FidelityFX 组件。");
                return;
            }

            _cachedDiagHint = string.Format("共发现 {0} 个 FidelityFX 组件：", reports.Count);
            _txtDiagHint.Text = _cachedDiagHint;
            RenderGameScanReports(reports);
            Log(string.Format("扫描完成：{0} 个组件，其中 {1} 个为厂商自签名。",
                reports.Count, reports.Count(x => x.IsVendorSignedCandidate)));
        }

        private void RenderGameScanReports(List<GameFsrDllReport> reports)
        {
            if (_diagResultPanel == null || reports == null) return;
            _diagResultPanel.Children.Clear();
            foreach (var r in reports)
            {
                bool highlight = r.IsVendorSignedCandidate || r.IsNonRsa4096Risk;
                var b = new Border
                {
                    Background = highlight
                        ? TitaniumPalette.WarnCardBg
                        : TitaniumPalette.CardBg,
                    BorderBrush = highlight ? TitaniumPalette.WarnCardBorder : TitaniumPalette.CardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(9, 6, 9, 6),
                    Margin = new Thickness(0, 4, 0, 0)
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} (v{1}) · {2}", r.FileName, r.FileVersion, r.Verdict),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = highlight ? TitaniumPalette.PopOrangeDark : TitaniumPalette.Ink,
                    TextWrapping = TextWrapping.Wrap
                });
                string keyInfo = r.PublicKeyBits > 0 ? string.Format("（公钥：{0}-bit{1}）", r.PublicKeyBits, r.IsNonRsa4096Risk ? " · 非 4096 风险" : "") : "";
                sp.Children.Add(new TextBlock
                {
                    Text = "签发者：" + r.SignerName + keyInfo,
                    FontSize = 11,
                    Foreground = TitaniumPalette.Muted,
                    TextWrapping = TextWrapping.Wrap
                });
                b.Child = sp;
                _diagResultPanel.Children.Add(b);
            }
        }

        private void ShowOperationError(string title, OperationResult res)
        {
            var sb = new StringBuilder(res.Message);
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
                if (_btnPower != null) _btnPower.IsEnabled = false;
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = false;
                if (_btnToggleWatermark != null) _btnToggleWatermark.IsEnabled = false;
                if (_btnToggleFsrOverride != null) _btnToggleFsrOverride.IsEnabled = false;
                if (_btnResetUserBlb != null) _btnResetUserBlb.IsEnabled = false;
                if (_btnSpoofApply != null) _btnSpoofApply.IsEnabled = false;
                if (_btnSpoofRestore != null) _btnSpoofRestore.IsEnabled = false;
            }
            else
            {
                if (_btnCleanCache != null) _btnCleanCache.IsEnabled = true;
                if (_btnToggleWatermark != null) _btnToggleWatermark.IsEnabled = true;
                if (_selectedGpu != null || _gpus.Count == 0) UpdateDashboardUi();
                UpdateFsrOverrideUi(_fsrOverrideState);
                UpdateUserBlbUi(_userBlbInspection);
                UpdateSpoofUi();
            }
            Cursor = active ? Cursors.Wait : Cursors.Arrow;
        }

        private static bool TryCopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                Forms.Clipboard.SetDataObject(text, true, 12, 40);
                return true;
            }
            catch { }
            for (int i = 0; i < 6; i++)
            {
                try { Clipboard.SetDataObject(text, true); return true; }
                catch { Thread.Sleep(50); }
            }
            return false;
        }

        private void Log(string msg)
        {
            string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine;
            _logBuffer.Append(line);
            if (_txtLog == null) return;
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
