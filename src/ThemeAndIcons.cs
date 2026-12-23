using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaPoint = System.Windows.Point;
using MediaSolidBrush = System.Windows.Media.SolidColorBrush;

namespace PowerGuard
{
    public static class Theme
    {
        // Liquid Glass Palette (luminous translucent surfaces floating over real-time Windows 11 DWM Acrylic/Mica blur)
        public static readonly MediaBrush ShellAcrylicTint = Freeze(new MediaSolidBrush(MediaColor.FromArgb(124, 8, 13, 24)));
        public static readonly MediaBrush ShellSolidBg     = Freeze(new MediaSolidBrush(MediaColor.FromRgb(10, 14, 22)));
        public static readonly MediaBrush SidebarGlass     = Freeze(new MediaSolidBrush(MediaColor.FromArgb(108, 12, 18, 32)));
        public static readonly MediaBrush CardGlass        = Freeze(new MediaSolidBrush(MediaColor.FromArgb(128, 18, 26, 44)));
        public static readonly MediaBrush CardGlassHover   = Freeze(new MediaSolidBrush(MediaColor.FromArgb(160, 25, 36, 58)));
        public static readonly MediaBrush InsetGlass       = Freeze(new MediaSolidBrush(MediaColor.FromArgb(132, 8, 12, 22)));
        public static readonly MediaBrush DividerGlass     = Freeze(new MediaSolidBrush(MediaColor.FromArgb(30, 255, 255, 255)));

        public static readonly MediaBrush TextMain         = Freeze(new MediaSolidBrush(MediaColor.FromRgb(244, 248, 255)));
        public static readonly MediaBrush TextSub          = Freeze(new MediaSolidBrush(MediaColor.FromRgb(148, 163, 184)));
        public static readonly MediaBrush TextDim          = Freeze(new MediaSolidBrush(MediaColor.FromRgb(100, 116, 139)));

        public static readonly MediaBrush AccentCyan       = Freeze(new MediaSolidBrush(MediaColor.FromRgb(56, 189, 248)));
        public static readonly MediaBrush AccentBlue       = Freeze(new MediaSolidBrush(MediaColor.FromRgb(59, 130, 246)));
        public static readonly MediaBrush AccentIndigo     = Freeze(new MediaSolidBrush(MediaColor.FromRgb(129, 140, 248)));
        public static readonly MediaBrush AccentGreen      = Freeze(new MediaSolidBrush(MediaColor.FromRgb(16, 185, 129)));
        public static readonly MediaBrush AccentAmber      = Freeze(new MediaSolidBrush(MediaColor.FromRgb(245, 158, 11)));
        public static readonly MediaBrush AccentRose       = Freeze(new MediaSolidBrush(MediaColor.FromRgb(244, 63, 94)));

        public static readonly MediaBrush PillGreenBg      = Freeze(new MediaSolidBrush(MediaColor.FromArgb(65, 16, 185, 129)));
        public static readonly MediaBrush PillBlueBg       = Freeze(new MediaSolidBrush(MediaColor.FromArgb(65, 56, 189, 248)));
        public static readonly MediaBrush PillAmberBg      = Freeze(new MediaSolidBrush(MediaColor.FromArgb(65, 245, 158, 11)));
        public static readonly MediaBrush PillRoseBg       = Freeze(new MediaSolidBrush(MediaColor.FromArgb(72, 244, 63, 94)));
        public static readonly MediaBrush PillNeutralBg    = Freeze(new MediaSolidBrush(MediaColor.FromArgb(32, 255, 255, 255)));

        public static readonly MediaBrush GlassSpecularBorder = CreateSpecularBorder();
        public static readonly MediaBrush BrandGradient       = CreateBrandGradient();

