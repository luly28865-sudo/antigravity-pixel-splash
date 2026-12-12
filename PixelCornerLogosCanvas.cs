using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AntigravitySplash;

public enum DepthPassMode
{
    All,
    Back,
    Front,
}

/// <summary>
/// Renders crisp aliased 16x16 pixelated brand logos in the four inner corners that lift off
/// into a true 3D tilted perspective orbit around the center emblem (with Back/Front z-occlusion,
/// perspective scaling, atmospheric depth fade, and 3D dotted orbital guide ring).
/// </summary>
public sealed class PixelCornerLogosCanvas : FrameworkElement
{
    private readonly record struct OrbitPoint3D(double X, double Y, double Z, double Persp, double Angle);
    private readonly record struct LogoSpec(
        string Label,
        string[] Grid,
        Brush Primary,
        Brush Accent,
        Brush Dark,
        Brush Light,
        double Phase,
        double EntryDelay);

    // 4x4 Bayer ordered dither matrix for crisp staggered pixel-art logo entrance
    private static readonly double[,] Bayer4x4 =
    {
        {  0 / 16.0,  8 / 16.0,  2 / 16.0, 10 / 16.0 },
        { 12 / 16.0,  4 / 16.0, 14 / 16.0,  6 / 16.0 },
        {  3 / 16.0, 11 / 16.0,  1 / 16.0,  9 / 16.0 },
        { 15 / 16.0,  7 / 16.0, 13 / 16.0,  5 / 16.0 },
    };

    // 16x16 handcrafted pixel-art bitmaps (frozen brushes pre-cached once at startup)
    // '.' = empty, '1' = Primary, '2' = Accent, '3' = Dark, '4' = Light/White
    private static readonly LogoSpec ClaudeLogo = new(
        "CLAUDE",
        new[]
        {
            ".......11.......",
            "..1....11....1..",
            "...1...11...1...",
            "....1..22..1....",
            ".1...1.22.1...1.",
            "..11..2222..11..",
            ".....222222.....",
            "1111222222221111",
            "1111222222221111",
            ".....222222.....",
            "..11..2222..11..",
            ".1...1.22.1...1.",
            "....1..22..1....",
            "...1...11...1...",
            "..1....11....1..",
            ".......11.......",
        },
        Primary:    FreezeBrush(Color.FromRgb(217, 119, 87)),  // #D97757 Claude terracotta
        Accent:     FreezeBrush(Color.FromRgb(242, 159, 126)), // #F29F7E warm highlight
        Dark:       FreezeBrush(Color.FromRgb(180, 88, 58)),
        Light:      FreezeBrush(Colors.White),
        Phase:      0.00,
        EntryDelay: 0.16);

    private static readonly LogoSpec ChatGptLogo = new(
        "CHATGPT",
        new[]
        {
            "....1111........",
            "...122221111....",
            "..121...12221...",
            "..11..111..121..",
            ".111.11.11..11..",
            "122111...111111.",
            "121.1.....1..121",
            "11..1.....1..121",
            "121..1.....1..11",
            "121..1.....1.121",
            ".111111...111221",
            "..11..11.11.111.",
            "..121..111..11..",
            "...12221...121..",
            "....111122221...",
            "........1111....",
        },
        Primary:    FreezeBrush(Color.FromRgb(16, 163, 127)),  // #10A37F OpenAI emerald teal
        Accent:     FreezeBrush(Color.FromRgb(52, 211, 153)),  // #34D399 bright mint accent
        Dark:       FreezeBrush(Color.FromRgb(13, 126, 98)),
        Light:      FreezeBrush(Colors.White),
        Phase:      0.25,
        EntryDelay: 0.30);

