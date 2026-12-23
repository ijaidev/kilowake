using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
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
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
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
        private bool _inModernStandbySleep;
        private uint _sleepStartInputTick;
        private int _graceCountdown = -1;
        private DateTime _cooldownUntil = DateTime.MinValue;
        private DateTime _lastLogRefresh = DateTime.MinValue;
        private string _lastTrayKey = string.Empty;

        private DispatcherTimer _pollTimer;
        private DispatcherTimer _sliderSaveTimer;
        private DispatcherTimer _toastTimer;
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayToggleAutoSleep;

        // Tab views
        private RadioButton _tabControlsBtn;
        private RadioButton _tabLogBtn;
        private UIElement _controlsView;
        private UIElement _logView;

        // Hero Battery UI
        private Border _heroIconCircle;
        private System.Windows.Shapes.Path _heroIconPath;
        private TextBlock _txtPercent;
        private TextBlock _txtPowerSource;
        private Border _statusPill;
        private TextBlock _txtStatusPill;
        private Button _btnCancelSleep;
        private Grid _batteryTrack;
        private Border _batteryFill;
        private Border _thresholdMarker;

        // Controls
        private CheckBox _chkAutoSleep;
        private Slider _sldThreshold;
        private TextBlock _txtThresholdPill;
        private List<RadioButton> _gracePills = new List<RadioButton>();
        private UIElement _sleepSubPanel;

        private CheckBox _chkAutoWake;
        private CheckBox _chkOnlyWakeIfScript;
        private CheckBox _chkKeepAwakeAC;

        private CheckBox _chkRequirePassword;
        private List<RadioButton> _hibernatePills = new List<RadioButton>();
        private CheckBox _chkStartAtLogin;

        // Log & Toast
        private TextBox _txtLog;
        private TextBlock _txtToast;

        // Fluent Dark Palette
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
            Width = 532;
            Height = 716;
            MinWidth = 500;
            MinHeight = 640;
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

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                SystemPower.EnableDarkTitleBar(hwnd);
            };

            Closing += MainWindow_Closing;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;

            // Debounce timer for slider disk writes
            _sliderSaveTimer = new DispatcherTimer();
            _sliderSaveTimer.Interval = TimeSpan.FromMilliseconds(250);
            _sliderSaveTimer.Tick += delegate
            {
                _sliderSaveTimer.Stop();
                _config.Save();
                AppLogger.Log("Config", "Sleep threshold set to " + _config.BatteryThresholdPercent + "%.", _config.EnableLogging);
            };

            // Toast auto-clear timer
            _toastTimer = new DispatcherTimer();
            _toastTimer.Interval = TimeSpan.FromSeconds(3);
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _txtToast.Text = string.Empty;
            };

            // Instant UI population (native PowrProf reads take < 0.1ms!)
            LoadImmediateState();
            // Async task status checks (never block UI thread!)
            RefreshTaskStatesAsync();

            AppLogger.Log("App", string.Format("PowerGuard started (Threshold={0}%, AutoSleep={1}, AutoWake={2}, KeepAwakeOnAC={3}).",
                _config.BatteryThresholdPercent, _config.AutoSleepEnabled, _config.AutoWakeEnabled, _config.KeepAwakeOnAC), _config.EnableLogging);

            _pollTimer = new DispatcherTimer();
            _pollTimer.Interval = TimeSpan.FromSeconds(1);
            _pollTimer.Tick += PollTimer_Tick;
            _pollTimer.Start();

            EvaluatePowerState();

            if (startHiddenInTray)
            {
                ShowInTaskbar = false;
                WindowState = WindowState.Minimized;
                Visibility = Visibility.Hidden;
            }
        }

        public void ShowAndActivate()
        {
            ShowInTaskbar = true;
            Visibility = Visibility.Visible;
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();

            // Instant PowrProf sync + non-blocking task check
            SyncNativePowerSettingsToUi();
            RefreshTaskStatesAsync();
            if (_logView.Visibility == Visibility.Visible)
            {
                RefreshLogView();
            }
        }

        public void ExitApplication()
        {
            _isExiting = true;
            try { SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged; } catch { }
            try { _pollTimer.Stop(); } catch { }
            try { _sliderSaveTimer.Stop(); } catch { }
            try { _toastTimer.Stop(); } catch { }
            SystemPower.SetKeepAwake(false);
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
                    _trayIcon.ShowBalloonTip(2200, "PowerGuard", "Running quietly in the system tray.", Forms.ToolTipIcon.Info);
                }
            }
        }

        private void BuildStyles()
        {
            // Smooth animated toggle switch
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
                "              <Ellipse.RenderTransform>" +
                "                <TranslateTransform x:Name='ThumbShift' X='0'/>" +
                "              </Ellipse.RenderTransform>" +
                "            </Ellipse>" +
                "          </Grid>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter TargetName='Track' Property='BorderBrush' Value='#58A6FF'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'>" +
                "            <Setter TargetName='Track' Property='Background' Value='#2563EB'/>" +
                "            <Setter TargetName='Track' Property='BorderBrush' Value='#3B82F6'/>" +
                "            <Setter TargetName='Thumb' Property='Fill' Value='#FFFFFF'/>" +
                "            <Trigger.EnterActions>" +
                "              <BeginStoryboard>" +
                "                <Storyboard>" +
                "                  <DoubleAnimation Storyboard.TargetName='ThumbShift' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.14'>" +
                "                    <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "                  </DoubleAnimation>" +
                "                </Storyboard>" +
                "              </BeginStoryboard>" +
                "            </Trigger.EnterActions>" +
                "            <Trigger.ExitActions>" +
                "              <BeginStoryboard>" +
                "                <Storyboard>" +
                "                  <DoubleAnimation Storyboard.TargetName='ThumbShift' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.14'>" +
                "                    <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "                  </DoubleAnimation>" +
                "                </Storyboard>" +
                "              </BeginStoryboard>" +
                "            </Trigger.ExitActions>" +
                "          </Trigger>" +
                "          <Trigger Property='IsEnabled' Value='False'>" +
                "            <Setter TargetName='Track' Property='Opacity' Value='0.4'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _toggleStyle = (Style)XamlReader.Parse(toggleXaml);

            // Modern Fluent Slider with accent filled left track & crisp thumb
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
                "                <RepeatButton.Template>" +
                "                  <ControlTemplate TargetType='RepeatButton'>" +
                "                    <Border Height='4' CornerRadius='2' Background='#3B82F6' VerticalAlignment='Center'/>" +
                "                  </ControlTemplate>" +
                "                </RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.DecreaseRepeatButton>" +
                "            <Track.IncreaseRepeatButton>" +
                "              <RepeatButton Command='Slider.IncreaseLarge'>" +
                "                <RepeatButton.Template>" +
                "                  <ControlTemplate TargetType='RepeatButton'>" +
                "                    <Border Height='14' Background='Transparent'/>" +
                "                  </ControlTemplate>" +
                "                </RepeatButton.Template>" +
                "              </RepeatButton>" +
                "            </Track.IncreaseRepeatButton>" +
                "            <Track.Thumb>" +
                "              <Thumb Width='16' Height='16'>" +
                "                <Thumb.Template>" +
                "                  <ControlTemplate TargetType='Thumb'>" +
                "                    <Ellipse x:Name='Dot' Width='16' Height='16' Fill='#F0F6FC' Stroke='#3B82F6' StrokeThickness='2.5'/>" +
                "                    <ControlTemplate.Triggers>" +
                "                      <Trigger Property='IsMouseOver' Value='True'>" +
                "                        <Setter TargetName='Dot' Property='Fill' Value='#FFFFFF'/>" +
                "                        <Setter TargetName='Dot' Property='Stroke' Value='#60A5FA'/>" +
                "                        <Setter TargetName='Dot' Property='StrokeThickness' Value='3'/>" +
                "                      </Trigger>" +
                "                      <Trigger Property='IsDragging' Value='True'>" +
                "                        <Setter TargetName='Dot' Property='Fill' Value='#DBEAFE'/>" +
                "                      </Trigger>" +
                "                    </ControlTemplate.Triggers>" +
                "                  </ControlTemplate>" +
                "                </Thumb.Template>" +
                "              </Thumb>" +
                "            </Track.Thumb>" +
                "          </Track>" +
                "        </Grid>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsEnabled' Value='False'>" +
                "            <Setter Property='Opacity' Value='0.4'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _sliderStyle = (Style)XamlReader.Parse(sliderXaml);

            // Segmented Option Pill (replaces ugly Win32 ComboBoxes!)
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
                "        <Border x:Name='Bd' Background='Transparent' CornerRadius='5' Padding='9,4'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#212834'/>" +
                "            <Setter Property='Foreground' Value='#F0F6FC'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#2563EB'/>" +
                "            <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "            <Setter Property='FontWeight' Value='SemiBold'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsEnabled' Value='False'>" +
                "            <Setter Property='Opacity' Value='0.4'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _segmentPillStyle = (Style)XamlReader.Parse(segPillXaml);

            // Header Tab Switcher Pill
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
                "        <Border x:Name='Bd' Background='Transparent' CornerRadius='6' Padding='12,5'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter Property='Foreground' Value='#F0F6FC'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsChecked' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#262D38'/>" +
                "            <Setter Property='Foreground' Value='#F0F6FC'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _tabPillStyle = (Style)XamlReader.Parse(tabPillXaml);

            // Clean Ghost Button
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
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#212834'/>" +
                "            <Setter TargetName='Bd' Property='BorderBrush' Value='#3B4554'/>" +
                "            <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "          </Trigger>" +
                "          <Trigger Property='IsPressed' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#2B3342'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _ghostBtnStyle = (Style)XamlReader.Parse(ghostBtnXaml);

            // Danger pill button (Cancel Sleep)
            string dangerBtnXaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#DC2626'/>" +
                "  <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "  <Setter Property='Padding' Value='12,5'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'>" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType='Button'>" +
                "        <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='12' Padding='{TemplateBinding Padding}'>" +
                "          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "        </Border>" +
                "        <ControlTemplate.Triggers>" +
                "          <Trigger Property='IsMouseOver' Value='True'>" +
                "            <Setter TargetName='Bd' Property='Background' Value='#EF4444'/>" +
                "          </Trigger>" +
                "        </ControlTemplate.Triggers>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _dangerBtnStyle = (Style)XamlReader.Parse(dangerBtnXaml);

            // Dark thin scrollbar for Activity Log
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
                "          <Track.Thumb>" +
                "            <Thumb>" +
                "              <Thumb.Template>" +
                "                <ControlTemplate TargetType='Thumb'>" +
                "                  <Border Background='#30363D' CornerRadius='3.5' Margin='1'/>" +
                "                </ControlTemplate>" +
                "              </Thumb.Template>" +
                "            </Thumb>" +
                "          </Track.Thumb>" +
                "        </Track>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            _thinScrollBarStyle = (Style)XamlReader.Parse(scrollXaml);
        }

        private void BuildUi()
        {
            Grid rootGrid = new Grid();
            rootGrid.Margin = new Thickness(18, 14, 18, 14);
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hero Battery
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer
            Content = rootGrid;

            // 1. HEADER BAR (Brand left + Segmented Tabs right)
            Grid header = new Grid();
            header.Margin = new Thickness(0, 0, 0, 12);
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
                Margin = new Thickness(0, 0, 10, 0)
            };
            logoBadge.Child = CreateIcon("M13,2 L4,14 H11 L10,22 L19,10 H12 Z", AccentBlue, 15);
            brand.Children.Add(logoBadge);

            TextBlock brandTitle = new TextBlock
            {
                Text = "PowerGuard",
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = TextMain,
                VerticalAlignment = VerticalAlignment.Center
            };
            brand.Children.Add(brandTitle);
            header.Children.Add(brand);

            // Segmented Tab Bar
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
            _tabLogBtn = new RadioButton { Content = "Activity", GroupName = "MainTabs", Style = _tabPillStyle };
            _tabControlsBtn.Checked += delegate
            {
                if (_controlsView != null) _controlsView.Visibility = Visibility.Visible;
                if (_logView != null) _logView.Visibility = Visibility.Collapsed;
            };
            _tabLogBtn.Checked += delegate
            {
                if (_controlsView != null) _controlsView.Visibility = Visibility.Collapsed;
                if (_logView != null) _logView.Visibility = Visibility.Visible;
                RefreshLogView();
            };
            tabRow.Children.Add(_tabControlsBtn);
            tabRow.Children.Add(_tabLogBtn);
            tabShell.Child = tabRow;
            Grid.SetColumn(tabShell, 1);
            header.Children.Add(tabShell);
            rootGrid.Children.Add(header);

            // 2. HERO BATTERY CARD
            Border heroCard = new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 13, 16, 14),
                Margin = new Thickness(0, 0, 0, 12)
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

            StackPanel pctStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _txtPercent = new TextBlock
            {
                Text = "--%",
                FontSize = 30,
                FontWeight = FontWeights.Bold,
                Foreground = TextMain,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 10, 0)
            };
            _txtPowerSource = new TextBlock
            {
                Text = "Checking...",
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = TextSub,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 5)
            };
            pctStack.Children.Add(_txtPercent);
            pctStack.Children.Add(_txtPowerSource);
            Grid.SetColumn(pctStack, 1);
            heroTop.Children.Add(pctStack);

            StackPanel rightStatus = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusPill = new Border
            {
                Background = PillGreenBg,
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 4, 10, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtStatusPill = new TextBlock
            {
                Text = "Active",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = AccentGreen
            };
            _statusPill.Child = _txtStatusPill;

            _btnCancelSleep = new Button
            {
                Content = "Cancel Sleep",
                Style = _dangerBtnStyle,
                Visibility = Visibility.Collapsed
            };
            _btnCancelSleep.Click += delegate
            {
                _graceCountdown = -1;
                _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(30, _config.PostWakeCooldownSeconds));
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                _statusPill.Visibility = Visibility.Visible;
                AppLogger.Log("Monitor", "Auto-sleep cancelled by user.", _config.EnableLogging);
                ShowToast("Sleep cancelled");
                EvaluatePowerState();
            };

            rightStatus.Children.Add(_statusPill);
            rightStatus.Children.Add(_btnCancelSleep);
            Grid.SetColumn(rightStatus, 2);
            heroTop.Children.Add(rightStatus);
            heroStack.Children.Add(heroTop);

            // Clean progress bar with threshold marker tick
            _batteryTrack = new Grid { Height = 6, Margin = new Thickness(0, 12, 0, 0) };
            _batteryTrack.SizeChanged += delegate { UpdateBatteryBarVisuals(SystemPower.GetBatterySnapshot()); };
            _batteryTrack.Children.Add(new Border { Background = BgInset, CornerRadius = new CornerRadius(3) });
            _batteryFill = new Border
            {
                Background = AccentGreen,
                CornerRadius = new CornerRadius(3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            _batteryTrack.Children.Add(_batteryFill);
            _thresholdMarker = new Border
            {
                Width = 2,
                Height = 10,
                Background = TextMain,
                Opacity = 0.7,
                CornerRadius = new CornerRadius(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            _batteryTrack.Children.Add(_thresholdMarker);
            heroStack.Children.Add(_batteryTrack);

            heroCard.Child = heroStack;
            Grid.SetRow(heroCard, 1);
            rootGrid.Children.Add(heroCard);

            // 3. BODY (Controls View & Activity Log View)
            Grid bodyHost = new Grid();
            Grid.SetRow(bodyHost, 2);
            rootGrid.Children.Add(bodyHost);

            // --- CONTROLS VIEW (Zero scrollbars!) ---
            StackPanel controlsStack = new StackPanel();
            _controlsView = controlsStack;

            // Card A: Auto-Sleep
            StackPanel sleepCard = new StackPanel();
            _chkAutoSleep = new CheckBox { Style = _toggleStyle };
            _chkAutoSleep.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.AutoSleepEnabled = (_chkAutoSleep.IsChecked == true);
                _graceCountdown = -1;
                _config.Save();
                UpdateSleepSubState();
                AppLogger.Log("Config", "Auto-Sleep " + (_config.AutoSleepEnabled ? "enabled" : "disabled") + ".", _config.EnableLogging);
                ShowToast(_config.AutoSleepEnabled ? "Auto-Sleep enabled" : "Auto-Sleep paused");
                EvaluatePowerState();
            };
            sleepCard.Children.Add(MakeSettingRow("Auto-Sleep on Low Battery", "Sleep when unplugged and battery hits threshold", _chkAutoSleep));

            StackPanel sleepSub = new StackPanel();
            _sleepSubPanel = sleepSub;
            sleepSub.Children.Add(MakeDivider());

            // Threshold row
            Grid threshTop = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            threshTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            threshTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            threshTop.Children.Add(new TextBlock { Text = "Battery Sleep Threshold", FontSize = 12.5, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });

            Border threshBadge = new Border { Background = PillBlueBg, CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 2, 8, 2) };
            _txtThresholdPill = new TextBlock { Text = "30%", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = AccentBlue };
            threshBadge.Child = _txtThresholdPill;
            Grid.SetColumn(threshBadge, 1);
            threshTop.Children.Add(threshBadge);
            sleepSub.Children.Add(threshTop);

            _sldThreshold = new Slider
            {
                Minimum = 5,
                Maximum = 95,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Style = _sliderStyle,
                Margin = new Thickness(0, 2, 0, 6)
            };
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

            // Grace Delay Segmented Pills
            FrameworkElement graceSelector = MakeSegmentedControl("GraceGroup", new string[] { "5s", "10s", "15s", "30s" }, new int[] { 5, 10, 15, 30 }, _gracePills, delegate(int val)
            {
                if (_isLoadingUi) return;
                _config.GracePeriodSeconds = val;
                _config.Save();
                AppLogger.Log("Config", "Grace delay set to " + val + "s.", _config.EnableLogging);
                ShowToast("Grace delay: " + val + "s");
            });
            sleepSub.Children.Add(MakeSettingRow("Flicker Grace Delay", "Wait before sleeping on unplug", graceSelector));
            sleepCard.Children.Add(sleepSub);
            controlsStack.Children.Add(MakeCard(sleepCard));

            // Card B: Wake & Resume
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
                    bool ok = SystemPower.SetWakeOnACTask(enable, exePath);
                    AppLogger.Log("Config", "Auto-Wake on AC " + (enable ? "enabled" : "disabled") + (ok ? "." : " (failed)."), _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast(ok ? ("Auto-Wake " + (enable ? "ON" : "OFF")) : "Failed to update wake task");
                    }));
                });
            };
            wakeCard.Children.Add(MakeSettingRow("Auto-Wake When Charger Reconnects", "Wake from Sleep automatically when power returns", _chkAutoWake));
            wakeCard.Children.Add(MakeDivider());

            _chkOnlyWakeIfScript = new CheckBox { Style = _toggleStyle };
            _chkOnlyWakeIfScript.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.OnlyWakeIfSleptByScript = (_chkOnlyWakeIfScript.IsChecked == true);
                _config.Save();
                ShowToast(_config.OnlyWakeIfSleptByScript ? "Wake only after auto-sleep" : "Wake on any AC reconnect");
            };
            wakeCard.Children.Add(MakeSettingRow("Only Wake After Auto-Sleep", "Ignore AC reconnect if you slept manually", _chkOnlyWakeIfScript));
            wakeCard.Children.Add(MakeDivider());

            _chkKeepAwakeAC = new CheckBox { Style = _toggleStyle };
            _chkKeepAwakeAC.Click += delegate
            {
                if (_isLoadingUi) return;
                _config.KeepAwakeOnAC = (_chkKeepAwakeAC.IsChecked == true);
                _config.Save();
                AppLogger.Log("Config", "Keep Awake on AC " + (_config.KeepAwakeOnAC ? "enabled" : "disabled") + ".", _config.EnableLogging);
                ShowToast(_config.KeepAwakeOnAC ? "Keep-Awake on AC: ON" : "Keep-Awake on AC: OFF");
                EvaluatePowerState();
            };
            wakeCard.Children.Add(MakeSettingRow("Keep Awake While Plugged In", "Prevent Modern Standby from pausing apps after wake", _chkKeepAwakeAC));
            controlsStack.Children.Add(MakeCard(wakeCard));

            // Card C: Windows Power & Security
            StackPanel winCard = new StackPanel();
            _chkRequirePassword = new CheckBox { Style = _toggleStyle };
            _chkRequirePassword.Click += delegate
            {
                if (_isLoadingUi) return;
                bool desired = (_chkRequirePassword.IsChecked == true);
                _chkRequirePassword.IsEnabled = false;
                ShowToast("Waiting for Windows permission...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err;
                    bool ok = SystemPower.SetRequirePasswordOnWake(desired, out err);
                    bool actual = SystemPower.GetRequirePasswordOnWake();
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
            winCard.Children.Add(MakeSettingRow("Require Password on Wakeup", "Turn OFF to resume straight to unlocked desktop (UAC)", _chkRequirePassword));
            winCard.Children.Add(MakeDivider());

            FrameworkElement hibSelector = MakeSegmentedControl("HibGroup", new string[] { "Never", "15m", "30m", "1h", "2h" }, new int[] { 0, 15, 30, 60, 120 }, _hibernatePills, delegate(int mins)
            {
                if (_isLoadingUi) return;
                string lbl = (mins == 0) ? "Never" : (mins >= 60 ? (mins / 60) + "h" : mins + "m");
                ShowToast("Setting battery hibernate: " + lbl + "...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool ok = SystemPower.SetBatteryHibernateMinutes(mins);
                    AppLogger.Log("Windows", "Battery Hibernate-After set to " + lbl + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast(ok ? ("Battery hibernate: " + lbl) : "Failed to update");
                    }));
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
                    bool ok = SystemPower.SetStartupTask(enable, exePath);
                    AppLogger.Log("Config", "Start at Windows login " + (enable ? "enabled" : "disabled") + ".", _config.EnableLogging);
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ShowToast(ok ? ("Login startup " + (enable ? "ON" : "OFF")) : "Startup update failed");
                    }));
                });
            };
            winCard.Children.Add(MakeSettingRow("Launch at Windows Login", "Starts silently in the system tray", _chkStartAtLogin));
            controlsStack.Children.Add(MakeCard(winCard));

            bodyHost.Children.Add(controlsStack);

            // --- ACTIVITY LOG VIEW ---
            Border logCard = new Border
            {
                Background = BgSurface,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed
            };
            _logView = logCard;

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
                FontSize = 11.5,
                Padding = new Thickness(10, 8, 10, 8),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                TextWrapping = TextWrapping.Wrap
            };
            _txtLog.Resources.Add(typeof(ScrollBar), _thinScrollBarStyle);
            logGrid.Children.Add(_txtLog);

            StackPanel logActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Button btnFolder = new Button { Content = "Open Folder", Style = _ghostBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnFolder.Click += delegate { try { Process.Start("explorer.exe", AppConfig.BaseDir); } catch { } };
            Button btnClear = new Button { Content = "Clear Log", Style = _ghostBtnStyle };
            btnClear.Click += delegate { AppLogger.Clear(); RefreshLogView(); ShowToast("Log cleared"); };
            logActions.Children.Add(btnFolder);
            logActions.Children.Add(btnClear);
            Grid.SetRow(logActions, 1);
            logGrid.Children.Add(logActions);
            logCard.Child = logGrid;
            bodyHost.Children.Add(logCard);

            // 4. COMPACT FOOTER
            Grid footer = new Grid { Margin = new Thickness(2, 2, 2, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtToast = new TextBlock
            {
                FontSize = 11.5,
                Foreground = AccentBlue,
                VerticalAlignment = VerticalAlignment.Center
            };
            footer.Children.Add(_txtToast);

            StackPanel footerBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Button btnTray = new Button { Content = "Minimize to Tray", Style = _ghostBtnStyle, Margin = new Thickness(0, 0, 8, 0) };
            btnTray.Click += delegate { Visibility = Visibility.Hidden; ShowInTaskbar = false; };
            Button btnExit = new Button { Content = "Exit", Style = _ghostBtnStyle };
            btnExit.Click += delegate { ExitApplication(); };
            footerBtns.Children.Add(btnTray);
            footerBtns.Children.Add(btnExit);
            Grid.SetColumn(footerBtns, 1);
            footer.Children.Add(footerBtns);

            Grid.SetRow(footer, 3);
            rootGrid.Children.Add(footer);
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

        private Border MakeDivider()
        {
            return new Border
            {
                Height = 1,
                Background = DividerLine,
                Margin = new Thickness(0, 5, 0, 5)
            };
        }

        private Grid MakeSettingRow(string title, string subtitle, FrameworkElement rightControl)
        {
            Grid g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = TextMain });
            left.Children.Add(new TextBlock { Text = subtitle, FontSize = 11, Foreground = TextSub, Margin = new Thickness(0, 1, 0, 0) });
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
                RadioButton rb = new RadioButton
                {
                    Content = labels[i],
                    Tag = capturedVal,
                    GroupName = groupName,
                    Style = _segmentPillStyle
                };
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
                if (v == value)
                {
                    pills[i].IsChecked = true;
                    return;
                }
                int diff = Math.Abs(v - value);
                if (diff < minDiff)
                {
                    minDiff = diff;
                    closest = pills[i];
                }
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

                // Optimistic default for startup until background task query resolves (< 200ms)
                _chkStartAtLogin.IsChecked = true;

                UpdateSleepSubState();
            }
            finally
            {
                _isLoadingUi = false;
            }

            SyncNativePowerSettingsToUi();
        }

        private void SyncNativePowerSettingsToUi()
        {
            bool reqPwd = SystemPower.GetRequirePasswordOnWake();
            int hibMins = SystemPower.GetBatteryHibernateMinutes();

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
                bool startupOn = SystemPower.IsScheduledTaskEnabled(SystemPower.MonitorTaskName);
                bool wakeTaskOn = SystemPower.IsScheduledTaskEnabled(SystemPower.WakeTaskName);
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

        private void UpdateSleepSubState()
        {
            bool on = _config.AutoSleepEnabled;
            _sleepSubPanel.IsEnabled = on;
            _sleepSubPanel.Opacity = on ? 1.0 : 0.45;
            if (_trayToggleAutoSleep != null)
            {
                _trayToggleAutoSleep.Text = on ? "Pause Auto-Sleep" : "Resume Auto-Sleep";
            }
        }

        private void ShowToast(string msg)
        {
            _txtToast.Text = msg;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void RefreshLogView()
        {
            _txtLog.Text = AppLogger.ReadRecent(60);
            _txtLog.ScrollToEnd();
            _lastLogRefresh = DateTime.Now;
        }

        private void ApplyWindowIcon()
        {
            try
            {
                using (System.Drawing.Icon ico = CreateBoltIcon(System.Drawing.Color.FromArgb(59, 130, 246)))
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
            _trayIcon.Icon = CreateBoltIcon(System.Drawing.Color.FromArgb(16, 185, 129));
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ShowAndActivate(); };

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            Forms.ToolStripMenuItem openItem = new Forms.ToolStripMenuItem("Open PowerGuard");
            openItem.Font = new Font(openItem.Font, System.Drawing.FontStyle.Bold);
            openItem.Click += delegate { ShowAndActivate(); };

            _trayToggleAutoSleep = new Forms.ToolStripMenuItem(_config.AutoSleepEnabled ? "Pause Auto-Sleep" : "Resume Auto-Sleep");
            _trayToggleAutoSleep.Click += delegate
            {
                _config.AutoSleepEnabled = !_config.AutoSleepEnabled;
                _graceCountdown = -1;
                _config.Save();
                _isLoadingUi = true;
                _chkAutoSleep.IsChecked = _config.AutoSleepEnabled;
                _isLoadingUi = false;
                UpdateSleepSubState();
                EvaluatePowerState();
            };

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("Exit PowerGuard");
            exitItem.Click += delegate { ExitApplication(); };

            menu.Items.Add(openItem);
            menu.Items.Add(_trayToggleAutoSleep);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(exitItem);
            _trayIcon.ContextMenuStrip = menu;
        }

        private System.Drawing.Icon CreateBoltIcon(System.Drawing.Color accent)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(13, 17, 23)))
                using (System.Drawing.Pen border = new System.Drawing.Pen(accent, 2.4f))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                    g.DrawEllipse(border, 2, 2, 28, 28);
                }

                PointF[] bolt = new PointF[]
                {
                    new PointF(18f, 6f),
                    new PointF(10f, 17f),
                    new PointF(16f, 17f),
                    new PointF(14f, 26f),
                    new PointF(22f, 15f),
                    new PointF(16f, 15f)
                };
                using (SolidBrush boltBrush = new SolidBrush(accent))
                {
                    g.FillPolygon(boltBrush, bolt);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    SystemPower.DestroyIcon(hIcon);
                }
            }
        }

        private void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    BatterySnapshot after = SystemPower.GetBatterySnapshot();
                    _inModernStandbySleep = false;
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                    AppLogger.Log("Monitor", string.Format("System resumed from Sleep (IsOnAC={0}, Battery={1}%).", after.IsOnAC, after.Percent), _config.EnableLogging);
                    if (after.IsOnAC && _config.KeepAwakeOnAC)
                    {
                        SystemPower.SetKeepAwake(true);
                        _keepAwakeActive = true;
                    }
                    EvaluatePowerState();
                }));
            }
        }

        private void PollTimer_Tick(object sender, EventArgs e)
        {
            EvaluatePowerState();
            if (Visibility == Visibility.Visible && _logView.Visibility == Visibility.Visible && (DateTime.Now - _lastLogRefresh).TotalSeconds >= 4)
            {
                RefreshLogView();
            }
        }

        private void UpdateThresholdMarker(int threshold)
        {
            double trackWidth = _batteryTrack.ActualWidth > 0 ? _batteryTrack.ActualWidth : 430;
            double x = Math.Max(0, Math.Min(trackWidth - 2, trackWidth * (threshold / 100.0)));
            _thresholdMarker.Margin = new Thickness(x, 0, 0, 0);
        }

        private void UpdateBatteryBarVisuals(BatterySnapshot snap)
        {
            int pct = snap.HasBattery ? snap.Percent : 100;
            double trackWidth = _batteryTrack.ActualWidth > 0 ? _batteryTrack.ActualWidth : 430;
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

        private void EvaluatePowerState()
        {
            BatterySnapshot snap = SystemPower.GetBatterySnapshot();

            // 1. Keep-Awake-on-AC enforcement
            bool shouldKeepAwake = _config.KeepAwakeOnAC && snap.IsOnAC;
            if (shouldKeepAwake != _keepAwakeActive)
            {
                SystemPower.SetKeepAwake(shouldKeepAwake);
                _keepAwakeActive = shouldKeepAwake;
                AppLogger.Log("Power", shouldKeepAwake
                    ? "AC connected — holding Keep-Awake so running apps stay active."
                    : "Keep-Awake released.", _config.EnableLogging);
            }

            // 2. Hero UI & Tray icon update
            int pct = snap.HasBattery ? snap.Percent : 0;
            _txtPercent.Text = snap.HasBattery ? (pct + "%") : "AC";

            MediaBrush barBrush;
            string trayKey;
            System.Drawing.Color trayColor;

            if (snap.IsOnAC)
            {
                string acDetail = (snap.HasBattery && pct >= 99) ? "Fully Charged"
                    : (snap.ChargeState.IndexOf("Charging", StringComparison.OrdinalIgnoreCase) >= 0 ? "Charging" : "AC Power");
                _txtPowerSource.Text = "Plugged In · " + acDetail;
                _heroIconCircle.Background = PillGreenBg;
                _heroIconPath.Fill = AccentGreen;
                barBrush = AccentGreen;
                trayKey = "AC";
                trayColor = System.Drawing.Color.FromArgb(16, 185, 129);
            }
            else if (snap.HasBattery && pct <= _config.BatteryThresholdPercent)
            {
                _txtPowerSource.Text = "On Battery · Low";
                _heroIconCircle.Background = PillRedBg;
                _heroIconPath.Fill = AccentRed;
                barBrush = AccentRed;
                trayKey = "LOW";
                trayColor = System.Drawing.Color.FromArgb(239, 68, 68);
            }
            else
            {
                _txtPowerSource.Text = "On Battery";
                _heroIconCircle.Background = PillAmberBg;
                _heroIconPath.Fill = AccentAmber;
                barBrush = AccentAmber;
                trayKey = "DC";
                trayColor = System.Drawing.Color.FromArgb(245, 158, 11);
            }

            _batteryFill.Background = barBrush;
            UpdateBatteryBarVisuals(snap);

            if (_trayIcon != null)
            {
                if (_lastTrayKey != trayKey)
                {
                    _lastTrayKey = trayKey;
                    System.Drawing.Icon old = _trayIcon.Icon;
                    _trayIcon.Icon = CreateBoltIcon(trayColor);
                    if (old != null) old.Dispose();
                }
                string tip = string.Format("PowerGuard: {0}% ({1})", pct, snap.IsOnAC ? "Plugged In" : "On Battery");
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _trayIcon.Text = tip;
            }

            // 3. Auto-Sleep State Machine
            if (!_config.AutoSleepEnabled)
            {
                _graceCountdown = -1;
                if (shouldKeepAwake) SetStatusPill("Keeping Awake · Paused", PillGrayBg, TextSub);
                else SetStatusPill("Auto-Sleep Paused", PillGrayBg, TextSub);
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
                if (shouldKeepAwake) SetStatusPill("Keeping Awake", PillGreenBg, AccentGreen);
                else SetStatusPill("Monitoring", PillBlueBg, AccentBlue);
                return;
            }

            if (_inModernStandbySleep)
            {
                if (SystemPower.GetLastInputTick() != _sleepStartInputTick)
                {
                    _inModernStandbySleep = false;
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                    AppLogger.Log("Monitor", string.Format("Resumed from Modern Standby via user input (Battery={0}%).", pct), _config.EnableLogging);
                }
                else
                {
                    SetStatusPill("Sleeping (Standby)", PillBlueBg, AccentBlue);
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
                }

                if (_graceCountdown > 0)
                {
                    _statusPill.Visibility = Visibility.Collapsed;
                    _btnCancelSleep.Visibility = Visibility.Visible;
                    _btnCancelSleep.Content = "Cancel Sleep (" + _graceCountdown + "s)";
                    _graceCountdown--;
                    return;
                }

                _graceCountdown = -1;
                _btnCancelSleep.Visibility = Visibility.Collapsed;
                string sleepMode = SystemPower.IsModernStandby() ? "Modern Standby (S0)" : "Sleep (S3)";
                AppLogger.Log("Monitor", string.Format("Entering {0} (Unplugged, Battery={1}%).", sleepMode, pct), _config.EnableLogging);

                _keepAwakeActive = false;
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                bool isModern = SystemPower.TriggerSleep(hwnd);

                if (isModern)
                {
                    // Modern Standby enters asynchronously; stay armed for Resume / AC reconnect / user input
                    _inModernStandbySleep = true;
                    _sleepStartInputTick = SystemPower.GetLastInputTick();
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(15, _config.PostWakeCooldownSeconds));
                }
                else
                {
                    // Classic S3 resumes synchronously right here
                    BatterySnapshot after = SystemPower.GetBatterySnapshot();
                    _cooldownUntil = DateTime.Now.AddSeconds(Math.Max(5, _config.PostWakeCooldownSeconds));
                    AppLogger.Log("Monitor", string.Format("Resumed from Sleep (IsOnAC={0}, Battery={1}%).", after.IsOnAC, after.Percent), _config.EnableLogging);
                    if (after.IsOnAC && _config.KeepAwakeOnAC)
                    {
                        SystemPower.SetKeepAwake(true);
                        _keepAwakeActive = true;
                    }
                }
            }
            else
            {
                _graceCountdown = -1;
                SetStatusPill("Sleep <= " + _config.BatteryThresholdPercent + "%", PillAmberBg, AccentAmber);
            }
        }
    }
}