        // Crisp 24x24 Vector Icon Paths
        public const string IconOverview  = "M3,13 H11 V3 H3 Z M3,21 H11 V15 H3 Z M13,21 H21 V11 H13 Z M13,3 V9 H21 V3 Z";
        public const string IconBolt      = "M13,2 L4,14 H11 L10,22 L20,10 H13 Z";
        public const string IconSliders   = "M4,21 V14 H2 V12 H8 V14 H6 V21 Z M4,10 V3 H6 V10 Z M11,21 V10 H9 V8 H15 V10 H13 V21 Z M11,6 V3 H13 V6 Z M18,21 V16 H16 V14 H22 V16 H20 V21 Z M18,12 V3 H20 V12 Z";
        public const string IconShield    = "M12,2 L4,5.5 V11.2 C4,16.5 7.4,21.2 12,22.5 C16.6,21.2 20,16.5 20,11.2 V5.5 Z M11,16 L7.5,12.5 L8.9,11.1 L11,13.2 L15.6,8.6 L17,10 Z";
        public const string IconHistory   = "M12,3 A9,9 0 1,1 3.7,8.4 L5.5,9.2 A7,7 0 1,0 12,5 V8 L8,4.5 L12,1 V3 Z M11,8 H13 V12.4 L16.2,14.3 L15.2,16 L11,13.5 Z";
        public const string IconMoon      = "M12.5,3 A9,9 0 1,0 21,14.5 A7,7 0 1,1 12.5,3 Z";
        public const string IconSun       = "M12,7 A5,5 0 1,0 12,17 A5,5 0 1,0 12,7 Z M11,1 H13 V4 H11 Z M11,20 H13 V23 H11 Z M1,11 H4 V13 H1 Z M20,11 H23 V13 H20 Z M4.2,5.6 L5.6,4.2 L7.7,6.3 L6.3,7.7 Z M16.3,17.7 L17.7,16.3 L19.8,18.4 L18.4,19.8 Z M18.4,4.2 L19.8,5.6 L17.7,7.7 L16.3,6.3 Z M6.3,16.3 L7.7,17.7 L5.6,19.8 L4.2,18.4 Z";
        public const string IconLock      = "M6,10 V7 A6,6 0 0,1 18,7 V10 H20 V21 H4 V10 Z M8,10 H16 V7 A4,4 0 0,0 8,7 Z M11,14 V17 H13 V14 Z";
        public const string IconMonitor   = "M3,4 H21 V16 H3 Z M5,6 V14 H19 V6 Z M8,19 H16 V21 H8 Z M11,16 H13 V19 H11 Z";
        public const string IconLaptop    = "M4,5 H20 V16 H4 Z M6,7 V14 H18 V7 Z M2,17 H22 V19 H2 Z";
        public const string IconPower     = "M11,2 H13 V12 H11 Z M16.2,4.8 L14.8,6.2 A6,6 0 1,1 9.2,6.2 L7.8,4.8 A8,8 0 1,0 16.2,4.8 Z";
        public const string IconClock     = "M12,2 A10,10 0 1,0 12,22 A10,10 0 1,0 12,2 Z M12,4 A8,8 0 1,1 12,20 A8,8 0 1,1 12,4 Z M11,7 H13 V12.2 L16.5,14.2 L15.5,15.9 L11,13.3 Z";
        public const string IconLeaf      = "M17,8 C8,10 5.9,16.2 3.8,20 L5.6,21 C6.6,19 7.8,17.5 9.5,16.5 C12.5,17.8 17.5,16.5 19.5,11.5 C20.5,9 21,6 21,3 C17.5,3 14.5,3.5 12,5 C9.5,6.5 8,9 7.5,12 C9.5,9.5 12.8,8.3 17,8 Z";
        public const string IconGauge     = "M12,4 A9,9 0 0,0 3,13 C3,16 4.5,18.7 6.8,20.3 L8,18.7 A7,7 0 1,1 16,18.7 L17.2,20.3 C19.5,18.7 21,16 21,13 A9,9 0 0,0 12,4 Z M12,13 L16.5,8.5 L15.1,7.1 L10.6,11.6 A2,2 0 1,0 12,13 Z";
        public const string IconRocket    = "M13,2 C17,2 21,3 21,3 C21,3 22,7 18,11 L15,14 L15,18 L12,21 L10,16 L8,14 L3,12 L6,9 L10,9 L13,6 C14.5,4.5 13,2 13,2 Z M15.5,7 A1.5,1.5 0 1,0 15.5,10 A1.5,1.5 0 1,0 15.5,7 Z";
        public const string IconReport    = "M6,2 H14 L20,8 V22 H6 Z M13,3.5 V9 H18.5 Z M9,13 H17 V15 H9 Z M9,17 H15 V19 H9 Z";
        public const string IconSpark     = "M12,2 L14.4,9.6 L22,12 L14.4,14.4 L12,22 L9.6,14.4 L2,12 L9.6,9.6 Z";
        public const string IconTerminal  = "M3,4 H21 V20 H3 Z M5,6 V18 H19 V6 Z M7,9 L11,12 L7,15 L8.3,16.5 L13.5,12 L8.3,7.5 Z M13,15 H17 V17 H13 Z";
        public const string IconMinimize  = "M5,11 H19 V13 H5 Z";
        public const string IconClose     = "M6.4,5 L12,10.6 L17.6,5 L19,6.4 L13.4,12 L19,17.6 L17.6,19 L12,13.4 L6.4,19 L5,17.6 L10.6,12 L5,6.4 Z";
        public const string IconTrayDown  = "M5,18 H19 V20 H5 Z M11,4 H13 V12.2 L16.2,9 L17.6,10.4 L12,16 L6.4,10.4 L7.8,9 L11,12.2 Z";
        public const string IconBell      = "M12,22 A2,2 0 0,0 14,20 H10 A2,2 0 0,0 12,22 Z M18,16 V11 C18,7.9 16.4,5.4 13.5,4.7 V4 A1.5,1.5 0 0,0 10.5,4 V4.7 C7.6,5.4 6,7.9 6,11 V16 L4,18 V19 H20 V18 Z";