    private static readonly LogoSpec DeepSeekLogo = new(
        "DEEPSEEK",
        new[]
        {
            "................",
            "...........11...",
            "....11111..121.1",
            "..11222221..1111",
            ".1222222221..11.",
            ".12211111111.11.",
            "111431111111111.",
            "11111111111111..",
            "11111111111111..",
            "1114411111111...",
            ".11144411111....",
            "..111111111.....",
            ".....1111.......",
            "......11........",
            "................",
            "................",
        },
        Primary:    FreezeBrush(Color.FromRgb(77, 107, 254)),  // #4D6BFE DeepSeek royal blue
        Accent:     FreezeBrush(Color.FromRgb(124, 150, 255)), // #7C96FF bright dorsal highlight
        Dark:       FreezeBrush(Color.FromRgb(23, 37, 84)),    // #172554 crisp pixel eye
        Light:      FreezeBrush(Color.FromRgb(248, 250, 252)), // crisp white belly & sclera
        Phase:      0.50,
        EntryDelay: 0.44);

    private static readonly LogoSpec GrokLogo = new(
        "GROK",
        new[]
        {
            ".............221",
            "............221.",
            "....11111..111..",
            "..111...11111...",
            ".11.......11....",
            ".11......11..1..",
            "11......11...11.",
            "11.....11....11.",
            "11....11.....11.",
            "11...11......11.",
            ".11.11......11..",
            ".1111.......11..",
            "..111.....111...",
            ".11..111111.....",
            "11..............",
            "................",
        },
        Primary:    FreezeBrush(Color.FromRgb(24, 24, 27)),    // #18181B Grok obsidian charcoal
        Accent:     FreezeBrush(Color.FromRgb(99, 102, 241)),  // #6366F1 subtle cosmic slash flare
        Dark:       FreezeBrush(Color.FromRgb(9, 9, 11)),
        Light:      FreezeBrush(Colors.White),
        Phase:      0.75,
        EntryDelay: 0.58);

    private static readonly LogoSpec[] AllLogos = { ClaudeLogo, ChatGptLogo, DeepSeekLogo, GrokLogo };

