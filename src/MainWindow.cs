using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaPoint = System.Windows.Point;
using MediaSolidBrush = System.Windows.Media.SolidColorBrush;

namespace PowerGuard
{
    public class MainWindow : Window
    {
        private AppConfig _config;
        private WindowsPowerSettings _winSettings;
        private BatteryHardwareInfo _hwInfo;

        private bool _isLoadingUi;
        private bool _isExiting;
        private bool _trayHintShown;
        private bool _keepAwakeActive;
        private string _keepAwakeAppliedMode = string.Empty;
        private bool _inModernStandbySleep;
        private uint _sleepStartInputTick;
        private int _graceCountdown = -1;
        private int _testSleepCountdown = -1;
        private DateTime _cooldownUntil = DateTime.MinValue;
        private DateTime _snoozeUntil = DateTime.MinValue;
        private bool _lidOpen = true;
        private bool _energySaverOn;
        private int _displayState = 1;
        private int _activePage = 0;
        private bool _powerControlsShowAc = false;
        private string _logFilter = "All";
        private string _lastTrayKey = string.Empty;

        private PowerNotificationRegistration _powerReg;
        private HwndSource _hwndSource;
        private DispatcherTimer _countdownTimer;
        private DispatcherTimer _uiTimer;
        private DispatcherTimer _sliderSaveTimer;
        private DispatcherTimer _toastTimer;

        private readonly List<double> _batteryHistory = new List<double>();
        private DateTime _lastHistorySample = DateTime.MinValue;

        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayToggleAutoSleep;

        // Shared Styles
        private Style _toggleStyle;
        private Style _sliderStyle;
        private Style _navStyle;
        private Style _segStyle;
        private Style _glassBtnStyle;
        private Style _primaryBtnStyle;
        private Style _dangerBtnStyle;
        private Style _scrollStyle;

        // Shell & Navigation
        private Border _shellRoot;
        private TextBlock _pageTitle;
        private TextBlock _pageSubtitle;
        private TextBlock _txtToast;
        private Ellipse _sidebarPulseDot;
        private TextBlock _sidebarStatusText;
        private List<RadioButton> _backdropPills = new List<RadioButton>();
        private UIElement[] _pages = new UIElement[5];
        private RadioButton[] _navBtns = new RadioButton[5];

        // Page 0: Overview
        private BatteryRingGauge _ringGauge;
        private TextBlock _ovHeadline;
        private TextBlock _ovMetrics;
        private Border _ovStatusPill;
        private Ellipse _ovStatusDot;
        private TextBlock _ovStatusText;
        private Button _btnCancelSleep;
        private List<RadioButton> _powerModePills = new List<RadioButton>();
        private CheckBox _ovChkAutoSleep;
        private TextBlock _ovSubAutoSleep;
        private CheckBox _ovChkAutoWake;
        private TextBlock _ovSubAutoWake;
        private CheckBox _ovChkKeepAwake;
        private TextBlock _ovSubKeepAwake;
        private CheckBox _ovChkPassword;
        private TextBlock _ovSubPassword;
        private Button _ovBtnSnooze;

        // Page 1: Automation
        private CheckBox _auChkAutoSleep;
        private Slider _auSldThreshold;
        private TextBlock _auTxtThreshold;
        private List<RadioButton> _auGracePills = new List<RadioButton>();
        private List<RadioButton> _auCooldownPills = new List<RadioButton>();
        private CheckBox _auChkNotify;
        private UIElement _auSleepSub;
        private CheckBox _auChkAutoWake;
        private CheckBox _auChkOnlyAutoSleep;
        private CheckBox _auChkKeepAwake;
        private List<RadioButton> _auKeepModePills = new List<RadioButton>();
        private UIElement _auKeepModeRow;
        private TextBox _auTxtPostWakeCmd;

        // Page 2: Power Controls
        private List<RadioButton> _pcScopePills = new List<RadioButton>();
        private List<RadioButton> _pcLidPills = new List<RadioButton>();
        private List<RadioButton> _pcPwrBtnPills = new List<RadioButton>();
        private List<RadioButton> _pcDispPills = new List<RadioButton>();
        private List<RadioButton> _pcSleepPills = new List<RadioButton>();
        private TextBlock _pcExtraTimeoutTitle;
        private TextBlock _pcExtraTimeoutSub;
        private StackPanel _pcExtraTimeoutHost;
        private List<RadioButton> _pcHibDcPills = new List<RadioButton>();
        private List<RadioButton> _pcUnattendAcPills = new List<RadioButton>();
        private UIElement _pcHibDcControl;
        private UIElement _pcUnattendAcControl;
        private List<RadioButton> _pcCritPctPills = new List<RadioButton>();
        private CheckBox _pcChkPassword;
        private CheckBox _pcChkLogin;

        // Page 3: Battery & Health
        private TextBlock _hlHealthVal, _hlHealthSub;
        private TextBlock _hlCapVal, _hlCapSub;
        private TextBlock _hlVoltVal, _hlVoltSub;
        private TextBlock _hlSysVal, _hlSysSub;
        private Border _chkPillModern, _chkPillWake, _chkPillHib, _chkPillUnattend, _chkPillReq, _chkPillLock;
        private TextBlock _chkTxtModern, _chkTxtWake, _chkTxtHib, _chkTxtUnattend, _chkTxtReq, _chkTxtLock;
        private Button _hlBtnTestSleep;

        // Page 4: History
        private TextBlock _hsOutageCount, _hsLastDuration, _hsLastDelta;
        private Canvas _sparkCanvas;
        private Polyline _sparkLine;
        private Polygon _sparkFill;
        private Line _sparkThresholdLine;
        private TextBlock _hsSparkCaption;
        private TextBox _hsLogBox;

