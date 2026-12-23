using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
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
        private bool _isLoadingUi;
        private bool _isExiting;
        private bool _trayHintShown;
        private bool _keepAwakeActive;
        private string _keepAwakeAppliedMode = string.Empty;
        private bool _inModernStandbySleep;
        private uint _sleepStartInputTick;
        private int _graceCountdown = -1;
        private DateTime _cooldownUntil = DateTime.MinValue;
        private DateTime _snoozeUntil = DateTime.MinValue;
        private int _testSleepCountdown = -1;
        private bool _lidOpen = true;
        private bool _energySaverOn;
        private int _displayState = 1; // 0=Off, 1=On, 2=Dimmed
        private string _lastTrayKey = string.Empty;

        // Native kernel power event subscription (zero idle polling!)
        private PowerNotificationRegistration _powerReg;
        private HwndSource _hwndSource;

        // Timers: _countdownTimer ONLY runs during active countdowns; _uiTimer ONLY runs while window is visible!
        private DispatcherTimer _countdownTimer;
        private DispatcherTimer _uiTimer;
        private DispatcherTimer _sliderSaveTimer;
        private DispatcherTimer _toastTimer;

        // Battery sparkline history (up to 60 points)
        private readonly List<double> _batteryHistory = new List<double>();
        private DateTime _lastHistorySample = DateTime.MinValue;

        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayToggleAutoSleep;
        private Forms.ToolStripMenuItem _traySnoozeMenu;

        // Tabs
        private RadioButton _tabControlsBtn;
        private RadioButton _tabHealthBtn;
        private RadioButton _tabActivityBtn;
        private UIElement _controlsView;
        private UIElement _healthView;
        private UIElement _activityView;

        // Hero UI
        private Border _heroIconCircle;
        private System.Windows.Shapes.Path _heroIconPath;
        private TextBlock _txtPercent;
        private TextBlock _txtPowerSource;
        private TextBlock _txtSubTelemetry;
        private Border _statusPill;
        private TextBlock _txtStatusPill;
        private Button _btnCancelSleep;
        private Button _btnSnooze;
        private Grid _batteryTrack;
        private Border _batteryFill;
        private Border _thresholdMarker;

        // Controls tab
        private CheckBox _chkAutoSleep;
        private Slider _sldThreshold;
        private TextBlock _txtThresholdPill;
        private List<RadioButton> _gracePills = new List<RadioButton>();
        private UIElement _sleepSubPanel;

        private CheckBox _chkAutoWake;
        private CheckBox _chkOnlyWakeIfScript;
        private CheckBox _chkKeepAwakeAC;
        private List<RadioButton> _keepModePills = new List<RadioButton>();
        private UIElement _keepModeRow;

        private CheckBox _chkRequirePassword;
        private List<RadioButton> _hibernatePills = new List<RadioButton>();
        private CheckBox _chkStartAtLogin;

        // Health tab
        private TextBlock _hModernStandby;
        private Border _hModernStandbyPill;
        private TextBlock _hWakeTask;
        private Border _hWakeTaskPill;
        private TextBlock _hHibernateDc;
        private Border _hHibernateDcPill;
        private TextBlock _hUnattendedAc;
        private Border _hUnattendedAcPill;
        private TextBlock _hPowerReq;
        private Border _hPowerReqPill;
        private TextBlock _hLockPolicy;
        private Border _hLockPolicyPill;
        private TextBlock _telCapacity;
        private TextBlock _telWatts;
        private TextBlock _telLidSaver;
        private TextBlock _telRam;
        private Button _btnTestSleep;

        // Activity tab
        private TextBlock _statOutageCount;
        private TextBlock _statLastDuration;
        private TextBlock _statLastDelta;
        private Canvas _sparkCanvas;
        private Polyline _sparkLine;
        private Polygon _sparkFill;
        private TextBlock _txtSparkCaption;
        private TextBox _txtLog;

        // Footer
        private TextBlock _txtToast;

        // Fluent Windows 11 Dark Palette
        private static readonly MediaBrush BgCanvas     = Freeze(new MediaSolidBrush(MediaColor.FromRgb(13, 17, 23)));    // #0D1117
        private static readonly MediaBrush BgSurface    = Freeze(new MediaSolidBrush(MediaColor.FromRgb(22, 27, 34)));    // #161B22
        private static readonly MediaBrush BgInset      = Freeze(new MediaSolidBrush(MediaColor.FromRgb(13, 17, 23)));    // #0D1117
        private static readonly MediaBrush BorderSubtle = Freeze(new MediaSolidBrush(MediaColor.FromRgb(38, 45, 56)));    // #262D38
        private static readonly MediaBrush DividerLine  = Freeze(new MediaSolidBrush(MediaColor.FromRgb(33, 38, 45)));    // #21262D
        private static readonly MediaBrush TextMain     = Freeze(new MediaSolidBrush(MediaColor.FromRgb(240, 246, 252))); // #F0F6FC
        private static readonly MediaBrush TextSub      = Freeze(new MediaSolidBrush(MediaColor.FromRgb(139, 148, 158))); // #8B949E
        private static readonly MediaBrush AccentBlue   = Freeze(new MediaSolidBrush(MediaColor.FromRgb(59, 130, 246)));  // #3B82F6
        private static readonly MediaBrush AccentGreen  = Freeze(new MediaSolidBrush(MediaColor.FromRgb(16, 185, 129)));  // #10B981
        private static readonly MediaBrush AccentAmber  = Freeze(new MediaSolidBrush(MediaColor.FromRgb(245, 158, 11)));  // #F59E0B
        private static readonly MediaBrush AccentRed    = Freeze(new MediaSolidBrush(MediaColor.FromRgb(239, 68, 68)));   // #EF4444

        private static readonly MediaBrush PillGreenBg  = Freeze(new MediaSolidBrush(MediaColor.FromRgb(13, 42, 34)));
        private static readonly MediaBrush PillBlueBg   = Freeze(new MediaSolidBrush(MediaColor.FromRgb(18, 36, 62)));
        private static readonly MediaBrush PillAmberBg  = Freeze(new MediaSolidBrush(MediaColor.FromRgb(46, 34, 15)));
        private static readonly MediaBrush PillRedBg    = Freeze(new MediaSolidBrush(MediaColor.FromRgb(54, 20, 24)));
        private static readonly MediaBrush PillGrayBg   = Freeze(new MediaSolidBrush(MediaColor.FromRgb(33, 38, 45)));

        private Style _toggleStyle;
        private Style _sliderStyle;
        private Style _segmentPillStyle;
        private Style _tabPillStyle;
        private Style _ghostBtnStyle;
        private Style _primaryBtnStyle;
        private Style _dangerBtnStyle;
        private Style _thinScrollBarStyle;

        private static MediaSolidBrush Freeze(MediaSolidBrush b)
        {
            b.Freeze();
            return b;
        }

        public MainWindow(bool startHiddenInTray)
        {
            _config = AppConfig.Load();

            Title = "PowerGuard";
            Width = 544;
            Height = 758;
            MinWidth = 510;
            MinHeight = 680;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgCanvas;
            Foreground = TextMain;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            BuildStyles();
            BuildUi();
            SetupTrayIcon();
            ApplyWindowIcon();

            SourceInitialized += MainWindow_SourceInitialized;
            Closing += MainWindow_Closing;
            IsVisibleChanged += MainWindow_IsVisibleChanged;

            // Event-driven architecture:
            // - _countdownTimer ONLY runs during active grace countdown / snooze / test-sleep (0 wakeups otherwise!)
            // - _uiTimer ONLY runs while window is visible to refresh live Watts / RAM / Sparkline (0 wakeups in tray!)
            _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _countdownTimer.Tick += CountdownTimer_Tick;

            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _uiTimer.Tick += delegate
            {
                if (Visibility == Visibility.Visible)
                {
                    EvaluatePowerState(false);
                    if (_healthView.Visibility == Visibility.Visible) RefreshHealthTelemetry();
                    if (_activityView.Visibility == Visibility.Visible) RefreshActivityView();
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

            LoadImmediateState();
            RefreshTaskStatesAsync();

            AppLogger.Log("App", string.Format("PowerGuard v2.0 started (Event-Driven, ModernStandby={0}, Threshold={1}%, KeepAwake={2}/{3}).",
                PowerEngine.IsModernStandby(), _config.BatteryThresholdPercent, _config.KeepAwakeOnAC, _config.KeepAwakeMode), _config.EnableLogging);

            EvaluatePowerState(true);

            if (startHiddenInTray)
            {
                // Ensure HWND exists so WM_POWERBROADCAST notifications work even when starting hidden!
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
            PowerEngine.ApplyWindows11Chrome(hwnd);
            AttachPowerHooks(hwnd);
        }

        private void AttachPowerHooks(IntPtr hwnd)
        {
            if (_powerReg != null || hwnd == IntPtr.Zero) return;
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProcHook);
            }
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

                        if (hdr.PowerSetting == PowerEngine.GUID_ACDC_POWER_SOURCE)
                        {
                            // Instant (< 1ms) kernel notification on charger plug/unplug!
                            EvaluatePowerState(true);
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_BATTERY_PERCENTAGE_REMAINING)
                        {
                            // Instant kernel notification when battery % changes!
                            EvaluatePowerState(true);
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_CONSOLE_DISPLAY_STATE)
                        {
                            int prevDisplay = _displayState;
                            _displayState = hdr.Data; // 0=Off, 1=On, 2=Dimmed
                            if (prevDisplay == 0 && _displayState == 1 && _inModernStandbySleep)
                            {
                                OnSystemResumed("DisplayWake");
                            }
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_LIDSWITCH_STATE_CHANGE)
                        {
                            _lidOpen = (hdr.Data != 0);
                            if (Visibility == Visibility.Visible && _healthView.Visibility == Visibility.Visible) RefreshHealthTelemetry();
                        }
                        else if (hdr.PowerSetting == PowerEngine.GUID_POWER_SAVING_STATUS)
                        {
                            _energySaverOn = (hdr.Data != 0);
                            if (Visibility == Visibility.Visible && _healthView.Visibility == Visibility.Visible) RefreshHealthTelemetry();
                        }
                    }
                    catch
                    {
                    }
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

            // Record manual/non-AC wake session if WakeOnAC didn't already record it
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
                if (_healthView.Visibility == Visibility.Visible) RefreshHealthViewAsync();
                if (_activityView.Visibility == Visibility.Visible) RefreshActivityView();
            }
            else
            {
                // Zero UI polling in tray — kernel WM_POWERBROADCAST drives everything!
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

            SyncNativePowerSettingsToUi();
            RefreshTaskStatesAsync();
            EvaluatePowerState(false);
            if (_healthView.Visibility == Visibility.Visible) RefreshHealthViewAsync();
            if (_activityView.Visibility == Visibility.Visible) RefreshActivityView();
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

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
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
                    _trayIcon.ShowBalloonTip(2000, "PowerGuard", "Running event-driven in the system tray (0% idle CPU).", Forms.ToolTipIcon.Info);
                }
            }
        }

        private void BuildStyles()
        {
            string toggleXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='VerticalAlignment' Value='Center'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='CheckBox'>" +
                "        <Border x:Name='Track' Width='42' Height='22' CornerRadius='11' Background='#212834' BorderBrush='#343E4F' BorderThickness='1'>" +
                "          <Grid>" +
                "            <Ellipse x:Name='Thumb' Width='16' Height='16' Fill='#C9D1D9' HorizontalAlignment='Left' Margin='2,0,0,0'>" +
                "              <Ellipse.RenderTransform><TranslateTransform x:Name='ThumbShift' X='0'/></Ellipse.RenderTransform>" +
                "            </Ellipse>" +
                "          </Grid>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#58A6FF'/></Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'>" +
                "            <Setter TargetName='Track' Property='Background' Value='#2563EB'/>" +
                "            <Setter TargetName='Track' Property='BorderBrush' Value='#3B82F6'/>" +
                "            <Setter TargetName='Thumb' Property='Fill' Value='#FFFFFF'/>" +
                "            <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "              <DoubleAnimation Storyboard.TargetName='ThumbShift' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.13'>" +
                "                <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "              </DoubleAnimation>" +
                "            </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "            <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "              <DoubleAnimation Storyboard.TargetName='ThumbShift' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.13'>" +
                "                <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "              </DoubleAnimation>" +
                "            </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "          </Trigger>" +
                "          <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Track' Property='Opacity' Value='0.38'/></Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _toggleStyle = (Style)XamlReader.Parse(toggleXaml);

            string sliderXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Slider'>" +
                "        <Grid VerticalAlignment='Center' Height='22'>" +
                "          <Border Height='4' CornerRadius='2' Background='#262D38' VerticalAlignment='Center'/>" +
                "          <Track x:Name='PART_Track'>" +
                "            <Track.DecreaseRepeatButton>" +
                "              <RepeatButton Command='Slider.DecreaseLarge'>" +
                "                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                "                  <Border Height='4' CornerRadius='2' Background='#3B82F6' VerticalAlignment='Center'/>" +
                "                </ControlTemplate></RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.DecreaseRepeatButton>" +
                "            <Track.IncreaseRepeatButton>" +
                "              <RepeatButton Command='Slider.IncreaseLarge'>" +
                "                <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                "                  <Border Height='14' Background='Transparent'/>" +
                "                </ControlTemplate></RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.IncreaseRepeatButton>" +
                "            <Track.Thumb>" +
                "              <Thumb Width='16' Height='16'>" +
                "                <Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "                  <Ellipse x:Name='Dot' Width='16' Height='16' Fill='#F0F6FC' Stroke='#3B82F6' StrokeThickness='2.5'/>" +
                "                  <ControlTemplate.Triggers>" +
                "                    <Trigger Property='IsMouseOver' Value='True'>" +
                "                      <Setter TargetName='Dot' Property='Fill' Value='#FFFFFF'/>" +
                "                      <Setter TargetName='Dot' Property='Stroke' Value='#60A5FA'/>" +
                "                      <Setter TargetName='Dot' Property='StrokeThickness' Value='3'/>" +
                "                    </Trigger>" +
                "                  </ControlTemplate.Triggers>" +
                "                </ControlTemplate></Thumb.Template>" +
                "              </Thumb>" +
                "            </Track.Thumb>" +
                "          </Track>" +
                "        </Grid>" +
                "        <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.38'/></Trigger></ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _sliderStyle = (Style)XamlReader.Parse(sliderXaml);

            string segPillXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='Foreground' Value='#8B949E'/>" +
                "  <Setter Property='FontSize' Value='11.5'/>" +
                "  <Setter Property='FontWeight' Value='Medium'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='RadioButton'>" +
                "        <Border x:Name='Bd' Background='Transparent' CornerRadius='5' Padding='9,3.5'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#212834'/><Setter Property='Foreground' Value='#F0F6FC'/></Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'><Setter TargetName='Bd' Property='Background' Value='#2563EB'/><Setter Property='Foreground' Value='#FFFFFF'/><Setter Property='FontWeight' Value='SemiBold'/></Trigger>" +
                "          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.38'/></Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _segmentPillStyle = (Style)XamlReader.Parse(segPillXaml);

            string tabPillXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='Foreground' Value='#8B949E'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='RadioButton'>" +
                "        <Border x:Name='Bd' Background='Transparent' CornerRadius='6' Padding='11,4.5'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='#F0F6FC'/></Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'><Setter TargetName='Bd' Property='Background' Value='#262D38'/><Setter Property='Foreground' Value='#F0F6FC'/></Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _tabPillStyle = (Style)XamlReader.Parse(tabPillXaml);

            string ghostBtnXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#161B22'/>" +
                "  <Setter Property='Foreground' Value='#C9D1D9'/>" +
                "  <Setter Property='Padding' Value='11,5'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Button'>" +
                "        <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='#262D38' BorderThickness='1' CornerRadius='6' Padding='{TemplateBinding Padding}'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#212834'/><Setter TargetName='Bd' Property='BorderBrush' Value='#3B4554'/><Setter Property='Foreground' Value='#FFFFFF'/></Trigger>" +
                "          <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Background' Value='#2B3342'/></Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _ghostBtnStyle = (Style)XamlReader.Parse(ghostBtnXaml);

            string primaryBtnXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#2563EB'/>" +
                "  <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "  <Setter Property='Padding' Value='13,6'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Button'>" +
                "        <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='7' Padding='{TemplateBinding Padding}'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#3B82F6'/></Trigger>" +
                "          <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Background' Value='#1D4ED8'/></Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _primaryBtnStyle = (Style)XamlReader.Parse(primaryBtnXaml);

            string dangerBtnXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#DC2626'/>" +
                "  <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "  <Setter Property='Padding' Value='12,4.5'/>" +
                "  <Setter Property='FontSize' Value='11.5'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Button'>" +
                "        <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='11' Padding='{TemplateBinding Padding}'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#EF4444'/></Trigger></ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _dangerBtnStyle = (Style)XamlReader.Parse(dangerBtnXaml);

            string scrollXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "  <Setter Property='Width' Value='7'/>" +
                "  <Setter Property='MinWidth' Value='7'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='ScrollBar'>" +
                "        <Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "            <Border Background='#30363D' CornerRadius='3.5' Margin='1'/>" +
                "          </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "        </Track>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _thinScrollBarStyle = (Style)XamlReader.Parse(scrollXaml);
        }

        private void BuildUi()
        {
            Grid rootGrid = new Grid { Margin = new Thickness(18, 10, 18, 14) };
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = rootGrid;

            // 1. HEADER BAR
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border logoBadge = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = PillBlueBg,
                BorderBrush = AccentBlue,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                Child = CreateIcon("M13,2 L4,14 H11 L10,22 L19,10 H12 Z", AccentBlue, 15)
            };
            brand.Children.Add(logoBadge);

            StackPanel brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };
            titleLine.Children.Add(new TextBlock { Text = "PowerGuard", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = TextMain });
            Border verBadge = new Border { Background = PillGrayBg, CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            verBadge.Child = new TextBlock { Text = "v2.0", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = TextSub };
            titleLine.Children.Add(verBadge);
            brandText.Children.Add(titleLine);
            brand.Children.Add(brandText);
            header.Children.Add(brand);

            // 3-Tab Segmented Switcher
            Border tabShell = new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(2)
            };
            StackPanel tabRow = new StackPanel { Orientation = Orientation.Horizontal };
            _tabControlsBtn = new RadioButton { Content = "Controls", GroupName = "MainTabs", Style = _tabPillStyle, IsChecked = true };
            _tabHealthBtn = new RadioButton { Content = "Health", GroupName = "MainTabs", Style = _tabPillStyle };
            _tabActivityBtn = new RadioButton { Content = "Activity", GroupName = "MainTabs", Style = _tabPillStyle };
            _tabControlsBtn.Checked += delegate { SwitchTab(0); };
            _tabHealthBtn.Checked += delegate { SwitchTab(1); };
            _tabActivityBtn.Checked += delegate { SwitchTab(2); };
            tabRow.Children.Add(_tabControlsBtn);
            tabRow.Children.Add(_tabHealthBtn);
            tabRow.Children.Add(_tabActivityBtn);
            tabShell.Child = tabRow;
            Grid.SetColumn(tabShell, 1);
            header.Children.Add(tabShell);
            rootGrid.Children.Add(header);

            // 2. HERO BATTERY TELEMETRY CARD
            Border heroCard = new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15, 11, 15, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel heroStack = new StackPanel();
            Grid heroTop = new Grid();
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _heroIconCircle = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(21),
                Background = PillGreenBg,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _heroIconPath = CreateIcon("M13,2 L4,14 H11 L10,22 L19,10 H12 Z", AccentGreen, 20);
            _heroIconCircle.Child = _heroIconPath;
            heroTop.Children.Add(_heroIconCircle);

            StackPanel heroMid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel topLine = new StackPanel { Orientation = Orientation.Horizontal };
            _txtPercent = new TextBlock { Text = "--%", FontSize = 27, FontWeight = FontWeights.Bold, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 9, 0) };
            _txtPowerSource = new TextBlock { Text = "Checking...", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) };
            topLine.Children.Add(_txtPercent);
            topLine.Children.Add(_txtPowerSource);
            heroMid.Children.Add(topLine);

            _txtSubTelemetry = new TextBlock { Text = "Reading kernel battery telemetry...", FontSize = 11, Foreground = TextSub, Margin = new Thickness(0, 1, 0, 0) };
            heroMid.Children.Add(_txtSubTelemetry);
            Grid.SetColumn(heroMid, 1);
            heroTop.Children.Add(heroMid);

            StackPanel rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusPill = new Border { Background = PillGreenBg, CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center };
            _txtStatusPill = new TextBlock { Text = "Active", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AccentGreen };
            _statusPill.Child = _txtStatusPill;

            _btnCancelSleep = new Button { Content = "Cancel Sleep", Style = _dangerBtnStyle, Visibility = Visibility.Collapsed };
            _btnCancelSleep.Click += delegate
            {
                _graceCountdown = -1;
                _testSleepCountdown = -1;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(30, _config.PostWakeCooldownSeconds));
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                _statusPill.Visibility = Visibility.Visible;
                AppLogger.Log("Monitor", "Sleep cancelled by user.", _config.EnableLogging);
                ShowToast("Sleep cancelled");
                EvaluatePowerState(false);
                SyncCountdownTimerState();
            };

            rightControls.Children.Add(_statusPill);
            rightControls.Children.Add(_btnCancelSleep);
            Grid.SetColumn(rightControls, 2);
            heroTop.Children.Add(rightControls);
            heroStack.Children.Add(heroTop);

            _batteryTrack = new Grid { Height = 6, Margin = new Thickness(0, 10, 0, 0) };
            _batteryTrack.SizeChanged += delegate { UpdateBatteryBarVisuals(PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent)); };
            _batteryTrack.Children.Add(new Border { Background = BgInset, CornerRadius = new CornerRadius(3) });
            _batteryFill = new Border { Background = AccentGreen, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            _batteryTrack.Children.Add(_batteryFill);
            _thresholdMarker = new Border { Width = 2, Height = 10, Background = TextMain, Opacity = 0.75, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            _batteryTrack.Children.Add(_thresholdMarker);
            heroStack.Children.Add(_batteryTrack);

            heroCard.Child = heroStack;
            Grid.SetRow(heroCard, 1);
            rootGrid.Children.Add(heroCard);

            // 3. BODY HOST
            Grid bodyHost = new Grid();
            Grid.SetRow(bodyHost, 2);
            rootGrid.Children.Add(bodyHost);

            _controlsView = BuildControlsTab();
            _healthView = BuildHealthTab();
            _activityView = BuildActivityTab();
            _healthView.Visibility = Visibility.Collapsed;
            _activityView.Visibility = Visibility.Collapsed;

            bodyHost.Children.Add(_controlsView);
            bodyHost.Children.Add(_healthView);
            bodyHost.Children.Add(_activityView);

            // 4. FOOTER BAR
            Grid footer = new Grid { Margin = new Thickness(2, 2, 2, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtToast = new TextBlock { FontSize = 11.5, Foreground = AccentBlue, VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(_txtToast);

            StackPanel footerBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _btnSnooze = new Button { Content = "Snooze 1h", Style = _ghostBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            _btnSnooze.Click += delegate
            {
                if (DateTime.Now < _snoozeUntil)
                {
                    SetSnoozeMinutes(0);
                }
                else
                {
                    SetSnoozeMinutes(60);
                }
            };
            Button btnTray = new Button { Content = "Minimize to Tray", Style = _ghostBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnTray.Click += delegate { Visibility = Visibility.Hidden; ShowInTaskbar = false; };
            Button btnExit = new Button { Content = "Exit", Style = _ghostBtnStyle };
            btnExit.Click += delegate { ExitApplication(); };

            footerBtns.Children.Add(_btnSnooze);
            footerBtns.Children.Add(btnTray);
            footerBtns.Children.Add(btnExit);
            Grid.SetColumn(footerBtns, 1);
            footer.Children.Add(footerBtns);

            Grid.SetRow(footer, 3);
            rootGrid.Children.Add(footer);
        }

        private UIElement BuildControlsTab()
        {
            StackPanel stack = new StackPanel();

            // Card A: Auto-Sleep
            StackPanel sleepCard = new StackPanel();
            _chkAutoSleep = new CheckBox { Style = _toggleStyle };
            _chkAutoSleep.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.AutoSleepEnabled = (_chkAutoSleep.IsChecked == true);
                _graceCountdown = -1;
                _snoozeUntil = DateTime.MinValue;
                _config.Save();
                UpdateSleepSubState();
                AppLogger.Log("Config", "Auto-Sleep " + (_config.AutoSleepEnabled ? "enabled" : "disabled") + ".", _config.EnableLogging);
                ShowToast(_config.AutoSleepEnabled ? "Auto-Sleep enabled" : "Auto-Sleep paused");
                EvaluatePowerState(false);
                SyncCountdownTimerState();
            };
            sleepCard.Children.Add(MakeSettingRow("Auto-Sleep on Low Battery", "Enter Modern Standby when unplugged at threshold", _chkAutoSleep));

            StackPanel sleepSub = new StackPanel();
            _sleepSubPanel = sleepSub;
            sleepSub.Children.Add(MakeDivider());

            Grid threshTop = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            threshTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            threshTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            threshTop.Children.Add(new TextBlock { Text = "Battery Sleep Threshold", FontSize = 12.5, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });

            Border threshBadge = new Border { Background = PillBlueBg, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2) };
            _txtThresholdPill = new TextBlock { Text = "30%", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = AccentBlue };
            threshBadge.Child = _txtThresholdPill;
            Grid.SetColumn(threshBadge, 1);
            threshTop.Children.Add(threshBadge);
            sleepSub.Children.Add(threshTop);

            _sldThreshold = new Slider { Minimum = 5, Maximum = 95, TickFrequency = 1, IsSnapToTickEnabled = true, Style = _sliderStyle, Margin = new Thickness(0, 1, 0, 4) };
            _sldThreshold.ValueChanged += delegate
            {
                int val = (int)Math.Round(_sldThreshold.Value);
                _txtThresholdPill.Text = val + "%";
                UpdateThresholdMarker(val);
                if (_isLoadingUi) return;
                _config.BatteryThresholdPercent = val;
                _sliderSaveTimer.Stop();
                _sliderSaveTimer.Start();
            };
            sleepSub.Children.Add(_sldThreshold);

            FrameworkElement graceSelector = MakeSegmentedControl("GraceGroup", new string[] { "5s", "10s", "15s", "30s" }, new int[] { 5, 10, 15, 30 }, _gracePills, delegate(int val)
            {
                if (_isLoadingUi) return;
                _config.GracePeriodSeconds = val;
                _config.Save();
                AppLogger.Log("Config", "Grace delay set to " + val + "s.", _config.EnableLogging);
                ShowToast("Grace delay: " + val + "s");
            });
            sleepSub.Children.Add(MakeSettingRow("Flicker Grace Delay", "Ignore brief unplugs before sleeping", graceSelector));
            sleepCard.Children.Add(sleepSub);
            stack.Children.Add(MakeCard(sleepCard));

            // Card B: Wake & Keep-Awake
            StackPanel wakeCard = new StackPanel();
            _chkAutoWake = new CheckBox { Style = _toggleStyle };
            _chkAutoWake.Click += delegate
            {
                if (_isLoadingUi) return;
                bool enable = (_chkAutoWake.IsChecked == true);
                _config.AutoWakeEnabled = enable;
                _config.Save();
                _chkOnlyWakeIfScript.IsEnabled = enable;
                ShowToast("Updating wake task...");
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.SetWakeOnACTask(enable, exePath);
                    AppLogger.Log("Config", "Auto-Wake on AC " + (enable ? "enabled" : "disabled") + (ok ? "." : " (failed)."), _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Auto-Wake " + (enable ? "ON" : "OFF")) : "Task update failed"); }));
                });
            };
            wakeCard.Children.Add(MakeSettingRow("Auto-Wake When Charger Reconnects", "Wake from Modern Standby on AC power return", _chkAutoWake));
            wakeCard.Children.Add(MakeDivider());

            _chkOnlyWakeIfScript = new CheckBox { Style = _toggleStyle };
            _chkOnlyWakeIfScript.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.OnlyWakeIfSleptByScript = (_chkOnlyWakeIfScript.IsChecked == true);
                _config.Save();
                ShowToast(_config.OnlyWakeIfSleptByScript ? "Wake only after auto-sleep" : "Wake on any AC reconnect");
            };
            wakeCard.Children.Add(MakeSettingRow("Only Wake After Auto-Sleep", "Skip auto-wake if you slept manually", _chkOnlyWakeIfScript));
            wakeCard.Children.Add(MakeDivider());

            _chkKeepAwakeAC = new CheckBox { Style = _toggleStyle };
            _chkKeepAwakeAC.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.KeepAwakeOnAC = (_chkKeepAwakeAC.IsChecked == true);
                _config.Save();
                UpdateKeepModeState();
                AppLogger.Log("Config", "Keep Awake on AC " + (_config.KeepAwakeOnAC ? "enabled" : "disabled") + ".", _config.EnableLogging);
                ShowToast(_config.KeepAwakeOnAC ? "Keep-Awake on AC: ON" : "Keep-Awake on AC: OFF");
                EvaluatePowerState(false);
            };
            wakeCard.Children.Add(MakeSettingRow("Keep Awake While Plugged In", "Hold kernel PowerRequest so apps never pause on AC", _chkKeepAwakeAC));

            FrameworkElement keepModeSelector = MakeSegmentedControl("KeepModeGroup", new string[] { "Screen + CPU", "Background" }, new int[] { 0, 1 }, _keepModePills, delegate(int modeIdx)
            {
                if (_isLoadingUi) return;
                _config.KeepAwakeMode = (modeIdx == 1) ? "Execution" : "Display";
                _config.Save();
                AppLogger.Log("Config", "Keep-Awake mode set to " + _config.KeepAwakeMode + ".", _config.EnableLogging);
                ShowToast(modeIdx == 1 ? "Background execution mode" : "Full screen + CPU mode");
                EvaluatePowerState(false);
            });
            _keepModeRow = MakeSettingRow("Keep-Awake Mode", "Screen + CPU blocks standby; Background lets screen dim", keepModeSelector);
            ((Grid)_keepModeRow).Margin = new Thickness(0, 6, 0, 1);
            wakeCard.Children.Add(_keepModeRow);
            stack.Children.Add(MakeCard(wakeCard));

            // Card C: Windows Power & Security
            StackPanel winCard = new StackPanel();
            _chkRequirePassword = new CheckBox { Style = _toggleStyle };
            _chkRequirePassword.Click += delegate
            {
                if (_isLoadingUi) return;
                bool desired = (_chkRequirePassword.IsChecked == true);
                _chkRequirePassword.IsEnabled = false;
                ShowToast("Updating Windows wake lock...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err;
                    bool ok = PowerEngine.SetRequirePasswordOnWake(desired, out err);
                    bool actual = PowerEngine.GetRequirePasswordOnWake();
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _isLoadingUi = true;
                        _chkRequirePassword.IsChecked = actual;
                        _isLoadingUi = false;
                        _chkRequirePassword.IsEnabled = true;
                        if (ok)
                        {
                            AppLogger.Log("Windows", "Require password on wakeup: " + (actual ? "YES" : "NO") + ".", _config.EnableLogging);
                            ShowToast("Password on wake: " + (actual ? "YES" : "NO"));
                        }
                        else
                        {
                            ShowToast(err ?? "Permission cancelled");
                        }
                    }));
                });
            };
            winCard.Children.Add(MakeSettingRow("Require Password on Wakeup", "Updates CONSOLELOCK + Modern Standby DelayLock", _chkRequirePassword));
            winCard.Children.Add(MakeDivider());

            FrameworkElement hibSelector = MakeSegmentedControl("HibGroup", new string[] { "Never", "15m", "30m", "1h", "2h" }, new int[] { 0, 15, 30, 60, 120 }, _hibernatePills, delegate(int mins)
            {
                if (_isLoadingUi) return;
                string lbl = (mins == 0) ? "Never" : (mins >= 60 ? (mins / 60) + "h" : mins + "m");
                ShowToast("Setting battery hibernate: " + lbl + "...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.SetBatteryHibernateMinutes(mins);
                    AppLogger.Log("Windows", "Battery Hibernate-After set to " + lbl + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Battery hibernate: " + lbl) : "Failed to update"); }));
                });
            });
            winCard.Children.Add(MakeSettingRow("Battery Hibernate Timeout", "Never keeps Sleep wakeable (15% safety stays ON)", hibSelector));
            winCard.Children.Add(MakeDivider());

            _chkStartAtLogin = new CheckBox { Style = _toggleStyle };
            _chkStartAtLogin.Click += delegate
            {
                if (_isLoadingUi) return;
                bool enable = (_chkStartAtLogin.IsChecked == true);
                ShowToast("Updating startup task...");
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.SetStartupTask(enable, exePath);
                    AppLogger.Log("Config", "Start at Windows login " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate { ShowToast(ok ? ("Login startup " + (enable ? "ON" : "OFF")) : "Startup update failed"); }));
                });
            };
            winCard.Children.Add(MakeSettingRow("Launch at Windows Login", "Starts silently in tray via Task Scheduler COM", _chkStartAtLogin));
            stack.Children.Add(MakeCard(winCard));

            return stack;
        }

        private UIElement BuildHealthTab()
        {
            StackPanel stack = new StackPanel();

            // Diagnostics Checklist Card
            StackPanel diag = new StackPanel();
            diag.Children.Add(new TextBlock { Text = "WAKE-ON-AC READINESS CHECKS", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = AccentBlue, Margin = new Thickness(0, 0, 0, 8) });
            diag.Children.Add(MakeHealthRow("Modern Standby (S0 Low Power Idle)", "Kernel stays responsive to AC attach while sleeping", out _hModernStandbyPill, out _hModernStandby));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeHealthRow("Wake-on-AC Task (Kernel-Power 105)", "Scheduled Task with WakeToRun triggers PowerGuard --wake", out _hWakeTaskPill, out _hWakeTask));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeHealthRow("Battery Hibernate Timeout", "Must be Never so outages don't drop into un-wakeable S4", out _hHibernateDcPill, out _hHibernateDc));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeHealthRow("AC Unattended Sleep Timeout", "Must be Never so Windows won't re-sleep 2 min after wake", out _hUnattendedAcPill, out _hUnattendedAc));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeHealthRow("Named Kernel PowerRequest", "Modern PowerCreateRequest visible in powercfg /requests", out _hPowerReqPill, out _hPowerReq));
            diag.Children.Add(MakeDivider());
            diag.Children.Add(MakeHealthRow("Wakeup Lock Policy", "CONSOLELOCK + Modern Standby DelayLockInterval sync", out _hLockPolicyPill, out _hLockPolicy));
            stack.Children.Add(MakeCard(diag));

            // Live Hardware Telemetry Grid
            Grid telGrid = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            for (int i = 0; i < 4; i++) telGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            telGrid.Children.Add(MakeStatCard("CAPACITY", "-- Wh", out _telCapacity, new Thickness(0, 0, 6, 0)));
            Border c2 = MakeStatCard("POWER RATE", "-- W", out _telWatts, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(c2, 1); telGrid.Children.Add(c2);
            Border c3 = MakeStatCard("LID / SAVER", "Open · Off", out _telLidSaver, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(c3, 2); telGrid.Children.Add(c3);
            Border c4 = MakeStatCard("APP RAM", "-- MB", out _telRam, new Thickness(6, 0, 0, 0));
            Grid.SetColumn(c4, 3); telGrid.Children.Add(c4);
            stack.Children.Add(telGrid);

            // Action Buttons Card
            Grid actGrid = new Grid();
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel actText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            actText.Children.Add(new TextBlock { Text = "Quick Diagnostics & Repair", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextMain });
            actText.Children.Add(new TextBlock { Text = "Auto-fix Windows power settings or test Modern Standby", FontSize = 11, Foreground = TextSub, Margin = new Thickness(0, 1, 0, 0) });
            actGrid.Children.Add(actText);

            StackPanel actBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnFix = new Button { Content = "Optimize All", Style = _primaryBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnFix.Click += delegate
            {
                ShowToast("Optimizing Windows settings...");
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = PowerEngine.OptimizeAllForWakeOnAC(exePath);
                    AppLogger.Log("Health", "OptimizeAllForWakeOnAC executed (success=" + ok + ").", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        SyncNativePowerSettingsToUi();
                        RefreshTaskStatesAsync();
                        RefreshHealthViewAsync();
                        ShowToast(ok ? "All settings optimized" : "Partial optimization — check log");
                    }));
                });
            };

            _btnTestSleep = new Button { Content = "Test Sleep (3s)", Style = _ghostBtnStyle };
            _btnTestSleep.Click += delegate
            {
                if (_testSleepCountdown > 0)
                {
                    _testSleepCountdown = -1;
                    _btnTestSleep.Content = "Test Sleep (3s)";
                    ShowToast("Test sleep cancelled");
                    SyncCountdownTimerState();
                    return;
                }
                _testSleepCountdown = 3;
                _btnTestSleep.Content = "Sleeping in 3s...";
                ShowToast("Entering Modern Standby in 3s — unplug/replug to test wake");
                SyncCountdownTimerState();
            };

            actBtns.Children.Add(btnFix);
            actBtns.Children.Add(_btnTestSleep);
            Grid.SetColumn(actBtns, 1);
            actGrid.Children.Add(actBtns);
            stack.Children.Add(MakeCard(actGrid));

            return stack;
        }

        private UIElement BuildActivityTab()
        {
            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Outage Stats
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Sparkline
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Log

            // Outage Stats Row
            Grid stats = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            stats.Children.Add(MakeStatCard("OUTAGES HANDLED", "0", out _statOutageCount, new Thickness(0, 0, 6, 0)));
            Border s2 = MakeStatCard("LAST OUTAGE", "None yet", out _statLastDuration, new Thickness(3, 0, 3, 0));
            Grid.SetColumn(s2, 1); stats.Children.Add(s2);
            Border s3 = MakeStatCard("LAST DRAIN", "--", out _statLastDelta, new Thickness(6, 0, 0, 0));
            Grid.SetColumn(s3, 2); stats.Children.Add(s3);
            grid.Children.Add(stats);

            // Live Battery Sparkline Card
            StackPanel sparkStack = new StackPanel();
            Grid sparkHdr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            sparkHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sparkHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sparkHdr.Children.Add(new TextBlock { Text = "BATTERY TREND", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = AccentBlue });
            _txtSparkCaption = new TextBlock { Text = "Live session", FontSize = 11, Foreground = TextSub };
            Grid.SetColumn(_txtSparkCaption, 1);
            sparkHdr.Children.Add(_txtSparkCaption);
            sparkStack.Children.Add(sparkHdr);

            Border sparkBox = new Border { Background = BgInset, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Height = 74, Padding = new Thickness(4) };
            _sparkCanvas = new Canvas { ClipToBounds = true };
            _sparkCanvas.SizeChanged += delegate { RedrawSparkline(); };

            System.Windows.Media.LinearGradientBrush fillGrad = new System.Windows.Media.LinearGradientBrush(
                MediaColor.FromArgb(80, 59, 130, 246),
                MediaColor.FromArgb(4, 59, 130, 246),
                new MediaPoint(0, 0), new MediaPoint(0, 1));
            fillGrad.Freeze();

            _sparkFill = new Polygon { Fill = fillGrad };
            _sparkLine = new Polyline { Stroke = AccentBlue, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            _sparkCanvas.Children.Add(_sparkFill);
            _sparkCanvas.Children.Add(_sparkLine);
            sparkBox.Child = _sparkCanvas;
            sparkStack.Children.Add(sparkBox);

            Border sparkCard = MakeCard(sparkStack);
            Grid.SetRow(sparkCard, 1);
            grid.Children.Add(sparkCard);

            // Log Viewer Card
            Grid logGrid = new Grid();
            logGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            logGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _txtLog = new TextBox
            {
                IsReadOnly = true,
                Background = BgInset,
                Foreground = TextSub,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11,
                Padding = new Thickness(9, 7, 9, 7),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                TextWrapping = TextWrapping.Wrap
            };
            _txtLog.Resources.Add(typeof(ScrollBar), _thinScrollBarStyle);
            logGrid.Children.Add(_txtLog);

            StackPanel logActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            Button btnFolder = new Button { Content = "Open Folder", Style = _ghostBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnFolder.Click += delegate { try { Process.Start("explorer.exe", AppConfig.BaseDir); } catch { } };
            Button btnClear = new Button { Content = "Clear Log", Style = _ghostBtnStyle };
            btnClear.Click += delegate { AppLogger.Clear(); RefreshActivityView(); ShowToast("Log cleared"); };
            logActions.Children.Add(btnFolder);
            logActions.Children.Add(btnClear);
            Grid.SetRow(logActions, 1);
            logGrid.Children.Add(logActions);

            Border logCard = MakeCard(logGrid);
            Grid.SetRow(logCard, 2);
            grid.Children.Add(logCard);

            return grid;
        }

        private void SwitchTab(int index)
        {
            if (_controlsView == null || _healthView == null || _activityView == null) return;
            _controlsView.Visibility = (index == 0) ? Visibility.Visible : Visibility.Collapsed;
            _healthView.Visibility = (index == 1) ? Visibility.Visible : Visibility.Collapsed;
            _activityView.Visibility = (index == 2) ? Visibility.Visible : Visibility.Collapsed;

            if (index == 1) RefreshHealthViewAsync();
            if (index == 2) RefreshActivityView();
        }

        private System.Windows.Shapes.Path CreateIcon(string pathData, MediaBrush fill, double size)
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Fill = fill,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private Border MakeCard(UIElement child)
        {
            return new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 9, 14, 9),
                Margin = new Thickness(0, 0, 0, 9),
                Child = child
            };
        }

        private Border MakeStatCard(string label, string initialValue, out TextBlock valueBlock, Thickness margin)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = TextSub });
            valueBlock = new TextBlock { Text = initialValue, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = TextMain, Margin = new Thickness(0, 3, 0, 0) };
            sp.Children.Add(valueBlock);
            return new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 8, 11, 9),
                Margin = margin,
                Child = sp
            };
        }

        private Grid MakeHealthRow(string title, string subtitle, out Border pill, out TextBlock pillText)
        {
            pillText = new TextBlock { Text = "Checking...", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = TextSub };
            pill = new Border { Background = PillGrayBg, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 3, 9, 3), Child = pillText };
            return MakeSettingRow(title, subtitle, pill);
        }

        private Border MakeDivider()
        {
            return new Border { Height = 1, Background = DividerLine, Margin = new Thickness(0, 5, 0, 5) };
        }

        private Grid MakeSettingRow(string title, string subtitle, FrameworkElement rightControl)
        {
            Grid g = new Grid { Margin = new Thickness(0, 1.5, 0, 1.5) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock { Text = title, FontSize = 12.8, FontWeight = FontWeights.SemiBold, Foreground = TextMain });
            left.Children.Add(new TextBlock { Text = subtitle, FontSize = 10.8, Foreground = TextSub, Margin = new Thickness(0, 1, 0, 0) });
            g.Children.Add(left);

            rightControl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(rightControl, 1);
            g.Children.Add(rightControl);
            return g;
        }

        private FrameworkElement MakeSegmentedControl(string groupName, string[] labels, int[] values, List<RadioButton> store, Action<int> onSelected)
        {
            Border shell = new Border
            {
                Background = BgInset,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2)
            };
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int capturedVal = values[i];
                RadioButton rb = new RadioButton { Content = labels[i], Tag = capturedVal, GroupName = groupName, Style = _segmentPillStyle };
                rb.Checked += delegate { onSelected(capturedVal); };
                store.Add(rb);
                row.Children.Add(rb);
            }
            shell.Child = row;
            return shell;
        }

        private void SelectPillByValue(List<RadioButton> pills, int value)
        {
            RadioButton closest = null;
            int minDiff = int.MaxValue;
            for (int i = 0; i < pills.Count; i++)
            {
                int v = (int)pills[i].Tag;
                if (v == value) { pills[i].IsChecked = true; return; }
                int diff = Math.Abs(v - value);
                if (diff < minDiff) { minDiff = diff; closest = pills[i]; }
            }
            if (closest != null) closest.IsChecked = true;
        }

        private void LoadImmediateState()
        {
            _isLoadingUi = true;
            try
            {
                _chkAutoSleep.IsChecked = _config.AutoSleepEnabled;
                _sldThreshold.Value = _config.BatteryThresholdPercent;
                _txtThresholdPill.Text = _config.BatteryThresholdPercent + "%";
                SelectPillByValue(_gracePills, _config.GracePeriodSeconds);

                _chkAutoWake.IsChecked = _config.AutoWakeEnabled;
                _chkOnlyWakeIfScript.IsChecked = _config.OnlyWakeIfSleptByScript;
                _chkOnlyWakeIfScript.IsEnabled = _config.AutoWakeEnabled;
                _chkKeepAwakeAC.IsChecked = _config.KeepAwakeOnAC;
                SelectPillByValue(_keepModePills, (_config.KeepAwakeMode == "Execution") ? 1 : 0);

                _chkStartAtLogin.IsChecked = true;

                UpdateSleepSubState();
                UpdateKeepModeState();
            }
            finally
            {
                _isLoadingUi = false;
            }

            SyncNativePowerSettingsToUi();
        }

        private void SyncNativePowerSettingsToUi()
        {
            bool reqPwd = PowerEngine.GetRequirePasswordOnWake();
            int hibMins = PowerEngine.GetBatteryHibernateMinutes();

            _isLoadingUi = true;
            try
            {
                _chkRequirePassword.IsChecked = reqPwd;
                SelectPillByValue(_hibernatePills, hibMins);
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        private void RefreshTaskStatesAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool startupOn = PowerEngine.IsScheduledTaskEnabled(PowerEngine.MonitorTaskName);
                bool wakeTaskOn = PowerEngine.IsScheduledTaskEnabled(PowerEngine.WakeTaskName);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isLoadingUi = true;
                    try
                    {
                        _chkStartAtLogin.IsChecked = startupOn;
                        _chkAutoWake.IsChecked = _config.AutoWakeEnabled && wakeTaskOn;
                        _chkOnlyWakeIfScript.IsEnabled = (_chkAutoWake.IsChecked == true);
                    }
                    finally
                    {
                        _isLoadingUi = false;
                    }
                }));
            });
        }

        private void RefreshHealthViewAsync()
        {
            RefreshHealthTelemetry();
            ThreadPool.QueueUserWorkItem(delegate
            {
                SystemHealthReport r = PowerEngine.GetHealthReport();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    SetHealthBadge(_hModernStandbyPill, _hModernStandby, r.IsModernStandby ? "Active (S0)" : "Classic S3", r.IsModernStandby ? PillGreenBg : PillAmberBg, r.IsModernStandby ? AccentGreen : AccentAmber);
                    SetHealthBadge(_hWakeTaskPill, _hWakeTask, r.WakeTaskEnabled ? "Armed" : "Disabled", r.WakeTaskEnabled ? PillGreenBg : PillRedBg, r.WakeTaskEnabled ? AccentGreen : AccentRed);
                    SetHealthBadge(_hHibernateDcPill, _hHibernateDc, (r.BatteryHibernateMinutes == 0) ? "Never (Optimal)" : (r.BatteryHibernateMinutes + "m (Limits Wake)"), (r.BatteryHibernateMinutes == 0) ? PillGreenBg : PillAmberBg, (r.BatteryHibernateMinutes == 0) ? AccentGreen : AccentAmber);
                    SetHealthBadge(_hUnattendedAcPill, _hUnattendedAc, (r.AcUnattendedSleepSeconds == 0) ? "Never (Optimal)" : (r.AcUnattendedSleepSeconds + "s"), (r.AcUnattendedSleepSeconds == 0) ? PillGreenBg : PillAmberBg, (r.AcUnattendedSleepSeconds == 0) ? AccentGreen : AccentAmber);

                    string reqMode = PowerEngine.ActivePowerRequestMode;
                    SetHealthBadge(_hPowerReqPill, _hPowerReq, (reqMode == "None") ? "Released (Battery)" : ("Holding (" + reqMode + ")"), (reqMode == "None") ? PillGrayBg : PillGreenBg, (reqMode == "None") ? TextSub : AccentGreen);

                    string lockLbl = r.RequirePasswordOnWake ? "Lock ON" : "Auto-Unlock (OFF)";
                    SetHealthBadge(_hLockPolicyPill, _hLockPolicy, lockLbl, r.RequirePasswordOnWake ? PillBlueBg : PillGreenBg, r.RequirePasswordOnWake ? AccentBlue : AccentGreen);
                }));
            });
        }

        private void RefreshHealthTelemetry()
        {
            BatteryTelemetry t = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            _telCapacity.Text = t.HasBattery
                ? string.Format("{0:0.0}/{1:0.0} Wh", t.RemainingCapacityMwh / 1000.0, t.MaxCapacityMwh / 1000.0)
                : "AC Only";
            _telWatts.Text = (Math.Abs(t.RateMw) > 200)
                ? string.Format("{0:+0.0;-0.0} W", t.Watts)
                : "0.0 W";
            _telLidSaver.Text = (_lidOpen ? "Open" : "Closed") + " · " + (_energySaverOn ? "Saver" : "Normal");
            double ramMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            _telRam.Text = string.Format("{0:0.0} MB", ramMb);
        }

        private void SetHealthBadge(Border pill, TextBlock text, string label, MediaBrush bg, MediaBrush fg)
        {
            pill.Background = bg;
            text.Text = label;
            text.Foreground = fg;
        }

        private void RefreshActivityView()
        {
            SleepSessionStore store = SleepSessionStore.Load();
            int count = store.Sessions.Count;
            _statOutageCount.Text = count.ToString();
            if (count > 0)
            {
                SleepSessionRecord last = store.Sessions[count - 1];
                _statLastDuration.Text = SleepSessionStore.FormatDuration(last.DurationSeconds);
                int delta = last.WakeBatteryPercent - last.SleepBatteryPercent;
                _statLastDelta.Text = string.Format("{0}% -> {1}% ({2:+0;-0;0}%)", last.SleepBatteryPercent, last.WakeBatteryPercent, delta);
            }
            else
            {
                _statLastDuration.Text = "None yet";
                _statLastDelta.Text = "--";
            }

            RedrawSparkline();
            _txtLog.Text = AppLogger.ReadRecent(60);
            _txtLog.ScrollToEnd();
        }

        private void RedrawSparkline()
        {
            if (_sparkCanvas == null || _batteryHistory.Count < 2)
            {
                return;
            }
            double w = _sparkCanvas.ActualWidth;
            double h = _sparkCanvas.ActualHeight;
            if (w <= 10 || h <= 10) return;

            PointCollection linePts = new PointCollection();
            PointCollection fillPts = new PointCollection();

            int n = _batteryHistory.Count;
            double minV = 100.0, maxV = 0.0;
            for (int i = 0; i < n; i++)
            {
                if (_batteryHistory[i] < minV) minV = _batteryHistory[i];
                if (_batteryHistory[i] > maxV) maxV = _batteryHistory[i];
            }
            // Keep clean visual span of at least 10%
            double span = Math.Max(10.0, maxV - minV);
            double bottomV = Math.Max(0.0, minV - span * 0.15);
            double topV = Math.Min(100.0, bottomV + span * 1.3);
            if (topV - bottomV < 5.0) { bottomV = 0; topV = 100; }

            fillPts.Add(new MediaPoint(0, h));
            for (int i = 0; i < n; i++)
            {
                double x = (i / (double)(n - 1)) * w;
                double norm = (_batteryHistory[i] - bottomV) / (topV - bottomV);
                double y = h - 4 - (norm * (h - 8));
                MediaPoint pt = new MediaPoint(x, y);
                linePts.Add(pt);
                fillPts.Add(pt);
            }
            fillPts.Add(new MediaPoint(w, h));

            _sparkLine.Points = linePts;
            _sparkFill.Points = fillPts;
            _txtSparkCaption.Text = string.Format("{0:0}% – {1:0}% ({2} samples)", minV, maxV, n);
        }

        private void UpdateSleepSubState()
        {
            bool on = _config.AutoSleepEnabled;
            _sleepSubPanel.IsEnabled = on;
            _sleepSubPanel.Opacity = on ? 1.0 : 0.42;
            if (_trayToggleAutoSleep != null) _trayToggleAutoSleep.Text = on ? "Pause Auto-Sleep" : "Resume Auto-Sleep";
        }

        private void UpdateKeepModeState()
        {
            bool on = _config.KeepAwakeOnAC;
            _keepModeRow.IsEnabled = on;
            _keepModeRow.Opacity = on ? 1.0 : 0.42;
        }

        private void SetSnoozeMinutes(int mins)
        {
            if (mins <= 0)
            {
                _snoozeUntil = DateTime.MinValue;
                _btnSnooze.Content = "Snooze 1h";
                AppLogger.Log("Monitor", "Snooze cleared — Auto-Sleep re-armed.", _config.EnableLogging);
                ShowToast("Snooze cleared");
            }
            else
            {
                _snoozeUntil = DateTime.Now.AddMinutes(mins);
                _graceCountdown = -1;
                _btnSnooze.Content = "Cancel Snooze";
                AppLogger.Log("Monitor", "Auto-Sleep snoozed for " + mins + " minutes.", _config.EnableLogging);
                ShowToast("Snoozed for " + mins + "m");
            }
            EvaluatePowerState(false);
            SyncCountdownTimerState();
        }

        private void ShowToast(string msg)
        {
            _txtToast.Text = msg;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void ApplyWindowIcon()
        {
            try
            {
                using (System.Drawing.Icon ico = CreateRingBadgeIcon(string.Empty, System.Drawing.Color.FromArgb(59, 130, 246), true))
                {
                    Icon = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch
            {
            }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.Text = "PowerGuard";
            _trayIcon.Icon = CreateRingBadgeIcon("--", System.Drawing.Color.FromArgb(16, 185, 129), false);
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ShowAndActivate(); };
            _trayIcon.BalloonTipClicked += delegate { ShowAndActivate(); };

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            Forms.ToolStripMenuItem openItem = new Forms.ToolStripMenuItem("Open PowerGuard");
            openItem.Font = new Font(openItem.Font, System.Drawing.FontStyle.Bold);
            openItem.Click += delegate { ShowAndActivate(); };

            _trayToggleAutoSleep = new Forms.ToolStripMenuItem(_config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep");
            _trayToggleAutoSleep.Click += delegate
            {
                _config.AutoSleepEnabled = !_config.AutoSleepEnabled;
                _graceCountdown = -1;
                _snoozeUntil = DateTime.MinValue;
                _config.Save();
                _isLoadingUi = true;
                _chkAutoSleep.IsChecked = _config.AutoSleepEnabled;
                _isLoadingUi = false;
                UpdateSleepSubState();
                EvaluatePowerState(false);
                SyncCountdownTimerState();
            };

            _traySnoozeMenu = new Forms.ToolStripMenuItem("Snooze Auto-Sleep");
            Forms.ToolStripMenuItem sn30 = new Forms.ToolStripMenuItem("30 minutes");
            sn30.Click += delegate { SetSnoozeMinutes(30); };
            Forms.ToolStripMenuItem sn60 = new Forms.ToolStripMenuItem("1 hour");
            sn60.Click += delegate { SetSnoozeMinutes(60); };
            Forms.ToolStripMenuItem sn120 = new Forms.ToolStripMenuItem("2 hours");
            sn120.Click += delegate { SetSnoozeMinutes(120); };
            Forms.ToolStripMenuItem snClr = new Forms.ToolStripMenuItem("Resume Now");
            snClr.Click += delegate { SetSnoozeMinutes(0); };
            _traySnoozeMenu.DropDownItems.Add(sn30);
            _traySnoozeMenu.DropDownItems.Add(sn60);
            _traySnoozeMenu.DropDownItems.Add(sn120);
            _traySnoozeMenu.DropDownItems.Add(new Forms.ToolStripSeparator());
            _traySnoozeMenu.DropDownItems.Add(snClr);

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("Exit PowerGuard");
            exitItem.Click += delegate { ExitApplication(); };

            menu.Items.Add(openItem);
            menu.Items.Add(_trayToggleAutoSleep);
            menu.Items.Add(_traySnoozeMenu);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);
            _trayIcon.ContextMenuStrip = menu;
        }

        private System.Drawing.Icon CreateRingBadgeIcon(string label, System.Drawing.Color accent, bool drawBolt)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(System.Drawing.Color.Transparent);

                using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(13, 17, 23)))
                using (System.Drawing.Pen border = new System.Drawing.Pen(accent, 2.5f))
                {
                    g.FillEllipse(bg, 1.5f, 1.5f, 29f, 29f);
                    g.DrawEllipse(border, 1.5f, 1.5f, 29f, 29f);
                }

                if (drawBolt)
                {
                    PointF[] bolt = new PointF[]
                    {
                        new PointF(18f, 6f), new PointF(10f, 17f), new PointF(16f, 17f),
                        new PointF(14f, 26f), new PointF(22f, 15f), new PointF(16f, 15f)
                    };
                    using (SolidBrush boltBrush = new SolidBrush(accent)) g.FillPolygon(boltBrush, bolt);
                }
                else
                {
                    float fontSize = (label.Length >= 3) ? 8.5f : 11f;
                    using (Font f = new Font("Segoe UI", fontSize, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush tb = new SolidBrush(System.Drawing.Color.FromArgb(245, 248, 252)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.DrawString(label, f, tb, new RectangleF(0, 1, 32, 31), sf);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    PowerEngine.DestroyIcon(hIcon);
                }
            }
        }

        private void SyncCountdownTimerState()
        {
            bool needsTick = (_graceCountdown >= 0)
                || (_testSleepCountdown > 0)
                || (DateTime.Now < _cooldownUntil)
                || (DateTime.Now < _snoozeUntil)
                || _inModernStandbySleep;

            if (needsTick)
            {
                if (!_countdownTimer.IsEnabled) _countdownTimer.Start();
            }
            else
            {
                if (_countdownTimer.IsEnabled) _countdownTimer.Stop();
            }
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            // Handle manual "Test Sleep (3s)" button
            if (_testSleepCountdown > 0)
            {
                _testSleepCountdown--;
                if (_testSleepCountdown > 0)
                {
                    _btnTestSleep.Content = "Sleeping in " + _testSleepCountdown + "s...";
                    return;
                }
                _testSleepCountdown = -1;
                _btnTestSleep.Content = "Test Sleep (3s)";
                BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
                AppLogger.Log("Health", "Running user-initiated Modern Standby test...", _config.EnableLogging);
                _keepAwakeActive = false;
                _inModernStandbySleep = PowerEngine.TriggerSleep(new WindowInteropHelper(this).Handle, snap.Percent);
                _sleepStartInputTick = PowerEngine.GetLastInputTick();
                SyncCountdownTimerState();
                return;
            }

            EvaluatePowerState(false);
            SyncCountdownTimerState();
        }

        private void UpdateThresholdMarker(int threshold)
        {
            double trackWidth = _batteryTrack.ActualWidth > 0 ? _batteryTrack.ActualWidth : 455;
            double x = Math.Max(0, Math.Min(trackWidth - 2, trackWidth * (threshold / 100.0)));
            _thresholdMarker.Margin = new Thickness(x, 0, 0, 0);
        }

        private void UpdateBatteryBarVisuals(BatteryTelemetry snap)
        {
            double pct = snap.HasBattery ? snap.ExactPercent : 100.0;
            double trackWidth = _batteryTrack.ActualWidth > 0 ? _batteryTrack.ActualWidth : 455;
            _batteryFill.Width = Math.Max(0, Math.Min(trackWidth, trackWidth * (pct / 100.0)));
            UpdateThresholdMarker(_config.BatteryThresholdPercent);
        }

        private void SetStatusPill(string text, MediaBrush bg, MediaBrush fg)
        {
            _statusPill.Visibility = Visibility.Visible;
            _btnCancelSleep.Visibility = Visibility.Collapsed;
            _statusPill.Background = bg;
            _txtStatusPill.Text = text;
            _txtStatusPill.Foreground = fg;
        }

        private void RecordHistorySample(BatteryTelemetry snap)
        {
            if (!snap.HasBattery) return;
            if ((DateTime.Now - _lastHistorySample).TotalSeconds < 20 && _batteryHistory.Count > 0) return;
            _lastHistorySample = DateTime.Now;
            _batteryHistory.Add(snap.ExactPercent);
            while (_batteryHistory.Count > 60) _batteryHistory.RemoveAt(0);
        }

        private void EvaluatePowerState(bool fromKernelEvent)
        {
            BatteryTelemetry snap = PowerEngine.GetBatteryTelemetry(_config.BatteryThresholdPercent);
            RecordHistorySample(snap);

            // 1. Named kernel PowerRequest (PowerCreateRequest / PowerSetRequest)
            bool shouldKeepAwake = _config.KeepAwakeOnAC && snap.IsOnAC;
            string desiredMode = _config.KeepAwakeMode;
            if (shouldKeepAwake != _keepAwakeActive || (shouldKeepAwake && _keepAwakeAppliedMode != desiredMode))
            {
                PowerEngine.SetKeepAwake(shouldKeepAwake, desiredMode);
                _keepAwakeActive = shouldKeepAwake;
                _keepAwakeAppliedMode = shouldKeepAwake ? desiredMode : string.Empty;
                AppLogger.Log("Power", shouldKeepAwake
                    ? ("AC connected — holding kernel PowerRequest (" + desiredMode + ").")
                    : "Kernel PowerRequest released.", _config.EnableLogging);
            }

            // 2. Hero UI & Live Battery % Tray Icon
            int pct = snap.HasBattery ? snap.Percent : 100;
            _txtPercent.Text = snap.HasBattery ? (pct + "%") : "AC";
            _txtPowerSource.Text = snap.StatusLabel;

            string subLine = snap.HasBattery
                ? string.Format("{0:0.0} / {1:0.0} Wh", snap.RemainingCapacityMwh / 1000.0, snap.MaxCapacityMwh / 1000.0)
                : "Desktop AC";
            if (snap.IsUnplugged && snap.MinutesToThreshold > 0)
            {
                string eta = (snap.MinutesToThreshold >= 60)
                    ? string.Format("{0}h {1}m", snap.MinutesToThreshold / 60, snap.MinutesToThreshold % 60)
                    : (snap.MinutesToThreshold + "m");
                subLine += string.Format(" · ~{0} until {1}% sleep", eta, _config.BatteryThresholdPercent);
            }
            else if (snap.IsOnAC)
            {
                subLine += " · Event-driven (0% idle CPU)";
            }
            _txtSubTelemetry.Text = subLine;

            bool isSnoozed = (DateTime.Now < _snoozeUntil);
            _btnSnooze.Content = isSnoozed ? "Cancel Snooze" : "Snooze 1h";

            MediaBrush barBrush;
            System.Drawing.Color trayColor;
            string trayStateTag;

            if (snap.IsOnAC)
            {
                _heroIconCircle.Background = PillGreenBg;
                _heroIconPath.Fill = AccentGreen;
                barBrush = AccentGreen;
                trayColor = System.Drawing.Color.FromArgb(16, 185, 129);
                trayStateTag = "AC";
            }
            else if (isSnoozed)
            {
                _heroIconCircle.Background = PillBlueBg;
                _heroIconPath.Fill = AccentBlue;
                barBrush = AccentBlue;
                trayColor = System.Drawing.Color.FromArgb(59, 130, 246);
                trayStateTag = "SNZ";
            }
            else if (snap.HasBattery && pct <= _config.BatteryThresholdPercent)
            {
                _heroIconCircle.Background = PillRedBg;
                _heroIconPath.Fill = AccentRed;
                barBrush = AccentRed;
                trayColor = System.Drawing.Color.FromArgb(239, 68, 68);
                trayStateTag = "LOW";
            }
            else
            {
                _heroIconCircle.Background = PillAmberBg;
                _heroIconPath.Fill = AccentAmber;
                barBrush = AccentAmber;
                trayColor = System.Drawing.Color.FromArgb(245, 158, 11);
                trayStateTag = "DC";
            }

            _batteryFill.Background = barBrush;
            UpdateBatteryBarVisuals(snap);

            if (_trayIcon != null)
            {
                string trayKey = trayStateTag + "_" + pct;
                if (_lastTrayKey != trayKey)
                {
                    _lastTrayKey = trayKey;
                    System.Drawing.Icon old = _trayIcon.Icon;
                    _trayIcon.Icon = CreateRingBadgeIcon(pct.ToString(), trayColor, false);
                    if (old != null) old.Dispose();
                }
                string tip = string.Format("PowerGuard: {0}% ({1})", pct, snap.StatusLabel);
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _trayIcon.Text = tip;
            }

            // 3. Auto-Sleep State Machine
            if (!_config.AutoSleepEnabled)
            {
                _graceCountdown = -1;
                SetStatusPill(shouldKeepAwake ? "Keeping Awake · Paused" : "Auto-Sleep Paused", PillGrayBg, TextSub);
                return;
            }

            if (isSnoozed)
            {
                _graceCountdown = -1;
                int remMins = Math.Max(1, (int)Math.Ceiling((_snoozeUntil - DateTime.Now).TotalMinutes));
                SetStatusPill("Snoozed (" + remMins + "m)", PillBlueBg, AccentBlue);
                return;
            }

            if (snap.IsOnAC)
            {
                _inModernStandbySleep = false;
                if (_graceCountdown >= 0)
                {
                    _graceCountdown = -1;
                    AppLogger.Log("Monitor", "AC reconnected during grace period — sleep cancelled.", _config.EnableLogging);
                }
                if (shouldKeepAwake) SetStatusPill(_config.KeepAwakeMode == "Execution" ? "Background Active" : "Keeping Awake", PillGreenBg, AccentGreen);
                else SetStatusPill("Monitoring", PillBlueBg, AccentBlue);
                SyncCountdownTimerState();
                return;
            }

            if (_inModernStandbySleep)
            {
                if (PowerEngine.GetLastInputTick() != _sleepStartInputTick)
                {
                    OnSystemResumed("UserInput");
                }
                else
                {
                    SetStatusPill("Modern Standby", PillBlueBg, AccentBlue);
                    return;
                }
            }

            if (DateTime.Now < _cooldownUntil)
            {
                int rem = (int)Math.Ceiling((_cooldownUntil - DateTime.Now).TotalSeconds);
                SetStatusPill("Cooldown " + rem + "s", PillAmberBg, AccentAmber);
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
                    _statusPill.Visibility = Visibility.Collapsed;
                    _btnCancelSleep.Visibility = Visibility.Visible;
                    _btnCancelSleep.Content = "Cancel Sleep (" + _graceCountdown + "s)";
                    if (!fromKernelEvent) _graceCountdown--;
                    SyncCountdownTimerState();
                    return;
                }

                // Grace reached 0 -> Enter true Modern Standby (or S3 on legacy laptops)
                _graceCountdown = -1;
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                string sleepMode = PowerEngine.IsModernStandby() ? "Modern Standby (S0)" : "Sleep (S3)";
                AppLogger.Log("Monitor", string.Format("Entering {0} (Unplugged, Battery={1}%).", sleepMode, pct), _config.EnableLogging);

                _keepAwakeActive = false;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                bool isModern = PowerEngine.TriggerSleep(hwnd, pct);

                if (isModern)
                {
                    _inModernStandbySleep = true;
                    _sleepStartInputTick = PowerEngine.GetLastInputTick();
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                    SyncCountdownTimerState();
                }
                else
                {
                    OnSystemResumed("S3Resume");
                }
            }
            else
            {
                _graceCountdown = -1;
                SetStatusPill("Sleep <= " + _config.BatteryThresholdPercent + "%", PillAmberBg, AccentAmber);
                SyncCountdownTimerState();
            }
        }
    }
}
