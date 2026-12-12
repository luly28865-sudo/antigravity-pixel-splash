using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace AntigravitySplash;

public partial class SplashWindow : Window
{
    private static readonly string[] PaletteHex =
    {
        "#2563EB", "#3B82F6", "#0EA5E9", "#06B6D4",
        "#14B8A6", "#10B981", "#22C55E", "#84CC16",
        "#EAB308", "#F59E0B", "#F97316", "#FB7185",
        "#EF4444", "#EC4899", "#A855F7", "#6366F1"
    };

    private static readonly Brush InactiveBrush = CreateBrush("#E2E8F0");
    private static readonly Brush BlueAccent = CreateBrush("#3B82F6");
    private static readonly Brush GreenAccent = CreateBrush("#10B981");
    private static readonly Brush OrangeAccent = CreateBrush("#F97316");
    private static readonly Brush VioletAccent = CreateBrush("#8B5CF6");

    private readonly bool _previewMode;
    private readonly string[] _passThroughArgs;
    private readonly Brush[] _paletteBrushes;
    private readonly List<Rectangle> _blocks = new();
    private readonly List<UIElement> _bgPixelElements = new();
    private readonly DispatcherTimer _ambientTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly Stopwatch _elapsed = new();
    private readonly Stopwatch _introClock = new();
    private readonly Stopwatch _exitClock = new();

    // Timeline: 1.88s..2.92s crisp uncovered Antigravity logo showcase -> 2.92s..3.58s collapse into Black Hole -> 3.58s..3.88s full gravity pull tug -> 3.88s+ 4 corner logos spiral in!
    private const double BlackHoleMorphStart = 2.92;
    private const double BlackHoleMorphDuration = 0.66;
    private const double BlackHoleOrbitStart = 3.88;

    private int _tickCount;
    private int _filledBlocks;
    private double _spiralProgress;
    private double _lastRenderSec;
    private bool _emblemRevealed;
    private bool _blackHoleActive;
    private bool _awaitingDetonation;
    private bool _isExiting;
    private bool _targetReady;
    private IntPtr _detectedTargetHwnd = IntPtr.Zero;

    public SplashWindow() : this(previewMode: true, passThroughArgs: Array.Empty<string>())
    {
    }

    public SplashWindow(bool previewMode, string[] passThroughArgs, double headlessWidth = 0, double headlessHeight = 0)
    {
        _previewMode = previewMode;
        _passThroughArgs = passThroughArgs;

        InitializeComponent();

        // Cover full primary screen edge-to-edge (including taskbar), or use headless snapshot size
        Left = 0;
        Top = 0;
        Width = headlessWidth > 0 ? headlessWidth : SystemParameters.PrimaryScreenWidth;
        Height = headlessHeight > 0 ? headlessHeight : SystemParameters.PrimaryScreenHeight;

        _paletteBrushes = Array.ConvertAll(PaletteHex, CreateBrush);
        BuildPixelBlocks();
        BuildPixelBackgroundDecor();
        ApplyResponsiveLayout();

        if (!_previewMode || headlessWidth > 0)
        {
            PreviewHint.Visibility = Visibility.Collapsed;
            CloseButton.Visibility = Visibility.Collapsed;
        }

        _ambientTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(360) };
        _ambientTimer.Tick += AmbientTimer_Tick;