    private static readonly Brush DropShadowBrush = FreezeBrush(Color.FromArgb(42, 30, 41, 59));
    private static readonly Brush GroundShadowBrush = FreezeBrush(Color.FromArgb(34, 30, 41, 59));
    private static readonly Brush LabelBrush = FreezeBrush(Color.FromArgb(175, 71, 85, 105));
    private static readonly Typeface MonoTypeface = new(new FontFamily("Cascadia Mono, Consolas, Courier New"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    // Pre-cached frozen trail brushes per logo (4 logos x 6 quantized alpha levels)
    private static readonly Brush[,] TrailBrushes = BuildTrailBrushes();
    private static readonly Brush OrbitGuideBackBrush = FreezeBrush(Color.FromArgb(46, 100, 116, 139));
    private static readonly Brush OrbitGuideFrontBrush = FreezeBrush(Color.FromArgb(92, 59, 130, 246));
    private static readonly Brush DepthHazeBrush = FreezeBrush(Color.FromArgb(88, 244, 250, 255));

    private static Brush[,] BuildTrailBrushes()
    {
        Color[] trailCols =
        {
            Color.FromRgb(217, 119, 87), // Claude terracotta
            Color.FromRgb(16, 163, 127), // ChatGPT emerald
            Color.FromRgb(77, 107, 254), // DeepSeek royal blue
            Color.FromRgb(99, 102, 241), // Grok cosmic indigo
        };
        var tbl = new Brush[4, 6];
        for (int i = 0; i < 4; i++)
        {
            for (int a = 0; a < 6; a++)
            {
                byte alpha = (byte)Math.Round(((a + 1) / 6.0) * 205.0);
                tbl[i, a] = FreezeBrush(Color.FromArgb(alpha, trailCols[i].R, trailCols[i].G, trailCols[i].B));
            }
        }
        return tbl;
    }

    private double _time;
    private double _spiralProgress;
    private double _emblemCenterOffsetY = -68.0;
    private double _exitTime = -1.0;
    private double _gravityPull;
    private double _cachedFontPx = -1;
    private double _cachedDpi = -1;
    private FormattedText[]? _cachedLabels;

    public DepthPassMode DepthPass { get; set; } = DepthPassMode.All;

    public double EmblemCenterOffsetY
    {
        get => _emblemCenterOffsetY;
        set => _emblemCenterOffsetY = value;
    }

    public PixelCornerLogosCanvas()
    {
        IsHitTestVisible = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SnapsToDevicePixels = true;
    }

    public void SetState(double seconds, double spiralProgress, double exitTime = -1.0, double gravityPull = 0.0)
    {
        _time = seconds;
        _spiralProgress = Math.Clamp(spiralProgress, 0.0, 1.0);
        _exitTime = exitTime;
        _gravityPull = Math.Clamp(gravityPull, 0.0, 1.0);
        InvalidateVisual();
    }

    /// <summary>
    /// Computes the exact live screen centers of all 4 corner/orbiting logos so the black hole's
    /// gravitational attraction streams lock onto each logo with pixel precision.
    /// </summary>
    public static Point[] ComputeLogoPositions(
        double w,
        double h,
        double emblemCenterOffsetY,
        double spiralProgress,
        double gravityPull)
    {
        double px = Math.Clamp(Math.Round(Math.Min(w, h) / 340.0), 2.0, 4.0);
        double iconSize = 16.0 * px;
        double padX = Math.Round(Math.Clamp(w * 0.042, 46.0, 74.0));
        double padTop = Math.Round(Math.Clamp(h * 0.125, 68.0, 96.0));
        double padBottom = Math.Round(Math.Clamp(h * 0.160, 80.0, 110.0));

        Point targetCenter = new(w * 0.5, h * 0.5 + emblemCenterOffsetY);
        double safeRx = Math.Max(60.0, Math.Min(targetCenter.X, w - targetCenter.X) - iconSize * 0.90);
        double safeRy = Math.Max(48.0, Math.Min(targetCenter.Y, h - targetCenter.Y) - iconSize * 0.72);
        double orbitR = Math.Min(safeRx * 0.86, safeRy * 1.48);

        double[] bxs = { padX, w - padX - iconSize, padX, w - padX - iconSize };
        double[] bys = { padTop, padTop, h - padBottom - iconSize, h - padBottom - iconSize };
        var result = new Point[4];

        for (int i = 0; i < 4; i++)
        {
            Point hc = new(bxs[i] + iconSize * 0.5, bys[i] + iconSize * 0.5);
            OrbitPoint3D pt = ComputeSpiral3D(i, hc, targetCenter, orbitR, spiralProgress, gravityPull);
            result[i] = new Point(pt.X, pt.Y);
        }

        return result;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        // Logos fuse into the singularity core and vaporize right after initial overcharge begins
        if (_exitTime >= 0.095) return;

        // Crisp integer pixel scale: 2px on compact 720x450 preview, 3px on 1080p/1440p, 4px on 4K
        double px = Math.Clamp(Math.Round(Math.Min(w, h) / 340.0), 2.0, 4.0);
        double iconSize = 16.0 * px;

        double padX = Math.Round(Math.Clamp(w * 0.042, 46.0, 74.0));
        double padTop = Math.Round(Math.Clamp(h * 0.125, 68.0, 96.0));
        double padBottom = Math.Round(Math.Clamp(h * 0.160, 80.0, 110.0));

        EnsureLabelCache(px);

        Point targetCenter = new(w * 0.5, h * 0.5 + _emblemCenterOffsetY);
        double safeRx = Math.Max(60.0, Math.Min(targetCenter.X, w - targetCenter.X) - iconSize * 0.90);
        double safeRy = Math.Max(48.0, Math.Min(targetCenter.Y, h - targetCenter.Y) - iconSize * 0.72);
        // Wide grand 3D orbital radius (foreshortened Y lets us sweep wider horizontally while staying 100% in bounds!)
        double orbitR = Math.Min(safeRx * 0.86, safeRy * 1.48);

        // Subtle dotted 3D orbital track ring (split cleanly into Back behind emblem & Front in front of emblem)
        if (_spiralProgress > 0.04 && _spiralProgress < 0.98)
        {
            DrawOrbitGuideRing(dc, targetCenter, orbitR, px, _spiralProgress);
        }

        // Compute current 3D positions for all 4 logos, then sort far -> near (ascending Z) for true depth painter's order
        var homes = new (int idx, double bx, double by, OrbitPoint3D pt)[4];
        double[] bxs = { padX, w - padX - iconSize, padX, w - padX - iconSize };
        double[] bys = { padTop, padTop, h - padBottom - iconSize, h - padBottom - iconSize };

        for (int i = 0; i < 4; i++)
        {
            Point hc = new(bxs[i] + iconSize * 0.5, bys[i] + iconSize * 0.5);
            OrbitPoint3D pt = ComputeSpiral3D(i, hc, targetCenter, orbitR, _spiralProgress, _gravityPull);
            homes[i] = (i, bxs[i], bys[i], pt);
        }

        Array.Sort(homes, static (a, b) => a.pt.Z.CompareTo(b.pt.Z));

        for (int k = 0; k < 4; k++)
        {
            var item = homes[k];
            DrawCornerLogo(dc, item.idx, item.bx, item.by, px, iconSize, targetCenter, orbitR, item.pt);
        }
    }

    private void DrawOrbitGuideRing(DrawingContext dc, Point targetCenter, double orbitR, double px, double p)
    {
        double alignBlend = SmoothStep(0.0, 0.28, p);
        double radDecay = Math.Max(0.0, 1.0 - (p < 0.5 ? 2.0 * p * p : 1.0 - Math.Pow(-2.0 * p + 2.0, 2.0) * 0.5));
        double ringR = orbitR * radDecay;
        if (ringR < 16.0 || alignBlend < 0.08) return;

        double ringFade = alignBlend * SmoothStep(0.04, 0.20, p) * (1.0 - SmoothStep(0.84, 0.98, p));
        if (ringFade <= 0.02) return;

        const double tiltY = 0.52;
        const double rollRad = -0.17; // -10 deg stylish planetary tilt
        double cosRoll = Math.Cos(rollRad);
        double sinRoll = Math.Sin(rollRad);
        double focal = Math.Max(260.0, orbitR * 2.55);

        const int dots = 40;
        dc.PushOpacity(ringFade);
        for (int i = 0; i < dots; i++)
        {
            double ang = (i / (double)dots) * Math.PI * 2.0 + _time * 0.55;
            double lx = Math.Cos(ang) * ringR;
            double ly = Math.Sin(ang) * ringR * tiltY;
            double z = Math.Sin(ang) * ringR * 0.85;

            bool isFront = z > 0.0;
            if (DepthPass == DepthPassMode.Back && isFront) continue;
            if (DepthPass == DepthPassMode.Front && !isFront) continue;

            double rx = lx * cosRoll - ly * sinRoll;
            double ry = lx * sinRoll + ly * cosRoll;
            double persp = focal / Math.Max(80.0, focal - z);

            double sx = targetCenter.X + rx * persp;
            double sy = targetCenter.Y + ry * persp;
            double dotSz = isFront ? Math.Max(2.0, Math.Round(px * 1.15)) : Math.Max(2.0, Math.Round(px * 0.8));
            dc.DrawRectangle(isFront ? OrbitGuideFrontBrush : OrbitGuideBackBrush, null,
                new Rect(Math.Round(sx - dotSz * 0.5), Math.Round(sy - dotSz * 0.5), dotSz, dotSz));
        }
        dc.Pop();
    }

    private void EnsureLabelCache(double px)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (_cachedLabels != null && Math.Abs(_cachedFontPx - px) < 0.01 && Math.Abs(_cachedDpi - dpi) < 0.01)
        {
            return;
        }

        _cachedFontPx = px;
        _cachedDpi = dpi;
        double fontSize = px <= 2.0 ? 8.5 : 10.0;
        _cachedLabels = new FormattedText[AllLogos.Length];
        for (int i = 0; i < AllLogos.Length; i++)
        {
            _cachedLabels[i] = new FormattedText(
                AllLogos[i].Label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                MonoTypeface,
                fontSize,
                LabelBrush,
                dpi);
        }
    }

    // Target 90-degree cardinal angles so the 4 logos lock into symmetric Top / Right / Bottom / Left orbit
    private static readonly double[] TargetCardinalAngles =
    {
        -Math.PI * 0.5, // 0: TL Claude   -> Top (-90°)
         0.0,           // 1: TR ChatGPT  -> Right (0°)
         Math.PI,       // 2: BL DeepSeek -> Left (+180°)
         Math.PI * 0.5, // 3: BR Grok     -> Bottom (+90°)
    };

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static OrbitPoint3D ComputeSpiral3D(int index, Point homeCenter, Point targetCenter, double orbitR, double p, double gravityPull)
    {
        // Smooth gravitational tug displacement toward the black hole before liftoff (C0-continuous into orbit!)
        double toCx = targetCenter.X - homeCenter.X;
        double toCy = targetCenter.Y - homeCenter.Y;
        double toLen = Math.Max(1.0, Math.Sqrt(toCx * toCx + toCy * toCy));
        double tugPx = gravityPull * gravityPull * 14.0;
        Point tugHome = new(homeCenter.X + (toCx / toLen) * tugPx, homeCenter.Y + (toCy / toLen) * tugPx);

        if (p <= 0.0001)
        {
            return new OrbitPoint3D(tugHome.X, tugHome.Y, 1.0, 1.0, 0.0);
        }

        double dx = tugHome.X - targetCenter.X;
        double dy = tugHome.Y - targetCenter.Y;
        double baseAngle = Math.Atan2(dy, dx);

        // Positive clockwise phase delta from widescreen corner onto exact 90° Top/Right/Bottom/Left slot
        double delta = TargetCardinalAngles[index] - baseAngle;
        while (delta < 0.0) delta += Math.PI * 2.0;
        while (delta >= Math.PI * 2.0) delta -= Math.PI * 2.0;

        double alignBlend = SmoothStep(0.0, 0.28, p);
        double radDecay = Math.Max(0.0, 1.0 - (p < 0.5 ? 2.0 * p * p : 1.0 - Math.Pow(-2.0 * p + 2.0, 2.0) * 0.5));
        double angle = baseAngle + delta * alignBlend + Math.Pow(p, 1.40) * (Math.PI * 2.0 * 1.25);

        // True 3D tilted orbital plane (sin(angle) > 0 sweeps IN FRONT of emblem, < 0 ducks BEHIND emblem)
        const double tiltY = 0.52;
        const double rollRad = -0.17; // -10° sculptural planetary roll
        double cosRoll = Math.Cos(rollRad);
        double sinRoll = Math.Sin(rollRad);

        double ringR = orbitR * radDecay;
        double lx = Math.Cos(angle) * ringR;
        double ly = Math.Sin(angle) * ringR * tiltY;
        double z3d = Math.Sin(angle) * ringR * 0.85 * alignBlend;

        double rotX = lx * cosRoll - ly * sinRoll;
        double rotY = lx * sinRoll + ly * cosRoll;

        double focal = Math.Max(260.0, orbitR * 2.55);
        double persp = focal / Math.Max(80.0, focal - z3d);

        double projX = targetCenter.X + rotX * persp;
        double projY = targetCenter.Y + rotY * persp;

        // Smooth blend from exact tugged home position into the 3D orbital projection
        double outX = tugHome.X * (1.0 - alignBlend) + projX * alignBlend;
        double outY = tugHome.Y * (1.0 - alignBlend) + projY * alignBlend;
        double outPersp = 1.0 * (1.0 - alignBlend) + persp * alignBlend;

        // Keep at-rest corner icons on Front pass (z > 0), then obey true 3D z once orbiting
        double outZ = p < 0.08 ? 1.0 : z3d;
        return new OrbitPoint3D(outX, outY, outZ, outPersp, angle);
    }

    private void DrawCornerLogo(
        DrawingContext dc,
        int index,
        double baseX,
        double baseY,
        double px,
        double iconSize,
        Point targetCenter,
        double orbitR,
        OrbitPoint3D cur3D)
    {
        LogoSpec spec = AllLogos[index];

        // Staggered pixel-dither pop-in entrance (0.30s per logo) so Welcome claims initial focus
        double entryP = Math.Clamp((_time - spec.EntryDelay) / 0.30, 0.0, 1.0);
        if (entryP <= 0.001) return;

        double p = _spiralProgress;
        Point homeCenter = new(baseX + iconSize * 0.5, baseY + iconSize * 0.5);

        // 1) Draw depth-sorted 3D pixel comet trail dots (each dot splits cleanly into Back vs Front pass!)
        if (p > 0.04)
        {
            const int trailDots = 10;
            double trailSpan = Math.Min(p, 0.19);
            for (int t = 0; t < trailDots; t++)
            {
                double frac = (t + 1) / (double)(trailDots + 1);
                double tp = p - trailSpan * (1.0 - frac);
                if (tp <= 0.0) continue;

                OrbitPoint3D pt = ComputeSpiral3D(index, homeCenter, targetCenter, orbitR, tp, _gravityPull);
                bool dotFront = pt.Z > 0.0;
                if (DepthPass == DepthPassMode.Back && dotFront) continue;
                if (DepthPass == DepthPassMode.Front && !dotFront) continue;

                double depthFade = dotFront ? 1.0 : 0.62;
                double dotSize = Math.Max(2.0, Math.Round(px * (1.3 + frac * 1.8) * pt.Persp));
                int alphaIdx = Math.Clamp((int)Math.Round(frac * depthFade * 5.0), 0, 5);
                double tx = Math.Round((pt.X - dotSize * 0.5) / 2.0) * 2.0;
                double ty = Math.Round((pt.Y - dotSize * 0.5) / 2.0) * 2.0;
                dc.DrawRectangle(TrailBrushes[index, alphaIdx], null, new Rect(tx, ty, dotSize, dotSize));
            }
        }

        // 2) Only draw this logo on its matching Z-depth pass (z <= 0 behind emblem, z > 0 in front of emblem)
        bool logoFront = cur3D.Z > 0.0;
        if (DepthPass == DepthPassMode.Back && logoFront) return;
        if (DepthPass == DepthPassMode.Front && !logoFront) return;

        // Subtle upward pop-in bounce settling into hover-bob at home corner (fades out once spiral starts)
        double entryLift = (1.0 - entryP) * (1.0 - entryP) * (px * 4.0);
        double cycle = ((_time / 1.35) + spec.Phase) % 1.0;
        double rawBob = Math.Sin(cycle * Math.PI * 2.0) * 0.5 + 0.5;
        double bobWeight = Math.Clamp(1.0 - p / 0.14, 0.0, 1.0) * (1.0 - _gravityPull * 0.65);
        double bobY = Math.Round((rawBob * px * 2.0 * bobWeight - entryLift) / 2.0) * 2.0;

        // Gravitational tremor as the black hole pulls on the 4 corner logos before they tear free!
        double tugTremor = (p <= 0.04 && _gravityPull > 0.05) ? _gravityPull * (1.0 - p / 0.04) : 0.0;
        double tremX = tugTremor > 0.01 ? Math.Round(Math.Sin(_time * 68.0 + index * 2.1) * tugTremor * 2.2) : 0.0;
        double tremY = tugTremor > 0.01 ? Math.Round(Math.Cos(_time * 79.0 + index * 1.7) * tugTremor * 2.2) : 0.0;

        Point curCenter = p > 0.001
            ? new Point(cur3D.X + tremX, cur3D.Y + tremY)
            : new Point(cur3D.X + tremX, cur3D.Y - bobY + tremY);

        // Ground shadow & brand label fade cleanly away as the logo lifts off into 3D orbit
        double homeChromeAlpha = Math.Clamp(1.0 - p / 0.16, 0.0, 1.0);
        double shY = Math.Round(baseY + iconSize + 3.0);
        if (homeChromeAlpha > 0.02)
        {
            double shScale = (0.72 + 0.24 * (1.0 - rawBob)) * entryP;
            double shW = Math.Max(4.0, Math.Round(iconSize * shScale / 2.0) * 2.0);
            double shX = Math.Round(baseX + (iconSize - shW) * 0.5);
            if (homeChromeAlpha < 0.99) dc.PushOpacity(homeChromeAlpha);
            dc.DrawRectangle(GroundShadowBrush, null, new Rect(shX, shY, shW, 2.0));
            if (homeChromeAlpha < 0.99) dc.Pop();
        }

        // Perspective-driven size + gentle merge shrink right at detonation
        double mergeShrink = p > 0.78 ? 1.0 - 0.52 * ((p - 0.78) / 0.22) : 1.0;
        double totalScale = cur3D.Persp * mergeShrink;
        double drawPx = Math.Max(1.0, px * totalScale);
        double drawSize = 16.0 * drawPx;
        double ox = Math.Round(curCenter.X - drawSize * 0.5);
        double oy = Math.Round(curCenter.Y - drawSize * 0.5);

        // Subtle atmospheric depth fade when receding behind the center emblem (z < 0)
        double depthOpacity = logoFront ? 1.0 : Math.Clamp(0.62 + 0.38 * (cur3D.Persp / 1.0), 0.58, 0.92);
        bool pushedDepthOp = depthOpacity < 0.99;
        if (pushedDepthOp) dc.PushOpacity(depthOpacity);

        // Dynamic perspective banking tilt + gravitational lean during pull + gentle self-spin
        double pullLeanDeg = tugTremor * (index % 2 == 0 ? 7.5 : -7.5);
        double selfSpinDeg = p > 0.001 ? Math.Pow(p, 1.35) * 270.0 * (index % 2 == 0 ? 1.0 : -1.0) : pullLeanDeg;
        bool dithering = entryP < 0.999;
        bool pushedRot = Math.Abs(selfSpinDeg) > 0.5;
        if (pushedRot)
        {
            dc.PushTransform(new RotateTransform(selfSpinDeg, curCenter.X, curCenter.Y));
        }

        // Pass 1: Crisp perspective drop shadow (stronger when close in front!)
        double shOff = drawPx * (logoFront ? 1.15 : 0.75);
        for (int row = 0; row < spec.Grid.Length; row++)
        {
            string line = spec.Grid[row];
            for (int col = 0; col < line.Length; col++)
            {
                if (line[col] == '.') continue;
                if (dithering && Bayer4x4[row & 3, col & 3] >= entryP) continue;
                dc.DrawRectangle(DropShadowBrush, null, new Rect(ox + col * drawPx + shOff, oy + row * drawPx + shOff, drawPx, drawPx));
            }
        }

        // Pass 2: Crisp 16x16 brand pixels (frozen pre-cached brushes)
        for (int row = 0; row < spec.Grid.Length; row++)
        {
            string line = spec.Grid[row];
            for (int col = 0; col < line.Length; col++)
            {
                char ch = line[col];
                if (ch == '.') continue;
                if (dithering && Bayer4x4[row & 3, col & 3] >= entryP) continue;
                Brush br = ch switch
                {
                    '2' => spec.Accent,
                    '3' => spec.Dark,
                    '4' => spec.Light,
                    _ => spec.Primary,
                };
                dc.DrawRectangle(br, null, new Rect(ox + col * drawPx, oy + row * drawPx, drawPx, drawPx));
            }
        }

        // Pass 3: Subtle airy pale haze over distant back-orbit icons to reinforce atmospheric perspective
        if (!logoFront && p > 0.14)
        {
            for (int row = 0; row < spec.Grid.Length; row++)
            {
                string line = spec.Grid[row];
                for (int col = 0; col < line.Length; col++)
                {
                    if (line[col] == '.') continue;
                    dc.DrawRectangle(DepthHazeBrush, null, new Rect(ox + col * drawPx, oy + row * drawPx, drawPx, drawPx));
                }
            }
        }

        if (pushedRot) dc.Pop();
        if (pushedDepthOp) dc.Pop();

        // Cached monospace brand tag fades cleanly in on entry and out on liftoff
        if (_cachedLabels != null && entryP > 0.35 && homeChromeAlpha > 0.02)
        {
            FormattedText ft = _cachedLabels[index];
            double labelX = Math.Round(baseX + (iconSize - ft.Width) * 0.5);
            double labelY = Math.Round(shY + 4.0);
            double lblOpacity = Math.Clamp((entryP - 0.35) / 0.65, 0.0, 1.0) * homeChromeAlpha;
            if (lblOpacity < 0.99)
            {
                dc.PushOpacity(lblOpacity);
                dc.DrawText(ft, new Point(labelX, labelY));
                dc.Pop();
            }
            else
            {
                dc.DrawText(ft, new Point(labelX, labelY));
            }
        }
    }

    private static Brush FreezeBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