        private static MediaSolidBrush Freeze(MediaSolidBrush b) { b.Freeze(); return b; }

        private static MediaBrush CreateSpecularBorder()
        {
            System.Windows.Media.LinearGradientBrush g = new System.Windows.Media.LinearGradientBrush(
                MediaColor.FromArgb(68, 255, 255, 255),
                MediaColor.FromArgb(18, 255, 255, 255),
                new MediaPoint(0, 0), new MediaPoint(1, 1));
            g.Freeze();
            return g;
        }

        private static MediaBrush CreateBrandGradient()
        {
            System.Windows.Media.LinearGradientBrush g = new System.Windows.Media.LinearGradientBrush(
                MediaColor.FromRgb(56, 189, 248),
                MediaColor.FromRgb(99, 102, 241),
                new MediaPoint(0, 0), new MediaPoint(1, 1));
            g.Freeze();
            return g;
        }

        public static System.Windows.Shapes.Path MakeIcon(string pathData, MediaBrush fill, double size)
        {
            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Fill = fill,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
        }

        /// <summary>
        /// Brand-new PowerGuard v3.0 Geometric Hex-Shield Crest Logo (Luminous Cyan-Indigo Bolt).
        /// </summary>
        public static UIElement BuildBrandLogo(double size)
        {
            Viewbox vb = new Viewbox { Width = size, Height = size, Stretch = Stretch.Uniform };
            Canvas c = new Canvas { Width = 40, Height = 40 };

            // Outer glowing hexagonal shield
            System.Windows.Media.LinearGradientBrush shieldBg = new System.Windows.Media.LinearGradientBrush(
                MediaColor.FromArgb(70, 56, 189, 248),
                MediaColor.FromArgb(55, 99, 102, 241),
                new MediaPoint(0, 0), new MediaPoint(1, 1));
            shieldBg.Freeze();

            System.Windows.Shapes.Path hexOuter = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M20,2 L35,9.5 V21.5 C35,30 28.5,35.8 20,38.5 C11.5,35.8 5,30 5,21.5 V9.5 Z"),
                Fill = shieldBg,
                Stroke = BrandGradient,
                StrokeThickness = 1.8
            };
            c.Children.Add(hexOuter);