        public MainWindow(bool startHiddenInTray)
        {
            _config = AppConfig.Load();
            _winSettings = PowerEngine.GetAllWindowsPowerSettings();
            _hwInfo = new BatteryHardwareInfo { Chemistry = "LIon", DeviceName = "Battery", Manufacturer = "" };

            Title = "PowerGuard";
            Width = 860;
            Height = 568;
            MinWidth = 820;
            MinHeight = 540;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = System.Windows.Media.Brushes.Transparent;
            Foreground = Theme.TextMain;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            WindowChrome chrome = new WindowChrome
            {
                CaptionHeight = 44,
                CornerRadius = new CornerRadius(12),
                GlassFrameThickness = new Thickness(-1),
                ResizeBorderThickness = new Thickness(5),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);

            BuildStyles();
            BuildShell();
            SetupTrayIcon();
            try { Icon = Theme.BuildWindowIconSource(); } catch { }

            SourceInitialized += MainWindow_SourceInitialized;
            Closing += MainWindow_Closing;
            IsVisibleChanged += MainWindow_IsVisibleChanged;

            _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _countdownTimer.Tick += CountdownTimer_Tick;

            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _uiTimer.Tick += delegate
            {
                if (Visibility == Visibility.Visible)
                {
                    EvaluatePowerState(false);
                    if (_activePage == 3) RefreshHealthHardwareCards();
                    if (_activePage == 4) RefreshHistoryView();
                }
            };

            _sliderSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _sliderSaveTimer.Tick += delegate
            {
                _sliderSaveTimer.Stop();
                _config.Save();
                AppLogger.Log("Config", "Sleep threshold set to " + _config.BatteryThresholdPercent + "%.", _config.EnableLogging);
            };

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _toastTimer.Tick += delegate { _toastTimer.Stop(); _txtToast.Text = string.Empty; };

            LoadStateIntoUi();
            RefreshAsyncData();

            AppLogger.Log("App", string.Format("PowerGuard v3.0 Liquid Glass started (Backdrop={0}, Threshold={1}%, ModernStandby={2}).",
                _config.BackdropStyle, _config.BatteryThresholdPercent, PowerEngine.IsModernStandby()), _config.EnableLogging);

            EvaluatePowerState(true);

            if (startHiddenInTray)
            {
                IntPtr h = new WindowInteropHelper(this).EnsureHandle();
                AttachPowerHooks(h);
                ShowInTaskbar = false;
                WindowState = WindowState.Minimized;
                Visibility = Visibility.Hidden;
                PowerEngine.TrimMemory();
            }
            else
            {
                _uiTimer.Start();
            }
        }

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null && src.CompositionTarget != null)
            {
                src.CompositionTarget.BackgroundColor = MediaColor.FromArgb(0, 0, 0, 0);
            }
            ApplyBackdropStyle(_config.BackdropStyle);
            AttachPowerHooks(hwnd);
        }

        private void ApplyBackdropStyle(string style)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                PowerEngine.ApplyLiquidGlassBackdrop(hwnd, style);
            }
            if (_shellRoot != null)
            {
                _shellRoot.Background = (style == "Solid") ? Theme.ShellSolidBg : Theme.ShellAcrylicTint;
            }
        }

        private void AttachPowerHooks(IntPtr hwnd)
        {
            if (_powerReg != null || hwnd == IntPtr.Zero) return;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null) _hwndSource.AddHook(WndProcHook);
            _powerReg = new PowerNotificationRegistration(hwnd);
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == PowerEngine.WM_POWERBROADCAST)
            {
                int evt = wParam.ToInt32();
                if (evt == PowerEngine.PBT_APMRESUMESUSPEND || evt == PowerEngine.PBT_APMRESUMEAUTOMATIC)
                {
                    OnSystemResumed("KernelResume");
                }
                else if (evt == PowerEngine.PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
                {
                    try
                    {
                        PowerEngine.POWERBROADCAST_SETTING_HEADER hdr =
                            (PowerEngine.POWERBROADCAST_SETTING_HEADER)Marshal.PtrToStructure(lParam, typeof(PowerEngine.POWERBROADCAST_SETTING_HEADER));

                        if (hdr.PowerSetting == PowerEngine.GUID_ACDC_POWER_SOURCE || hdr.PowerSetting == PowerEngine.GUID_BATTERY_PERCENTAGE_REMAINING)
                        {
                            EvaluatePowerState(true);
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_CONSOLE_DISPLAY_STATE)
                        {
                            int prev = _displayState;
                            _displayState = hdr.Data;
                            if (prev == 0 && _displayState == 1 && _inModernStandbySleep) OnSystemResumed("DisplayWake");
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_LIDSWITCH_STATE_CHANGE)
                        {
                            _lidOpen = (hdr.Data != 0);
                            if (Visibility == Visibility.Visible && _activePage == 3) RefreshHealthHardwareCards();
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_POWER_SAVING_STATUS)
                        {
                            _energySaverOn = (hdr.Data != 0);
                            if (Visibility == Visibility.Visible && _activePage == 3) RefreshHealthHardwareCards();
                        }
                    }
                    catch { }
                }
            }
            return IntPtr.Zero;
        }

        private void OnSystemResumed(string source)
        {
            BatteryTelemetry after = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            bool wasAutoSlept = _inModernStandbySleep;
            _inModernStandbySleep = false;
            _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));

            DateTime sleepTime;
            int sleepPct;
            if (wasAutoSlept && !after.IsOnAC && SleepSessionStore.TryReadSleepMarker(out sleepTime, out sleepPct))
            {
                SleepSessionStore.RecordCompletedSession(sleepTime, sleepPct >= 0 ? sleepPct : after.Percent, DateTime.Now, after.Percent, false);
                SleepSessionStore.ClearSleepMarker();
            }

            AppLogger.Log("Monitor", string.Format("Resumed ({0}) — IsOnAC={1}, Battery={2}%.", source, after.IsOnAC, after.Percent), _config.EnableLogging);
            EvaluatePowerState(true);
            SyncCountdownTimerState();
        }

        private void MainWindow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (Visibility == Visibility.Visible)
            {
                _uiTimer.Start();
                EvaluatePowerState(false);
                RefreshAsyncData();
            }
            else
            {
                _uiTimer.Stop();
                PowerEngine.TrimMemory();
            }
        }

        public void ShowAndActivate()
        {
            ShowInTaskbar = true;
            Visibility = Visibility.Visible;
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
            RefreshAsyncData();
            EvaluatePowerState(false);
        }

        public void ExitApplication()
        {
            _isExiting = true;
            try { _countdownTimer.Stop(); } catch { }
            try { _uiTimer.Stop(); } catch { }
            try { _sliderSaveTimer.Stop(); } catch { }
            try { _toastTimer.Stop(); } catch { }
            if (_powerReg != null) { _powerReg.Dispose(); _powerReg = null; }
            if (_hwndSource != null) { _hwndSource.RemoveHook(WndProcHook); _hwndSource = null; }
            PowerEngine.DisposePowerRequest();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
            AppLogger.Log("App", "PowerGuard exited by user.", _config.EnableLogging);
            Close();
            System.Windows.Application.Current.Shutdown();
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExiting)
            {
                e.Cancel = true;
                Visibility = Visibility.Hidden;
                ShowInTaskbar = false;
                if (!_trayHintShown && _trayIcon != null)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip(2000, "PowerGuard", "Minimized to tray (event-driven, ~15 MB RAM, 0% idle CPU).", Forms.ToolTipIcon.Info);
                }
            }
        }

        private void BuildStyles()
        {
            _toggleStyle = Theme.CreateToggleStyle();
            _sliderStyle = Theme.CreateSliderStyle();
            _navStyle = Theme.CreateNavItemStyle();
            _segStyle = Theme.CreateSegmentPillStyle();
            _glassBtnStyle = Theme.CreateGlassButtonStyle();
            _primaryBtnStyle = Theme.CreatePrimaryButtonStyle();
            _dangerBtnStyle = Theme.CreateDangerButtonStyle();
            _scrollStyle = Theme.CreateThinScrollBarStyle();
        }

        private void BuildShell()
        {
            _shellRoot = new Border
            {
                Background = (_config.BackdropStyle == "Solid") ? Theme.ShellSolidBg : Theme.ShellAcrylicTint
            };

            Grid mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(206) });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // LEFT FROSTED SIDEBAR
            Border sidebar = new Border
            {
                Background = Theme.SidebarGlass,
                BorderBrush = Theme.DividerGlass,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 16, 14, 14)
            };

            Grid sideGrid = new Grid();
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Brand
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // Brand header with new crest logo
            StackPanel brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 2, 0, 22) };
            brandRow.Children.Add(Theme.BuildBrandLogo(34));
            StackPanel brandCol = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal };
            nameRow.Children.Add(new TextBlock { Text = "PowerGuard", FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextMain });
            Border vPill = new Border { Background = Theme.PillBlueBg, CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            vPill.Child = new TextBlock { Text = "3.0", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Theme.AccentCyan };
            nameRow.Children.Add(vPill);
            brandCol.Children.Add(nameRow);
            brandCol.Children.Add(new TextBlock { Text = "Power Command Center", FontSize = 10.2, Foreground = Theme.TextSub, Margin = new Thickness(0, 1, 0, 0) });
            brandRow.Children.Add(brandCol);
            sideGrid.Children.Add(brandRow);

            // Navigation Rail (Icons + Text)
            StackPanel navStack = new StackPanel();
            string[] navNames = new string[] { "Overview", "Automation", "Power Controls", "Battery & Health", "History" };
            string[] navIcons = new string[] { Theme.IconOverview, Theme.IconBolt, Theme.IconSliders, Theme.IconShield, Theme.IconHistory };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                RadioButton rb = new RadioButton { GroupName = "SideNav", Style = _navStyle, IsChecked = (i == 0) };
                WindowChrome.SetIsHitTestVisibleInChrome(rb, true);
                StackPanel itemContent = new StackPanel { Orientation = Orientation.Horizontal };
                itemContent.Children.Add(Theme.MakeIcon(navIcons[i], Theme.AccentCyan, 15));
                itemContent.Children.Add(new TextBlock { Text = navNames[i], Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                rb.Content = itemContent;
                rb.Checked += delegate { NavigateTo(idx); };
                _navBtns[i] = rb;
                navStack.Children.Add(rb);
            }
            Grid.SetRow(navStack, 1);
            sideGrid.Children.Add(navStack);

            // Sidebar Footer (Live Pulse + Glass Backdrop Switcher)
            StackPanel sideFoot = new StackPanel();
            Border statusChip = new Border
            {
                Background = Theme.InsetGlass,
                BorderBrush = Theme.DividerGlass,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel pulseRow = new StackPanel { Orientation = Orientation.Horizontal };
            _sidebarPulseDot = new Ellipse { Width = 8, Height = 8, Fill = Theme.AccentGreen, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Theme.StartPulseAnimation(_sidebarPulseDot);
            _sidebarStatusText = new TextBlock { Text = "Keeping Awake", FontSize = 11.2, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain, VerticalAlignment = VerticalAlignment.Center };
            pulseRow.Children.Add(_sidebarPulseDot);
            pulseRow.Children.Add(_sidebarStatusText);
            statusChip.Child = pulseRow;
            sideFoot.Children.Add(statusChip);

            sideFoot.Children.Add(new TextBlock { Text = "GLASS THEME", FontSize = 9.2, FontWeight = FontWeights.Bold, Foreground = Theme.TextDim, Margin = new Thickness(2, 0, 0, 4) });
            Border glassShell = new Border { Background = Theme.InsetGlass, BorderBrush = Theme.DividerGlass, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(2) };
            UniformGrid glassGrid = new UniformGrid { Columns = 3 };
            string[] gLabels = new string[] { "Acrylic", "Mica", "Solid" };
            for (int gi = 0; gi < 3; gi++)
            {
                int gVal = gi;
                RadioButton grb = new RadioButton { Content = gLabels[gi], Tag = gVal, GroupName = "BackdropGroup", Style = _segStyle };
                grb.Checked += delegate
                {
                    if (_isLoadingUi) return;
                    string style = (gVal == 1) ? "Mica" : (gVal == 2 ? "Solid" : "Acrylic");
                    _config.BackdropStyle = style;
                    _config.Save();
                    ApplyBackdropStyle(style);
                    ShowToast("Theme: " + style);
                };
                _backdropPills.Add(grb);
                glassGrid.Children.Add(grb);
            }
            glassShell.Child = glassGrid;
            sideFoot.Children.Add(glassShell);

            Grid.SetRow(sideFoot, 2);
            sideGrid.Children.Add(sideFoot);
            sidebar.Child = sideGrid;
            mainGrid.Children.Add(sidebar);

            // RIGHT CONTENT STAGE
            Grid rightStage = new Grid();
            rightStage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) }); // Custom Glass Titlebar
            rightStage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Page host

            // Custom Frameless Glass Top Bar
            Grid topBar = new Grid { Margin = new Thickness(20, 8, 12, 4) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _pageTitle = new TextBlock { Text = "Overview", FontSize = 16.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextMain };
            _pageSubtitle = new TextBlock { Text = "Live power telemetry & quick controls", FontSize = 11, Foreground = Theme.TextSub };
            titleBlock.Children.Add(_pageTitle);
            titleBlock.Children.Add(_pageSubtitle);
            topBar.Children.Add(titleBlock);

            _txtToast = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = Theme.AccentCyan, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            Grid.SetColumn(_txtToast, 1);
            topBar.Children.Add(_txtToast);

            // Minimalist Window Caption Buttons
            StackPanel capBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            Style capNormal = Theme.CreateTitleBarButtonStyle(false);
            Style capClose = Theme.CreateTitleBarButtonStyle(true);

            Button btnMin = new Button { Style = capNormal, ToolTip = "Minimize", Content = Theme.MakeIcon(Theme.IconMinimize, Theme.TextSub, 12) };
            WindowChrome.SetIsHitTestVisibleInChrome(btnMin, true);
            btnMin.Click += delegate { WindowState = WindowState.Minimized; };

            Button btnTray = new Button { Style = capNormal, ToolTip = "Hide to System Tray", Content = Theme.MakeIcon(Theme.IconTrayDown, Theme.TextSub, 13) };
            WindowChrome.SetIsHitTestVisibleInChrome(btnTray, true);
            btnTray.Click += delegate { Visibility = Visibility.Hidden; ShowInTaskbar = false; };

            Button btnClose = new Button { Style = capClose, ToolTip = "Hide to Tray (Right-click tray to exit)", Content = Theme.MakeIcon(Theme.IconClose, Theme.TextSub, 12) };
            WindowChrome.SetIsHitTestVisibleInChrome(btnClose, true);
            btnClose.Click += delegate { Close(); };

            capBtns.Children.Add(btnMin);
            capBtns.Children.Add(btnTray);
            capBtns.Children.Add(btnClose);
            Grid.SetColumn(capBtns, 2);
            topBar.Children.Add(capBtns);
            rightStage.Children.Add(topBar);

            // Content Pages Host
            Grid pageHost = new Grid { Margin = new Thickness(20, 6, 20, 16) };
            _pages[0] = BuildOverviewPage();
            _pages[1] = BuildAutomationPage();
            _pages[2] = BuildPowerControlsPage();
            _pages[3] = BuildHealthPage();
            _pages[4] = BuildHistoryPage();

            for (int i = 0; i < 5; i++)
            {
                _pages[i].Visibility = (i == 0) ? Visibility.Visible : Visibility.Collapsed;
                pageHost.Children.Add(_pages[i]);
            }
            Grid.SetRow(pageHost, 1);
            rightStage.Children.Add(pageHost);

            Grid.SetColumn(rightStage, 1);
            mainGrid.Children.Add(rightStage);
            _shellRoot.Child = mainGrid;
            Content = _shellRoot;
        }

        // ==================== PAGE 0: OVERVIEW ====================
        private UIElement BuildOverviewPage()
        {
            StackPanel root = new StackPanel();

            // Hero Battery Gauge Card
            Grid hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _ringGauge = new BatteryRingGauge(112);
            _ringGauge.Margin = new Thickness(2, 0, 18, 0);
            hero.Children.Add(_ringGauge);

            StackPanel mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _ovHeadline = new TextBlock { Text = "Plugged In", FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Theme.TextMain };
            _ovMetrics = new TextBlock { Text = "Reading hardware telemetry...", FontSize = 12, Foreground = Theme.TextSub, Margin = new Thickness(0, 4, 0, 10), TextWrapping = TextWrapping.Wrap };

            StackPanel statusLine = new StackPanel { Orientation = Orientation.Horizontal };
            _ovStatusPill = new Border { Background = Theme.PillGreenBg, CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 4, 10, 4) };
            StackPanel spInner = new StackPanel { Orientation = Orientation.Horizontal };
            _ovStatusDot = new Ellipse { Width = 7, Height = 7, Fill = Theme.AccentGreen, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _ovStatusText = new TextBlock { Text = "Keeping Awake", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.AccentGreen };
            spInner.Children.Add(_ovStatusDot);
            spInner.Children.Add(_ovStatusText);
            _ovStatusPill.Child = spInner;

            _btnCancelSleep = new Button { Content = "Cancel Sleep", Style = _dangerBtnStyle, Visibility = Visibility.Collapsed };
            _btnCancelSleep.Click += delegate
            {
                _graceCountdown = -1;
                _testSleepCountdown = -1;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(30, _config.PostWakeCooldownSeconds));
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                _ovStatusPill.Visibility = Visibility.Visible;
                AppLogger.Log("Monitor", "Auto-sleep cancelled by user.", _config.EnableLogging);
                ShowToast("Sleep cancelled");
                EvaluatePowerState(false);
                SyncCountdownTimerState();
            };
            statusLine.Children.Add(_ovStatusPill);
            statusLine.Children.Add(_btnCancelSleep);

            mid.Children.Add(_ovHeadline);
            mid.Children.Add(_ovMetrics);
            mid.Children.Add(statusLine);
            Grid.SetColumn(mid, 1);
            hero.Children.Add(mid);
            root.Children.Add(MakeGlassCard(hero, new Thickness(16, 13, 16, 13), new Thickness(0, 0, 0, 10)));

            // Windows 11 Power Mode Bar (Efficiency | Balanced | Performance)
            Grid modeBar = new Grid();
            modeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel modeLbl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            modeLbl.Children.Add(MakeIconBadge(Theme.IconGauge, Theme.AccentCyan, Theme.PillBlueBg, 30));
            StackPanel modeTxt = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            modeTxt.Children.Add(new TextBlock { Text = "Windows 11 Power Mode", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            modeTxt.Children.Add(new TextBlock { Text = "Instant kernel power overlay profile", FontSize = 10.8, Foreground = Theme.TextSub });
            modeLbl.Children.Add(modeTxt);
            modeBar.Children.Add(modeLbl);

            FrameworkElement modePicker = MakeIconSegmented("PowerModeGroup",
                new string[] { "Efficiency", "Balanced", "Performance" },
                new string[] { Theme.IconLeaf, Theme.IconGauge, Theme.IconRocket },
                new int[] { 0, 1, 2 }, _powerModePills, delegate(int mode)
                {
                    if (_isLoadingUi) return;
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        bool ok = PowerEngine.SetWindowsPowerMode(mode);
                        string name = (mode == 0) ? "Best Power Efficiency" : (mode == 2 ? "Best Performance" : "Balanced");
                        AppLogger.Log("Power", "Windows Power Mode -> " + name + ".", _config.EnableLogging);
                        Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Mode: " + name) : "Mode change failed"); }));
                    });
                });
            Grid.SetColumn(modePicker, 1);
            modeBar.Children.Add(modePicker);
            root.Children.Add(MakeGlassCard(modeBar, new Thickness(14, 10, 14, 10), new Thickness(0, 0, 0, 10)));

            // 2x2 Quick Bento Toggle Grid
            Grid bento = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            bento.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bento.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            bento.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bento.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            bento.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            bento.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _ovChkAutoSleep = new CheckBox { Style = _toggleStyle };
            _ovChkAutoSleep.Click += delegate { ToggleAutoSleep(_ovChkAutoSleep.IsChecked == true); };
            Border t1 = MakeBentoToggle(Theme.IconMoon, Theme.AccentCyan, Theme.PillBlueBg, "Auto-Sleep", "Unplugged <= 30%", out _ovSubAutoSleep, _ovChkAutoSleep);
            bento.Children.Add(t1);

            _ovChkAutoWake = new CheckBox { Style = _toggleStyle };
            _ovChkAutoWake.Click += delegate { ToggleAutoWake(_ovChkAutoWake.IsChecked == true); };
            Border t2 = MakeBentoToggle(Theme.IconSun, Theme.AccentAmber, Theme.PillAmberBg, "Wake on AC", "Event 105 Armed", out _ovSubAutoWake, _ovChkAutoWake);
            Grid.SetColumn(t2, 2); bento.Children.Add(t2);

            _ovChkKeepAwake = new CheckBox { Style = _toggleStyle };
            _ovChkKeepAwake.Click += delegate { ToggleKeepAwake(_ovChkKeepAwake.IsChecked == true); };
            Border t3 = MakeBentoToggle(Theme.IconBolt, Theme.AccentGreen, Theme.PillGreenBg, "Keep Awake on AC", "Screen + CPU", out _ovSubKeepAwake, _ovChkKeepAwake);
            Grid.SetRow(t3, 2); bento.Children.Add(t3);

            _ovChkPassword = new CheckBox { Style = _toggleStyle };
            _ovChkPassword.Click += delegate { ToggleWakePassword(_ovChkPassword.IsChecked == true); };
            Border t4 = MakeBentoToggle(Theme.IconLock, Theme.AccentIndigo, Theme.PillNeutralBg, "Wake Password", "Auto-Unlock", out _ovSubPassword, _ovChkPassword);
            Grid.SetRow(t4, 2); Grid.SetColumn(t4, 2); bento.Children.Add(t4);
            root.Children.Add(bento);

            // Quick Power Actions Strip (Icons + Text)
            Grid actions = new Grid();
            for (int i = 0; i < 5; i++) actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button bSleep = MakeActionPill(Theme.IconMoon, "Sleep Now", new Thickness(0, 0, 6, 0));
            bSleep.Click += delegate
            {
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Power", "Manual Modern Standby Sleep triggered from Overview.", _config.EnableLogging);
                _keepAwakeActive = false;
                _inModernStandbySleep = PowerEngine.TriggerSleep(new WindowInteropHelper(this).Handle, s.Percent);
                _sleepStartInputTick = PowerEngine.GetLastInputTick();
                SyncCountdownTimerState();
            };

            _ovBtnSnooze = MakeActionPill(Theme.IconClock, "Snooze 1h", new Thickness(3, 0, 3, 0));
            _ovBtnSnooze.Click += delegate { SetSnoozeMinutes(DateTime.Now < _snoozeUntil ? 0 : 60); };

            Button bLock = MakeActionPill(Theme.IconLock, "Lock PC", new Thickness(3, 0, 3, 0));
            bLock.Click += delegate { PowerEngine.LockWorkStation(); };

            Button bScreen = MakeActionPill(Theme.IconMonitor, "Screen Off", new Thickness(3, 0, 3, 0));
            bScreen.Click += delegate { PowerEngine.TurnScreenOff(new WindowInteropHelper(this).Handle); };

            Button bReport = MakeActionPill(Theme.IconReport, "Bat. Report", new Thickness(6, 0, 0, 0));
            bReport.Click += delegate { GenerateBatteryReportAsync(); };

            actions.Children.Add(bSleep);
            Grid.SetColumn(_ovBtnSnooze, 1); actions.Children.Add(_ovBtnSnooze);
            Grid.SetColumn(bLock, 2); actions.Children.Add(bLock);
            Grid.SetColumn(bScreen, 3); actions.Children.Add(bScreen);
            Grid.SetColumn(bReport, 4); actions.Children.Add(bReport);
            root.Children.Add(actions);

            return root;
        }

        // ==================== PAGE 1: AUTOMATION ====================
        private UIElement BuildAutomationPage()
        {
            StackPanel root = new StackPanel();

            // Card 1: Auto-Sleep Rules
            StackPanel s1 = new StackPanel();
            _auChkAutoSleep = new CheckBox { Style = _toggleStyle };
            _auChkAutoSleep.Click += delegate { ToggleAutoSleep(_auChkAutoSleep.IsChecked == true); };
            s1.Children.Add(MakeIconRow(Theme.IconMoon, Theme.AccentCyan, "Auto-Sleep on Low Battery", "Enter Modern Standby (S0) when unplugged at threshold", _auChkAutoSleep));

            StackPanel sub = new StackPanel();
            _auSleepSub = sub;
            sub.Children.Add(MakeDivider());

            Grid thRow = new Grid { Margin = new Thickness(0, 2, 0, 1) };
            thRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            thRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            thRow.Children.Add(new TextBlock { Text = "Battery Sleep Threshold", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            Border thBadge = new Border { Background = Theme.PillBlueBg, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2) };
            _auTxtThreshold = new TextBlock { Text = "30%", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = Theme.AccentCyan };
            thBadge.Child = _auTxtThreshold;
            Grid.SetColumn(thBadge, 1);
            thRow.Children.Add(thBadge);
            sub.Children.Add(thRow);

            _auSldThreshold = new Slider { Minimum = 5, Maximum = 95, TickFrequency = 1, IsSnapToTickEnabled = true, Style = _sliderStyle, Margin = new Thickness(0, 2, 0, 6) };
            _auSldThreshold.ValueChanged += delegate
            {
                int val = (int)Math.Round(_auSldThreshold.Value);
                _auTxtThreshold.Text = val + "%";
                _ovSubAutoSleep.Text = _config.AutoSleepEnabled ? ("Unplugged <= " + val + "%") : "Paused";
                if (_isLoadingUi) return;
                _config.BatteryThresholdPercent = val;
                _sliderSaveTimer.Stop();
                _sliderSaveTimer.Start();
                EvaluatePowerState(false);
            };
            sub.Children.Add(_auSldThreshold);

            FrameworkElement graceSeg = MakeSegmented("AuGrace", new string[] { "5s", "10s", "15s", "30s" }, new int[] { 5, 10, 15, 30 }, _auGracePills, delegate(int v)
            {
                if (_isLoadingUi) return;
                _config.GracePeriodSeconds = v; _config.Save(); ShowToast("Grace delay: " + v + "s");
            });
            sub.Children.Add(MakeSimpleRow("Flicker Grace Delay", "Ignore brief unplugs before sleeping", graceSeg));

            FrameworkElement coolSeg = MakeSegmented("AuCool", new string[] { "30s", "60s", "2m", "5m" }, new int[] { 30, 60, 120, 300 }, _auCooldownPills, delegate(int v)
            {
                if (_isLoadingUi) return;
                _config.PostWakeCooldownSeconds = v; _config.Save(); ShowToast("Cooldown: " + v + "s");
            });
            sub.Children.Add(MakeSimpleRow("Post-Wake Cooldown", "Pause auto-sleep briefly after waking", coolSeg));

            _auChkNotify = new CheckBox { Style = _toggleStyle };
            _auChkNotify.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.NotifyBeforeSleep = (_auChkNotify.IsChecked == true);
                _config.Save();
                ShowToast(_config.NotifyBeforeSleep ? "Pre-sleep alerts ON" : "Pre-sleep alerts OFF");
            };
            sub.Children.Add(MakeSimpleRow("Pre-Sleep Tray Alert", "Show cancelable warning before sleeping when hidden", _auChkNotify));
            s1.Children.Add(sub);
            root.Children.Add(MakeGlassCard(s1, new Thickness(15, 11, 15, 11), new Thickness(0, 0, 0, 10)));

            // Card 2: Wake & Keep-Awake
            StackPanel s2 = new StackPanel();
            _auChkAutoWake = new CheckBox { Style = _toggleStyle };
            _auChkAutoWake.Click += delegate { ToggleAutoWake(_auChkAutoWake.IsChecked == true); };
            s2.Children.Add(MakeIconRow(Theme.IconSun, Theme.AccentAmber, "Auto-Wake When Charger Reconnects", "Wakes Modern Standby on Kernel-Power Event 105", _auChkAutoWake));
            s2.Children.Add(MakeDivider());

            _auChkOnlyAutoSleep = new CheckBox { Style = _toggleStyle };
            _auChkOnlyAutoSleep.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.OnlyWakeIfSleptByScript = (_auChkOnlyAutoSleep.IsChecked == true);
                _config.Save();
                ShowToast(_config.OnlyWakeIfSleptByScript ? "Only wake after auto-sleep" : "Wake on any AC reconnect");
            };
            s2.Children.Add(MakeSimpleRow("Only Wake After Auto-Sleep", "Ignore AC reconnect if you manually slept the laptop", _auChkOnlyAutoSleep));
            s2.Children.Add(MakeDivider());

            _auChkKeepAwake = new CheckBox { Style = _toggleStyle };
            _auChkKeepAwake.Click += delegate { ToggleKeepAwake(_auChkKeepAwake.IsChecked == true); };
            s2.Children.Add(MakeIconRow(Theme.IconBolt, Theme.AccentGreen, "Keep Awake While Plugged In", "Holds named kernel PowerRequest so apps continue", _auChkKeepAwake));

            FrameworkElement kmSeg = MakeSegmented("AuKeepMode", new string[] { "Screen + CPU", "Background" }, new int[] { 0, 1 }, _auKeepModePills, delegate(int v)
            {
                if (_isLoadingUi) return;
                _config.KeepAwakeMode = (v == 1) ? "Execution" : "Display";
                _config.Save();
                ShowToast(v == 1 ? "Background execution mode" : "Screen + CPU mode");
                EvaluatePowerState(false);
            });
            _auKeepModeRow = MakeSimpleRow("Keep-Awake Mode", "Screen + CPU blocks standby; Background lets screen dim", kmSeg);
            s2.Children.Add(_auKeepModeRow);
            root.Children.Add(MakeGlassCard(s2, new Thickness(15, 11, 15, 11), new Thickness(0, 0, 0, 10)));

            // Card 3: Post-Wake Hook Command
            Grid hookGrid = new Grid();
            hookGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            hookGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel hookHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            hookHdr.Children.Add(Theme.MakeIcon(Theme.IconTerminal, Theme.AccentCyan, 14));
            hookHdr.Children.Add(new TextBlock { Text = "Post-Wake Command Hook (Optional)", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain, Margin = new Thickness(8, 0, 0, 0) });
            hookGrid.Children.Add(hookHdr);

            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _auTxtPostWakeCmd = new TextBox
            {
                Background = Theme.InsetGlass,
                Foreground = Theme.TextMain,
                CaretBrush = Theme.AccentCyan,
                BorderBrush = Theme.DividerGlass,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 6, 9, 6),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 8, 0)
            };
            inputRow.Children.Add(_auTxtPostWakeCmd);

            Button btnSaveHook = new Button { Content = "Save Hook", Style = _glassBtnStyle };
            btnSaveHook.Click += delegate
            {
                _config.PostWakeCommand = (_auTxtPostWakeCmd.Text ?? string.Empty).Trim();
                _config.Save();
                AppLogger.Log("Config", string.IsNullOrEmpty(_config.PostWakeCommand) ? "Post-wake command cleared." : ("Post-wake command saved: " + _config.PostWakeCommand), _config.EnableLogging);
                ShowToast("Post-wake hook saved");
            };
            Grid.SetColumn(btnSaveHook, 1);
            inputRow.Children.Add(btnSaveHook);
            Grid.SetRow(inputRow, 1);
            hookGrid.Children.Add(inputRow);
            root.Children.Add(MakeGlassCard(hookGrid, new Thickness(15, 10, 15, 11), new Thickness(0)));

            return WrapInSmoothScroll(root);
        }

        // ==================== PAGE 2: POWER CONTROLS ====================
        private UIElement BuildPowerControlsPage()
        {
            StackPanel root = new StackPanel();

            // Scope Switcher: On Battery (DC) vs Plugged In (AC)
            Grid scopeBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            scopeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scopeBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock scopeHint = new TextBlock { Text = "Configure Windows hardware buttons & timeouts separately for Battery and AC", FontSize = 11.5, Foreground = Theme.TextSub, VerticalAlignment = VerticalAlignment.Center };
            scopeBar.Children.Add(scopeHint);

            FrameworkElement scopeSeg = MakeIconSegmented("PcScope",
                new string[] { "On Battery (DC)", "Plugged In (AC)" },
                new string[] { Theme.IconMoon, Theme.IconBolt },
                new int[] { 0, 1 }, _pcScopePills, delegate(int v)
                {
                    _powerControlsShowAc = (v == 1);
                    SyncPowerControlsScopeToUi();
                });
            Grid.SetColumn(scopeSeg, 1);
            scopeBar.Children.Add(scopeSeg);
            root.Children.Add(scopeBar);

            // Card 1: Physical Buttons & Lid
            StackPanel bCard = new StackPanel();
            FrameworkElement lidSeg = MakeSegmented("PcLid", new string[] { "Nothing", "Sleep", "Hibernate", "Shut down" }, new int[] { 0, 1, 2, 3 }, _pcLidPills, delegate(int v)
            {
                if (_isLoadingUi) return;
                bool ac = _powerControlsShowAc;
                if (ac) _winSettings.LidActionAc = v; else _winSettings.LidActionDc = v;
                ApplyWinPowerAsync("SUB_BUTTONS", "LIDACTION", ac, v, "Lid action");
            });
            bCard.Children.Add(MakeIconRow(Theme.IconLaptop, Theme.AccentCyan, "Lid Close Action", "What happens when you close the laptop lid", lidSeg));
            bCard.Children.Add(MakeDivider());

            FrameworkElement pwrSeg = MakeSegmented("PcPwrBtn", new string[] { "Nothing", "Sleep", "Hibernate", "Shut down", "Screen Off" }, new int[] { 0, 1, 2, 3, 4 }, _pcPwrBtnPills, delegate(int v)
            {
                if (_isLoadingUi) return;
                bool ac = _powerControlsShowAc;
                if (ac) _winSettings.PowerButtonAc = v; else _winSettings.PowerButtonDc = v;
                ApplyWinPowerAsync("SUB_BUTTONS", "PBUTTONACTION", ac, v, "Power button");
            });
            bCard.Children.Add(MakeIconRow(Theme.IconPower, Theme.AccentAmber, "Power Button Action", "Action when pressing the physical power button", pwrSeg));
            root.Children.Add(MakeGlassCard(bCard, new Thickness(15, 11, 15, 11), new Thickness(0, 0, 0, 10)));

            // Card 2: Timeouts (Display, Sleep, Hibernate/Unattended)
            StackPanel tCard = new StackPanel();
            FrameworkElement dispSeg = MakeSegmented("PcDisp", new string[] { "1m", "3m", "5m", "10m", "15m", "Never" }, new int[] { 1, 3, 5, 10, 15, 0 }, _pcDispPills, delegate(int mins)
            {
                if (_isLoadingUi) return;
                bool ac = _powerControlsShowAc;
                if (ac) _winSettings.DisplayTimeoutAcMin = mins; else _winSettings.DisplayTimeoutDcMin = mins;
                ApplyWinPowerAsync("SUB_VIDEO", "VIDEOIDLE", ac, mins * 60, "Display timeout");
            });
            tCard.Children.Add(MakeIconRow(Theme.IconMonitor, Theme.AccentCyan, "Turn Off Display After", "Idle time before screen powers off", dispSeg));
            tCard.Children.Add(MakeDivider());

            FrameworkElement slpSeg = MakeSegmented("PcSleep", new string[] { "3m", "5m", "10m", "30m", "Never" }, new int[] { 3, 5, 10, 30, 0 }, _pcSleepPills, delegate(int mins)
            {
                if (_isLoadingUi) return;
                bool ac = _powerControlsShowAc;
                if (ac) _winSettings.SleepTimeoutAcMin = mins; else _winSettings.SleepTimeoutDcMin = mins;
                ApplyWinPowerAsync("SUB_SLEEP", "STANDBYIDLE", ac, mins * 60, "Idle sleep");
            });
            tCard.Children.Add(MakeIconRow(Theme.IconMoon, Theme.AccentIndigo, "Idle Sleep After", "Idle time before Windows enters Standby", slpSeg));
            tCard.Children.Add(MakeDivider());

            // Scope-aware 3rd timeout row: Battery Hibernate (DC) vs AC Unattended Sleep (AC)
            _pcHibDcControl = MakeSegmented("PcHibDc", new string[] { "Never", "15m", "30m", "1h", "2h" }, new int[] { 0, 15, 30, 60, 120 }, _pcHibDcPills, delegate(int mins)
            {
                if (_isLoadingUi) return;
                _winSettings.HibernateTimeoutDcMin = mins;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.SetBatteryHibernateMinutes(mins);
                    string lbl = (mins == 0) ? "Never" : (mins + "m");
                    AppLogger.Log("Windows", "Battery Hibernate-After -> " + lbl + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Hibernate DC: " + lbl) : "Failed"); }));
                });
            });
            _pcUnattendAcControl = MakeSegmented("PcUnattendAc", new string[] { "Never", "2m", "5m", "15m" }, new int[] { 0, 120, 300, 900 }, _pcUnattendAcPills, delegate(int secs)
            {
                if (_isLoadingUi) return;
                _winSettings.AcUnattendedSleepSec = secs;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.SetAcUnattendedSleepSeconds(secs);
                    string lbl = (secs == 0) ? "Never" : ((secs / 60) + "m");
                    AppLogger.Log("Windows", "AC Unattended Sleep -> " + lbl + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Unattended AC: " + lbl) : "Failed"); }));
                });
            });
            _pcExtraTimeoutHost = new StackPanel();
            _pcExtraTimeoutHost.Children.Add(_pcHibDcControl);
            _pcExtraTimeoutHost.Children.Add(_pcUnattendAcControl);
            _pcUnattendAcControl.Visibility = Visibility.Collapsed;

            Grid extraRow = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            extraRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            extraRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            extraRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            extraRow.Children.Add(MakeIconBadge(Theme.IconClock, Theme.AccentGreen, Theme.PillGreenBg, 28));
            StackPanel extTxt = new StackPanel { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            _pcExtraTimeoutTitle = new TextBlock { Text = "Hibernate on Battery After", FontSize = 12.8, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain };
            _pcExtraTimeoutSub = new TextBlock { Text = "Never keeps Sleep wakeable on AC (15% safety stays ON)", FontSize = 10.8, Foreground = Theme.TextSub };
            extTxt.Children.Add(_pcExtraTimeoutTitle);
            extTxt.Children.Add(_pcExtraTimeoutSub);
            Grid.SetColumn(extTxt, 1); extraRow.Children.Add(extTxt);
            _pcExtraTimeoutHost.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_pcExtraTimeoutHost, 2); extraRow.Children.Add(_pcExtraTimeoutHost);
            tCard.Children.Add(extraRow);
            root.Children.Add(MakeGlassCard(tCard, new Thickness(15, 11, 15, 11), new Thickness(0, 0, 0, 10)));

            // Card 3: Safety, Security & Startup
            StackPanel pCard = new StackPanel();
            FrameworkElement critSeg = MakeSegmented("PcCrit", new string[] { "5%", "10%", "15%", "20%" }, new int[] { 5, 10, 15, 20 }, _pcCritPctPills, delegate(int pct)
            {
                if (_isLoadingUi) return;
                _winSettings.CriticalBatteryPercentDc = pct;
                ApplyWinPowerAsync("SUB_BATTERY", "BATLEVELCRIT", false, pct, "Critical battery");
            });
            pCard.Children.Add(MakeIconRow(Theme.IconShield, Theme.AccentRose, "Critical Battery Safety Level", "Windows forces emergency Hibernate at this level", critSeg));
            pCard.Children.Add(MakeDivider());

            _pcChkPassword = new CheckBox { Style = _toggleStyle };
            _pcChkPassword.Click += delegate { ToggleWakePassword(_pcChkPassword.IsChecked == true); };
            pCard.Children.Add(MakeIconRow(Theme.IconLock, Theme.AccentIndigo, "Require Password on Wakeup (UAC)", "Syncs CONSOLELOCK + Modern Standby DelayLockInterval", _pcChkPassword));
            pCard.Children.Add(MakeDivider());

            _pcChkLogin = new CheckBox { Style = _toggleStyle };
            _pcChkLogin.Click += delegate { ToggleStartAtLogin(_pcChkLogin.IsChecked == true); };
            pCard.Children.Add(MakeIconRow(Theme.IconSpark, Theme.AccentCyan, "Launch PowerGuard at Login", "Runs silently in tray via native Task Scheduler COM", _pcChkLogin));
            root.Children.Add(MakeGlassCard(pCard, new Thickness(15, 11, 15, 11), new Thickness(0)));

            return WrapInSmoothScroll(root);
        }

        // ==================== PAGE 3: BATTERY & HEALTH ====================
        private UIElement BuildHealthPage()
        {
            StackPanel root = new StackPanel();

            // 4 Hardware Telemetry Bento Cards (from direct kernel IOCTL!)
            Grid hwGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 4; i++) hwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            hwGrid.Children.Add(MakeKpiCard(Theme.IconShield, Theme.AccentGreen, "BATTERY HEALTH", "--%", "Probing IOCTL...", out _hlHealthVal, out _hlHealthSub, new Thickness(0, 0, 6, 0)));
            Border c2 = MakeKpiCard(Theme.IconBolt, Theme.AccentCyan, "CAPACITY", "-- Wh", "Design -- Wh", out _hlCapVal, out _hlCapSub, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(c2, 1); hwGrid.Children.Add(c2);
            Border c3 = MakeKpiCard(Theme.IconGauge, Theme.AccentAmber, "VOLTAGE & RATE", "-- V", "0.0 W", out _hlVoltVal, out _hlVoltSub, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(c3, 2); hwGrid.Children.Add(c3);
            Border c4 = MakeKpiCard(Theme.IconLaptop, Theme.AccentIndigo, "SYSTEM & RAM", "Open", "0% idle CPU", out _hlSysVal, out _hlSysSub, new Thickness(6, 0, 0, 0));
            Grid.SetColumn(c4, 3); hwGrid.Children.Add(c4);
            root.Children.Add(hwGrid);

            // 6-Point Wake-on-AC Diagnostics Card
            StackPanel diag = new StackPanel();
            diag.Children.Add(new TextBlock { Text = "WAKE-ON-AC READINESS DIAGNOSTICS", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Theme.AccentCyan, Margin = new Thickness(0, 0, 0, 8) });
            diag.Children.Add(MakeDiagRow("Modern Standby (S0 Low Power Idle)", "Kernel ACPI EC stays awake to catch AC attach", out _chkPillModern, out _chkTxtModern));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeDiagRow("Wake-on-AC Event Trigger (ID 105)", "Task Scheduler WakeToRun launches PowerGuard --wake", out _chkPillWake, out _chkTxtWake));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeDiagRow("Battery Hibernate Timeout", "Never keeps outages in wakeable Modern Standby", out _chkPillHib, out _chkTxtHib));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeDiagRow("AC Unattended Sleep Timeout", "Never stops Windows from re-sleeping 2m after wake", out _chkPillUnattend, out _chkTxtUnattend));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeDiagRow("Named Kernel PowerRequest", "PowerCreateRequest keeps running apps active on AC", out _chkPillReq, out _chkTxtReq));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeDiagRow("Wakeup Lock Policy", "CONSOLELOCK + Modern Standby DelayLockInterval", out _chkPillLock, out _chkTxtLock));
            root.Children.Add(MakeGlassCard(diag, new Thickness(15, 11, 15, 11), new Thickness(0, 0, 0, 10)));

            // Quick Actions Bar
            Grid act = new Grid();
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            act.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel actL = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            actL.Children.Add(new TextBlock { Text = "Diagnostics & One-Click Repair", FontSize = 12.8, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            actL.Children.Add(new TextBlock { Text = "Repair power plan settings, test Modern Standby, or inspect full Windows battery report", FontSize = 10.8, Foreground = Theme.TextSub });
            act.Children.Add(actL);

            StackPanel actR = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnOpt = new Button { Content = "Optimize All", Style = _primaryBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnOpt.Click += delegate
            {
                ShowToast("Optimizing Windows power plan...");
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.OptimizeAllForWakeOnAC(exe);
                    AppLogger.Log("Health", "OptimizeAll executed (ok=" + ok + ").", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        RefreshAsyncData();
                        ShowToast(ok ? "All settings optimized" : "Check log for details");
                    }));
                });
            };

            _hlBtnTestSleep = new Button { Content = "Test Sleep (3s)", Style = _glassBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            _hlBtnTestSleep.Click += delegate
            {
                if (_testSleepCountdown > 0) { _testSleepCountdown = -1; _hlBtnTestSleep.Content = "Test Sleep (3s)"; ShowToast("Cancelled"); SyncCountdownTimerState(); return; }
                _testSleepCountdown = 3;
                _hlBtnTestSleep.Content = "Sleeping in 3s...";
                ShowToast("Entering Modern Standby in 3s...");
                SyncCountdownTimerState();
            };

            Button btnRep = new Button { Content = "Battery Report", Style = _glassBtnStyle };
            btnRep.Click += delegate { GenerateBatteryReportAsync(); };

            actR.Children.Add(btnOpt);
            actR.Children.Add(_hlBtnTestSleep);
            actR.Children.Add(btnRep);
            Grid.SetColumn(actR, 1);
            act.Children.Add(actR);
            root.Children.Add(MakeGlassCard(act, new Thickness(15, 10, 15, 10), new Thickness(0)));

            return WrapInSmoothScroll(root);
        }

        // ==================== PAGE 4: HISTORY ====================
        private UIElement BuildHistoryPage()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // 3 Outage KPI Cards
            Grid stats = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < 3; i++) stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock dummy1, dummy2, dummy3;
            stats.Children.Add(MakeKpiCard(Theme.IconBolt, Theme.AccentCyan, "OUTAGES HANDLED", "0", "Auto-sleep & wake cycles", out _hsOutageCount, out dummy1, new Thickness(0, 0, 6, 0)));
            Border s2 = MakeKpiCard(Theme.IconClock, Theme.AccentAmber, "LAST OUTAGE", "None yet", "Duration in standby", out _hsLastDuration, out dummy2, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(s2, 1); stats.Children.Add(s2);
            Border s3 = MakeKpiCard(Theme.IconShield, Theme.AccentGreen, "LAST BATTERY DELTA", "--", "Sleep -> Wake charge", out _hsLastDelta, out dummy3, new Thickness(6, 0, 0, 0));
            Grid.SetColumn(s3, 2); stats.Children.Add(s3);
            root.Children.Add(stats);

            // Live Sparkline Trend Card
            StackPanel sp = new StackPanel();
            Grid spHdr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            spHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            spHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            spHdr.Children.Add(new TextBlock { Text = "LIVE BATTERY TREND & THRESHOLD", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Theme.AccentCyan });
            _hsSparkCaption = new TextBlock { Text = "Live session", FontSize = 11, Foreground = Theme.TextSub };
            Grid.SetColumn(_hsSparkCaption, 1); spHdr.Children.Add(_hsSparkCaption);
            sp.Children.Add(spHdr);

            Border sparkBox = new Border { Background = Theme.InsetGlass, BorderBrush = Theme.DividerGlass, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Height = 90, Padding = new Thickness(6) };
            _sparkCanvas = new Canvas { ClipToBounds = true };
            _sparkCanvas.SizeChanged += delegate { RedrawSparkline(); };

            System.Windows.Media.LinearGradientBrush grad = new System.Windows.Media.LinearGradientBrush(
                MediaColor.FromArgb(95, 56, 189, 248), MediaColor.FromArgb(5, 99, 102, 241),
                new MediaPoint(0, 0), new MediaPoint(0, 1));
            grad.Freeze();

            _sparkFill = new Polygon { Fill = grad };
            _sparkThresholdLine = new Line { Stroke = Theme.AccentAmber, StrokeThickness = 1, StrokeDashArray = new DoubleCollection(new double[] { 4, 4 }), Opacity = 0.6 };
            _sparkLine = new Polyline { Stroke = Theme.AccentCyan, StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round };
            _sparkCanvas.Children.Add(_sparkFill);
            _sparkCanvas.Children.Add(_sparkThresholdLine);
            _sparkCanvas.Children.Add(_sparkLine);
            sparkBox.Child = _sparkCanvas;
            sp.Children.Add(sparkBox);

            Border sparkCard = MakeGlassCard(sp, new Thickness(14, 10, 14, 11), new Thickness(0, 0, 0, 10));
            Grid.SetRow(sparkCard, 1); root.Children.Add(sparkCard);

            // Event Log Card with Filters
            Grid logGrid = new Grid();
            logGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Grid logBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            logBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            List<RadioButton> filterPills = new List<RadioButton>();
            string[] filters = new string[] { "All", "Outages", "Power", "Config" };
            FrameworkElement filterSeg = MakeSegmented("LogFilter", filters, new int[] { 0, 1, 2, 3 }, filterPills, delegate(int idx)
            {
                _logFilter = filters[idx];
                if (_hsLogBox != null) RefreshHistoryView();
            });
            filterSeg.HorizontalAlignment = HorizontalAlignment.Left;
            logBar.Children.Add(filterSeg);

            StackPanel logBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button bDir = new Button { Content = "Open Folder", Style = _glassBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            bDir.Click += delegate { try { Process.Start("explorer.exe", AppConfig.BaseDir); } catch { } };
            Button bClr = new Button { Content = "Clear", Style = _glassBtnStyle };
            bClr.Click += delegate { AppLogger.Clear(); RefreshHistoryView(); ShowToast("Log cleared"); };
            logBtns.Children.Add(bDir); logBtns.Children.Add(bClr);
            Grid.SetColumn(logBtns, 1); logBar.Children.Add(logBtns);
            logGrid.Children.Add(logBar);

            _hsLogBox = new TextBox
            {
                IsReadOnly = true,
                Background = Theme.InsetGlass,
                Foreground = Theme.TextSub,
                BorderBrush = Theme.DividerGlass,
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11,
                Padding = new Thickness(10, 8, 10, 8),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                TextWrapping = TextWrapping.Wrap
            };
            _hsLogBox.Resources.Add(typeof(ScrollBar), _scrollStyle);
            Grid.SetRow(_hsLogBox, 1); logGrid.Children.Add(_hsLogBox);
            filterPills[0].IsChecked = true;

            Border logCard = MakeGlassCard(logGrid, new Thickness(14, 10, 14, 11), new Thickness(0));
            Grid.SetRow(logCard, 2); root.Children.Add(logCard);

            return root;
        }

        // ==================== UI BUILDER HELPERS ====================
        private ScrollViewer WrapInSmoothScroll(UIElement content)
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 4, 0), Content = content };
            sv.Resources.Add(typeof(ScrollBar), _scrollStyle);
            return sv;
        }

        private Border MakeGlassCard(UIElement child, Thickness pad, Thickness margin)
        {
            return new Border
            {
                Background = Theme.CardGlass,
                BorderBrush = Theme.GlassSpecularBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13),
                Padding = pad,
                Margin = margin,
                Child = child
            };
        }

        private Border MakeIconBadge(string iconPath, MediaBrush iconFg, MediaBrush bg, double size)
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size * 0.3),
                Background = bg,
                VerticalAlignment = VerticalAlignment.Center,
                Child = Theme.MakeIcon(iconPath, iconFg, size * 0.54)
            };
        }

        private Border MakeBentoToggle(string icon, MediaBrush iconFg, MediaBrush badgeBg, string title, string sub, out TextBlock subBlock, CheckBox toggle)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(MakeIconBadge(icon, iconFg, badgeBg, 34));
            StackPanel sp = new StackPanel { Margin = new Thickness(11, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            subBlock = new TextBlock { Text = sub, FontSize = 11, Foreground = Theme.TextSub, Margin = new Thickness(0, 1, 0, 0) };
            sp.Children.Add(subBlock);
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            Grid.SetColumn(toggle, 2); g.Children.Add(toggle);

            return MakeGlassCard(g, new Thickness(13, 12, 13, 12), new Thickness(0));
        }

        private Border MakeKpiCard(string icon, MediaBrush fg, string label, string val, string sub, out TextBlock valBlock, out TextBlock subBlock, Thickness margin)
        {
            StackPanel sp = new StackPanel();
            StackPanel hdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
            hdr.Children.Add(Theme.MakeIcon(icon, fg, 12));
            hdr.Children.Add(new TextBlock { Text = label, FontSize = 9.3, FontWeight = FontWeights.Bold, Foreground = Theme.TextSub, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(hdr);
            valBlock = new TextBlock { Text = val, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Theme.TextMain };
            subBlock = new TextBlock { Text = sub, FontSize = 10.5, Foreground = Theme.TextSub, Margin = new Thickness(0, 1, 0, 0) };
            sp.Children.Add(valBlock);
            sp.Children.Add(subBlock);
            return MakeGlassCard(sp, new Thickness(12, 10, 12, 10), margin);
        }

        private Button MakeActionPill(string iconPath, string label, Thickness margin)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(Theme.MakeIcon(iconPath, Theme.AccentCyan, 13));
            sp.Children.Add(new TextBlock { Text = label, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            return new Button { Style = _glassBtnStyle, Content = sp, Margin = margin, Padding = new Thickness(8, 8, 8, 8) };
        }

        private Grid MakeIconRow(string iconPath, MediaBrush fg, string title, string sub, FrameworkElement right)
        {
            Grid g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(MakeIconBadge(iconPath, fg, Theme.PillNeutralBg, 28));
            StackPanel sp = new StackPanel { Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 12.8, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 10.8, Foreground = Theme.TextSub, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 2); g.Children.Add(right);
            return g;
        }

        private Grid MakeSimpleRow(string title, string sub, FrameworkElement right)
        {
            Grid g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 12.4, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 10.6, Foreground = Theme.TextSub, Margin = new Thickness(0, 1, 0, 0) });
            g.Children.Add(sp);
            right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 1); g.Children.Add(right);
            return g;
        }

        private Grid MakeDiagRow(string title, string sub, out Border pill, out TextBlock txt)
        {
            txt = new TextBlock { Text = "Checking...", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextSub };
            pill = new Border { Background = Theme.PillNeutralBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 3, 9, 3), Child = txt };
            return MakeSimpleRow(title, sub, pill);
        }

        private Border MakeDivider() { return new Border { Height = 1, Background = Theme.DividerGlass, Margin = new Thickness(0, 6, 0, 6) }; }

        private FrameworkElement MakeSegmented(string group, string[] labels, int[] values, List<RadioButton> store, Action<int> onPick)
        {
            Border shell = new Border { Background = Theme.InsetGlass, BorderBrush = Theme.DividerGlass, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(2) };
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int val = values[i];
                RadioButton rb = new RadioButton { Content = labels[i], Tag = val, GroupName = group, Style = _segStyle };
                rb.Checked += delegate { onPick(val); };
                store.Add(rb);
                row.Children.Add(rb);
            }
            shell.Child = row;
            return shell;
        }

        private FrameworkElement MakeIconSegmented(string group, string[] labels, string[] icons, int[] values, List<RadioButton> store, Action<int> onPick)
        {
            Border shell = new Border { Background = Theme.InsetGlass, BorderBrush = Theme.DividerGlass, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(2) };
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int val = values[i];
                StackPanel content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(Theme.MakeIcon(icons[i], Theme.TextMain, 12));
                content.Children.Add(new TextBlock { Text = labels[i], Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                RadioButton rb = new RadioButton { Content = content, Tag = val, GroupName = group, Style = _segStyle };
                rb.Checked += delegate { onPick(val); };
                store.Add(rb);
                row.Children.Add(rb);
            }
            shell.Child = row;
            return shell;
        }

        private void SelectPill(List<RadioButton> pills, int value)
        {
            RadioButton best = null;
            int minDiff = int.MaxValue;
            for (int i = 0; i < pills.Count; i++)
            {
                int v = (int)pills[i].Tag;
                if (v == value) { pills[i].IsChecked = true; return; }
                int d = Math.Abs(v - value);
                if (d < minDiff) { minDiff = d; best = pills[i]; }
            }
            if (best != null) best.IsChecked = true;
        }

        // ==================== NAVIGATION & ACTIONS ====================
        private void NavigateTo(int pageIndex)
        {
            if (_pages[0] == null) return;
            _activePage = pageIndex;
            string[] titles = new string[] { "Overview", "Automation", "Power Controls", "Battery & Health", "History" };
            string[] subs = new string[]
            {
                "Live power telemetry & quick controls",
                "Auto-sleep thresholds, wake-on-AC & post-wake hooks",
                "Windows lid, power button, display, sleep & hibernate policies",
                "Hardware battery IOCTL diagnostics & Wake-on-AC readiness",
                "Power outage backups, live battery trend & event triggers"
            };
            _pageTitle.Text = titles[pageIndex];
            _pageSubtitle.Text = subs[pageIndex];

            for (int i = 0; i < 5; i++)
            {
                _pages[i].Visibility = (i == pageIndex) ? Visibility.Visible : Visibility.Collapsed;
            }
            Theme.AnimatePageEntrance(_pages[pageIndex]);

            if (pageIndex == 2) SyncPowerControlsScopeToUi();
            if (pageIndex == 3) { RefreshHealthHardwareCards(); RefreshHealthChecksAsync(); }
            if (pageIndex == 4) RefreshHistoryView();
        }

        private void ToggleAutoSleep(bool enable)
        {
            if (_isLoadingUi) return;
            _config.AutoSleepEnabled = enable;
            _graceCountdown = -1;
            _snoozeUntil = DateTime.MinValue;
            _config.Save();
            SyncTogglesUi();
            AppLogger.Log("Config", "Auto-Sleep " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
            ShowToast(enable ? "Auto-Sleep ON" : "Auto-Sleep OFF");
            EvaluatePowerState(false);
            SyncCountdownTimerState();
        }

        private void ToggleAutoWake(bool enable)
        {
            if (_isLoadingUi) return;
            _config.AutoWakeEnabled = enable;
            _config.Save();
            SyncTogglesUi();
            ShowToast("Updating wake task...");
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = PowerEngine.SetWakeOnACTask(enable, exe);
                AppLogger.Log("Config", "Auto-Wake on AC " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
                Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Wake on AC " + (enable ? "ON" : "OFF")) : "Task update failed"); }));
            });
        }

        private void ToggleKeepAwake(bool enable)
        {
            if (_isLoadingUi) return;
            _config.KeepAwakeOnAC = enable;
            _config.Save();
            SyncTogglesUi();
            AppLogger.Log("Config", "Keep Awake on AC " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
            ShowToast(enable ? "Keep-Awake on AC ON" : "Keep-Awake on AC OFF");
            EvaluatePowerState(false);
        }

        private void ToggleWakePassword(bool desired)
        {
            if (_isLoadingUi) return;
            _ovChkPassword.IsEnabled = false;
            _pcChkPassword.IsEnabled = false;
            ShowToast("Updating Windows wake lock...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                bool ok = PowerEngine.SetRequirePasswordOnWake(desired, out err);
                bool actual = PowerEngine.GetRequirePasswordOnWake();
                _winSettings.RequirePasswordOnWake = actual;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingUi = true;
                    _ovChkPassword.IsChecked = actual;
                    _pcChkPassword.IsChecked = actual;
                    _ovSubPassword.Text = actual ? "Lock Screen ON" : "Auto-Unlock";
                    _isLoadingUi = false;
                    _ovChkPassword.IsEnabled = true;
                    _pcChkPassword.IsEnabled = true;
                    if (ok) { AppLogger.Log("Windows", "Wake password -> " + (actual ? "YES" : "NO") + ".", _config.EnableLogging); ShowToast("Wake password: " + (actual ? "YES" : "NO")); }
                    else ShowToast(err ?? "Cancelled");
                }));
            });
        }

        private void ToggleStartAtLogin(bool enable)
        {
            if (_isLoadingUi) return;
            ShowToast("Updating login startup...");
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = PowerEngine.SetStartupTask(enable, exe);
                AppLogger.Log("Config", "Login startup " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
                Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Login startup " + (enable ? "ON" : "OFF")) : "Update failed"); }));
            });
        }

        private void ApplyWinPowerAsync(string subAlias, string setAlias, bool isAc, int val, string label)
        {
            ShowToast("Applying " + label + "...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = PowerEngine.SetPowerValue(subAlias, setAlias, isAc, val);
                AppLogger.Log("Windows", string.Format("{0} ({1}) updated -> {2}.", label, isAc ? "AC" : "DC", val), _config.EnableLogging);
                Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? (label + " updated") : "Failed to apply"); }));
            });
        }

        private void GenerateBatteryReportAsync()
        {
            ShowToast("Generating Windows Battery Report...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = PowerEngine.GenerateBatteryReport();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!string.IsNullOrEmpty(path))
                    {
                        ShowToast("Opening Battery Report");
                        try { Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true }); } catch { }
                    }
                    else ShowToast("Could not generate report");
                }));
            });
        }

        private void LoadStateIntoUi()
        {
            _isLoadingUi = true;
            try
            {
                SelectPill(_backdropPills, _config.BackdropStyle == "Mica" ? 1 : (_config.BackdropStyle == "Solid" ? 2 : 0));
                SelectPill(_powerModePills, _winSettings.PowerMode);
                _auSldThreshold.Value = _config.BatteryThresholdPercent;
                _auTxtThreshold.Text = _config.BatteryThresholdPercent + "%";
                SelectPill(_auGracePills, _config.GracePeriodSeconds);
                SelectPill(_auCooldownPills, _config.PostWakeCooldownSeconds);
                _auChkNotify.IsChecked = _config.NotifyBeforeSleep;
                _auChkOnlyAutoSleep.IsChecked = _config.OnlyWakeIfSleptByScript;
                SelectPill(_auKeepModePills, _config.KeepAwakeMode == "Execution" ? 1 : 0);
                _auTxtPostWakeCmd.Text = _config.PostWakeCommand ?? string.Empty;

                _ovChkPassword.IsChecked = _winSettings.RequirePasswordOnWake;
                _pcChkPassword.IsChecked = _winSettings.RequirePasswordOnWake;
                _ovSubPassword.Text = _winSettings.RequirePasswordOnWake ? "Lock Screen ON" : "Auto-Unlock";
                _pcChkLogin.IsChecked = true;
                SelectPill(_pcScopePills, 0);
                SelectPill(_pcCritPctPills, _winSettings.CriticalBatteryPercentDc);
            }
            finally { _isLoadingUi = false; }

            SyncTogglesUi();
            SyncPowerControlsScopeToUi();
        }

        private void SyncTogglesUi()
        {
            bool prev = _isLoadingUi;
            _isLoadingUi = true;
            try
            {
                _ovChkAutoSleep.IsChecked = _config.AutoSleepEnabled;
                _auChkAutoSleep.IsChecked = _config.AutoSleepEnabled;
                _ovSubAutoSleep.Text = _config.AutoSleepEnabled ? ("Unplugged <= " + _config.BatteryThresholdPercent + "%") : "Paused";
                _auSleepSub.IsEnabled = _config.AutoSleepEnabled;
                _auSleepSub.Opacity = _config.AutoSleepEnabled ? 1.0 : 0.4;

                _ovChkAutoWake.IsChecked = _config.AutoWakeEnabled;
                _auChkAutoWake.IsChecked = _config.AutoWakeEnabled;
                _ovSubAutoWake.Text = _config.AutoWakeEnabled ? "Event 105 Armed" : "Disabled";
                _auChkOnlyAutoSleep.IsEnabled = _config.AutoWakeEnabled;

                _ovChkKeepAwake.IsChecked = _config.KeepAwakeOnAC;
                _auChkKeepAwake.IsChecked = _config.KeepAwakeOnAC;
                _ovSubKeepAwake.Text = !_config.KeepAwakeOnAC ? "Disabled" : (_config.KeepAwakeMode == "Execution" ? "Background Only" : "Screen + CPU");
                _auKeepModeRow.IsEnabled = _config.KeepAwakeOnAC;
                _auKeepModeRow.Opacity = _config.KeepAwakeOnAC ? 1.0 : 0.4;

                if (_trayToggleAutoSleep != null) _trayToggleAutoSleep.Text = _config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep";
            }
            finally { _isLoadingUi = prev; }
        }

        private void SyncPowerControlsScopeToUi()
        {
            bool prev = _isLoadingUi;
            _isLoadingUi = true;
            try
            {
                bool ac = _powerControlsShowAc;
                SelectPill(_pcLidPills, ac ? _winSettings.LidActionAc : _winSettings.LidActionDc);
                SelectPill(_pcPwrBtnPills, ac ? _winSettings.PowerButtonAc : _winSettings.PowerButtonDc);
                SelectPill(_pcDispPills, ac ? _winSettings.DisplayTimeoutAcMin : _winSettings.DisplayTimeoutDcMin);
                SelectPill(_pcSleepPills, ac ? _winSettings.SleepTimeoutAcMin : _winSettings.SleepTimeoutDcMin);

                if (ac)
                {
                    _pcExtraTimeoutTitle.Text = "AC Unattended Sleep Timeout";
                    _pcExtraTimeoutSub.Text = "Never prevents re-sleeping 2 min after auto-wake";
                    _pcHibDcControl.Visibility = Visibility.Collapsed;
                    _pcUnattendAcControl.Visibility = Visibility.Visible;
                    SelectPill(_pcUnattendAcPills, _winSettings.AcUnattendedSleepSec);
                }
                else
                {
                    _pcExtraTimeoutTitle.Text = "Hibernate on Battery After";
                    _pcExtraTimeoutSub.Text = "Never keeps Sleep wakeable on AC (15% safety stays ON)";
                    _pcUnattendAcControl.Visibility = Visibility.Collapsed;
                    _pcHibDcControl.Visibility = Visibility.Visible;
                    SelectPill(_pcHibDcPills, _winSettings.HibernateTimeoutDcMin);
                }
            }
            finally { _isLoadingUi = prev; }
        }

        private void RefreshAsyncData()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                BatteryHardwareInfo hw = PowerEngine.GetBatteryHardwareInfo();
                WindowsPowerSettings ws = PowerEngine.GetAllWindowsPowerSettings();
                bool startOn = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
                bool wakeOn = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _hwInfo = hw;
                    _winSettings = ws;
                    _isLoadingUi = true;
                    try
                    {
                        SelectPill(_powerModePills, ws.PowerMode);
                        _ovChkPassword.IsChecked = ws.RequirePasswordOnWake;
                        _pcChkPassword.IsChecked = ws.RequirePasswordOnWake;
                        _ovSubPassword.Text = ws.RequirePasswordOnWake ? "Lock Screen ON" : "Auto-Unlock";
                        _pcChkLogin.IsChecked = startOn;
                        _ovChkAutoWake.IsChecked = _config.AutoWakeEnabled && wakeOn;
                        _auChkAutoWake.IsChecked = _config.AutoWakeEnabled && wakeOn;
                    }
                    finally { _isLoadingUi = false; }

                    SyncPowerControlsScopeToUi();
                    if (_activePage == 3) { RefreshHealthHardwareCards(); RefreshHealthChecksAsync(); }
                    EvaluatePowerState(false);
                }));
            });
        }

        private void RefreshHealthHardwareCards()
        {
            BatteryTelemetry t = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            if (_hwInfo != null && _hwInfo.Available)
            {
                _hlHealthVal.Text = string.Format("{0:0.0}%", _hwInfo.HealthPercent);
                _hlHealthSub.Text = string.Format("{0} · {1:0.0}% wear", _hwInfo.Chemistry, _hwInfo.WearPercent);
                _hlCapVal.Text = string.Format("{0:0.0}/{1:0.0} Wh", t.RemainingCapacityMwh / 1000.0, t.MaxCapacityMwh / 1000.0);
                _hlCapSub.Text = string.Format("Design {0:0.0} Wh{1}", _hwInfo.DesignedCapacityMwh / 1000.0, _hwInfo.CycleCount > 0 ? (" · " + _hwInfo.CycleCount + " cyc") : "");
                _hlVoltVal.Text = (_hwInfo.VoltageMv > 0) ? string.Format("{0:0.00} V", _hwInfo.VoltageMv / 1000.0) : "-- V";
                _hlVoltSub.Text = (Math.Abs(t.RateMw) > 200) ? string.Format("Rate {0:+0.0;-0.0} W", t.Watts) : "Rate 0.0 W (idle/hold)";
            }
            else
            {
                _hlHealthVal.Text = "N/A";
                _hlCapVal.Text = t.HasBattery ? string.Format("{0:0.0}/{1:0.0} Wh", t.RemainingCapacityMwh / 1000.0, t.MaxCapacityMwh / 1000.0) : "AC Only";
            }
            double ramMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            _hlSysVal.Text = (_lidOpen ? "Lid Open" : "Lid Closed");
            _hlSysSub.Text = string.Format("{0:0.0} MB RAM · {1}", ramMb, _energySaverOn ? "Saver ON" : "0% idle CPU");
        }

        private void RefreshHealthChecksAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                SystemHealthReport r = PowerEngine.GetHealthReport();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    SetDiag(_chkPillModern, _chkTxtModern, r.IsModernStandby ? "Active (S0)" : "Classic S3", r.IsModernStandby ? Theme.PillGreenBg : Theme.PillAmberBg, r.IsModernStandby ? Theme.AccentGreen : Theme.AccentAmber);
                    SetDiag(_chkPillWake, _chkTxtWake, r.WakeTaskEnabled ? "Armed" : "Disabled", r.WakeTaskEnabled ? Theme.PillGreenBg : Theme.PillRoseBg, r.WakeTaskEnabled ? Theme.AccentGreen : Theme.AccentRose);
                    SetDiag(_chkPillHib, _chkTxtHib, r.BatteryHibernateMinutes == 0 ? "Never (Optimal)" : (r.BatteryHibernateMinutes + "m"), r.BatteryHibernateMinutes == 0 ? Theme.PillGreenBg : Theme.PillAmberBg, r.BatteryHibernateMinutes == 0 ? Theme.AccentGreen : Theme.AccentAmber);
                    SetDiag(_chkPillUnattend, _chkTxtUnattend, r.AcUnattendedSleepSeconds == 0 ? "Never (Optimal)" : (r.AcUnattendedSleepSeconds + "s"), r.AcUnattendedSleepSeconds == 0 ? Theme.PillGreenBg : Theme.PillAmberBg, r.AcUnattendedSleepSeconds == 0 ? Theme.AccentGreen : Theme.AccentAmber);
                    string req = PowerEngine.ActivePowerRequestMode;
                    SetDiag(_chkPillReq, _chkTxtReq, req == "None" ? "Released (Battery)" : ("Holding (" + req + ")"), req == "None" ? Theme.PillNeutralBg : Theme.PillGreenBg, req == "None" ? Theme.TextSub : Theme.AccentGreen);
                    SetDiag(_chkPillLock, _chkTxtLock, r.RequirePasswordOnWake ? "Lock Screen ON" : "Auto-Unlock (OFF)", r.RequirePasswordOnWake ? Theme.PillBlueBg : Theme.PillGreenBg, r.RequirePasswordOnWake ? Theme.AccentCyan : Theme.AccentGreen);
                }));
            });
        }

        private void SetDiag(Border pill, TextBlock txt, string label, MediaBrush bg, MediaBrush fg)
        {
            pill.Background = bg; txt.Text = label; txt.Foreground = fg;
        }

        private void RefreshHistoryView()
        {
            if (_hsLogBox == null) return;
            SleepSessionStore store = SleepSessionStore.Load();
            int count = store.Sessions.Count;
            _hsOutageCount.Text = count.ToString();
            if (count > 0)
            {
                SleepSessionRecord last = store.Sessions[count - 1];
                _hsLastDuration.Text = SleepSessionStore.FormatDuration(last.DurationSeconds);
                int delta = last.WakeBatteryPercent - last.SleepBatteryPercent;
                _hsLastDelta.Text = string.Format("{0}% -> {1}% ({2:+0;-0;0}%)", last.SleepBatteryPercent, last.WakeBatteryPercent, delta);
            }
            else { _hsLastDuration.Text = "None yet"; _hsLastDelta.Text = "--"; }

            RedrawSparkline();
            string[] lines = AppLogger.ReadRecentLines(70, _logFilter);
            _hsLogBox.Text = (lines.Length > 0) ? string.Join(Environment.NewLine, lines) : "No matching events logged yet.";
            _hsLogBox.ScrollToEnd();
        }

        private void RedrawSparkline()
        {
            if (_sparkCanvas == null) return;
            double w = _sparkCanvas.ActualWidth;
            double h = _sparkCanvas.ActualHeight;
            if (w <= 10 || h <= 10 || _batteryHistory.Count < 2) return;

            int n = _batteryHistory.Count;
            double minV = Math.Min(_config.BatteryThresholdPercent, 100.0), maxV = 0.0;
            for (int i = 0; i < n; i++) { if (_batteryHistory[i] < minV) minV = _batteryHistory[i]; if (_batteryHistory[i] > maxV) maxV = _batteryHistory[i]; }
            double bot = Math.Max(0.0, minV - 6.0);
            double top = Math.Min(100.0, Math.Max(bot + 15.0, maxV + 6.0));

            double ty = h - 4 - (((_config.BatteryThresholdPercent - bot) / (top - bot)) * (h - 8));
            _sparkThresholdLine.X1 = 0; _sparkThresholdLine.X2 = w; _sparkThresholdLine.Y1 = ty; _sparkThresholdLine.Y2 = ty;

            PointCollection lPts = new PointCollection();
            PointCollection fPts = new PointCollection();
            fPts.Add(new MediaPoint(0, h));
            for (int i = 0; i < n; i++)
            {
                double x = (i / (double)(n - 1)) * w;
                double y = h - 4 - (((_batteryHistory[i] - bot) / (top - bot)) * (h - 8));
                MediaPoint pt = new MediaPoint(x, y);
                lPts.Add(pt); fPts.Add(pt);
            }
            fPts.Add(new MediaPoint(w, h));
            _sparkLine.Points = lPts;
            _sparkFill.Points = fPts;
            _hsSparkCaption.Text = string.Format("Threshold {0}% · {1} samples", _config.BatteryThresholdPercent, n);
        }

        // ==================== SNOOZE, TRAY & ENGINE LOOP ====================
        private void SetSnoozeMinutes(int mins)
        {
            if (mins <= 0)
            {
                _snoozeUntil = DateTime.MinValue;
                AppLogger.Log("Monitor", "Snooze cleared.", _config.EnableLogging);
                ShowToast("Snooze cleared");
            }
            else
            {
                _snoozeUntil = DateTime.Now.AddMinutes(mins);
                _graceCountdown = -1;
                AppLogger.Log("Monitor", "Auto-Sleep snoozed for " + mins + "m.", _config.EnableLogging);
                ShowToast("Snoozed " + mins + "m");
            }
            EvaluatePowerState(false);
            SyncCountdownTimerState();
        }

        private void ShowToast(string msg) { _txtToast.Text = msg; _toastTimer.Stop(); _toastTimer.Start(); }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon { Text = "PowerGuard", Visible = true };
            _trayIcon.Icon = Theme.CreateCrestTrayIcon("--", System.Drawing.Color.FromArgb(16, 185, 129), false);
            _trayIcon.DoubleClick += delegate { ShowAndActivate(); };
            _trayIcon.BalloonTipClicked += delegate { ShowAndActivate(); };

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            Forms.ToolStripMenuItem openItem = new Forms.ToolStripMenuItem("Open PowerGuard");
            openItem.Font = new Font(openItem.Font, System.Drawing.FontStyle.Bold);
            openItem.Click += delegate { ShowAndActivate(); };

            _trayToggleAutoSleep = new Forms.ToolStripMenuItem(_config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep");
            _trayToggleAutoSleep.Click += delegate { ToggleAutoSleep(!_config.AutoSleepEnabled); };

            Forms.ToolStripMenuItem snz = new Forms.ToolStripMenuItem("Snooze Auto-Sleep");
            Forms.ToolStripMenuItem s30 = new Forms.ToolStripMenuItem("30 minutes"); s30.Click += delegate { SetSnoozeMinutes(30); };
            Forms.ToolStripMenuItem s60 = new Forms.ToolStripMenuItem("1 hour"); s60.Click += delegate { SetSnoozeMinutes(60); };
            Forms.ToolStripMenuItem s120 = new Forms.ToolStripMenuItem("2 hours"); s120.Click += delegate { SetSnoozeMinutes(120); };
            Forms.ToolStripMenuItem sClr = new Forms.ToolStripMenuItem("Resume Now"); sClr.Click += delegate { SetSnoozeMinutes(0); };
            snz.DropDownItems.Add(s30); snz.DropDownItems.Add(s60); snz.DropDownItems.Add(s120);
            snz.DropDownItems.Add(new Forms.ToolStripSeparator()); snz.DropDownItems.Add(sClr);

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("Exit PowerGuard");
            exitItem.Click += delegate { ExitApplication(); };

            menu.Items.Add(openItem); menu.Items.Add(_trayToggleAutoSleep); menu.Items.Add(snz);
            menu.Items.Add(new Forms.ToolStripSeparator()); menu.Items.Add(exitItem);
            _trayIcon.ContextMenuStrip = menu;
        }

        private void SyncCountdownTimerState()
        {
            bool need = (_graceCountdown >= 0) || (_testSleepCountdown > 0) || (DateTime.Now < _cooldownUntil) || (DateTime.Now < _snoozeUntil) || _inModernStandbySleep;
            if (need && !_countdownTimer.IsEnabled) _countdownTimer.Start();
            else if (!need && _countdownTimer.IsEnabled) _countdownTimer.Stop();
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            if (_testSleepCountdown > 0)
            {
                _testSleepCountdown--;
                if (_testSleepCountdown > 0) { _hlBtnTestSleep.Content = "Sleeping in " + _testSleepCountdown + "s..."; return; }
                _testSleepCountdown = -1;
                _hlBtnTestSleep.Content = "Test Sleep (3s)";
                BatteryTelemetry s = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Health", "Running user-initiated Modern Standby test...", _config.EnableLogging);
                _keepAwakeActive = false;
                _inModernStandbySleep = PowerEngine.TriggerSleep(new WindowInteropHelper(this).Handle, s.Percent);
                _sleepStartInputTick = PowerEngine.GetLastInputTick();
                SyncCountdownTimerState();
                return;
            }
            EvaluatePowerState(false);
            SyncCountdownTimerState();
        }

        private void SetLiveStatus(string text, MediaBrush pillBg, MediaBrush accent)
        {
            _ovStatusPill.Visibility = Visibility.Visible;
            _btnCancelSleep.Visibility = Visibility.Collapsed;
            _ovStatusPill.Background = pillBg;
            _ovStatusDot.Fill = accent;
            _ovStatusText.Text = text;
            _ovStatusText.Foreground = accent;
            _sidebarPulseDot.Fill = accent;
            _sidebarStatusText.Text = text;
        }

        private void EvaluatePowerState(bool fromKernelEvent)
        {
            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            if (snap.HasBattery && ((DateTime.Now - _lastHistorySample).TotalSeconds >= 15 || _batteryHistory.Count == 0))
            {
                _lastHistorySample = DateTime.Now;
                _batteryHistory.Add(snap.ExactPercent);
                while (_batteryHistory.Count > 60) _batteryHistory.RemoveAt(0);
            }

            // 1. Named Kernel PowerRequest
            bool shouldKeep = _config.KeepAwakeOnAC && snap.IsOnAC;
            string desiredMode = _config.KeepAwakeMode;
            if (shouldKeep != _keepAwakeActive || (shouldKeep && _keepAwakeAppliedMode != desiredMode))
            {
                PowerEngine.SetKeepAwake(shouldKeep, desiredMode);
                _keepAwakeActive = shouldKeep;
                _keepAwakeAppliedMode = shouldKeep ? desiredMode : string.Empty;
                AppLogger.Log("Power", shouldKeep ? ("AC connected — holding kernel PowerRequest (" + desiredMode + ").") : "Kernel PowerRequest released.", _config.EnableLogging);
            }

            // 2. Hero Gauge & Telemetry
            int pct = snap.HasBattery ? snap.Percent : 100;
            bool isSnoozed = (DateTime.Now < _snoozeUntil);
            _ovHeadline.Text = snap.StatusLabel;

            StringBuilder meta = new StringBuilder();
            if (snap.HasBattery) meta.AppendFormat("{0:0.0} / {1:0.0} Wh", snap.RemainingCapacityMwh / 1000.0, snap.MaxCapacityMwh / 1000.0);
            if (_hwInfo != null && _hwInfo.Available)
            {
                if (_hwInfo.VoltageMv > 0) meta.AppendFormat("  ·  {0:0.00} V", _hwInfo.VoltageMv / 1000.0);
                meta.AppendFormat("  ·  Health {0:0}%", _hwInfo.HealthPercent);
            }
            if (snap.IsUnplugged && snap.MinutesToThreshold > 0)
            {
                string eta = (snap.MinutesToThreshold >= 60) ? string.Format("{0}h {1}m", snap.MinutesToThreshold / 60, snap.MinutesToThreshold % 60) : (snap.MinutesToThreshold + "m");
                meta.AppendFormat("  ·  ~{0} to {1}% sleep", eta, _config.BatteryThresholdPercent);
            }
            _ovMetrics.Text = meta.ToString();

            MediaBrush ringBrush;
            System.Drawing.Color trayColor;
            string ringCaption, trayTag;

            if (snap.IsOnAC)
            {
                ringBrush = Theme.AccentGreen; trayColor = System.Drawing.Color.FromArgb(16, 185, 129);
                ringCaption = snap.Charging ? "CHARGING" : "AC POWER"; trayTag = "AC";
            }
            else if (isSnoozed)
            {
                ringBrush = Theme.AccentCyan; trayColor = System.Drawing.Color.FromArgb(56, 189, 248);
                ringCaption = "SNOOZED"; trayTag = "SNZ";
            }
            else if (snap.HasBattery && pct <= _config.BatteryThresholdPercent)
            {
                ringBrush = Theme.AccentRose; trayColor = System.Drawing.Color.FromArgb(244, 63, 94);
                ringCaption = "LOW"; trayTag = "LOW";
            }
            else
            {
                ringBrush = Theme.AccentAmber; trayColor = System.Drawing.Color.FromArgb(245, 158, 11);
                ringCaption = "BATTERY"; trayTag = "DC";
            }

            _ringGauge.SetValue(snap.HasBattery ? snap.ExactPercent : 100.0, _config.BatteryThresholdPercent, ringBrush, ringCaption);

            StackPanel snzContent = _ovBtnSnooze.Content as StackPanel;
            if (snzContent != null && snzContent.Children.Count >= 2 && snzContent.Children[1] is TextBlock)
            {
                ((TextBlock)snzContent.Children[1]).Text = isSnoozed ? "Resume" : "Snooze 1h";
            }

            if (_trayIcon != null)
            {
                string trayKey = trayTag + "_" + pct;
                if (_lastTrayKey != trayKey)
                {
                    _lastTrayKey = trayKey;
                    System.Drawing.Icon old = _trayIcon.Icon;
                    _trayIcon.Icon = Theme.CreateCrestTrayIcon(pct.ToString(), trayColor, false);
                    if (old != null) old.Dispose();
                }
                string tip = string.Format("PowerGuard: {0}% ({1})", pct, snap.StatusLabel);
                _trayIcon.Text = (tip.Length > 63) ? tip.Substring(0, 63) : tip;
            }

            // 3. Auto-Sleep State Machine
            if (!_config.AutoSleepEnabled) { _graceCountdown = -1; SetLiveStatus(shouldKeep ? "Keeping Awake · Paused" : "Auto-Sleep Paused", Theme.PillNeutralBg, Theme.TextSub); return; }
            if (isSnoozed)
            {
                _graceCountdown = -1;
                int rem = Math.Max(1, (int)Math.Ceiling((_snoozeUntil - DateTime.Now).TotalMinutes));
                SetLiveStatus("Snoozed (" + rem + "m)", Theme.PillBlueBg, Theme.AccentCyan);
                return;
            }
            if (snap.IsOnAC)
            {
                _inModernStandbySleep = false;
                if (_graceCountdown >= 0) { _graceCountdown = -1; AppLogger.Log("Monitor", "AC reconnected during grace — sleep cancelled.", _config.EnableLogging); }
                SetLiveStatus(shouldKeep ? (_config.KeepAwakeMode == "Execution" ? "Background Active" : "Keeping Awake") : "Monitoring", shouldKeep ? Theme.PillGreenBg : Theme.PillBlueBg, shouldKeep ? Theme.AccentGreen : Theme.AccentCyan);
                SyncCountdownTimerState();
                return;
            }
            if (_inModernStandbySleep)
            {
                if (PowerEngine.GetLastInputTick() != _sleepStartInputTick) OnSystemResumed("UserInput");
                else { SetLiveStatus("Modern Standby", Theme.PillBlueBg, Theme.AccentCyan); return; }
            }
            if (DateTime.Now < _cooldownUntil)
            {
                int rem = (int)Math.Ceiling((_cooldownUntil - DateTime.Now).TotalSeconds);
                SetLiveStatus("Cooldown " + rem + "s", Theme.PillAmberBg, Theme.AccentAmber);
                return;
            }

            if (snap.HasBattery && snap.IsUnplugged && pct <= _config.BatteryThresholdPercent)
            {
                if (_graceCountdown < 0)
                {
                    _graceCountdown = Math.Max(0, _config.GracePeriodSeconds);
                    AppLogger.Log("Monitor", string.Format("Unplugged at {0}% (<= {1}%). Starting {2}s grace countdown...", pct, _config.BatteryThresholdPercent, _graceCountdown), _config.EnableLogging);
                    if (_config.NotifyBeforeSleep && _trayIcon != null && Visibility != Visibility.Visible && _graceCountdown >= 3)
                    {
                        _trayIcon.ShowBalloonTip(4000, "PowerGuard — Low Battery", string.Format("Battery at {0}%. Sleeping in {1}s — click to cancel.", pct, _graceCountdown), Forms.ToolTipIcon.Warning);
                    }
                    SyncCountdownTimerState();
                }

                if (_graceCountdown > 0)
                {
                    _ovStatusPill.Visibility = Visibility.Collapsed;
                    _btnCancelSleep.Visibility = Visibility.Visible;
                    _btnCancelSleep.Content = "Cancel Sleep (" + _graceCountdown + "s)";
                    _sidebarPulseDot.Fill = Theme.AccentRose;
                    _sidebarStatusText.Text = "Sleeping in " + _graceCountdown + "s";
                    if (!fromKernelEvent) _graceCountdown--;
                    SyncCountdownTimerState();
                    return;
                }

                _graceCountdown = -1;
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                AppLogger.Log("Monitor", string.Format("Entering {0} (Unplugged, Battery={1}%).", PowerEngine.IsModernStandby() ? "Modern Standby (S0)" : "Sleep (S3)", pct), _config.EnableLogging);
                _keepAwakeActive = false;
                bool isModern = PowerEngine.TriggerSleep(new WindowInteropHelper(this).Handle, pct);
                if (isModern)
                {
                    _inModernStandbySleep = true;
                    _sleepStartInputTick = PowerEngine.GetLastInputTick();
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                    SyncCountdownTimerState();
                }
                else OnSystemResumed("S3Resume");
            }
            else
            {
                _graceCountdown = -1;
                SetLiveStatus("Sleep <= " + _config.BatteryThresholdPercent + "%", Theme.PillAmberBg, Theme.AccentAmber);
                SyncCountdownTimerState();
            }
        }
    }
}
