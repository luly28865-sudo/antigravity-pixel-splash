using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace AntigravitySplash;

/// <summary>
/// Crisp aliased pixel-art renderer for:
/// 1) Cursive "Welcome" stroke rasterized onto an integer pixel grid with retro drop shadow and pixel dust
/// 2) Stepped rainbow pixel comet swooping from the final 'e' into the emblem center
/// 3) Layered pixelated 4-pointed rainbow star bloom that pops open the pixel emblem
/// 4) Expanding pixelated 4-pointed rainbow star shockwave rings during exit
/// </summary>
public sealed class PixelWelcomeCanvas : FrameworkElement
{
    public const double IntroDuration = 2.18;
    public const double EmblemRevealTime = 1.88;

    private readonly record struct GridCell(int X, int Y, double ColorT, int Order);
    private readonly record struct CubicSeg(Point P1, Point P2, Point P3);
    private readonly record struct ExplosionShard(
        double DirX,
        double DirY,
        double DirZ,
        double SpeedMul,
        double SizeCells,
        double GravityMul,
        int ColorIdx,
        bool IsSparkPlus,
        double FadeStart);

    private static readonly Color[] ExplosionPalette =
    {
        Color.FromRgb(217, 119, 87),  // Claude terracotta
        Color.FromRgb(16, 163, 127),  // ChatGPT emerald
        Color.FromRgb(77, 107, 254),  // DeepSeek royal blue
        Color.FromRgb(24, 24, 27),    // Grok obsidian
        Color.FromRgb(14, 165, 233),  // sky cyan
        Color.FromRgb(34, 197, 94),   // emerald green
        Color.FromRgb(250, 204, 21),  // bright gold
        Color.FromRgb(244, 114, 182), // vibrant pink
        Color.FromRgb(139, 92, 246),  // violet
        Color.FromRgb(255, 255, 255), // flash white
    };

    private static readonly Brush[,] ExplosionBrushes = BuildMultiAlphaSeries(ExplosionPalette, 250);
    private static readonly ExplosionShard[] Shards = BuildExplosionShards();

    private static ExplosionShard[] BuildExplosionShards()
    {
        const int count = 112;
        var arr = new ExplosionShard[count];
        // Dense 112-shard Fibonacci 3D sphere: huge foreground +Z camera flyby cubes, chunky debris, & '+' star sparks!
        const double goldenAngle = 2.399963229728653;
        for (int i = 0; i < count; i++)
        {
            double z = 1.0 - (2.0 * (i + 0.5)) / count;
            double rXY = Math.Sqrt(Math.Max(0.0, 1.0 - z * z));
            double phi = i * goldenAngle;
            double dx = Math.Cos(phi) * rXY;
            double dy = Math.Sin(phi) * rXY;
            double dz = z * 0.96;

            double tier = (i % 5) switch
            {
                0 => 1.36, // blazing outer shockwave chunks
                1 => 1.04, // fast mid debris
                2 => 0.72, // heavy inner chunks
                3 => 1.58, // ultra-fast leading '+' sparks
                _ => 1.24, // high-speed foreground flyby cubes
            };
            double speedJitter = 0.85 + (((i * 29 + 7) % 17) / 17.0) * 0.36;
            double sizeCells = (i % 5) == 2 ? 3.5 : ((i % 5) == 4 ? 3.1 : ((i % 5) == 1 ? 2.5 : 2.0));
            double grav = 0.16 + (((i * 17) % 13) / 13.0) * 0.44;
            bool isPlus = (i % 5) == 3;
            int colIdx = i < 40 ? (i % 4) : (i % ExplosionPalette.Length);
            double fadeStart = 0.44 + (((i * 23) % 11) / 11.0) * 0.28;
            arr[i] = new ExplosionShard(dx, dy, dz, tier * speedJitter, sizeCells, grav, colIdx, isPlus, fadeStart);
        }
        // Sort far (-Z) to near (+Z) once for crisp 3D painter's order
        Array.Sort(arr, static (a, b) => a.DirZ.CompareTo(b.DirZ));
        return arr;
    }

    private static readonly Color[] RainbowStops =
    {
        Color.FromRgb(37, 99, 235),   // #2563EB royal blue
        Color.FromRgb(14, 165, 233),  // #0EA5E9 sky blue
        Color.FromRgb(6, 182, 212),   // #06B6D4 cyan
        Color.FromRgb(16, 185, 129),  // #10B981 emerald
        Color.FromRgb(34, 197, 94),   // #22C55E green
        Color.FromRgb(234, 179, 8),   // #EAB308 yellow
        Color.FromRgb(245, 158, 11),  // #F59E0B amber
        Color.FromRgb(249, 115, 22),  // #F97316 orange
        Color.FromRgb(239, 68, 68),   // #EF4444 red
        Color.FromRgb(236, 72, 153),  // #EC4899 pink
        Color.FromRgb(139, 92, 246),  // #8B5CF6 violet
    };

    private static readonly Color[] StarBloomColors =
    {
        Color.FromRgb(59, 130, 246),  // #3B82F6 bright blue outer
        Color.FromRgb(6, 182, 212),   // #06B6D4 cyan
        Color.FromRgb(34, 197, 94),   // #22C55E bright pixel green
        Color.FromRgb(250, 204, 21),  // #FACC15 bright yellow
        Color.FromRgb(244, 114, 182), // #F472B6 vibrant pink
        Color.FromRgb(255, 255, 255), // crisp white core
    };

    private static readonly double[] StarBloomRadii = { 1.00, 0.85, 0.70, 0.54, 0.38, 0.22 };

    // Pre-cached frozen brush lookup tables for zero per-frame allocations at 180Hz
    private const int RainbowBuckets = 64;
    private const int FlashLevels = 5;
    private const int AlphaSteps = 12;
    private static readonly Brush[,] RainbowFlashBrushes = BuildRainbowFlashBrushes();
    private static readonly Brush[] ShadowBrushes = BuildShadowBrushes();
    private static readonly Brush[] WhiteAlphaBrushes = BuildAlphaSeries(Colors.White, 250);
    private static readonly Brush[,] CometBrushes = BuildCometBrushes();
    private static readonly Brush[,] StarBloomBrushes = BuildMultiAlphaSeries(StarBloomColors, 238);
    private static readonly Color[] ExitRingColors =
    {
        Color.FromRgb(14, 165, 233),  // 0: electric cyan
        Color.FromRgb(236, 72, 153),  // 1: neon magenta
        Color.FromRgb(250, 204, 21),  // 2: solar gold
        Color.FromRgb(255, 255, 255), // 3: blinding white core wave
    };
    private static readonly Brush[,] ExitRingBrushes = BuildMultiAlphaSeries(ExitRingColors, 245);
    private static readonly Brush[] FlashVeilBrushes = BuildAlphaSeries(Color.FromRgb(240, 250, 255), 148);
    private static readonly Brush[] VignetteBrushes = BuildAlphaSeries(Color.FromRgb(15, 23, 42), 96);
    private static readonly Brush[] VacuumRingBrushes = BuildAlphaSeries(Color.FromRgb(15, 23, 42), 230);
    private static readonly Brush[,] ChargeArcBrushes = BuildMultiAlphaSeries(new[]
    {
        Color.FromRgb(217, 119, 87),  // Claude terracotta bolt
        Color.FromRgb(16, 163, 127),  // ChatGPT emerald bolt
        Color.FromRgb(77, 107, 254),  // DeepSeek electric blue bolt
        Color.FromRgb(139, 92, 246),  // Grok cosmic violet bolt
        Color.FromRgb(250, 204, 21),  // solar gold overcharge bolt
        Color.FromRgb(255, 255, 255), // hot white core bolt
    }, 248);
    private static readonly Brush[,] RainbowTintAlphaBrushes = BuildRainbowTintAlphaBrushes();

    private static Brush[,] BuildRainbowFlashBrushes()
    {
        var tbl = new Brush[RainbowBuckets, FlashLevels];
        for (int i = 0; i < RainbowBuckets; i++)
        {
            Color baseCol = SampleRainbow(i / (double)(RainbowBuckets - 1));
            for (int f = 0; f < FlashLevels; f++)
            {
                double flash = (f / (double)(FlashLevels - 1)) * 0.65;
                tbl[i, f] = MakeBrush(LerpColor(baseCol, Colors.White, flash));
            }
        }
        return tbl;
    }