            // Inner specular glass bevel
            System.Windows.Shapes.Path hexInner = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M20,5.2 L32,11.2 V21 C32,27.8 26.8,32.7 20,35 C13.2,32.7 8,27.8 8,21 V11.2 Z"),
                Fill = Freeze(new MediaSolidBrush(MediaColor.FromArgb(140, 10, 15, 28))),
                Stroke = Freeze(new MediaSolidBrush(MediaColor.FromArgb(35, 255, 255, 255))),
                StrokeThickness = 0.8
            };
            c.Children.Add(hexInner);

            // Dual-tone razor electric bolt
            System.Windows.Shapes.Path boltTop = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M22.5,8.5 L12.5,21 H20 L22.5,8.5 Z"),
                Fill = AccentCyan
            };
            System.Windows.Shapes.Path boltBottom = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M20,21 H27.5 L17.5,32 L20,21 Z"),
                Fill = BrandGradient
            };
            c.Children.Add(boltTop);
            c.Children.Add(boltBottom);

            vb.Child = c;
            return vb;
        }

        public static ImageSource BuildWindowIconSource()
        {
            using (System.Drawing.Icon ico = CreateCrestTrayIcon(string.Empty, System.Drawing.Color.FromArgb(56, 189, 248), true))
            {
                return Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
        }

        public static System.Drawing.Icon CreateCrestTrayIcon(string label, System.Drawing.Color accent, bool drawCrestBolt)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(System.Drawing.Color.Transparent);

                if (drawCrestBolt)
                {
                    PointF[] hex = new PointF[]
                    {
                        new PointF(16f, 1.5f), new PointF(28.5f, 7.5f), new PointF(28.5f, 18.5f),
                        new PointF(16f, 30.5f), new PointF(3.5f, 18.5f), new PointF(3.5f, 7.5f)
                    };
                    using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(12, 18, 32)))
                    using (System.Drawing.Drawing2D.LinearGradientBrush grad = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new PointF(0, 0), new PointF(32, 32),
                        System.Drawing.Color.FromArgb(56, 189, 248),
                        System.Drawing.Color.FromArgb(99, 102, 241)))
                    using (System.Drawing.Pen p = new System.Drawing.Pen(grad, 2.2f))
                    {
                        g.FillPolygon(bg, hex);
                        g.DrawPolygon(p, hex);

                        PointF[] bolt = new PointF[]
                        {
                            new PointF(18f, 6.5f), new PointF(10f, 16.8f), new PointF(15.8f, 16.8f),
                            new PointF(14f, 25.5f), new PointF(22f, 15.2f), new PointF(16.2f, 15.2f)
                        };
                        g.FillPolygon(grad, bolt);
                    }
                }
                else
                {
                    using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(12, 18, 32)))
                    using (System.Drawing.Pen border = new System.Drawing.Pen(accent, 2.5f))
                    {
                        g.FillEllipse(bg, 1.5f, 1.5f, 29f, 29f);
                        g.DrawEllipse(border, 1.5f, 1.5f, 29f, 29f);
                    }
                    float fontSize = (label.Length >= 3) ? 8.5f : 11f;
                    using (Font f = new Font("Segoe UI", fontSize, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush tb = new SolidBrush(System.Drawing.Color.FromArgb(245, 250, 255)))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.DrawString(label, f, tb, new RectangleF(0, 1, 32, 31), sf);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(hIcon).Clone(); }
                finally { PowerEngine.DestroyIcon(hIcon); }
            }
        }

        public static void AnimatePageEntrance(UIElement element)
        {
            TranslateTransform tt = new TranslateTransform(0, 12);
            element.RenderTransform = tt;
            element.Opacity = 0;

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
            DoubleAnimation slide = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(210)) { EasingFunction = ease };

            element.BeginAnimation(UIElement.OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        public static void StartPulseAnimation(UIElement dot)
        {
            DoubleAnimation pulse = new DoubleAnimation(1.0, 0.3, TimeSpan.FromSeconds(1.5))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            dot.BeginAnimation(UIElement.OpacityProperty, pulse);
        }

        public static Style CreateToggleStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='VerticalAlignment' Value='Center'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>" +
                "    <Border x:Name='Track' Width='44' Height='24' CornerRadius='12' Background='#26FFFFFF' BorderBrush='#34FFFFFF' BorderThickness='1'>" +
                "      <Grid><Ellipse x:Name='Thumb' Width='18' Height='18' Fill='#CBD5E1' HorizontalAlignment='Left' Margin='2,0,0,0'>" +
                "        <Ellipse.RenderTransform><TranslateTransform x:Name='Shift' X='0'/></Ellipse.RenderTransform>" +
                "      </Ellipse></Grid>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers>" +
                "      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Track' Property='BorderBrush' Value='#8038BDF8'/></Trigger>" +
                "      <Trigger Property='IsChecked' Value='True'>" +
                "        <Setter TargetName='Track' Property='Background'>" +
                "          <Setter.Value><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#38BDF8' Offset='0'/><GradientStop Color='#3B82F6' Offset='1'/></LinearGradientBrush></Setter.Value>" +
                "        </Setter>" +
                "        <Setter TargetName='Track' Property='BorderBrush' Value='#60A5FA'/>" +
                "        <Setter TargetName='Thumb' Property='Fill' Value='#FFFFFF'/>" +
                "        <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "          <DoubleAnimation Storyboard.TargetName='Shift' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.17'>" +
                "            <DoubleAnimation.EasingFunction><BackEase Amplitude='0.35' EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "          </DoubleAnimation>" +
                "        </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "        <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "          <DoubleAnimation Storyboard.TargetName='Shift' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.16'>" +
                "            <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>" +
                "          </DoubleAnimation>" +
                "        </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "      </Trigger>" +
                "      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Track' Property='Opacity' Value='0.35'/></Trigger>" +
                "    </ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateSliderStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>" +
                "    <Grid VerticalAlignment='Center' Height='24'>" +
                "      <Border Height='5' CornerRadius='2.5' Background='#22FFFFFF' VerticalAlignment='Center'/>" +
                "      <Track x:Name='PART_Track'>" +
                "        <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'>" +
                "          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                "            <Border Height='5' CornerRadius='2.5' VerticalAlignment='Center'>" +
                "              <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,0'><GradientStop Color='#38BDF8' Offset='0'/><GradientStop Color='#6366F1' Offset='1'/></LinearGradientBrush></Border.Background>" +
                "            </Border>" +
                "          </ControlTemplate></RepeatButton.Template>" +
                "        </RepeatButton></Track.DecreaseRepeatButton>" +
                "        <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'>" +
                "          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='14' Background='Transparent'/></ControlTemplate></RepeatButton.Template>" +
                "        </RepeatButton></Track.IncreaseRepeatButton>" +
                "        <Track.Thumb><Thumb Width='18' Height='18'>" +
                "          <Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "            <Ellipse x:Name='Dot' Width='18' Height='18' Fill='#FFFFFF' Stroke='#38BDF8' StrokeThickness='3'/>" +
                "            <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Dot' Property='Stroke' Value='#818CF8'/></Trigger></ControlTemplate.Triggers>" +
                "          </ControlTemplate></Thumb.Template>" +
                "        </Thumb></Track.Thumb>" +
                "      </Track>" +
                "    </Grid>" +
                "    <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.35'/></Trigger></ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateNavItemStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='Foreground' Value='#94A3B8'/>" +
                "  <Setter Property='FontSize' Value='12.8'/>" +
                "  <Setter Property='FontWeight' Value='Medium'/>" +
                "  <Setter Property='Margin' Value='0,2'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>" +
                "    <Border x:Name='Bd' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='9' Padding='10,8.5'>" +
                "      <Grid>" +
                "        <Border x:Name='AccentBar' Width='3' Height='16' CornerRadius='1.5' HorizontalAlignment='Left' Margin='-10,0,0,0' Opacity='0'>" +
                "          <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#38BDF8' Offset='0'/><GradientStop Color='#6366F1' Offset='1'/></LinearGradientBrush></Border.Background>" +
                "        </Border>" +
                "        <ContentPresenter VerticalAlignment='Center'/>" +
                "      </Grid>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers>" +
                "      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#14FFFFFF'/><Setter Property='Foreground' Value='#F8FAFC'/></Trigger>" +
                "      <Trigger Property='IsChecked' Value='True'>" +
                "        <Setter TargetName='Bd' Property='Background' Value='#2238BDF8'/>" +
                "        <Setter TargetName='Bd' Property='BorderBrush' Value='#3838BDF8'/>" +
                "        <Setter TargetName='AccentBar' Property='Opacity' Value='1'/>" +
                "        <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "        <Setter Property='FontWeight' Value='SemiBold'/>" +
                "      </Trigger>" +
                "    </ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateSegmentPillStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='RadioButton'>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='Foreground' Value='#94A3B8'/>" +
                "  <Setter Property='FontSize' Value='11.5'/>" +
                "  <Setter Property='FontWeight' Value='Medium'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'>" +
                "    <Border x:Name='Bd' Background='Transparent' CornerRadius='6' Padding='9,4'>" +
                "      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers>" +
                "      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#16FFFFFF'/><Setter Property='Foreground' Value='#F8FAFC'/></Trigger>" +
                "      <Trigger Property='IsChecked' Value='True'>" +
                "        <Setter TargetName='Bd' Property='Background'>" +
                "          <Setter.Value><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#0284C7' Offset='0'/><GradientStop Color='#3B82F6' Offset='1'/></LinearGradientBrush></Setter.Value>" +
                "        </Setter>" +
                "        <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "        <Setter Property='FontWeight' Value='SemiBold'/>" +
                "      </Trigger>" +
                "      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.35'/></Trigger>" +
                "    </ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateGlassButtonStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#1AFFFFFF'/>" +
                "  <Setter Property='Foreground' Value='#E2E8F0'/>" +
                "  <Setter Property='Padding' Value='12,6.5'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='FontWeight' Value='Medium'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='RenderTransformOrigin' Value='0.5,0.5'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "    <Border x:Name='Bd' Background='{TemplateBinding Background}' BorderBrush='#26FFFFFF' BorderThickness='1' CornerRadius='8' Padding='{TemplateBinding Padding}'>" +
                "      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers>" +
                "      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#28FFFFFF'/><Setter TargetName='Bd' Property='BorderBrush' Value='#4838BDF8'/><Setter Property='Foreground' Value='#FFFFFF'/></Trigger>" +
                "      <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Background' Value='#3838BDF8'/></Trigger>" +
                "    </ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreatePrimaryButtonStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "  <Setter Property='Padding' Value='14,7'/>" +
                "  <Setter Property='FontSize' Value='12'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "    <Border x:Name='Bd' CornerRadius='8' Padding='{TemplateBinding Padding}' BorderBrush='#55FFFFFF' BorderThickness='1'>" +
                "      <Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,1'><GradientStop Color='#0EA5E9' Offset='0'/><GradientStop Color='#3B82F6' Offset='1'/></LinearGradientBrush></Border.Background>" +
                "      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers>" +
                "      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.92'/></Trigger>" +
                "      <Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.8'/></Trigger>" +
                "    </ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateDangerButtonStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Background' Value='#E11D48'/>" +
                "  <Setter Property='Foreground' Value='#FFFFFF'/>" +
                "  <Setter Property='Padding' Value='12,5'/>" +
                "  <Setter Property='FontSize' Value='11.5'/>" +
                "  <Setter Property='FontWeight' Value='SemiBold'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "    <Border x:Name='Bd' Background='{TemplateBinding Background}' CornerRadius='12' Padding='{TemplateBinding Padding}'>" +
                "      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#F43F5E'/></Trigger></ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateTitleBarButtonStyle(bool isClose)
        {
            string hoverBg = isClose ? "#D9E11D48" : "#22FFFFFF";
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Setter Property='Width' Value='34'/>" +
                "  <Setter Property='Height' Value='28'/>" +
                "  <Setter Property='Cursor' Value='Hand'/>" +
                "  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>" +
                "    <Border x:Name='Bd' Background='Transparent' CornerRadius='7'>" +
                "      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "    </Border>" +
                "    <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='" + hoverBg + "'/></Trigger></ControlTemplate.Triggers>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        public static Style CreateThinScrollBarStyle()
        {
            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "  <Setter Property='Width' Value='6'/>" +
                "  <Setter Property='MinWidth' Value='6'/>" +
                "  <Setter Property='Background' Value='Transparent'/>" +
                "  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
                "    <Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "      <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "        <Border Background='#38FFFFFF' CornerRadius='3' Margin='1'/>" +
                "      </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "    </Track>" +
                "  </ControlTemplate></Setter.Value></Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }
    }

    /// <summary>
    /// Animated Liquid-Glass Circular Battery Arc Gauge with threshold dot.
    /// </summary>
    public class BatteryRingGauge : Grid
    {
        private readonly System.Windows.Shapes.Path _arcPath;
        private readonly Ellipse _thresholdDot;
        private readonly TextBlock _pctText;
        private readonly TextBlock _subText;
        private double _currentPct = 0;

        public BatteryRingGauge(double diameter)
        {
            Width = diameter;
            Height = diameter;

            double stroke = 8.5;
            double r = (diameter - stroke) / 2.0;

            // Frosted ring track
            Ellipse track = new Ellipse
            {
                Width = diameter - stroke,
                Height = diameter - stroke,
                Stroke = new MediaSolidBrush(MediaColor.FromArgb(30, 255, 255, 255)),
                StrokeThickness = stroke
            };
            Children.Add(track);

            // Dynamic arc path
            _arcPath = new System.Windows.Shapes.Path
            {
                Stroke = Theme.AccentGreen,
                StrokeThickness = stroke,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            Children.Add(_arcPath);

            // Threshold marker dot positioned on ring perimeter
            Canvas dotLayer = new Canvas { Width = diameter, Height = diameter };
            _thresholdDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = Theme.TextMain,
                Stroke = Theme.ShellSolidBg,
                StrokeThickness = 1.5
            };
            dotLayer.Children.Add(_thresholdDot);
            Children.Add(dotLayer);

            // Center readout
            StackPanel center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _pctText = new TextBlock { Text = "--%", FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Theme.TextMain, HorizontalAlignment = HorizontalAlignment.Center };
            _subText = new TextBlock { Text = "BATTERY", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Theme.TextSub, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) };
            center.Children.Add(_pctText);
            center.Children.Add(_subText);
            Children.Add(center);

            SetValue(0, 30, Theme.AccentGreen, "BATTERY");
        }

        public void SetValue(double percent, int thresholdPercent, MediaBrush arcBrush, string caption)
        {
            _currentPct = Math.Max(0, Math.Min(100, percent));
            _arcPath.Stroke = arcBrush;
            _pctText.Text = string.Format("{0:0}%", _currentPct);
            _subText.Text = caption;

            double diameter = Width;
            double stroke = 8.5;
            double r = (diameter - stroke) / 2.0;
            double cx = diameter / 2.0;
            double cy = diameter / 2.0;

            // Update arc geometry (start at 12 o'clock = -90 deg, clockwise)
            double sweep = (_currentPct >= 99.8) ? 359.6 : (_currentPct * 3.6);
            if (sweep < 1.0)
            {
                _arcPath.Data = null;
            }
            else
            {
                double startRad = -Math.PI / 2.0;
                double endRad = startRad + (sweep * Math.PI / 180.0);
                MediaPoint startPt = new MediaPoint(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
                MediaPoint endPt = new MediaPoint(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));

                PathFigure fig = new PathFigure { StartPoint = startPt, IsClosed = false };
                fig.Segments.Add(new ArcSegment(endPt, new System.Windows.Size(r, r), 0, sweep > 180.0, SweepDirection.Clockwise, true));
                PathGeometry geom = new PathGeometry();
                geom.Figures.Add(fig);
                _arcPath.Data = geom;
            }

            // Position threshold dot
            double tRad = -Math.PI / 2.0 + (thresholdPercent * 3.6 * Math.PI / 180.0);
            Canvas.SetLeft(_thresholdDot, cx + r * Math.Cos(tRad) - 3.5);
            Canvas.SetTop(_thresholdDot, cy + r * Math.Sin(tRad) - 3.5);
        }
    }
}
