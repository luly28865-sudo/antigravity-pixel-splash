using System;
using System.Windows;
using System.Windows.Media;

namespace AntigravitySplash;

/// <summary>
/// Crisp aliased 3D pixel-art Gargantua Black Hole renderer:
/// - Morph implosion swirl pulling Antigravity rainbow pixels into the opening dark singularity
/// - Contracting violet/cyan gravitational wave rings
/// - High-visibility curved pixel tractor streams pulling Claude, ChatGPT, DeepSeek &amp; Grok toward the center
/// - Continuous dense stepped-pixel 3D tilted accretion disk (Back pass behind void + Front pass slashing across void)
/// - Thick glowing Einstein gravitational lensing arches over the north &amp; south poles + pitch-black event horizon + photon ring
/// </summary>
public sealed class PixelBlackHoleCanvas : FrameworkElement
{
    private readonly record struct DiskSpark(
        double RadiusFrac,
        double BaseAngle,
        double SpeedMul,
        double SizeCells,
        int ColorIdx);

    private readonly record struct MorphSwirlCell(
        double StartAngle,
        double StartRadMul,
        double SpinSpeed,
        int ColorIdx,
        double SizeMul);

    private const int AlphaSteps = 12;

    // Vivid Gargantua pixel plasma palette (high contrast on bright pastel grid!)
    private static readonly Color[] DiskPalette =
    {
        Color.FromRgb(255, 253, 240), // 0: blinding white-hot inner plasma
        Color.FromRgb(253, 224, 71),  // 1: luminous solar gold
        Color.FromRgb(249, 115, 22),  // 2: fiery accretion orange
        Color.FromRgb(56, 189, 248),  // 3: electric sky cyan
        Color.FromRgb(124, 58, 237),  // 4: vivid cosmic violet
        Color.FromRgb(49, 46, 129),   // 5: deep outer indigo shadow
        Color.FromRgb(236, 72, 153),  // 6: relativistic magenta flare
    };

    private static readonly Color[] CornerBrandColors =
    {
        Color.FromRgb(217, 119, 87),  // 0: Claude terracotta
        Color.FromRgb(16, 163, 127),  // 1: ChatGPT emerald
        Color.FromRgb(77, 107, 254),  // 2: DeepSeek royal blue
        Color.FromRgb(99, 102, 241),  // 3: Grok cosmic indigo
    };

    private static readonly Color[] AntigravityMorphColors =
    {
        Color.FromRgb(37, 99, 235),
        Color.FromRgb(14, 165, 233),
        Color.FromRgb(16, 185, 129),
        Color.FromRgb(245, 158, 11),
        Color.FromRgb(239, 68, 68),
        Color.FromRgb(236, 72, 153),
        Color.FromRgb(139, 92, 246),
    };

    // Pre-cached frozen brush lookup tables for zero per-frame allocations at 60-180Hz
    private static readonly Brush[] VoidCoreBrushes = BuildAlphaSeries(Color.FromRgb(4, 6, 14), 255);
    private static readonly Brush[] InnerRimBrushes = BuildAlphaSeries(Color.FromRgb(26, 19, 68), 248);
    private static readonly Brush[] HaloDarkBrushes = BuildAlphaSeries(Color.FromRgb(30, 27, 75), 118);
    private static readonly Brush[] RippleVioletBrushes = BuildAlphaSeries(Color.FromRgb(109, 40, 217), 185);
    private static readonly Brush[] RippleCyanBrushes = BuildAlphaSeries(Color.FromRgb(14, 165, 233), 205);
    private static readonly Brush[] PhotonWhiteBrushes = BuildAlphaSeries(Color.FromRgb(255, 255, 255), 255);
    private static readonly Brush[] PhotonCyanBrushes = BuildAlphaSeries(Color.FromRgb(56, 189, 248), 250);
    private static readonly Brush[] PhotonGoldBrushes = BuildAlphaSeries(Color.FromRgb(250, 204, 21), 250);
    private static readonly Brush[,] DiskBrushes = BuildMultiAlphaSeries(DiskPalette, 252);
    private static readonly Brush[,] CornerStreamBrushes = BuildMultiAlphaSeries(CornerBrandColors, 242);
    private static readonly Brush[,] MorphSwirlBrushes = BuildMultiAlphaSeries(AntigravityMorphColors, 250);