        _progressTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_previewMode ? 145 : 220)
        };
        _progressTimer.Tick += ProgressTimer_Tick;

        if (headlessWidth <= 0)
        {
            Loaded += SplashWindow_Loaded;
            Closed += SplashWindow_Closed;
        }
    }

    /// <summary>
    /// Deterministic state setup for headless keyframe contact-sheet verification.
    /// </summary>
    internal void ApplySnapshotState(double introTime, double exitTime, int filledBlocks, bool showHud, double spiralOverride = -1.0)
    {
        double bhMorph = Math.Clamp((introTime - BlackHoleMorphStart) / BlackHoleMorphDuration, 0.0, 1.0);
        double bhPull = SmoothStep(0.32, 0.88, bhMorph);
        _blackHoleActive = introTime >= BlackHoleOrbitStart || spiralOverride > 0.0 || exitTime >= 0.0;

        UpdateProgressVisuals(filledBlocks);
        if (showHud && !_blackHoleActive && bhMorph > 0.02)
        {
            StatusText.Text = "正在开启引力奇点";
            PromptArrow.Foreground = VioletAccent;
            CursorBlock.Fill = VioletAccent;
        }

        EmblemLayer.BeginAnimation(OpacityProperty, null);
        BootHudStack.BeginAnimation(OpacityProperty, null);
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CircleFrame.BeginAnimation(OpacityProperty, null);
        OrbitRing.BeginAnimation(OpacityProperty, null);
        LogoZoomTarget.BeginAnimation(OpacityProperty, null);

        double spiralP = spiralOverride >= 0.0
            ? Math.Clamp(spiralOverride, 0.0, 1.0)
            : (_blackHoleActive ? (double)filledBlocks / _paletteBrushes.Length : 0.0);

        if (exitTime >= 0)
        {
            const double boomAt = 0.175;
            EmblemLayer.Opacity = 0.0;
            bhMorph = 1.0;
            bhPull = 1.0;
            spiralP = 1.0;

            if (exitTime < boomAt)
            {
                CardChrome.Opacity = 1.0;
                BootHudStack.Opacity = 1.0;
            }
            else
            {
                if (!PixelGlassShatterLayer.HasSnapshot)
                {
                    CardChrome.Opacity = 1.0;
                    BootHudStack.Opacity = 1.0;
                    CardChrome.Measure(new Size(Width, Height));
                    CardChrome.Arrange(new Rect(0, 0, Width, Height));
                    CardChrome.UpdateLayout();
                    PixelGlassShatterLayer.CaptureBackdrop(CardChrome, Width, Height);
                }
                CardChrome.Opacity = 0.0;
                BootHudStack.Opacity = 0.0;
            }
        }
        else if (showHud)
        {
            CardChrome.Opacity = 1.0;
            EmblemIntroScale.ScaleX = 1.0;
            EmblemIntroScale.ScaleY = 1.0;
            BootHudStack.Opacity = 1.0;
            PixelGlassShatterLayer.ClearSnapshot();
            ApplyBlackHoleMorphVisuals(bhMorph, introTime);
        }
        else
        {
            CardChrome.Opacity = 1.0;
            EmblemLayer.Opacity = 0.0;
            EmblemIntroScale.ScaleX = 0.6;
            EmblemIntroScale.ScaleY = 0.6;
            BootHudStack.Opacity = 0.0;
            PixelGlassShatterLayer.ClearSnapshot();
        }

        double bgT = exitTime >= 0 ? introTime + exitTime : introTime;
        PixelWelcomeLayer.SetState(introTime, exitTime, spiralP, bgT);
        PixelBlackHoleLayer.SetState(bgT, bhMorph, spiralP, exitTime);
        PixelGlassShatterLayer.SetExitTime(exitTime);
        PixelBounceLayer.SetTime(bgT);
        PixelLogosBackLayer.SetState(bgT, spiralP, exitTime, bhPull);
        PixelLogosFrontLayer.SetState(bgT, spiralP, exitTime, bhPull);
    }

    private void ApplyBlackHoleMorphVisuals(double bhMorph, double timeSec)
    {
        if (bhMorph <= 0.001)
        {
            EmblemLayer.Opacity = 1.0;
            CircleFrame.Opacity = 1.0;
            CircleScale.ScaleX = 1.0;
            CircleScale.ScaleY = 1.0;
            OrbitRing.Opacity = 1.0;
            OrbitScale.ScaleX = 1.0;
            OrbitScale.ScaleY = 1.0;
            LogoZoomTarget.Opacity = 1.0;
            LogoZoomScale.ScaleX = 1.0;
            LogoZoomScale.ScaleY = 1.0;
            LogoMorphRotate.Angle = 0.0;
            SparkleA.Opacity = 1.0;
            SparkleB.Opacity = 1.0;
            return;
        }

        if (bhMorph >= 0.74)
        {
            EmblemLayer.Opacity = 0.0;
            return;
        }

        double implode = Math.Clamp((bhMorph - 0.14) / 0.58, 0.0, 1.0);
        double easeIn = implode * implode;
        double logoScale = bhMorph < 0.16
            ? 1.0 + 0.14 * (bhMorph / 0.16)
            : Math.Max(0.06, 1.14 * (1.0 - easeIn * 0.94));
        double frameScale = bhMorph < 0.14
            ? 1.0 + 0.08 * (bhMorph / 0.14)
            : Math.Max(0.10, 1.08 * (1.0 - easeIn * 0.90));

        EmblemLayer.Opacity = Math.Clamp(1.0 - SmoothStep(0.42, 0.74, bhMorph), 0.0, 1.0);
        LogoZoomTarget.Opacity = Math.Clamp(1.0 - SmoothStep(0.38, 0.70, bhMorph), 0.0, 1.0);
        LogoZoomScale.ScaleX = logoScale;
        LogoZoomScale.ScaleY = logoScale;
        LogoMorphRotate.Angle = Math.Pow(implode, 1.35) * 260.0;

        CircleFrame.Opacity = Math.Clamp(1.0 - SmoothStep(0.28, 0.62, bhMorph), 0.0, 1.0);
        CircleScale.ScaleX = frameScale;
        CircleScale.ScaleY = frameScale;

        OrbitRing.Opacity = Math.Clamp(1.0 - SmoothStep(0.18, 0.56, bhMorph), 0.0, 1.0);
        double orbScale = Math.Max(0.24, 1.0 - implode * 0.76);
        OrbitScale.ScaleX = orbScale;
        OrbitScale.ScaleY = orbScale;
        RingRotate.Angle = (RingRotate.Angle + 14.0) % 360.0;

        double sparkFade = Math.Clamp(1.0 - SmoothStep(0.08, 0.36, bhMorph), 0.0, 1.0);
        SparkleA.Opacity = sparkFade;
        SparkleB.Opacity = sparkFade;

        if (bhMorph < 0.38)
        {
            EmblemFloat.Y = Math.Round(Math.Sin(timeSec * 85.0) * 2.5);
        }
        else
        {
            EmblemFloat.Y = 0;
        }
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private void ApplyResponsiveLayout()
    {
        if (Height >= 760)
        {
            EmblemLayer.Margin = new Thickness(0, -136, 0, 0);
            BootHudStack.Margin = new Thickness(0, 248, 0, 0);
            BootHudScale.ScaleX = 1.0;
            BootHudScale.ScaleY = 1.0;
            PixelWelcomeLayer.EmblemCenterOffsetY = -68.0;
            PixelBlackHoleLayer.EmblemCenterOffsetY = -68.0;
            PixelGlassShatterLayer.EmblemCenterOffsetY = -68.0;
            PixelLogosBackLayer.EmblemCenterOffsetY = -68.0;
            PixelLogosFrontLayer.EmblemCenterOffsetY = -68.0;
            return;
        }

        // Compact or high-DPI screens: scale HUD gently and keep generous clearance above bottom GRID tag
        double hudScale = Math.Clamp(Height / 640.0, 0.70, 0.96);
        double emblemOffsetY = Math.Round(Height * 0.145);
        double hudOffsetY = Math.Round(Height * 0.215);

        EmblemLayer.Margin = new Thickness(0, -emblemOffsetY * 2.0, 0, 0);
        BootHudStack.Margin = new Thickness(0, hudOffsetY * 2.0, 0, 0);
        BootHudScale.ScaleX = hudScale;
        BootHudScale.ScaleY = hudScale;
        PixelWelcomeLayer.EmblemCenterOffsetY = -emblemOffsetY;
        PixelBlackHoleLayer.EmblemCenterOffsetY = -emblemOffsetY;
        PixelGlassShatterLayer.EmblemCenterOffsetY = -emblemOffsetY;
        PixelLogosBackLayer.EmblemCenterOffsetY = -emblemOffsetY;
        PixelLogosFrontLayer.EmblemCenterOffsetY = -emblemOffsetY;
    }

    private void EnableClickThrough()
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = GetWindowLong(hwnd, GwlExStyle);
            SetWindowLong(hwnd, GwlExStyle, exStyle | WsExTransparent | WsExLayered);
        }
        catch
        {
            // Ignore style updates during shutdown
        }
    }

    private static Brush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private void BuildPixelBlocks()
    {
        PixelBarPanel.Children.Clear();
        _blocks.Clear();

        for (int i = 0; i < _paletteBrushes.Length; i++)
        {
            var rect = new Rectangle
            {
                Width = 20,
                Height = 20,
                Fill = InactiveBrush,
                Margin = i == _paletteBrushes.Length - 1 ? new Thickness(0) : new Thickness(0, 0, 5, 0)
            };
            PixelBarPanel.Children.Add(rect);
            _blocks.Add(rect);
        }
    }

    private void BuildPixelBackgroundDecor()
    {
        PixelBgCanvas.Children.Clear();
        _bgPixelElements.Clear();

        double w = Width;
        double h = Height;
        ResTag.Text = $"GRID 28PX · {(int)w}x{(int)h}";

        // Tasteful pastel pixel clusters in outer bands (avoiding the 4 corner AI logo zones)
        var decorSpecs = new (double rx, double ry, string kind, string color)[]
        {
            (0.14, 0.30, "plus",    "#AA0EA5E9"),
            (0.06, 0.48, "hollow",  "#8810B981"),
            (0.14, 0.65, "stairs",  "#6622C55E"),
            (0.22, 0.84, "plus",    "#AAF59E0B"),

            (0.84, 0.32, "stairs",  "#66EF4444"),
            (0.92, 0.46, "plus",    "#AAF97316"),
            (0.84, 0.64, "cluster", "#668B5CF6"),
            (0.76, 0.82, "hollow",  "#886366F1"),
            (0.74, 0.14, "plus",    "#AA3B82F6"),
            (0.26, 0.15, "hollow",  "#8814B8A6"),
            (0.24, 0.78, "dot",     "#AA06B6D4"),
            (0.75, 0.74, "dot",     "#AAA855F7")
        };

        foreach (var (rx, ry, kind, hex) in decorSpecs)
        {
            var brush = CreateBrush(hex);
            double x = Math.Round(w * rx / 14.0) * 14.0;
            double y = Math.Round(h * ry / 14.0) * 14.0;
            UIElement elem = kind switch
            {
                "plus" => CreatePixelPlus(brush),
                "hollow" => CreatePixelHollowSquare(brush),
                "stairs" => CreatePixelStairs(brush),
                "cluster" => CreatePixelCluster(brush),
                _ => new Rectangle { Width = 10, Height = 10, Fill = brush }
            };

            System.Windows.Controls.Canvas.SetLeft(elem, x);
            System.Windows.Controls.Canvas.SetTop(elem, y);
            PixelBgCanvas.Children.Add(elem);
            _bgPixelElements.Add(elem);
        }
    }

    private static UIElement CreatePixelPlus(Brush brush)
    {
        var c = new System.Windows.Controls.Canvas { Width = 18, Height = 18 };
        var v = new Rectangle { Width = 4, Height = 18, Fill = brush };
        var h = new Rectangle { Width = 18, Height = 4, Fill = brush };
        System.Windows.Controls.Canvas.SetLeft(v, 7);
        System.Windows.Controls.Canvas.SetTop(h, 7);
        c.Children.Add(v);
        c.Children.Add(h);
        return c;
    }

    private static UIElement CreatePixelHollowSquare(Brush brush)
    {
        return new System.Windows.Controls.Border
        {
            Width = 22,
            Height = 22,
            BorderBrush = brush,
            BorderThickness = new Thickness(3),
            Background = Brushes.Transparent
        };
    }

    private static UIElement CreatePixelStairs(Brush brush)
    {
        var c = new System.Windows.Controls.Canvas { Width = 42, Height = 42 };
        int[,] cells = { { 0, 0 }, { 1, 0 }, { 1, 1 }, { 2, 1 }, { 2, 2 } };
        for (int i = 0; i < cells.GetLength(0); i++)
        {
            var r = new Rectangle { Width = 12, Height = 12, Fill = brush };
            System.Windows.Controls.Canvas.SetLeft(r, cells[i, 0] * 14);
            System.Windows.Controls.Canvas.SetTop(r, cells[i, 1] * 14);
            c.Children.Add(r);
        }
        return c;
    }

    private static UIElement CreatePixelCluster(Brush brush)
    {
        var c = new System.Windows.Controls.Canvas { Width = 42, Height = 28 };
        int[,] cells = { { 0, 0 }, { 2, 0 }, { 1, 1 }, { 0, 2 } };
        for (int i = 0; i < cells.GetLength(0); i++)
        {
            var r = new Rectangle { Width = 10, Height = 10, Fill = brush };
            System.Windows.Controls.Canvas.SetLeft(r, cells[i, 0] * 14);
            System.Windows.Controls.Canvas.SetTop(r, cells[i, 1] * 14);
            c.Children.Add(r);
        }
        return c;
    }

    private void SplashWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _elapsed.Restart();
        _ambientTimer.Start();
        CompositionTarget.Rendering += OnPixelFrame;
        RestartSequence();

        if (!_previewMode)
        {
            _ = LaunchAndTrackAntigravityAsync();
        }
    }

    private void SplashWindow_Closed(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnPixelFrame;
    }

    private void OnPixelFrame(object? sender, EventArgs e)
    {
        double bgT = _elapsed.Elapsed.TotalSeconds;
        double dt = bgT - _lastRenderSec;
        _lastRenderSec = bgT;
        if (dt <= 0) dt = 0.008;
        if (dt > 0.05) dt = 0.05;

        double introT = _introClock.Elapsed.TotalSeconds;
        double exitT = _isExiting ? _exitClock.Elapsed.TotalSeconds : -1.0;

        if (!_emblemRevealed && introT >= PixelWelcomeCanvas.EmblemRevealTime)
        {
            RevealBootHudAndEmblem();
        }

        // Phase 3: Antigravity logo showcases cleanly (1.88s..2.92s), then collapses into a 3D pixel Black Hole (2.92s..3.58s) and pulls the 4 corner logos before orbit (3.58s..3.88s)!
        double bhMorph = _isExiting
            ? 1.0
            : Math.Clamp((introT - BlackHoleMorphStart) / BlackHoleMorphDuration, 0.0, 1.0);
        double bhPull = SmoothStep(0.32, 0.88, bhMorph);

        if (!_isExiting && _emblemRevealed && bhMorph > 0.001)
        {
            // Release intro pop-in animations once the black-hole collapse starts
            EmblemLayer.BeginAnimation(OpacityProperty, null);
            ApplyBlackHoleMorphVisuals(bhMorph, bgT);

            if (!_blackHoleActive && bhMorph > 0.04)
            {
                StatusText.Text = "正在开启引力奇点";
                PromptArrow.Foreground = VioletAccent;
                CursorBlock.Fill = VioletAccent;
            }
        }

        // Phase 4: Only AFTER the black hole finishes opening & tugging the 4 corners, begin progress & orbital pull!
        if (!_blackHoleActive && !_isExiting && introT >= BlackHoleOrbitStart)
        {
            _blackHoleActive = true;
            UpdateProgressVisuals(_filledBlocks);
            _progressTimer.Interval = TimeSpan.FromMilliseconds(_previewMode ? 125 : 200);
            _progressTimer.Start();
        }

        // Smoothly interpolate spiral convergence (0..1) toward current progress bar fill once black hole is active
        double targetSpiral = _blackHoleActive ? (double)_filledBlocks / _paletteBrushes.Length : 0.0;
        if (!_isExiting)
        {
            if (targetSpiral > _spiralProgress)
            {
                double lerpStep = (targetSpiral - _spiralProgress) * Math.Min(1.0, dt * 7.2);
                double minStep = targetSpiral >= 0.999 ? dt * 0.65 : dt * 0.16;
                _spiralProgress = Math.Min(targetSpiral, _spiralProgress + Math.Max(lerpStep, minStep));
            }
            else if (targetSpiral < _spiralProgress)
            {
                _spiralProgress = targetSpiral;
            }

            // The exact instant all 4 spiraling logos plunge into the black hole at 100%, DETONATE!
            if (_awaitingDetonation && _spiralProgress >= 0.992)
            {
                _awaitingDetonation = false;
                if (!_previewMode && _detectedTargetHwnd != IntPtr.Zero)
                {
                    FocusTargetWindow(_detectedTargetHwnd);
                }
                PlayLogoPopZoomExit();
                exitT = 0.0;
            }
        }

        // Repaint PixelWelcomeLayer during intro, critical convergence buildup (spiral > 0.60), and supernova exit
        if (introT <= 2.48 || (!_isExiting && _spiralProgress > 0.60) || (_isExiting && exitT <= 1.35))
        {
            PixelWelcomeLayer.SetState(introT, exitT, _isExiting ? 1.0 : _spiralProgress, bgT);
        }

        // Snap CardChrome invisible at the exact millisecond of detonation (0.175s) so the shattered glass panes
        // take over seamlessly and expose the real Antigravity workspace behind the cracks!
        if (_isExiting)
        {
            if (exitT >= 0.175 && CardChrome.Opacity > 0.0)
            {
                CardChrome.Opacity = 0.0;
            }
            if (exitT <= 1.35)
            {
                PixelGlassShatterLayer.SetExitTime(exitT);
            }
        }

        // Subtle morph tremor -> progressive buildup rumble -> vacuum hit-stop stillness -> massive 16px supernova screen shake!
        if (!_isExiting && bhMorph > 0.14 && bhMorph < 0.72)
        {
            double mEnv = Math.Sin(((bhMorph - 0.14) / 0.58) * Math.PI);
            double amp = 2.0 * mEnv;
            RootShakeTransform.X = Math.Round(Math.Sin(bgT * 74.0) * amp / 2.0) * 2.0;
            RootShakeTransform.Y = Math.Round(Math.Cos(bgT * 92.0) * amp * 0.85 / 2.0) * 2.0;
        }
        else if (!_isExiting && _blackHoleActive && _spiralProgress > 0.72)
        {
            double charge = (_spiralProgress - 0.72) / 0.28;
            double amp = 1.5 + charge * charge * 4.5;
            RootShakeTransform.X = Math.Round(Math.Sin(bgT * 88.0) * amp / 2.0) * 2.0;
            RootShakeTransform.Y = Math.Round(Math.Cos(bgT * 106.0) * amp * 0.85 / 2.0) * 2.0;
        }
        else if (_isExiting && exitT < 0.110)
        {
            RootShakeTransform.X = Math.Round(Math.Sin(exitT * 145.0) * 6.5 / 2.0) * 2.0;
            RootShakeTransform.Y = Math.Round(Math.Cos(exitT * 168.0) * 5.5 / 2.0) * 2.0;
        }
        else if (_isExiting && exitT >= 0.110 && exitT < 0.175)
        {
            RootShakeTransform.X = 0;
            RootShakeTransform.Y = 0;
        }
        else if (_isExiting && exitT >= 0.175 && exitT <= 0.60)
        {
            double st = exitT - 0.175;
            double amp = 16.0 * Math.Exp(-st * 9.0);
            RootShakeTransform.X = Math.Round(Math.Sin(st * 96.0) * amp / 2.0) * 2.0;
            RootShakeTransform.Y = Math.Round(Math.Cos(st * 118.0) * amp * 0.85 / 2.0) * 2.0;
        }
        else if (RootShakeTransform.X != 0 || RootShakeTransform.Y != 0)
        {
            RootShakeTransform.X = 0;
            RootShakeTransform.Y = 0;
        }

        // Keep background bouncing squares, center 3D pixel black hole, and dual-pass 3D orbiting AI logos animated
        PixelBounceLayer.SetTime(bgT);
        double activeSpiral = _isExiting ? 1.0 : _spiralProgress;
        if (bhMorph > 0.001 || (_isExiting && exitT <= 0.22))
        {
            PixelBlackHoleLayer.SetState(bgT, bhMorph, activeSpiral, exitT);
        }
        PixelLogosBackLayer.SetState(bgT, activeSpiral, exitT, bhPull);
        PixelLogosFrontLayer.SetState(bgT, activeSpiral, exitT, bhPull);
    }

    private void RevealBootHudAndEmblem()
    {
        _emblemRevealed = true;

        var popDur = TimeSpan.FromMilliseconds(320);
        var popEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };
        var fadeEase = new CubicEase { EasingMode = EasingMode.EaseOut };

        EmblemLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = fadeEase });
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.55, 1.0, popDur) { EasingFunction = popEase });
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.55, 1.0, popDur) { EasingFunction = popEase });
        BootHudStack.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = fadeEase });
    }

    private void AmbientTimer_Tick(object? sender, EventArgs e)
    {
        if (_isExiting)
        {
            return;
        }

        _tickCount++;
        CursorBlock.Visibility = (_tickCount % 2 == 0) ? Visibility.Visible : Visibility.Hidden;

        if (!_blackHoleActive && _introClock.Elapsed.TotalSeconds < BlackHoleMorphStart)
        {
            double[] floatSteps = { 0, -1, -2, -1 };
            EmblemFloat.Y = floatSteps[_tickCount % floatSteps.Length];
            RingRotate.Angle = (_tickCount * 22.5) % 360;
            SparkleA.Opacity = (_tickCount % 3 == 0) ? 0.25 : 1.0;
            SparkleB.Opacity = (_tickCount % 3 == 1) ? 0.25 : 1.0;
        }

        // Subtle stepped pixel blink on background decor elements
        for (int i = 0; i < _bgPixelElements.Count; i++)
        {
            _bgPixelElements[i].Opacity = ((_tickCount + i) % 5 == 0) ? 0.35 : 0.92;
        }
    }

    private void RestartSequence()
    {
        _isExiting = false;
        _emblemRevealed = false;
        _blackHoleActive = false;
        _awaitingDetonation = false;
        _spiralProgress = 0.0;
        _lastRenderSec = _elapsed.Elapsed.TotalSeconds;
        _progressTimer.Stop();
        _exitClock.Reset();
        _introClock.Restart();
        _filledBlocks = 0;

        // Reset HUD & Emblem so Pixel Welcome -> Antigravity Logo -> Black Hole plays cleanly from start
        RootShakeTransform.X = 0;
        RootShakeTransform.Y = 0;
        CardChrome.BeginAnimation(OpacityProperty, null);
        CardChrome.Opacity = 1.0;
        CardChromeScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CardChromeScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CardChromeScale.ScaleX = 1.0;
        CardChromeScale.ScaleY = 1.0;
        EmblemLayer.BeginAnimation(OpacityProperty, null);
        EmblemLayer.Opacity = 0.0;
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        EmblemIntroScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        EmblemIntroScale.ScaleX = 0.55;
        EmblemIntroScale.ScaleY = 0.55;
        CircleFrame.BeginAnimation(OpacityProperty, null);
        CircleFrame.Opacity = 1.0;
        CircleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CircleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CircleScale.ScaleX = 1.0;
        CircleScale.ScaleY = 1.0;
        OrbitRing.BeginAnimation(OpacityProperty, null);
        OrbitRing.Opacity = 1.0;
        OrbitScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        OrbitScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        OrbitScale.ScaleX = 1.0;
        OrbitScale.ScaleY = 1.0;
        LogoZoomTarget.BeginAnimation(OpacityProperty, null);
        LogoZoomTarget.Opacity = 1.0;
        LogoZoomScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        LogoZoomScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        LogoZoomScale.ScaleX = 1.0;
        LogoZoomScale.ScaleY = 1.0;
        LogoMorphRotate.Angle = 0.0;
        SparkleA.BeginAnimation(OpacityProperty, null);
        SparkleA.Opacity = 1.0;
        SparkleB.BeginAnimation(OpacityProperty, null);
        SparkleB.Opacity = 1.0;
        BootHudStack.BeginAnimation(OpacityProperty, null);
        BootHudStack.Opacity = 0.0;

        UpdateProgressVisuals(0);
        PixelWelcomeLayer.SetState(0.0, -1.0);
        PixelBlackHoleLayer.SetState(0.0, 0.0, 0.0, -1.0);
        PixelGlassShatterLayer.ClearSnapshot();
        PixelLogosBackLayer.SetState(0.0, 0.0, -1.0, 0.0);
        PixelLogosFrontLayer.SetState(0.0, 0.0, -1.0, 0.0);
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        if (_isExiting || _awaitingDetonation)
        {
            return;
        }

        int total = _paletteBrushes.Length;

        if (_previewMode)
        {
            _filledBlocks++;
            UpdateProgressVisuals(_filledBlocks);

            if (_filledBlocks >= total)
            {
                _progressTimer.Stop();
                _awaitingDetonation = true;
            }
            return;
        }

        // Real launcher mode: pace smoothly while Antigravity's spinner is still up,
        // then rapidly complete to 100% once the actual chat UI has rendered.
        int maxWhileWaiting = total - 2;
        if (_targetReady && _elapsed.ElapsedMilliseconds >= 1200)
        {
            _progressTimer.Interval = TimeSpan.FromMilliseconds(85);
            _filledBlocks = Math.Min(total, _filledBlocks + 2);
            UpdateProgressVisuals(_filledBlocks);

            if (_filledBlocks >= total)
            {
                _progressTimer.Stop();
                _awaitingDetonation = true;
            }
        }
        else if (_filledBlocks < maxWhileWaiting)
        {
            _filledBlocks++;
            UpdateProgressVisuals(_filledBlocks);

            // Slow down gently past 62% so the bar feels alive during longer cold boots.
            if (_filledBlocks >= 10)
            {
                _progressTimer.Interval = TimeSpan.FromMilliseconds(750);
            }
        }
    }

    private async Task LaunchAndTrackAntigravityAsync()
    {
        string targetExe = ResolveAntigravityExe();
        if (!File.Exists(targetExe))
        {
            StatusText.Text = "未找到 Antigravity 主程序";
            await Task.Delay(2000);
            Close();
            return;
        }

        var preExistingWindows = FindVisibleAntigravityWindows();

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = targetExe,
                UseShellExecute = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(targetExe) ?? Environment.CurrentDirectory
            };

            foreach (string arg in _passThroughArgs)
            {
                startInfo.ArgumentList.Add(arg);
            }

            Process.Start(startInfo);
        }
        catch
        {
            StatusText.Text = "启动 Antigravity 失败";
            await Task.Delay(2000);
            Close();
            return;
        }

        // Wait until Antigravity's actual UI has replaced the dark-gray loading spinner.
        const int maxWaitMs = 35000;
        int consecutiveReadyFrames = 0;

        while (!_isExiting && _elapsed.ElapsedMilliseconds < maxWaitMs)
        {
            await Task.Delay(200);

            var currentWindows = FindVisibleAntigravityWindows();
            IntPtr candidate = currentWindows.FirstOrDefault(h => !preExistingWindows.Contains(h));

            if (candidate == IntPtr.Zero && preExistingWindows.Count > 0 && _elapsed.ElapsedMilliseconds >= 1000)
            {
                candidate = currentWindows.FirstOrDefault();
            }

            if (candidate == IntPtr.Zero)
            {
                consecutiveReadyFrames = 0;
                continue;
            }

            _detectedTargetHwnd = candidate;

            // Inspect the actual rendered pixels of Antigravity's window behind our splash.
            if (IsAntigravityUiRendered(candidate))
            {
                consecutiveReadyFrames++;
                if (consecutiveReadyFrames >= 2)
                {
                    _targetReady = true;
                    return;
                }
            }
            else
            {
                consecutiveReadyFrames = 0;
            }
        }

        // Safety fallback so splash never hangs indefinitely.
        _targetReady = true;
    }

    /// <summary>
    /// Captures the target window off-screen using PrintWindow(PW_RENDERFULLCONTENT)
    /// and checks the left sidebar region for real UI elements vs the uniform dark-gray spinner screen.
    /// </summary>
    private static bool IsAntigravityUiRendered(IntPtr hWnd)
    {
        if (!GetWindowRect(hWnd, out RECT rect))
        {
            return false;
        }

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (width < 320 || height < 220)
        {
            return false;
        }

        IntPtr hdcScreen = IntPtr.Zero;
        IntPtr hdcMem = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr hOld = IntPtr.Zero;

        try
        {
            hdcScreen = GetDC(IntPtr.Zero);
            if (hdcScreen == IntPtr.Zero)
            {
                return false;
            }

            hdcMem = CreateCompatibleDC(hdcScreen);
            hBitmap = CreateCompatibleBitmap(hdcScreen, width, height);
            hOld = SelectObject(hdcMem, hBitmap);

            if (!PrintWindow(hWnd, hdcMem, PwRenderFullContent))
            {
                return false;
            }

            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };

            byte[] pixels = new byte[width * height * 4];
            int scanLines = GetDIBits(hdcMem, hBitmap, 0, (uint)height, pixels, ref bmi, 0);
            if (scanLines == 0)
            {
                return false;
            }

            // Sample the left sidebar area (3%..20% width, 6%..52% height),
            // completely avoiding the center loading spinner and top-right window controls.
            int xStart = Math.Max(8, (int)(width * 0.03));
            int xEnd = Math.Min(width - 8, (int)(width * 0.20));
            int yStart = Math.Max(36, (int)(height * 0.06));
            int yEnd = Math.Min(height - 20, (int)(height * 0.52));

            int baseOffset = (yStart * width + xStart) * 4;
            int baseLum = (299 * pixels[baseOffset + 2] + 587 * pixels[baseOffset + 1] + 114 * pixels[baseOffset]) / 1000;

            int minLum = 255;
            int maxLum = 0;
            int contrastPixels = 0;

            for (int y = yStart; y < yEnd; y += 5)
            {
                int rowOffset = y * width * 4;
                for (int x = xStart; x < xEnd; x += 5)
                {
                    int idx = rowOffset + x * 4;
                    int b = pixels[idx];
                    int g = pixels[idx + 1];
                    int r = pixels[idx + 2];
                    int lum = (299 * r + 587 * g + 114 * b) / 1000;

                    if (lum < minLum) minLum = lum;
                    if (lum > maxLum) maxLum = lum;
                    if (Math.Abs(lum - baseLum) >= 32)
                    {
                        contrastPixels++;
                    }
                }
            }

            // Real UI sidebar has text/icons/borders with clear luminance range and contrast;
            // the loading spinner screen is flat uniform dark gray in this region.
            return (maxLum - minLum) >= 45 && contrastPixels >= 16;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (hdcMem != IntPtr.Zero && hOld != IntPtr.Zero) SelectObject(hdcMem, hOld);
            if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
            if (hdcMem != IntPtr.Zero) DeleteDC(hdcMem);
            if (hdcScreen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, hdcScreen);
        }
    }

    private static string ResolveAntigravityExe()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] candidates =
        {
            System.IO.Path.Combine(localAppData, "Programs", "Antigravity", "Antigravity.exe"),
            System.IO.Path.Combine(localAppData, "Antigravity", "Antigravity.exe"),
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Antigravity", "Antigravity.exe")
        };

        return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
    }

    private static List<IntPtr> FindVisibleAntigravityWindows()
    {
        var result = new List<IntPtr>();
        try
        {
            var pids = new HashSet<uint>(
                Process.GetProcessesByName("Antigravity").Select(p => (uint)p.Id));

            if (pids.Count == 0)
            {
                return result;
            }

            EnumWindows((hWnd, _) =>
            {
                if (!IsWindowVisible(hWnd))
                {
                    return true;
                }

                GetWindowThreadProcessId(hWnd, out uint pid);
                if (!pids.Contains(pid))
                {
                    return true;
                }

                if (GetWindowRect(hWnd, out RECT rect))
                {
                    int width = rect.Right - rect.Left;
                    int height = rect.Bottom - rect.Top;
                    if (width >= 320 && height >= 220)
                    {
                        result.Add(hWnd);
                    }
                }

                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Ignore transient process enumeration errors.
        }

        return result;
    }

    private static void FocusTargetWindow(IntPtr hWnd)
    {
        try
        {
            if (IsIconic(hWnd))
            {
                ShowWindow(hWnd, SwRestore);
            }
            SetForegroundWindow(hWnd);
        }
        catch
        {
            // Ignore focus restrictions.
        }
    }

    private void UpdateProgressVisuals(int count)
    {
        int total = _paletteBrushes.Length;
        for (int i = 0; i < total; i++)
        {
            _blocks[i].Fill = i < count ? _paletteBrushes[i] : InactiveBrush;
        }

        int pct = (int)Math.Round((double)count / total * 100);
        PercentText.Text = $"{pct}%";

        if (!_blackHoleActive)
        {
            StatusText.Text = "正在唤醒工作区";
            PromptArrow.Foreground = BlueAccent;
            CursorBlock.Fill = BlueAccent;
        }
        else if (count < 5)
        {
            StatusText.Text = "黑洞引力锁定中";
            PromptArrow.Foreground = VioletAccent;
            CursorBlock.Fill = VioletAccent;
        }
        else if (count < 10)
        {
            StatusText.Text = "正在汇聚多核引擎";
            PromptArrow.Foreground = GreenAccent;
            CursorBlock.Fill = GreenAccent;
        }
        else if (count < total)
        {
            StatusText.Text = "引力临界蓄能中";
            PromptArrow.Foreground = OrangeAccent;
            CursorBlock.Fill = OrangeAccent;
        }
        else
        {
            StatusText.Text = "准备就绪";
            PromptArrow.Foreground = VioletAccent;
            CursorBlock.Fill = VioletAccent;
        }
    }

    public void PlayLogoPopZoomExit()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _awaitingDetonation = false;
        _exitClock.Restart();
        _ambientTimer.Stop();
        _progressTimer.Stop();
        EmblemFloat.Y = 0;
        EnableClickThrough();

        // Capture the intact 100%-ready splash backdrop into a frozen bitmap so detonation shatters the exact live screen!
        EmblemLayer.BeginAnimation(OpacityProperty, null);
        EmblemLayer.Opacity = 0.0;
        CardChrome.BeginAnimation(OpacityProperty, null);
        CardChrome.Opacity = 1.0;
        BootHudStack.BeginAnimation(OpacityProperty, null);
        BootHudStack.Opacity = 1.0;
        PixelGlassShatterLayer.CaptureBackdrop(CardChrome, ActualWidth > 1 ? ActualWidth : Width, ActualHeight > 1 ? ActualHeight : Height);
        PixelGlassShatterLayer.SetExitTime(0.0);

        var closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1360) };
        closeTimer.Tick += (_, _) =>
        {
            closeTimer.Stop();
            Close();
        };
        closeTimer.Start();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!_previewMode && _detectedTargetHwnd != IntPtr.Zero)
            {
                FocusTargetWindow(_detectedTargetHwnd);
            }
            Close();
        }
        else if (e.Key == Key.Space && _previewMode && !_isExiting)
        {
            RestartSequence();
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2 && !_isExiting)
        {
            if (!_previewMode && _detectedTargetHwnd != IntPtr.Zero)
            {
                FocusTargetWindow(_detectedTargetHwnd);
            }
            PlayLogoPopZoomExit();
        }
    }

    private const int SwRestore = 9;
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExLayered = 0x00080000;
    private const uint PwRenderFullContent = 0x00000002;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, ref BITMAPINFO lpbi, uint uUsage);
}