    private static Brush[] BuildShadowBrushes()
    {
        var arr = new Brush[AlphaSteps + 1];
        for (int i = 0; i <= AlphaSteps; i++)
        {
            byte a = (byte)Math.Round((i / (double)AlphaSteps) * 0.20 * 255.0);
            arr[i] = MakeBrush(Color.FromArgb(a, 30, 41, 59));
        }
        return arr;
    }

    private static Brush[] BuildAlphaSeries(Color baseCol, byte maxAlpha)
    {
        var arr = new Brush[AlphaSteps + 1];
        for (int i = 0; i <= AlphaSteps; i++)
        {
            byte a = (byte)Math.Round((i / (double)AlphaSteps) * maxAlpha);
            arr[i] = MakeBrush(Color.FromArgb(a, baseCol.R, baseCol.G, baseCol.B));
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
                tbl[c, i] = MakeBrush(Color.FromArgb(a, colors[c].R, colors[c].G, colors[c].B));
            }
        }
        return tbl;
    }

    private static Brush[,] BuildCometBrushes()
    {
        var tbl = new Brush[16, 6]; // 16 color positions along tail -> head, 6 quantized alpha levels (0..5)
        for (int c = 0; c < 16; c++)
        {
            double loc = c / 15.0;
            Color lit = LerpColor(SampleRainbow(0.55 + loc * 0.42), Colors.White, loc > 0.80 ? 0.55 : 0.15);
            for (int q = 0; q <= 5; q++)
            {
                byte a = (byte)Math.Round((q / 5.0) * 245.0);
                tbl[c, q] = MakeBrush(Color.FromArgb(a, lit.R, lit.G, lit.B));
            }
        }
        return tbl;
    }

    private static Brush[,] BuildRainbowTintAlphaBrushes()
    {
        var tbl = new Brush[RainbowBuckets, AlphaSteps + 1];
        for (int i = 0; i < RainbowBuckets; i++)
        {
            Color col = SampleRainbow(i / (double)(RainbowBuckets - 1));
            for (int a = 0; a <= AlphaSteps; a++)
            {
                byte alpha = (byte)Math.Round((a / (double)AlphaSteps) * 165.0);
                tbl[i, a] = MakeBrush(Color.FromArgb(alpha, col.R, col.G, col.B));
            }
        }
        return tbl;
    }

    private double _emblemCenterOffsetY = -68.0;
    public double EmblemCenterOffsetY
    {
        get => _emblemCenterOffsetY;
        set
        {
            if (Math.Abs(_emblemCenterOffsetY - value) > 0.1)
            {
                _emblemCenterOffsetY = value;
                _cachedW = -1;
            }
        }
    }

    private double _introTime;
    private double _exitTime = -1.0;
    private double _spiralProgress;
    private double _bgTime;

    private double _cachedW = -1;
    private double _cachedH = -1;
    private double _cellSize = 6.0;
    private Point _emblemCenter;
    private GridCell[] _wCells = Array.Empty<GridCell>();
    private GridCell[] _elCells = Array.Empty<GridCell>();
    private GridCell[] _subCells = Array.Empty<GridCell>();
    private GridCell[] _swoopCells = Array.Empty<GridCell>();

    // Crisp 13-row handcrafted pixel-art glyphs for "Antigravity" (rows 0..9 cap->baseline, 10..12 descenders)
    private static readonly Dictionary<char, string[]> SubGlyphs = new()
    {
        ['A'] = new[]
        {
            "..####..",
            ".######.",
            "##....##",
            "##....##",
            "##....##",
            "########",
            "########",
            "##....##",
            "##....##",
            "##....##",
            "........",
            "........",
            "........",
        },
        ['n'] = new[]
        {
            ".......",
            ".......",
            ".......",
            "##.###.",
            "#######",
            "##...##",
            "##...##",
            "##...##",
            "##...##",
            "##...##",
            ".......",
            ".......",
            ".......",
        },
        ['t'] = new[]
        {
            "......",
            ".##...",
            ".##...",
            "#####.",
            "#####.",
            ".##...",
            ".##...",
            ".##...",
            ".##.##",
            "..###.",
            "......",
            "......",
            "......",
        },
        ['i'] = new[]
        {
            "##",
            "##",
            "..",
            "##",
            "##",
            "##",
            "##",
            "##",
            "##",
            "##",
            "..",
            "..",
            "..",
        },
        ['g'] = new[]
        {
            ".......",
            ".......",
            ".......",
            ".######",
            "#######",
            "##...##",
            "##...##",
            "##...##",
            "#######",
            ".######",
            ".....##",
            "##...##",
            ".#####.",
        },
        ['r'] = new[]
        {
            "......",
            "......",
            "......",
            "##.###",
            "######",
            "##....",
            "##....",
            "##....",
            "##....",
            "##....",
            "......",
            "......",
            "......",
        },
        ['a'] = new[]
        {
            ".......",
            ".......",
            ".......",
            ".#####.",
            ".######",
            ".....##",
            ".######",
            "##...##",
            "#######",
            ".######",
            ".......",
            ".......",
            ".......",
        },
        ['v'] = new[]
        {
            "........",
            "........",
            "........",
            "##....##",
            "##....##",
            "##....##",
            ".##..##.",
            ".##..##.",
            "..####..",
            "...##...",
            "........",
            "........",
            "........",
        },
        ['y'] = new[]
        {
            ".......",
            ".......",
            ".......",
            "##...##",
            "##...##",
            "##...##",
            "##...##",
            "##...##",
            "#######",
            ".######",
            ".....##",
            "##...##",
            ".#####.",
        },
    };

    public PixelWelcomeCanvas()
    {
        IsHitTestVisible = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SnapsToDevicePixels = true;
    }

    public void SetState(double introTime, double exitTime, double spiralProgress = 0.0, double bgTime = 0.0)
    {
        _introTime = introTime;
        _exitTime = exitTime;
        _spiralProgress = Math.Clamp(spiralProgress, 0.0, 1.0);
        _bgTime = bgTime;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        RenderAt(dc, w, h, _introTime, _exitTime, _spiralProgress, _bgTime);
    }

    public void RenderAt(
        DrawingContext dc,
        double viewW,
        double viewH,
        double introT,
        double exitT,
        double spiralP = 0.0,
        double bgT = 0.0)
    {
        EnsureCache(viewW, viewH);
        double cs = _cellSize;

        // ------------------------------------------------------------------
        // 1. Pixelated Cursive "Welcome" + smaller pixel "Antigravity" subtitle
        //    (0.06s -> 1.38s, pixel-dissolves together 1.48s -> 1.84s)
        // ------------------------------------------------------------------
        double wordDissolve = Clamp01((introT - 1.48) / 0.36);
        if (introT >= 0.06 && wordDissolve < 0.999)
        {
            double wProg = EaseInOutSine(Clamp01((introT - 0.06) / 0.42));
            double elProg = EaseInOutSine(Clamp01((introT - 0.50) / 0.88));
            double subProg = EaseOutCubic(Clamp01((introT - 0.62) / 0.74));

            int wCount = (int)Math.Round(wProg * _wCells.Length);
            int elCount = (int)Math.Round(elProg * _elCells.Length);
            int subCount = (int)Math.Round(subProg * _subCells.Length);

            // Crisp retro drop shadow pass (+1, +1 art-pixel offset, pre-cached brush)
            int shIdx = (int)Math.Round((1.0 - wordDissolve) * AlphaSteps);
            if (shIdx > 0)
            {
                Brush shadowBrush = ShadowBrushes[Math.Clamp(shIdx, 0, AlphaSteps)];
                DrawPixelCellsShadow(dc, _wCells, wCount, cs, shadowBrush, wordDissolve);
                DrawPixelCellsShadow(dc, _elCells, elCount, cs, shadowBrush, wordDissolve);
                DrawPixelCellsShadow(dc, _subCells, subCount, cs, shadowBrush, wordDissolve);
            }

            // Main vibrant rainbow pixel calligraphy blocks + smaller pixel "Antigravity" blocks
            DrawPixelCells(dc, _wCells, wCount, cs, wordDissolve, wProg < 0.995);
            DrawPixelCells(dc, _elCells, elCount, cs, wordDissolve, elProg < 0.995);
            DrawPixelCells(dc, _subCells, subCount, cs, wordDissolve, subProg < 0.995);

            // Sparkling pixel '+' cursor riding the active stroke tip
            if (wCount > 0 && wProg < 0.995)
            {
                var head = _wCells[Math.Min(wCount - 1, _wCells.Length - 1)];
                DrawPixelCursorSpark(dc, head.X, head.Y, cs, head.ColorT, 1.0 - wordDissolve, introT);
            }
            else if (elCount > 0 && elProg < 0.995)
            {
                var head = _elCells[Math.Min(elCount - 1, _elCells.Length - 1)];
                DrawPixelCursorSpark(dc, head.X, head.Y, cs, head.ColorT, 1.0 - wordDissolve, introT);
            }
        }

        // ------------------------------------------------------------------
        // 2. Stepped Rainbow Pixel Comet Swooping into the Pixel Emblem (1.34s -> 1.94s)
        // ------------------------------------------------------------------
        if (introT >= 1.34 && introT <= 1.98 && _swoopCells.Length > 2)
        {
            double rawP = Clamp01((introT - 1.34) / 0.56);
            double headF = EaseInOutCubic(rawP);
            double tailF = EaseInOutQuad(Clamp01((rawP - 0.30) / 0.70));
            double cometFade = 1.0 - SmoothStep(1.86, 1.97, introT);

            int iHead = Math.Clamp((int)Math.Round(headF * (_swoopCells.Length - 1)), 0, _swoopCells.Length - 1);
            int iTail = Math.Clamp((int)Math.Round(tailF * (_swoopCells.Length - 1)), 0, iHead);
            int span = Math.Max(1, iHead - iTail);

            for (int i = iTail; i <= iHead; i++)
            {
                double local = (i - iTail) / (double)span; // 0 = faint tail, 1 = bright head
                double alpha = Math.Pow(local, 1.35) * cometFade;
                if (alpha <= 0.04) continue;

                var cell = _swoopCells[i];
                int cIdx = Math.Clamp((int)Math.Round(local * 15.0), 0, 15);
                int qIdx = Math.Clamp((int)Math.Ceiling(alpha * 5.0), 1, 5);
                dc.DrawRectangle(CometBrushes[cIdx, qIdx], null, new Rect(cell.X * cs, cell.Y * cs, cs, cs));
            }

            if (cometFade > 0.1)
            {
                var head = _swoopCells[iHead];
                DrawPixelCursorSpark(dc, head.X, head.Y, cs, 0.12, cometFade, introT);
            }
        }

        // ------------------------------------------------------------------
        // 3. Layered Pixelated 4-Pointed Rainbow Star Bloom at Emblem Center (1.78s -> 2.38s)
        // ------------------------------------------------------------------
        if (introT >= 1.78 && introT <= 2.42)
        {
            double p = Clamp01((introT - 1.78) / 0.60);
            double fadeOut = 1.0 - SmoothStep(0.56, 1.0, p);
            double maxStarR = Math.Clamp(Math.Min(viewW, viewH) * 0.145, 76.0, 148.0);
            double expand = p < 0.55
                ? 0.25 + 0.85 * EaseOutCubic(p / 0.55)
                : 1.10 + 0.75 * EaseInQuad((p - 0.55) / 0.45);

            if (fadeOut > 0.02)
            {
                for (int i = 0; i < StarBloomColors.Length; i++)
                {
                    double delay = i * 0.055;
                    double lp = Clamp01((p - delay) / 0.45);
                    if (lp <= 0.01) continue;

                    double r = maxStarR * StarBloomRadii[i] * expand * (0.45 + 0.55 * EaseOutCubic(lp));
                    double alpha = Clamp01(lp * 2.0) * fadeOut;
                    int aIdx = Math.Clamp((int)Math.Round(alpha * AlphaSteps), 0, AlphaSteps);
                    if (aIdx == 0) continue;

                    Brush brush = StarBloomBrushes[i, aIdx];
                    if (p < 0.62)
                    {
                        DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, r, cs, brush);
                    }
                    else
                    {
                        DrawPixelStarOutline(dc, _emblemCenter.X, _emblemCenter.Y, r, cs, brush, thicknessCells: i < 2 ? 2 : 1);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // 3b. Critical-Mass Convergence Buildup (spiralP: 0.62 -> 1.00, before detonation!)
        //     Edge focus vignette + 24 inward pixel suction streaks + crackling lightning bolts + plasma aura
        // ------------------------------------------------------------------
        if (exitT < 0.0 && spiralP > 0.62)
        {
            double charge = Clamp01((spiralP - 0.62) / 0.38);
            double chargeEase = charge * charge;
            double diag = Math.Sqrt(viewW * viewW + viewH * viewH);
            int flickStep = (int)(bgT * 28.0);

            // 1) Crisp stepped pixel energy vignette framing outer edges to focus all energy on center
            int vigIdx = Math.Clamp((int)Math.Round(chargeEase * 0.72 * AlphaSteps), 0, AlphaSteps);
            if (vigIdx > 0)
            {
                DrawPixelEdgeVignette(dc, viewW, viewH, cs, VignetteBrushes[vigIdx], 0.55 + 0.45 * charge);
            }

            // 2) Contracting pixelated energy compression rings squeezing inward toward the center emblem
            if (charge > 0.12)
            {
                double ringPhase = (bgT * 2.6) % 1.0;
                for (int k = 0; k < 2; k++)
                {
                    double rp = (ringPhase + k * 0.5) % 1.0;
                    double ringR = Math.Min(viewW, viewH) * (0.42 - rp * 0.34);
                    double rAlpha = SmoothStep(0.0, 0.25, rp) * (1.0 - SmoothStep(0.75, 1.0, rp)) * charge;
                    int rIdx = Math.Clamp((int)Math.Round(rAlpha * AlphaSteps), 0, AlphaSteps);
                    if (rIdx > 0)
                    {
                        DrawPixelStarOutline(dc, _emblemCenter.X, _emblemCenter.Y, ringR, cs, ExitRingBrushes[k, rIdx], 1);
                    }
                }
            }

            // 3) 24 radial pixel suction speedlines racing inward from the perimeter into the singularity!
            int streakCount = 12 + (int)(charge * 12);
            double minR = Math.Clamp(Math.Min(viewW, viewH) * 0.07, 32.0, 68.0);
            double maxR = diag * 0.46;
            for (int s = 0; s < streakCount; s++)
            {
                double ang = (s / (double)streakCount) * Math.PI * 2.0 + ((s * 19) % 7) * 0.04;
                double speed = 1.65 + charge * 1.45 + (s % 3) * 0.35;
                double u = ((bgT * speed) + (s * 0.137)) % 1.0;
                double headR = maxR * (1.0 - Math.Pow(u, 1.45)) + minR * Math.Pow(u, 1.45);
                double len = (18.0 + charge * 36.0) * (1.0 - u * 0.45);
                double sAlpha = SmoothStep(0.0, 0.20, u) * (1.0 - SmoothStep(0.84, 1.0, u)) * (0.45 + 0.55 * charge);
                int aIdx = Math.Clamp((int)Math.Round(sAlpha * AlphaSteps), 0, AlphaSteps);
                if (aIdx == 0) continue;

                Brush br = ChargeArcBrushes[s % 6, aIdx];
                DrawPixelRadialStreak(dc, _emblemCenter, ang, headR, headR + len, cs, br);
            }

            // 4) High-voltage jagged pixel lightning bolts crackling into the center core!
            if (charge > 0.22)
            {
                double boltReach = Math.Clamp(Math.Min(viewW, viewH) * (0.24 - charge * 0.14), 48.0, 180.0);
                int boltCount = charge > 0.65 ? 8 : 4;
                int bAlphaIdx = Math.Clamp((int)Math.Round((0.55 + 0.45 * charge) * AlphaSteps), 1, AlphaSteps);
                for (int b = 0; b < boltCount; b++)
                {
                    if (((flickStep + b * 3) % 3) == 0 && charge < 0.78) continue;
                    double baseAng = (b / (double)boltCount) * Math.PI * 2.0 + bgT * 3.8;
                    Point tip = new(_emblemCenter.X + Math.Cos(baseAng) * boltReach, _emblemCenter.Y + Math.Sin(baseAng) * boltReach);
                    Brush boltBr = ChargeArcBrushes[b < 4 ? b : (4 + (b % 2)), bAlphaIdx];
                    DrawPixelLightningBolt(dc, tip, _emblemCenter, cs, boltBr, flickStep * 17 + b * 31, jitterScale: 1.0 + charge * 0.8);
                }
            }

            // 5) Pulsing plasma overcharge star halo swelling around the center core right before 100%!
            if (charge > 0.35)
            {
                double glowP = (charge - 0.35) / 0.65;
                double pulse = 0.86 + 0.24 * Math.Sin(bgT * 46.0);
                double haloR = Math.Clamp(Math.Min(viewW, viewH) * 0.145, 58.0, 140.0) * (0.55 + 0.65 * glowP) * pulse;
                int gIdx = Math.Clamp((int)Math.Round(glowP * 0.85 * AlphaSteps), 1, AlphaSteps);
                DrawPixelStarOutline(dc, _emblemCenter.X, _emblemCenter.Y, haloR * 1.18, cs, ExitRingBrushes[0, gIdx], 2);
                DrawPixelStarOutline(dc, _emblemCenter.X, _emblemCenter.Y, haloR * 0.88, cs, ExitRingBrushes[2, gIdx], 2);
            }
        }

        // ------------------------------------------------------------------
        // 4. Exit Finale: Critical Singularity Collapse (0..0.175s) -> 7-Layer 3D Pixel Supernova (0.175..1.18s)
        // ------------------------------------------------------------------
        if (exitT >= 0.0 && exitT <= 1.20)
        {
            const double overchargeEnd = 0.110;
            const double boomStart = 0.175;
            double diag = Math.Sqrt(viewW * viewW + viewH * viewH);
            double maxBurstDist = Math.Min(viewW, viewH) * 0.80;

            // 4a) Critical Singularity Overcharge & Vacuum Pinch Hit-Stop (0.00s -> 0.175s)
            if (exitT < boomStart)
            {
                int flick = (int)(exitT * 95.0);
                if (exitT < overchargeEnd)
                {
                    double cp = Clamp01(exitT / overchargeEnd);
                    DrawPixelEdgeVignette(dc, viewW, viewH, cs, VignetteBrushes[AlphaSteps], 0.95);

                    double pullR = Math.Clamp(Math.Min(viewW, viewH) * 0.34, 120.0, 290.0) * (1.0 - cp * 0.72);
                    for (int s = 0; s < 24; s++)
                    {
                        double a = (s / 24.0) * Math.PI * 2.0 + cp * 0.55;
                        Brush br = ChargeArcBrushes[s % 6, AlphaSteps];
                        DrawPixelRadialStreak(dc, _emblemCenter, a, pullR * 0.55, pullR, cs, br);
                    }

                    double boltR = Math.Clamp(Math.Min(viewW, viewH) * 0.28, 100.0, 240.0) * (1.0 - cp * 0.45);
                    for (int b = 0; b < 8; b++)
                    {
                        double ba = (b / 8.0) * Math.PI * 2.0 + cp * 1.4;
                        Point pOut = new(_emblemCenter.X + Math.Cos(ba) * boltR, _emblemCenter.Y + Math.Sin(ba) * boltR);
                        DrawPixelLightningBolt(dc, pOut, _emblemCenter, cs, ChargeArcBrushes[b % 6, AlphaSteps], flick * 23 + b * 41, 1.9);
                    }

                    double starR = Math.Clamp(Math.Min(viewW, viewH) * 0.16, 68.0, 165.0) * (0.78 + 0.42 * Math.Sin(cp * Math.PI));
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, starR * 1.18, cs, StarBloomBrushes[4, AlphaSteps]);
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, starR * 0.88, cs, StarBloomBrushes[3, AlphaSteps]);
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, starR * 0.58, cs, WhiteAlphaBrushes[AlphaSteps]);
                }
                else
                {
                    // 65ms ANIME VACUUM SINGULARITY PINCH HIT-STOP!
                    double vp = Clamp01((exitT - overchargeEnd) / (boomStart - overchargeEnd));
                    DrawPixelEdgeVignette(dc, viewW, viewH, cs, VignetteBrushes[AlphaSteps], 1.15);

                    double pinchR = Math.Clamp(Math.Min(viewW, viewH) * 0.24, 90.0, 210.0) * (1.0 - vp * 0.86);
                    DrawPixelStarOutline(dc, _emblemCenter.X, _emblemCenter.Y, pinchR, cs, ExitRingBrushes[0, AlphaSteps], 2);

                    double darkR = Math.Max(cs * 6.0, Math.Min(viewW, viewH) * 0.105 * (1.0 - vp * 0.42));
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, darkR, cs, VacuumRingBrushes[AlphaSteps]);
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, darkR * 0.56, cs, WhiteAlphaBrushes[AlphaSteps]);

                    double crackLen = diag * (0.14 + vp * 0.18);
                    dc.DrawRectangle(WhiteAlphaBrushes[AlphaSteps], null, new Rect(Math.Round(_emblemCenter.X - crackLen), Math.Round(_emblemCenter.Y - cs * 0.5), crackLen * 2.0, cs));
                    dc.DrawRectangle(WhiteAlphaBrushes[AlphaSteps], null, new Rect(Math.Round(_emblemCenter.X - cs * 0.5), Math.Round(_emblemCenter.Y - crackLen), cs, crackLen * 2.0));
                }
                return;
            }

            double bt = exitT - boomStart;
            double ep = Clamp01(bt / 0.98);

            // 4b) Crisp momentary impact flash veil (0.00s -> 0.14s post-boom, brief so shattering glass stays razor-clear!)
            if (bt <= 0.15)
            {
                double vp = Clamp01(bt / 0.14);
                double veilAlpha = vp < 0.18 ? (vp / 0.18) : Math.Pow(1.0 - (vp - 0.18) / 0.82, 2.0);
                int vIdx = Math.Clamp((int)Math.Round(veilAlpha * AlphaSteps), 0, AlphaSteps);
                if (vIdx > 0)
                {
                    dc.DrawRectangle(FlashVeilBrushes[vIdx], null, new Rect(0, 0, viewW, viewH));
                }
            }

            // 4c) 8-Ray Pixel Supernova God-Rays slashing across the screen (0.00s -> 0.30s post-boom)
            if (bt <= 0.31)
            {
                double gp = Clamp01(bt / 0.30);
                double rayAlpha = gp < 0.18 ? (gp / 0.18) : Math.Pow(1.0 - (gp - 0.18) / 0.82, 1.5);
                int gIdx = Math.Clamp((int)Math.Round(rayAlpha * AlphaSteps), 0, AlphaSteps);
                if (gIdx > 0)
                {
                    double reach = diag * 0.62 * EaseOutCubic(Math.Min(1.0, gp * 2.4));
                    double thickCard = Math.Max(cs, Math.Round(cs * (3.6 * (1.0 - gp * 0.72)) / 2.0) * 2.0);
                    double thickDiag = Math.Max(cs, Math.Round(cs * (2.2 * (1.0 - gp * 0.72)) / 2.0) * 2.0);

                    // 4 blazing cardinal pixel beams (horizontal + vertical)
                    Brush cardBr = WhiteAlphaBrushes[gIdx];
                    Brush cyanBr = ExitRingBrushes[0, gIdx];
                    double cx0 = Math.Round(_emblemCenter.X);
                    double cy0 = Math.Round(_emblemCenter.Y);
                    dc.DrawRectangle(cyanBr, null, new Rect(cx0 - reach, cy0 - thickCard * 0.85, reach * 2.0, thickCard * 1.7));
                    dc.DrawRectangle(cyanBr, null, new Rect(cx0 - thickCard * 0.85, cy0 - reach, thickCard * 1.7, reach * 2.0));
                    dc.DrawRectangle(cardBr, null, new Rect(cx0 - reach, cy0 - thickCard * 0.5, reach * 2.0, thickCard));
                    dc.DrawRectangle(cardBr, null, new Rect(cx0 - thickCard * 0.5, cy0 - reach, thickCard, reach * 2.0));

                    // 4 diagonal stepped pixel nova beams (magenta & gold)
                    double diagReach = reach * 0.72;
                    int diagSteps = Math.Clamp((int)(diagReach / (cs * 1.5)), 12, 70);
                    Brush magBr = ExitRingBrushes[1, gIdx];
                    Brush goldBr = ExitRingBrushes[2, gIdx];
                    for (int s = 1; s <= diagSteps; s++)
                    {
                        double f = s / (double)diagSteps;
                        double d = diagReach * f;
                        double stepW = Math.Max(cs, Math.Round(thickDiag * (1.0 - f * 0.65) / 2.0) * 2.0);
                        double ox = Math.Round(d * 0.7071);
                        dc.DrawRectangle(magBr, null, new Rect(cx0 + ox - stepW * 0.5, cy0 - ox - stepW * 0.5, stepW, stepW));
                        dc.DrawRectangle(magBr, null, new Rect(cx0 - ox - stepW * 0.5, cy0 + ox - stepW * 0.5, stepW, stepW));
                        dc.DrawRectangle(goldBr, null, new Rect(cx0 + ox - stepW * 0.5, cy0 + ox - stepW * 0.5, stepW, stepW));
                        dc.DrawRectangle(goldBr, null, new Rect(cx0 - ox - stepW * 0.5, cy0 - ox - stepW * 0.5, stepW, stepW));
                    }
                }
            }

            // 4d) Crisp Multi-Stage Pixel Supernova Core Star (0.00s -> 0.22s post-boom)
            if (bt <= 0.23)
            {
                double fp = Clamp01(bt / 0.22);
                double flashAlpha = fp < 0.22 ? (fp / 0.22) : Math.Pow(1.0 - (fp - 0.22) / 0.78, 1.6);
                int fIdx = Math.Clamp((int)Math.Round(flashAlpha * AlphaSteps), 0, AlphaSteps);
                if (fIdx > 0)
                {
                    double outerR = Math.Clamp(Math.Min(viewW, viewH) * 0.26, 95.0, 240.0) * (0.42 + 0.85 * EaseOutCubic(fp));
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, outerR, cs, StarBloomBrushes[1, fIdx]);        // cyan outer nova
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, outerR * 0.80, cs, StarBloomBrushes[4, fIdx]); // hot pink mid
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, outerR * 0.60, cs, StarBloomBrushes[3, fIdx]); // solar gold
                    DrawPixelStarFilled(dc, _emblemCenter.X, _emblemCenter.Y, outerR * 0.42, cs, WhiteAlphaBrushes[fIdx]);   // blinding white core
                }
            }

            // 4e) Dual Crossed 3D Tilted Planetary Shockwave Rings (Cyan -14° & Magenta-Gold +22°)
            var planeRings = new (double delay, double roll, double speed, int colorIdx)[]
            {
                (0.00, -0.24, 0.88, 0), // electric cyan orbital shockwave
                (0.05,  0.38, 0.74, 1), // crossed hot magenta shockwave
            };
            foreach (var pr in planeRings)
            {
                double pp = Clamp01((ep - pr.delay) / 0.72);
                if (pp <= 0.005 || pp >= 1.0) continue;
                double ringAlpha = SmoothStep(0.0, 0.07, pp) * (1.0 - SmoothStep(0.42, 0.98, pp));
                int paIdx = Math.Clamp((int)Math.Round(ringAlpha * AlphaSteps), 0, AlphaSteps);
                if (paIdx == 0) continue;

                double ringR = 40.0 + Math.Pow(pp, 1.35) * diag * pr.speed;
                const double tiltY = 0.48;
                double cosR = Math.Cos(pr.roll), sinR = Math.Sin(pr.roll);
                double focalRing = Math.Max(320.0, diag * 0.62);
                Brush ringBr = ExitRingBrushes[pr.colorIdx, paIdx];
                const int steps = 64;
                for (int s = 0; s < steps; s++)
                {
                    double a = (s / (double)steps) * Math.PI * 2.0;
                    double lx = Math.Cos(a) * ringR;
                    double ly = Math.Sin(a) * ringR * tiltY;
                    double lz = Math.Sin(a) * ringR * 0.72;
                    double rx = lx * cosR - ly * sinR;
                    double ry = lx * sinR + ly * cosR;
                    double persp = focalRing / Math.Max(100.0, focalRing - lz);
                    double sx = _emblemCenter.X + rx * persp;
                    double sy = _emblemCenter.Y + ry * persp;
                    double dSz = Math.Max(2.0, Math.Round(cs * (lz > 0 ? 1.85 : 1.0) * persp / 2.0) * 2.0);
                    dc.DrawRectangle(ringBr, null, new Rect(Math.Round(sx - dSz * 0.5), Math.Round(sy - dSz * 0.5), dSz, dSz));
                }
            }

            // 4f) Four Giant Staggered Pixelated 4-Pointed Rainbow Star Shockwave Rings
            var rings = new (double delay, double speed, int colorIdx, int thick)[]
            {
                (0.00, 1.48, 3, 3), // blinding white lead shockwave
                (0.04, 1.30, 0, 2), // electric cyan
                (0.10, 0.96, 1, 2), // neon magenta
                (0.16, 0.68, 2, 2), // solar gold
            };

            foreach (var ring in rings)
            {
                double rp = Clamp01((ep - ring.delay) / 0.62);
                if (rp <= 0.01 || rp >= 1.0) continue;

                double radius = 56.0 + Math.Pow(rp, 1.48) * diag * 0.96 * ring.speed;
                double alpha = SmoothStep(0.0, 0.06, rp) * (1.0 - SmoothStep(0.36, 0.94, rp));
                int aIdx = Math.Clamp((int)Math.Round(alpha * AlphaSteps), 0, AlphaSteps);
                if (aIdx == 0) continue;

                DrawPixelStarOutline(
                    dc,
                    _emblemCenter.X,
                    _emblemCenter.Y,
                    radius,
                    cs,
                    ExitRingBrushes[ring.colorIdx, aIdx],
                    ring.thick);
            }

            // 4g) 112 True-3D Spherical Pixel Explosion Shards + Trailing Spark Echoes + Camera Flyby Cubes!
            double dragCurve = 1.0 - Math.Pow(1.0 - ep, 2.55);
            double prevDrag = 1.0 - Math.Pow(1.0 - Math.Max(0.0, ep - 0.045), 2.55);
            double gravityDrop = ep * ep * (Math.Min(viewW, viewH) * 0.14);
            double focal = Math.Max(310.0, Math.Min(viewW, viewH) * 0.84);

            for (int i = 0; i < Shards.Length; i++)
            {
                var sh = Shards[i];
                double dist = maxBurstDist * sh.SpeedMul * dragCurve;
                double x3 = sh.DirX * dist;
                double y3 = sh.DirY * dist + gravityDrop * sh.GravityMul;
                double z3 = sh.DirZ * dist * 0.88;

                if (z3 >= focal * 0.88) continue;
                double persp = focal / (focal - z3);

                double sx = _emblemCenter.X + x3 * persp;
                double sy = _emblemCenter.Y + y3 * persp;

                double depthAlpha = z3 < 0 ? Math.Clamp(0.52 + 0.48 * persp, 0.42, 0.95) : 1.0;
                double shAlpha = (1.0 - SmoothStep(sh.FadeStart, 0.98, ep)) * depthAlpha;
                int aIdx = Math.Clamp((int)Math.Round(shAlpha * AlphaSteps), 0, AlphaSteps);
                if (aIdx == 0) continue;

                double pxSz = Math.Clamp(Math.Round(cs * sh.SizeCells * persp / 2.0) * 2.0, 2.0, cs * 8.0);
                double qx = Math.Round((sx - pxSz * 0.5) / 2.0) * 2.0;
                double qy = Math.Round((sy - pxSz * 0.5) / 2.0) * 2.0;
                Brush br = ExplosionBrushes[sh.ColorIdx, aIdx];

                // Draw trailing motion-streak pixel echo behind fast/foreground shards
                if (ep > 0.03 && ep < 0.65 && (z3 > 0 || sh.SpeedMul > 1.1))
                {
                    double pDist = maxBurstDist * sh.SpeedMul * prevDrag;
                    double pz3 = sh.DirZ * pDist * 0.88;
                    if (pz3 < focal * 0.86)
                    {
                        double pPersp = focal / (focal - pz3);
                        double psx = _emblemCenter.X + sh.DirX * pDist * pPersp;
                        double psy = _emblemCenter.Y + (sh.DirY * pDist + gravityDrop * 0.75 * sh.GravityMul) * pPersp;
                        int tIdx = Math.Max(1, aIdx / 2);
                        double tSz = Math.Max(2.0, Math.Round(pxSz * 0.62 / 2.0) * 2.0);
                        dc.DrawRectangle(ExplosionBrushes[sh.ColorIdx, tIdx], null,
                            new Rect(Math.Round((psx - tSz * 0.5) / 2.0) * 2.0, Math.Round((psy - tSz * 0.5) / 2.0) * 2.0, tSz, tSz));
                    }
                }

                if (sh.IsSparkPlus)
                {
                    double arm = Math.Max(2.0, Math.Round(pxSz * 0.42 / 2.0) * 2.0);
                    double len = arm * 3.0;
                    dc.DrawRectangle(br, null, new Rect(qx - arm, qy, len, arm));
                    dc.DrawRectangle(br, null, new Rect(qx, qy - arm, arm, len));
                }
                else
                {
                    double shrink = ep > sh.FadeStart ? Math.Max(0.42, 1.0 - (ep - sh.FadeStart) * 0.85) : 1.0;
                    double drawSz = Math.Max(2.0, Math.Round(pxSz * shrink / 2.0) * 2.0);
                    dc.DrawRectangle(br, null, new Rect(qx, qy, drawSz, drawSz));
                    // Crisp white hot specular pixel on big foreground flyby cubes
                    if (z3 > 0 && drawSz >= 8.0 && ep < 0.55)
                    {
                        dc.DrawRectangle(WhiteAlphaBrushes[aIdx], null, new Rect(qx + 2, qy + 2, 2, 2));
                    }
                }
            }
        }
    }

    private void DrawPixelCellsShadow(
        DrawingContext dc,
        GridCell[] cells,
        int count,
        double cs,
        Brush shadowBrush,
        double dissolve)
    {
        for (int i = 0; i < count; i++)
        {
            var c = cells[i];
            if (dissolve > 0.001 && PixelDitherHash(c.X, c.Y) < dissolve) continue;
            dc.DrawRectangle(shadowBrush, null, new Rect((c.X + 1) * cs, (c.Y + 1) * cs, cs, cs));
        }
    }

    private void DrawPixelCells(
        DrawingContext dc,
        GridCell[] cells,
        int count,
        double cs,
        double dissolve,
        bool isActivelyDrawing)
    {
        for (int i = 0; i < count; i++)
        {
            var c = cells[i];
            if (dissolve > 0.001 && PixelDitherHash(c.X, c.Y) < dissolve) continue;

            int bucket = Math.Clamp((int)Math.Round(c.ColorT * (RainbowBuckets - 1)), 0, RainbowBuckets - 1);
            int flashLevel = 0;
            if (isActivelyDrawing && count - i <= 9)
            {
                double flash = 1.0 - (count - i) / 9.0;
                flashLevel = Math.Clamp((int)Math.Round(flash * (FlashLevels - 1)), 0, FlashLevels - 1);
            }

            dc.DrawRectangle(RainbowFlashBrushes[bucket, flashLevel], null, new Rect(c.X * cs, c.Y * cs, cs, cs));
        }
    }

    private static void DrawPixelEdgeVignette(DrawingContext dc, double w, double h, double cs, Brush brush, double strength)
    {
        double band = Math.Round(Math.Min(w, h) * 0.14 * strength / cs) * cs;
        if (band < cs) return;
        dc.DrawRectangle(brush, null, new Rect(0, 0, w, band * 0.55));
        dc.DrawRectangle(brush, null, new Rect(0, h - band * 0.55, w, band * 0.55));
        dc.DrawRectangle(brush, null, new Rect(0, band * 0.55, band * 0.72, h - band * 1.1));
        dc.DrawRectangle(brush, null, new Rect(w - band * 0.72, band * 0.55, band * 0.72, h - band * 1.1));

        double corner = band * 1.15;
        dc.DrawRectangle(brush, null, new Rect(0, 0, corner, corner * 0.7));
        dc.DrawRectangle(brush, null, new Rect(w - corner, 0, corner, corner * 0.7));
        dc.DrawRectangle(brush, null, new Rect(0, h - corner * 0.7, corner, corner * 0.7));
        dc.DrawRectangle(brush, null, new Rect(w - corner, h - corner * 0.7, corner, corner * 0.7));
    }

    private static void DrawPixelRadialStreak(DrawingContext dc, Point center, double angle, double rInner, double rOuter, double cs, Brush brush)
    {
        double dx = Math.Cos(angle), dy = Math.Sin(angle);
        int dots = Math.Clamp((int)((rOuter - rInner) / (cs * 1.35)), 3, 12);
        for (int i = 0; i < dots; i++)
        {
            double f = i / (double)Math.Max(1, dots - 1);
            double r = rInner + (rOuter - rInner) * f;
            double sz = Math.Max(cs * 0.8, Math.Round(cs * (1.5 - f * 0.75) / 2.0) * 2.0);
            double sx = Math.Round((center.X + dx * r - sz * 0.5) / 2.0) * 2.0;
            double sy = Math.Round((center.Y + dy * r - sz * 0.5) / 2.0) * 2.0;
            dc.DrawRectangle(brush, null, new Rect(sx, sy, sz, sz));
        }
    }

    private static void DrawPixelLightningBolt(DrawingContext dc, Point start, Point end, double cs, Brush brush, int seed, double jitterScale)
    {
        const int segs = 6;
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < cs * 2.0) return;

        double nx = -dy / len;
        double ny = dx / len;
        double maxJit = Math.Min(len * 0.22, cs * 4.5 * jitterScale);

        Point prev = start;
        for (int i = 1; i <= segs; i++)
        {
            double t = i / (double)segs;
            double h = (((seed * 73 + i * 191) % 97) / 97.0 - 0.5) * 2.0;
            double env = i == segs ? 0.0 : Math.Sin(t * Math.PI);
            Point cur = new(
                start.X + dx * t + nx * h * maxJit * env,
                start.Y + dy * t + ny * h * maxJit * env);

            int steps = Math.Clamp((int)((cur - prev).Length / (cs * 0.9)), 2, 18);
            for (int k = 0; k <= steps; k++)
            {
                double u = k / (double)steps;
                double px = Math.Round((prev.X + (cur.X - prev.X) * u) / cs) * cs;
                double py = Math.Round((prev.Y + (cur.Y - prev.Y) * u) / cs) * cs;
                dc.DrawRectangle(brush, null, new Rect(px, py, cs, cs));
            }
            prev = cur;
        }
    }

    private static void DrawPixelCursorSpark(
        DrawingContext dc,
        int gx,
        int gy,
        double cs,
        double colorT,
        double alpha,
        double time)
    {
        int aIdx = Math.Clamp((int)Math.Round(alpha * AlphaSteps), 0, AlphaSteps);
        if (aIdx == 0) return;

        int cIdx = Math.Clamp((int)Math.Round(colorT * (RainbowBuckets - 1)), 0, RainbowBuckets - 1);
        Brush whiteBrush = WhiteAlphaBrushes[aIdx];
        Brush tintBrush = RainbowTintAlphaBrushes[cIdx, aIdx];

        // Crisp 5x5 pixel '+' sparkle cursor centered on active cell
        dc.DrawRectangle(tintBrush, null, new Rect((gx - 2) * cs, gy * cs, cs * 5, cs));
        dc.DrawRectangle(tintBrush, null, new Rect(gx * cs, (gy - 2) * cs, cs, cs * 5));
        dc.DrawRectangle(whiteBrush, null, new Rect((gx - 1) * cs, gy * cs, cs * 3, cs));
        dc.DrawRectangle(whiteBrush, null, new Rect(gx * cs, (gy - 1) * cs, cs, cs * 3));

        // Two subtle floating pixel-dust motes twinkling nearby
        int step = (int)(time * 18);
        int ox = ((step % 3) - 1) * 2;
        int oy = -2 - (step % 2);
        dc.DrawRectangle(tintBrush, null, new Rect((gx + ox) * cs, (gy + oy) * cs, cs, cs));
        dc.DrawRectangle(tintBrush, null, new Rect((gx - ox - 1) * cs, (gy + 2 + (step % 2)) * cs, cs, cs));
    }

    private static void DrawPixelStarFilled(DrawingContext dc, double cx, double cy, double radius, double cs, Brush brush)
    {
        int rCells = (int)Math.Ceiling(radius / cs);
        if (rCells < 1) return;

        int gcx = (int)Math.Round(cx / cs);
        int gcy = (int)Math.Round(cy / cs);

        const double p = 0.62;
        double rPow = Math.Pow(Math.Max(1.0, radius / cs), p);

        for (int dy = -rCells; dy <= rCells; dy++)
        {
            double ay = Math.Pow(Math.Abs(dy), p);
            if (ay > rPow) continue;
            double maxX = Math.Pow(rPow - ay, 1.0 / p);
            int halfW = (int)Math.Floor(maxX + 0.35);
            if (halfW < 0) continue;

            double xPx = (gcx - halfW) * cs;
            double yPx = (gcy + dy) * cs;
            dc.DrawRectangle(brush, null, new Rect(xPx, yPx, (halfW * 2 + 1) * cs, cs));
        }
    }

    private static void DrawPixelStarOutline(
        DrawingContext dc,
        double cx,
        double cy,
        double radius,
        double cs,
        Brush brush,
        int thicknessCells)
    {
        if (radius < cs) return;
        double k = radius * 0.37;

        Point top = new(cx, cy - radius);
        Point right = new(cx + radius, cy);
        Point bottom = new(cx, cy + radius);
        Point left = new(cx - radius, cy);

        var segs = new (Point p0, Point p1, Point p2, Point p3)[]
        {
            (top,    new Point(cx, cy - k), new Point(cx + k, cy), right),
            (right,  new Point(cx + k, cy), new Point(cx, cy + k), bottom),
            (bottom, new Point(cx, cy + k), new Point(cx - k, cy), left),
            (left,   new Point(cx - k, cy), new Point(cx, cy - k), top),
        };

        int steps = Math.Clamp((int)(radius / cs * 3.2), 36, 420);
        var drawn = new HashSet<long>();
        int halfT = Math.Max(0, thicknessCells - 1);

        foreach (var (p0, p1, p2, p3) in segs)
        {
            for (int i = 0; i <= steps; i++)
            {
                Point pt = EvalCubic(p0, p1, p2, p3, i / (double)steps);
                int gx = (int)Math.Round(pt.X / cs);
                int gy = (int)Math.Round(pt.Y / cs);

                for (int ox = 0; ox <= halfT; ox++)
                {
                    for (int oy = 0; oy <= halfT; oy++)
                    {
                        int tx = gx + ox;
                        int ty = gy + oy;
                        long key = ((long)tx << 32) | (uint)ty;
                        if (drawn.Add(key))
                        {
                            dc.DrawRectangle(brush, null, new Rect(tx * cs, ty * cs, cs, cs));
                        }
                    }
                }
            }
        }
    }

    private void EnsureCache(double viewW, double viewH)
    {
        if (Math.Abs(_cachedW - viewW) < 0.5 && Math.Abs(_cachedH - viewH) < 0.5 && _wCells.Length > 0)
        {
            return;
        }

        _cachedW = viewW;
        _cachedH = viewH;

        // Crisp art-pixel cell size aligned nicely to screen resolution
        _cellSize = Math.Clamp(Math.Round(Math.Min(viewW, viewH) / 155.0), 3.0, 7.0);
        double cs = _cellSize;

        double cx = viewW * 0.5;
        double cy = viewH * 0.5;

        // Syncs exactly with SplashWindow's responsive EmblemLayer vertical offset
        _emblemCenter = new Point(cx, cy + _emblemCenterOffsetY);

        // Build cursive "Welcome" in design space [0..515 x 0..124]
        const double designW = 515.0;
        const double designCx = 256.0;
        const double designCy = 58.0;

        double scale = Math.Min(viewW * 0.52 / designW, viewH * 0.21 / 100.0);
        scale = Math.Clamp(scale, 0.45, 2.6);

        double wordMinX = cx - designCx * scale;
        double wordSpanX = designW * scale;
        // Shift Welcome slightly upward so Welcome + Antigravity subtitle sit balanced around center
        double welcomeCenterY = cy - cs * 6.5;

        Point MapWord(double x, double y) =>
            new(cx + (x - designCx) * scale, welcomeCenterY + (y - designCy) * scale);

        var wStart = new Point(4, 30);
        var wSegs = new[]
        {
            new CubicSeg(new Point(11, 15), new Point(22, 16), new Point(24, 34)),
            new CubicSeg(new Point(27, 58), new Point(28, 98), new Point(44, 98)),
            new CubicSeg(new Point(58, 98), new Point(68, 66), new Point(75, 38)),
            new CubicSeg(new Point(79, 25), new Point(86, 25), new Point(85, 40)),
            new CubicSeg(new Point(84, 62), new Point(84, 98), new Point(100, 98)),
            new CubicSeg(new Point(116, 98), new Point(129, 58), new Point(138, 22)),
            new CubicSeg(new Point(140, 14), new Point(144, 11), new Point(148, 13)),
        };

        var elStart = new Point(146, 76);
        var elSegs = new[]
        {
            // 'e'
            new CubicSeg(new Point(164, 73), new Point(185, 62), new Point(186, 51)),
            new CubicSeg(new Point(187, 41), new Point(172, 40), new Point(163, 51)),
            new CubicSeg(new Point(152, 64), new Point(154, 98), new Point(177, 98)),
            new CubicSeg(new Point(195, 98), new Point(210, 76), new Point(223, 42)),
            // 'l'
            new CubicSeg(new Point(231, 19), new Point(236, 6), new Point(226, 6)),
            new CubicSeg(new Point(216, 6), new Point(209, 28), new Point(207, 58)),
            new CubicSeg(new Point(205, 86), new Point(212, 98), new Point(229, 98)),
            new CubicSeg(new Point(245, 98), new Point(258, 78), new Point(268, 59)),
            // 'c'
            new CubicSeg(new Point(275, 48), new Point(286, 44), new Point(291, 50)),
            new CubicSeg(new Point(284, 42), new Point(268, 44), new Point(259, 57)),
            new CubicSeg(new Point(248, 72), new Point(253, 98), new Point(276, 98)),
            new CubicSeg(new Point(292, 98), new Point(304, 82), new Point(313, 62)),
            // 'o'
            new CubicSeg(new Point(320, 48), new Point(336, 44), new Point(345, 54)),
            new CubicSeg(new Point(336, 42), new Point(318, 46), new Point(311, 62)),
            new CubicSeg(new Point(303, 79), new Point(311, 98), new Point(329, 98)),
            new CubicSeg(new Point(346, 98), new Point(354, 78), new Point(348, 56)),
            new CubicSeg(new Point(345, 49), new Point(355, 60), new Point(368, 59)),
            // 'm'
            new CubicSeg(new Point(375, 47), new Point(386, 44), new Point(387, 58)),
            new CubicSeg(new Point(389, 72), new Point(384, 88), new Point(383, 97)),
            new CubicSeg(new Point(386, 75), new Point(398, 46), new Point(413, 46)),
            new CubicSeg(new Point(425, 46), new Point(422, 73), new Point(419, 97)),
            new CubicSeg(new Point(422, 75), new Point(434, 46), new Point(448, 46)),
            new CubicSeg(new Point(460, 46), new Point(455, 76), new Point(456, 90)),
            new CubicSeg(new Point(457, 99), new Point(467, 99), new Point(478, 86)),
            // final 'e'
            new CubicSeg(new Point(489, 75), new Point(509, 63), new Point(511, 52)),
            new CubicSeg(new Point(512, 42), new Point(498, 40), new Point(488, 52)),
            new CubicSeg(new Point(477, 65), new Point(479, 98), new Point(502, 98)),
            new CubicSeg(new Point(517, 98), new Point(529, 89), new Point(538, 74)),
        };

        _wCells = RasterizeBezierChain(wStart, wSegs, MapWord, cs, wordMinX, wordSpanX, brushRadiusCells: 1);
        _elCells = RasterizeBezierChain(elStart, elSegs, MapWord, cs, wordMinX, wordSpanX, brushRadiusCells: 1);

        // Smaller pixelated "Antigravity" subtitle centered cleanly underneath Welcome
        double welcomeBaselineY = MapWord(0, 99).Y;
        int subTopGy = (int)Math.Round(welcomeBaselineY / cs) + 6;
        _subCells = BuildPixelSubtitleCells("Antigravity", cx, subTopGy, cs);

        // Swoop pixel comet from the exit tail of 'e', arcing up-over Welcome straight into _emblemCenter
        Point swoopStart = MapWord(538, 74);
        double wordHalfW = designW * 0.5 * scale;
        double arcTopY = Math.Max(viewH * 0.14, _emblemCenter.Y - viewH * 0.18);

        var swoopSegs = new[]
        {
            new CubicSeg(
                new Point(swoopStart.X + 48 * scale, swoopStart.Y - 48 * scale),
                new Point(cx + wordHalfW + 88 * scale, cy - viewH * 0.16),
                new Point(cx + wordHalfW * 0.42, arcTopY)),
            new CubicSeg(
                new Point(cx - wordHalfW * 0.05, arcTopY - viewH * 0.06),
                new Point(cx - wordHalfW * 0.28, arcTopY + viewH * 0.05),
                new Point(cx - wordHalfW * 0.12, _emblemCenter.Y - viewH * 0.07)),
            new CubicSeg(
                new Point(cx - wordHalfW * 0.04, _emblemCenter.Y - viewH * 0.03),
                new Point(_emblemCenter.X - 18, _emblemCenter.Y - 12),
                _emblemCenter),
        };

        _swoopCells = RasterizeBezierChain(
            swoopStart,
            swoopSegs,
            static (x, y) => new Point(x, y),
            cs,
            wordMinX,
            wordSpanX,
            brushRadiusCells: 1);
    }

    private static GridCell[] RasterizeBezierChain(
        Point start,
        CubicSeg[] segments,
        Func<double, double, Point> map,
        double cs,
        double colorMinX,
        double colorSpanX,
        int brushRadiusCells)
    {
        var cells = new List<GridCell>(600);
        var seen = new HashSet<long>();
        Point cur = map(start.X, start.Y);
        int order = 0;

        void Stamp(Point pt)
        {
            int gx = (int)Math.Round(pt.X / cs);
            int gy = (int)Math.Round(pt.Y / cs);
            double colorT = colorSpanX > 1 ? Clamp01((pt.X - colorMinX) / colorSpanX) : 0.0;

            // Crisp 2x2 chunky pixel stamp for bold, clean pixel calligraphy
            for (int ox = 0; ox <= brushRadiusCells; ox++)
            {
                for (int oy = 0; oy <= brushRadiusCells; oy++)
                {
                    int tx = gx + ox;
                    int ty = gy + oy;
                    long key = ((long)tx << 32) | (uint)ty;
                    if (seen.Add(key))
                    {
                        cells.Add(new GridCell(tx, ty, colorT, order++));
                    }
                }
            }
        }

        Stamp(cur);

        foreach (CubicSeg seg in segments)
        {
            Point p0 = cur;
            Point p1 = map(seg.P1.X, seg.P1.Y);
            Point p2 = map(seg.P2.X, seg.P2.Y);
            Point p3 = map(seg.P3.X, seg.P3.Y);

            double approxLen = (p1 - p0).Length + (p2 - p1).Length + (p3 - p2).Length;
            int steps = Math.Max(20, (int)Math.Ceiling(approxLen / (cs * 0.25)));

            for (int i = 1; i <= steps; i++)
            {
                Stamp(EvalCubic(p0, p1, p2, p3, i / (double)steps));
            }
            cur = p3;
        }

        return cells.ToArray();
    }

    private static GridCell[] BuildPixelSubtitleCells(string text, double centerX, int topGy, double cs)
    {
        const int letterGap = 2;
        int totalCols = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (SubGlyphs.TryGetValue(text[i], out string[]? g))
            {
                totalCols += g[0].Length;
                if (i < text.Length - 1) totalCols += letterGap;
            }
        }

        int startGx = (int)Math.Round(centerX / cs - totalCols * 0.5);
        var list = new List<GridCell>(360);
        int cursorX = startGx;
        int order = 0;

        for (int i = 0; i < text.Length; i++)
        {
            if (!SubGlyphs.TryGetValue(text[i], out string[]? glyph)) continue;
            int gw = glyph[0].Length;

            // Emit column-by-column left-to-right so reveal flows smoothly across "Antigravity"
            for (int col = 0; col < gw; col++)
            {
                int gx = cursorX + col;
                double colorT = totalCols > 1 ? Clamp01((gx - startGx) / (double)(totalCols - 1)) : 0.0;
                for (int row = 0; row < glyph.Length; row++)
                {
                    if (glyph[row][col] == '#')
                    {
                        list.Add(new GridCell(gx, topGy + row, colorT, order++));
                    }
                }
            }
            cursorX += gw + letterGap;
        }

        return list.ToArray();
    }

    // 4x4 Bayer ordered dither matrix normalized to [0..1) for crisp retro pixel fade-out
    private static readonly double[,] Bayer4x4 =
    {
        {  0 / 16.0,  8 / 16.0,  2 / 16.0, 10 / 16.0 },
        { 12 / 16.0,  4 / 16.0, 14 / 16.0,  6 / 16.0 },
        {  3 / 16.0, 11 / 16.0,  1 / 16.0,  9 / 16.0 },
        { 15 / 16.0,  7 / 16.0, 13 / 16.0,  5 / 16.0 },
    };

    private static double PixelDitherHash(int gx, int gy)
    {
        int x = ((gx % 4) + 4) % 4;
        int y = ((gy % 4) + 4) % 4;
        return Bayer4x4[y, x];
    }

    private static Color SampleRainbow(double t)
    {
        t = Clamp01(t);
        double scaled = t * (RainbowStops.Length - 1);
        int idx = Math.Min((int)Math.Floor(scaled), RainbowStops.Length - 2);
        double frac = scaled - idx;
        return LerpColor(RainbowStops[idx], RainbowStops[idx + 1], frac);
    }

    private static Color LerpColor(Color a, Color b, double t)
    {
        t = Clamp01(t);
        return Color.FromArgb(
            (byte)Math.Round(a.A + (b.A - a.A) * t),
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    private static Brush MakeBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Point EvalCubic(Point p0, Point p1, Point p2, Point p3, double t)
    {
        double u = 1.0 - t;
        double uu = u * u;
        double tt = t * t;
        double uuu = uu * u;
        double ttt = tt * t;
        return new Point(
            uuu * p0.X + 3 * uu * t * p1.X + 3 * u * tt * p2.X + ttt * p3.X,
            uuu * p0.Y + 3 * uu * t * p1.Y + 3 * u * tt * p2.Y + ttt * p3.Y);
    }

    private static double Clamp01(double v) => v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Clamp01((x - e0) / (e1 - e0));
        return t * t * (3.0 - 2.0 * t);
    }

    private static double EaseInOutSine(double t) => -(Math.Cos(Math.PI * t) - 1.0) * 0.5;
    private static double EaseInOutQuad(double t) => t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) * 0.5;
    private static double EaseInOutCubic(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) * 0.5;
    private static double EaseInQuad(double t) => t * t;
    private static double EaseOutCubic(double t) => 1.0 - Math.Pow(1.0 - t, 3);
}