    private static readonly DiskSpark[] DiskSparks = BuildDiskSparks();
    private static readonly MorphSwirlCell[] MorphCells = BuildMorphCells();

    private double _time;
    private double _morphProgress;
    private double _spiralProgress;
    private double _exitTime = -1.0;
    private double _emblemCenterOffsetY = -68.0;

    public double EmblemCenterOffsetY
    {
        get => _emblemCenterOffsetY;
        set => _emblemCenterOffsetY = value;
    }

    public PixelBlackHoleCanvas()
    {
        IsHitTestVisible = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SnapsToDevicePixels = true;
    }

    public void SetState(double timeSec, double morphProgress, double spiralProgress, double exitTime = -1.0)
    {
        _time = timeSec;
        _morphProgress = Math.Clamp(morphProgress, 0.0, 1.0);
        _spiralProgress = Math.Clamp(spiralProgress, 0.0, 1.0);
        _exitTime = exitTime;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        if (_morphProgress <= 0.001 || _exitTime >= 0.175) return;

        double cs = Math.Clamp(Math.Round(Math.Min(w, h) / 225.0), 2.0, 4.0);
        Point center = new(w * 0.5, h * 0.5 + _emblemCenterOffsetY);
        double baseHorizonR = Math.Clamp(Math.Min(w, h) * 0.074, 28.0, 56.0);

        // Swift dramatic bloom out of the collapsing Antigravity logo -> swells with devoured energy -> pinches at hit-stop!
        double openP = SmoothStep(0.10, 0.72, _morphProgress);
        double massGrowth = 1.0 + _spiralProgress * 0.22;
        double pulse = 1.0 + Math.Sin(_time * (8.5 + _spiralProgress * 22.0)) * (0.016 + _spiralProgress * 0.024);
        double exitScale = 1.0;
        double exitAlpha = 1.0;

        if (_exitTime >= 0.0)
        {
            if (_exitTime < 0.110)
            {
                double cp = _exitTime / 0.110;
                exitScale = 1.0 + 0.34 * EaseOutCubic(cp);
            }
            else
            {
                double vp = Math.Clamp((_exitTime - 0.110) / 0.065, 0.0, 1.0);
                exitScale = Math.Max(0.16, 1.34 * (1.0 - vp * 0.85));
                exitAlpha = 1.0 - vp * 0.25;
            }
        }

        double horizonR = baseHorizonR * (0.15 + 0.85 * EaseOutBackClamp(openP)) * massGrowth * pulse * exitScale;
        double masterAlpha = Math.Clamp(openP * 1.45, 0.0, 1.0) * exitAlpha;

        // ------------------------------------------------------------------
        // 1. Morph Implosion Vortex (0.0 -> 0.82): Antigravity rainbow pixels spiraling into the opening black void!
        // ------------------------------------------------------------------
        if (_morphProgress < 0.84 && _exitTime < 0.0)
        {
            DrawMorphImplosion(dc, center, baseHorizonR, cs, _morphProgress);
        }

        if (masterAlpha <= 0.02) return;

        // ------------------------------------------------------------------
        // 2. Contracting Gravitational Wave Ripple Rings
        // ------------------------------------------------------------------
        DrawGravityRipples(dc, center, horizonR, cs, masterAlpha);

        // ------------------------------------------------------------------
        // 3. Bold Curved Pixel Gravity Tractor Streams pulling Claude, ChatGPT, DeepSeek & Grok toward the Black Hole!
        // ------------------------------------------------------------------
        double pullStrength = SmoothStep(0.32, 0.88, _morphProgress);
        if (pullStrength > 0.02 && _spiralProgress < 0.86 && _exitTime < 0.0)
        {
            DrawCornerGravityStreams(dc, w, h, center, horizonR, cs, pullStrength);
        }

        // ------------------------------------------------------------------
        // 4. Deep Dark-Cosmos Gravitational Halo (gives crisp separation on light pixel grid)
        // ------------------------------------------------------------------
        int haloIdx = Math.Clamp((int)Math.Round(masterAlpha * (0.72 + _spiralProgress * 0.28) * AlphaSteps), 1, AlphaSteps);
        DrawPixelCircleFilled(dc, center.X, center.Y, horizonR * 1.56, cs, HaloDarkBrushes[Math.Max(1, haloIdx / 2)]);
        DrawPixelCircleFilled(dc, center.X, center.Y, horizonR * 1.30, cs, HaloDarkBrushes[haloIdx]);

        // ------------------------------------------------------------------
        // 5. Back Half of Continuous 3D Tilted Pixel Accretion Disk (z < 0, behind event horizon)
        // ------------------------------------------------------------------
        double spinSpeed = 2.0 + _spiralProgress * 3.8 + (_exitTime >= 0 ? 4.5 : 0.0);
        DrawContinuousAccretionDisk(dc, center, horizonR, cs, masterAlpha, spinSpeed, drawFront: false);

        // ------------------------------------------------------------------
        // 6. Thick Continuous Gargantua Einstein Lensing Arches (over north & south poles!)
        // ------------------------------------------------------------------
        DrawGravitationalLensingArches(dc, center, horizonR, cs, masterAlpha);

        // ------------------------------------------------------------------
        // 7. Pitch-Black Stepped Pixel Event Horizon + Blazing Photon Sphere Rim
        // ------------------------------------------------------------------
        int coreIdx = Math.Clamp((int)Math.Round(masterAlpha * AlphaSteps), 1, AlphaSteps);
        DrawPixelCircleFilled(dc, center.X, center.Y, horizonR * 1.04, cs, InnerRimBrushes[coreIdx]);
        DrawPixelCircleFilled(dc, center.X, center.Y, Math.Max(cs * 2.0, horizonR * 0.94), cs, VoidCoreBrushes[coreIdx]);
        DrawPhotonRing(dc, center, horizonR, cs, masterAlpha);

        // ------------------------------------------------------------------
        // 8. Front Half of Continuous 3D Tilted Pixel Accretion Disk (z >= 0, slashing right across the black sphere!)
        // ------------------------------------------------------------------
        DrawContinuousAccretionDisk(dc, center, horizonR, cs, masterAlpha, spinSpeed, drawFront: true);
    }

    private void DrawMorphImplosion(DrawingContext dc, Point center, double baseHorizonR, double cs, double mp)
    {
        // Sharp expanding violet-indigo spacetime tear ring as the black hole awakens
        if (mp >= 0.05 && mp <= 0.68)
        {
            double rp = (mp - 0.05) / 0.63;
            double ringR = baseHorizonR * (0.75 + EaseOutCubic(rp) * 2.15);
            double rAlpha = SmoothStep(0.0, 0.16, rp) * (1.0 - SmoothStep(0.42, 1.0, rp));
            int aIdx = Math.Clamp((int)Math.Round(rAlpha * AlphaSteps), 0, AlphaSteps);
            if (aIdx > 0)
            {
                DrawPixelCircleDotted(dc, center, ringR, cs, 44, RippleVioletBrushes[aIdx], mp * 2.8, cs * 1.6);
                DrawPixelCircleDotted(dc, center, ringR * 0.84, cs, 36, RippleCyanBrushes[aIdx], -mp * 3.4, cs * 1.2);
            }
        }

        // 24 Antigravity rainbow pixels spiraling tightly inward into the newborn singularity
        double swirlP = Math.Clamp(mp / 0.78, 0.0, 1.0);
        if (swirlP >= 0.995) return;

        double fade = SmoothStep(0.0, 0.12, swirlP) * (1.0 - SmoothStep(0.74, 1.0, swirlP));
        int sIdx = Math.Clamp((int)Math.Round(fade * AlphaSteps), 0, AlphaSteps);
        if (sIdx == 0) return;

        for (int i = 0; i < MorphCells.Length; i++)
        {
            var m = MorphCells[i];
            double r = baseHorizonR * m.StartRadMul * Math.Pow(1.0 - swirlP, 1.32);
            double ang = m.StartAngle + Math.Pow(swirlP, 1.20) * m.SpinSpeed * 5.6;
            double sz = Math.Max(cs, Math.Round(cs * m.SizeMul * (1.25 - swirlP * 0.55) / 2.0) * 2.0);
            double sx = Math.Round((center.X + Math.Cos(ang) * r - sz * 0.5) / cs) * cs;
            double sy = Math.Round((center.Y + Math.Sin(ang) * r - sz * 0.5) / cs) * cs;
            dc.DrawRectangle(MorphSwirlBrushes[m.ColorIdx, sIdx], null, new Rect(sx, sy, sz, sz));
        }
    }

    private void DrawGravityRipples(DrawingContext dc, Point center, double horizonR, double cs, double masterAlpha)
    {
        const int ringCount = 3;
        double rate = 0.92 + _spiralProgress * 1.25;
        for (int k = 0; k < ringCount; k++)
        {
            double u = ((_time * rate) + k / (double)ringCount) % 1.0;
            double r = horizonR * (3.75 - Math.Pow(u, 1.35) * 2.65);
            double alpha = SmoothStep(0.0, 0.20, u) * (1.0 - SmoothStep(0.76, 1.0, u)) * masterAlpha * (0.58 + _spiralProgress * 0.40);
            int aIdx = Math.Clamp((int)Math.Round(alpha * AlphaSteps), 0, AlphaSteps);
            if (aIdx == 0) continue;

            Brush br = (k % 2 == 0) ? RippleVioletBrushes[aIdx] : RippleCyanBrushes[aIdx];
            DrawPixelCircleDotted(dc, center, r, cs, 36 + k * 8, br, _time * (1.0 + k * 0.35), cs * (u > 0.50 ? 1.45 : 1.05));
        }
    }

    private void DrawCornerGravityStreams(
        DrawingContext dc,
        double w,
        double h,
        Point center,
        double horizonR,
        double cs,
        double pullStrength)
    {
        double fadeOut = 1.0 - SmoothStep(0.58, 0.86, _spiralProgress);
        double streamAlpha = pullStrength * fadeOut;
        if (streamAlpha <= 0.03) return;

        Point[] logoPositions = PixelCornerLogosCanvas.ComputeLogoPositions(w, h, _emblemCenterOffsetY, _spiralProgress, pullStrength);
        const int cometsPerLogo = 4;

        for (int i = 0; i < 4; i++)
        {
            Point start = logoPositions[i];
            double dx = center.X - start.X;
            double dy = center.Y - start.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < horizonR * 1.22) continue;

            double nx = -dy / dist;
            double ny = dx / dist;
            double curveAmp = Math.Min(dist * 0.18, 46.0);
            double stopFrac = Math.Max(0.15, 1.0 - (horizonR * 0.92) / dist);

            // 1) Faint dotted curved pixel gravity tether line linking corner logo straight into the black hole!
            int guideAlphaIdx = Math.Clamp((int)Math.Round(streamAlpha * 0.38 * AlphaSteps), 0, AlphaSteps);
            if (guideAlphaIdx > 0)
            {
                const int guideDots = 16;
                Brush guideBr = RippleVioletBrushes[guideAlphaIdx];
                for (int g = 1; g < guideDots; g++)
                {
                    double gu = g / (double)guideDots;
                    double gf = gu * stopFrac;
                    double gb = Math.Sin(gu * Math.PI) * curveAmp * (1.0 - gu * 0.35);
                    double gx = Math.Round((start.X + dx * gf + nx * gb) / cs) * cs;
                    double gy = Math.Round((start.Y + dy * gf + ny * gb) / cs) * cs;
                    dc.DrawRectangle(guideBr, null, new Rect(gx, gy, cs, cs));
                }
            }

            // 2) 4 bold multi-pixel racing suction comets streaming out of each corner logo into the accretion disk!
            for (int c = 0; c < cometsPerLogo; c++)
            {
                double speed = 1.15 + _spiralProgress * 0.95 + (c % 2) * 0.14;
                double headU = ((_time * speed) + (c / (double)cometsPerLogo) + i * 0.17) % 1.0;

                const int segs = 6;
                for (int s = 0; s < segs; s++)
                {
                    double u = headU - s * 0.032;
                    if (u <= 0.02 || u >= 0.99) continue;

                    double travel = Math.Pow(u, 1.42);
                    double f = travel * stopFrac;
                    double bend = Math.Sin(travel * Math.PI) * curveAmp * (1.0 - travel * 0.35);
                    double px = start.X + dx * f + nx * bend;
                    double py = start.Y + dy * f + ny * bend;

                    double segFade = 1.0 - (s / (double)segs) * 0.72;
                    double pAlpha = SmoothStep(0.02, 0.15, u) * (1.0 - SmoothStep(0.86, 1.0, u)) * streamAlpha * segFade;
                    int aIdx = Math.Clamp((int)Math.Round(pAlpha * AlphaSteps), 0, AlphaSteps);
                    if (aIdx == 0) continue;

                    // Transition from brand color near the logo -> hot cyan/gold as it hits the black hole photon rim!
                    Brush br = u > 0.72
                        ? (s == 0 ? PhotonWhiteBrushes[aIdx] : (c % 2 == 0 ? PhotonCyanBrushes[aIdx] : PhotonGoldBrushes[aIdx]))
                        : (s == 0 ? CornerStreamBrushes[i, aIdx] : (s <= 2 ? CornerStreamBrushes[i, aIdx] : RippleVioletBrushes[aIdx]));

                    double sz = Math.Max(cs, Math.Round(cs * (s == 0 ? 1.85 : (s <= 2 ? 1.40 : 1.0)) / 2.0) * 2.0);
                    double qx = Math.Round((px - sz * 0.5) / 2.0) * 2.0;
                    double qy = Math.Round((py - sz * 0.5) / 2.0) * 2.0;
                    dc.DrawRectangle(br, null, new Rect(qx, qy, sz, sz));
                }
            }
        }
    }

    private void DrawContinuousAccretionDisk(
        DrawingContext dc,
        Point center,
        double horizonR,
        double cs,
        double masterAlpha,
        double spinSpeed,
        bool drawFront)
    {
        // Dramatic -12° tilted Gargantua equatorial accretion belt with solid stepped pixel plasma layers!
        const double tiltY = 0.28;
        const double rollRad = -0.21;
        double cosRoll = Math.Cos(rollRad);
        double sinRoll = Math.Sin(rollRad);
        double focal = Math.Max(220.0, horizonR * 5.0);

        // 5 concentric continuous plasma ribbons (outer indigo -> violet -> fiery orange -> solar gold -> white-hot inner edge!)
        var ribbons = new (double rMul, int colorIdx, double thickCells, double alphaMul, double speedMul)[]
        {
            (2.42, 5, 1.45, 0.72, 0.72), // outer cosmic indigo skirt
            (2.12, 4, 1.75, 0.88, 0.96), // vibrant violet band
            (1.80, 2, 1.95, 0.95, 1.30), // fiery accretion orange band
            (1.48, 1, 1.85, 0.98, 1.75), // luminous solar gold band
            (1.22, 0, 1.40, 1.00, 2.35), // white-hot inner photon belt
        };

        const int samples = 76;
        foreach (var rb in ribbons)
        {
            double phaseShift = _time * spinSpeed * rb.speedMul;
            double r = horizonR * rb.rMul;

            for (int i = 0; i < samples; i++)
            {
                double ang = (i / (double)samples) * Math.PI * 2.0;
                double sinA = Math.Sin(ang);
                bool isFront = sinA >= 0.0;
                if (drawFront != isFront) continue;

                // Subtle Keplerian wave ripple along the swirling plasma ribbon
                double wave = Math.Sin(ang * 3.0 - phaseShift) * 0.045 + Math.Cos(ang * 5.0 + phaseShift * 1.3) * 0.025;
                double curR = r * (1.0 + wave);

                double lx = Math.Cos(ang) * curR;
                double ly = sinA * curR * tiltY;
                double lz = sinA * curR * 0.90;

                double rx = lx * cosRoll - ly * sinRoll;
                double ry = lx * sinRoll + ly * cosRoll;
                double persp = focal / Math.Max(80.0, focal - lz);

                double sx = center.X + rx * persp;
                double sy = center.Y + ry * persp;

                // Relativistic Doppler beaming: left approaching side glows extra intense, right receding side shifts hotter violet/cyan
                double doppler = 0.76 + 0.24 * (-Math.Cos(ang));
                double streakBoost = 0.84 + 0.16 * Math.Sin(ang * 4.0 - phaseShift * 1.4);
                double alpha = masterAlpha * rb.alphaMul * (isFront ? 1.0 : 0.76) * doppler * streakBoost;
                int aIdx = Math.Clamp((int)Math.Round(alpha * AlphaSteps), 0, AlphaSteps);
                if (aIdx == 0) continue;

                // Inject electric cyan & magenta plasma streaks whipping through the fiery disk so it ties into our Antigravity palette!
                int colIdx = rb.colorIdx;
                double swirlWave = Math.Sin(ang * 2.0 - phaseShift * 1.25);
                if (rb.colorIdx == 2 && swirlWave > 0.58) colIdx = 3;      // electric cyan plasma arc
                else if (rb.colorIdx == 4 && swirlWave < -0.58) colIdx = 6; // relativistic magenta arc

                double sz = Math.Max(cs, Math.Round(cs * rb.thickCells * persp * (isFront ? 1.15 : 0.92) / 2.0) * 2.0);
                double qx = Math.Round((sx - sz * 0.5) / 2.0) * 2.0;
                double qy = Math.Round((sy - sz * 0.5) / 2.0) * 2.0;
                dc.DrawRectangle(DiskBrushes[colIdx, aIdx], null, new Rect(qx, qy, sz, sz));
            }
        }

        // Fast orbiting bright plasma sparks skimming above and below the disk plane for lively kinetic motion
        for (int i = 0; i < DiskSparks.Length; i++)
        {
            var sp = DiskSparks[i];
            double ang = sp.BaseAngle + _time * spinSpeed * sp.SpeedMul;
            double sinA = Math.Sin(ang);
            bool isFront = sinA >= 0.0;
            if (drawFront != isFront) continue;

            double r = horizonR * sp.RadiusFrac;
            double lx = Math.Cos(ang) * r;
            double ly = sinA * r * tiltY;
            double lz = sinA * r * 0.90;

            double rx = lx * cosRoll - ly * sinRoll;
            double ry = lx * sinRoll + ly * cosRoll;
            double persp = focal / Math.Max(80.0, focal - lz);

            int aIdx = Math.Clamp((int)Math.Round(masterAlpha * (isFront ? 0.98 : 0.65) * AlphaSteps), 0, AlphaSteps);
            if (aIdx == 0) continue;

            double sz = Math.Max(cs, Math.Round(cs * sp.SizeCells * persp / 2.0) * 2.0);
            double qx = Math.Round((center.X + rx * persp - sz * 0.5) / 2.0) * 2.0;
            double qy = Math.Round((center.Y + ry * persp - sz * 0.5) / 2.0) * 2.0;
            dc.DrawRectangle(DiskBrushes[sp.ColorIdx, aIdx], null, new Rect(qx, qy, sz, sz));
        }
    }

    private void DrawGravitationalLensingArches(DrawingContext dc, Point center, double horizonR, double cs, double masterAlpha)
    {
        // Signature Gargantua bent-light upper & lower halo arches framing the black hole shadow!
        const double rollRad = -0.21;
        double cosRoll = Math.Cos(rollRad);
        double sinRoll = Math.Sin(rollRad);
        double spin = _time * (2.2 + _spiralProgress * 3.0);

        var bands = new (double rMul, int colorIdx, double alphaMul, double szMul)[]
        {
            (1.38, 4, 0.78, 1.75), // outer cosmic violet Einstein arch
            (1.25, 2, 0.90, 1.65), // fiery orange lensed accretion band
            (1.14, 1, 0.96, 1.50), // solar gold lensed light
            (1.06, 0, 1.00, 1.25), // razor white-hot inner Einstein rim
        };

        const int arcSamples = 46;
        foreach (var band in bands)
        {
            int aIdx = Math.Clamp((int)Math.Round(masterAlpha * band.alphaMul * AlphaSteps), 0, AlphaSteps);
            if (aIdx == 0) continue;

            double sz = Math.Max(cs, Math.Round(cs * band.szMul / 2.0) * 2.0);
            double rad = horizonR * band.rMul;

            for (int side = -1; side <= 1; side += 2)
            {
                // Top arch is brighter/taller than bottom arch (exact Interstellar relativistic perspective!)
                double heightScale = side < 0 ? 1.04 : 0.90;
                for (int i = 1; i < arcSamples; i++)
                {
                    double t = i / (double)arcSamples;
                    double ang = (side < 0 ? -Math.PI * 0.96 : Math.PI * 0.04) + t * (Math.PI * 0.92);
                    double env = Math.Sin(t * Math.PI);
                    if (env < 0.08) continue;

                    double lx = Math.Cos(ang) * rad;
                    double ly = Math.Sin(ang) * rad * heightScale;
                    double rx = lx * cosRoll - ly * sinRoll;
                    double ry = lx * sinRoll + ly * cosRoll;

                    // Subtle chasing cyan shimmer across the violet/orange Einstein arch
                    int cIdx = (band.colorIdx == 2 && Math.Sin(ang * 3.0 - spin) > 0.65) ? 3 : band.colorIdx;
                    double qx = Math.Round((center.X + rx - sz * 0.5) / 2.0) * 2.0;
                    double qy = Math.Round((center.Y + ry - sz * 0.5) / 2.0) * 2.0;
                    dc.DrawRectangle(DiskBrushes[cIdx, aIdx], null, new Rect(qx, qy, sz, sz));
                }
            }
        }
    }

    private void DrawPhotonRing(DrawingContext dc, Point center, double horizonR, double cs, double masterAlpha)
    {
        int pIdx = Math.Clamp((int)Math.Round(masterAlpha * AlphaSteps), 1, AlphaSteps);
        int dots = Math.Clamp((int)(horizonR * 2.0), 48, 96);
        double spin = _time * (3.0 + _spiralProgress * 5.2);
        double ringR = horizonR * 0.98;
        double sz = Math.Max(2.0, cs);

        for (int i = 0; i < dots; i++)
        {
            double ang = (i / (double)dots) * Math.PI * 2.0 + spin;
            double sx = Math.Round((center.X + Math.Cos(ang) * ringR - sz * 0.5) / cs) * cs;
            double sy = Math.Round((center.Y + Math.Sin(ang) * ringR - sz * 0.5) / cs) * cs;

            int pat = (i + (int)(_time * 24.0)) % 6;
            Brush br = pat switch
            {
                0 or 3 => PhotonWhiteBrushes[pIdx],
                1 or 4 => PhotonGoldBrushes[pIdx],
                _ => PhotonCyanBrushes[pIdx],
            };
            dc.DrawRectangle(br, null, new Rect(sx, sy, sz, sz));
        }

        // Critical-mass instability spark fractures inside the event horizon rim right before detonation!
        if (_spiralProgress > 0.65 || _exitTime >= 0.0)
        {
            double crit = _exitTime >= 0.0 ? 1.0 : (_spiralProgress - 0.65) / 0.35;
            int sparkCount = 6 + (int)(crit * 10);
            int cIdx = Math.Clamp((int)Math.Round(crit * masterAlpha * AlphaSteps), 1, AlphaSteps);
            for (int k = 0; k < sparkCount; k++)
            {
                double a = (k / (double)sparkCount) * Math.PI * 2.0 - _time * 8.0;
                double r = horizonR * (0.36 + ((k * 37) % 10) * 0.052);
                double qx = Math.Round((center.X + Math.Cos(a) * r) / cs) * cs;
                double qy = Math.Round((center.Y + Math.Sin(a) * r) / cs) * cs;
                Brush sbr = (k % 2 == 0) ? PhotonWhiteBrushes[cIdx] : PhotonCyanBrushes[cIdx];
                dc.DrawRectangle(sbr, null, new Rect(qx, qy, cs, cs));
            }
        }
    }

    private static void DrawPixelCircleFilled(DrawingContext dc, double cx, double cy, double radius, double cs, Brush brush)
    {
        int rCells = (int)Math.Ceiling(radius / cs);
        if (rCells < 1) return;

        int gcx = (int)Math.Round(cx / cs);
        int gcy = (int)Math.Round(cy / cs);
        double rSq = (radius / cs) * (radius / cs);

        for (int dy = -rCells; dy <= rCells; dy++)
        {
            double rem = rSq - dy * dy;
            if (rem < 0.0) continue;
            int halfW = (int)Math.Floor(Math.Sqrt(rem) + 0.35);
            if (halfW < 0) continue;

            dc.DrawRectangle(brush, null, new Rect((gcx - halfW) * cs, (gcy + dy) * cs, (halfW * 2 + 1) * cs, cs));
        }
    }

    private static void DrawPixelCircleDotted(
        DrawingContext dc,
        Point center,
        double radius,
        double cs,
        int dots,
        Brush brush,
        double phaseRad,
        double dotSz)
    {
        double sz = Math.Max(2.0, Math.Round(dotSz / 2.0) * 2.0);
        for (int i = 0; i < dots; i++)
        {
            double ang = (i / (double)dots) * Math.PI * 2.0 + phaseRad;
            double sx = Math.Round((center.X + Math.Cos(ang) * radius - sz * 0.5) / 2.0) * 2.0;
            double sy = Math.Round((center.Y + Math.Sin(ang) * radius - sz * 0.5) / 2.0) * 2.0;
            dc.DrawRectangle(brush, null, new Rect(sx, sy, sz, sz));
        }
    }

    private static DiskSpark[] BuildDiskSparks()
    {
        const int count = 34;
        var arr = new DiskSpark[count];
        for (int i = 0; i < count; i++)
        {
            double rad = 1.25 + ((i * 23) % 15) * 0.11;
            double spd = 2.6 - (rad - 1.25) * 0.85;
            int col = (i % 4) switch
            {
                0 => 0,
                1 => 1,
                2 => 3,
                _ => 6,
            };
            arr[i] = new DiskSpark(rad, (i / (double)count) * Math.PI * 2.0, spd, (i % 3 == 0) ? 1.6 : 1.15, col);
        }
        return arr;
    }

    private static MorphSwirlCell[] BuildMorphCells()
    {
        const int count = 24;
        var arr = new MorphSwirlCell[count];
        for (int i = 0; i < count; i++)
        {
            double ang = (i / (double)count) * Math.PI * 2.0;
            double radMul = 1.15 + ((i * 13) % 7) * 0.16;
            double spin = 0.85 + ((i * 19) % 5) * 0.18;
            double sz = (i % 3 == 0) ? 2.2 : 1.5;
            arr[i] = new MorphSwirlCell(ang, radMul, spin, i % AntigravityMorphColors.Length, sz);
        }
        return arr;
    }

    private static Brush[] BuildAlphaSeries(Color baseCol, byte maxAlpha)
    {
        var arr = new Brush[AlphaSteps + 1];
        for (int i = 0; i <= AlphaSteps; i++)
        {
            byte a = (byte)Math.Round((i / (double)AlphaSteps) * maxAlpha);
            arr[i] = FreezeBrush(Color.FromArgb(a, baseCol.R, baseCol.G, baseCol.B));
        }
        return arr;
    }

    private static Brush[,] BuildMultiAlphaSeries(Color[] colors, byte maxAlpha)
    {
        var tbl = new Brush[colors.Length, AlphaSteps + 1];
        for (int c = 0; c < colors.Length; c++)
        {
            for (int i = 0; i <= AlphaSteps; i++)
            {
                byte a = (byte)Math.Round((i / (double)AlphaSteps) * maxAlpha);
                tbl[c, i] = FreezeBrush(Color.FromArgb(a, colors[c].R, colors[c].G, colors[c].B));
            }
        }
        return tbl;
    }

    private static Brush FreezeBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double EaseOutCubic(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        double u = 1.0 - t;
        return 1.0 - u * u * u;
    }

    private static double EaseOutBackClamp(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        const double c1 = 1.15;
        const double c3 = c1 + 1.0;
        return 1.0 + c3 * Math.Pow(t - 1.0, 3.0) + c1 * Math.Pow(t - 1.0, 2.0);
    }
}
