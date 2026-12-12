using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace AntigravitySplash;

/// <summary>
/// Renders lively hopping/bouncing retro pixel squares across the airy pastel graph-paper
/// backdrop, with quantized pixel-step parabolic gravity arcs, landing squash, and ground shadows.
/// Automatically avoids the central stage so Welcome, Antigravity, Emblem, and Progress stay crisp.
/// </summary>
public sealed class PixelBounceBgCanvas : FrameworkElement
{
    private readonly record struct Bouncer(
        double BaseX,
        double BaseY,
        double Size,
        double HopHeight,
        double Period,
        double Phase,
        int DepthTier, // 0 = far distant plane, 1 = mid plane, 2 = near foreground plane
        bool Hollow,
        Brush Brush);

    private static readonly Color[] Palette =
    {
        Color.FromRgb(59, 130, 246),  // #3B82F6 blue
        Color.FromRgb(14, 165, 233),  // #0EA5E9 sky
        Color.FromRgb(6, 182, 212),   // #06B6D4 cyan
        Color.FromRgb(16, 185, 129),  // #10B981 emerald
        Color.FromRgb(34, 197, 94),   // #22C55E green
        Color.FromRgb(132, 204, 22),  // #84CC16 lime
        Color.FromRgb(234, 179, 8),   // #EAB308 yellow
        Color.FromRgb(245, 158, 11),  // #F59E0B amber
        Color.FromRgb(249, 115, 22),  // #F97316 orange
        Color.FromRgb(251, 113, 133), // #FB7185 rose
        Color.FromRgb(239, 68, 68),   // #EF4444 red
        Color.FromRgb(236, 72, 153),  // #EC4899 pink
        Color.FromRgb(168, 85, 247),  // #A855F7 purple
        Color.FromRgb(99, 102, 241),  // #6366F1 indigo
    };

    private static readonly Brush[] FarSolidBrushes = BuildPaletteBrushes(96);
    private static readonly Brush[] MidSolidBrushes = BuildPaletteBrushes(168);
    private static readonly Brush[] NearSolidBrushes = BuildPaletteBrushes(232);
    private static readonly Brush[] HollowPaletteBrushes = BuildPaletteBrushes(185);
    private static readonly Brush FarShadowBrush = FreezeBrush(Color.FromArgb(20, 30, 41, 59));
    private static readonly Brush MidShadowBrush = FreezeBrush(Color.FromArgb(40, 30, 41, 59));
    private static readonly Brush NearShadowBrush = FreezeBrush(Color.FromArgb(62, 30, 41, 59));

    private static Brush[] BuildPaletteBrushes(byte alpha)
    {
        var arr = new Brush[Palette.Length];
        for (int i = 0; i < Palette.Length; i++)
        {
            var c = Palette[i];
            arr[i] = FreezeBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        }
        return arr;
    }

    // Normalized (rx, ry, sizePx, hopPx, periodSec, phase01, colorIdx, hollow)
    // Placed around all 4 sides & flanks, keeping center stage and the 4 corner AI logo badges clear
    private static readonly (double Rx, double Ry, double Size, double Hop, double Period, double Phase, int Col, bool Hollow)[] Specs =
    {
        // Left flank (safely between TL Claude and BL DeepSeek)
        (0.05, 0.34, 12, 20, 0.92, 0.05,  0, false),
        (0.10, 0.41, 14, 24, 1.08, 0.34,  2, false),
        (0.04, 0.56, 10, 18, 0.84, 0.62,  3, false),
        (0.11, 0.61, 16, 26, 1.18, 0.18,  4, false),
        (0.08, 0.71, 12, 20, 0.96, 0.77,  7, false),
        (0.15, 0.45, 10, 18, 0.88, 0.49,  1, true),
        (0.16, 0.54, 12, 22, 1.02, 0.86, 13, false),
        (0.17, 0.74, 10, 16, 0.79, 0.25,  6, false),
        (0.18, 0.22, 12, 20, 1.12, 0.55,  1, false),
        (0.19, 0.85, 14, 22, 0.94, 0.11,  8, false),
        (0.18, 0.33, 10, 18, 0.89, 0.91,  3, false),
        (0.16, 0.67, 10, 18, 0.95, 0.43,  9, false),

        // Top band
        (0.28, 0.13, 12, 18, 0.90, 0.41,  2, false),
        (0.35, 0.18, 10, 16, 0.82, 0.73,  4, false),
        (0.43, 0.12, 14, 20, 1.05, 0.14,  7, true),
        (0.51, 0.11, 10, 16, 0.78, 0.58,  9, false),
        (0.59, 0.13, 12, 20, 0.96, 0.88, 11, false),
        (0.66, 0.18, 10, 16, 0.85, 0.29, 12, false),
        (0.73, 0.12, 14, 22, 1.10, 0.64,  0, false),

        // Right flank (safely between TR ChatGPT and BR Grok)
        (0.82, 0.21, 12, 20, 0.95, 0.22, 10, false),
        (0.88, 0.34, 16, 26, 1.16, 0.67,  8, false),
        (0.94, 0.38, 10, 18, 0.81, 0.44,  9, false),
        (0.84, 0.45, 12, 20, 1.00, 0.08, 11, true),
        (0.92, 0.49, 14, 24, 1.06, 0.52, 12, false),
        (0.89, 0.59, 10, 18, 0.86, 0.83, 13, false),
        (0.93, 0.68, 12, 20, 0.98, 0.31,  0, false),
        (0.83, 0.74, 14, 22, 1.14, 0.71,  1, false),
        (0.79, 0.85, 10, 16, 0.83, 0.16,  3, false),
        (0.82, 0.64, 10, 18, 0.91, 0.47,  7, false),
        (0.82, 0.34, 10, 18, 0.87, 0.19,  6, false),

        // Bottom flanking band (clear of BL DeepSeek, BR Grok, and progress bar)
        (0.24, 0.90, 10, 16, 0.80, 0.04,  2, false),
        (0.30, 0.89, 10, 16, 1.09, 0.53, 12, false),
        (0.68, 0.89, 10, 16, 0.86, 0.27,  8, true),
        (0.74, 0.90, 12, 18, 1.04, 0.38,  0, false),
    };

    private double _time;
    private double _cachedW = -1;
    private double _cachedH = -1;
    private Bouncer[] _bouncers = Array.Empty<Bouncer>();

    private static readonly Brush ShadowBrush = FreezeBrush(Color.FromArgb(46, 30, 41, 59));
    private static readonly Brush GlintBrush = FreezeBrush(Color.FromArgb(145, 255, 255, 255));

    public PixelBounceBgCanvas()
    {
        IsHitTestVisible = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        SnapsToDevicePixels = true;
    }

    public void SetTime(double seconds)
    {
        _time = seconds;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1) return;

        EnsureLayout(w, h);

        for (int i = 0; i < _bouncers.Length; i++)
        {
            var b = _bouncers[i];
            double cycle = ((_time / b.Period) + b.Phase) % 1.0;

            // Active hop occupies 78% of each cycle; crisp 22% landing squash & rest pause
            double hopOffset = 0.0;
            double wMod = b.Size;
            double hMod = b.Size;
            double shadowScale = 1.0;

            if (cycle < 0.78)
            {
                double u = cycle / 0.78;
                // Crisp parabolic gravity arc quantized to 2px pixel steps
                double rawHop = 4.0 * u * (1.0 - u) * b.HopHeight;
                hopOffset = Math.Round(rawHop / 2.0) * 2.0;
                shadowScale = 1.0 - 0.42 * (rawHop / Math.Max(1.0, b.HopHeight));

                // Subtle vertical stretch near launch/landing
                if (u < 0.14 || u > 0.86)
                {
                    wMod = Math.Max(4, b.Size - 2);
                    hMod = b.Size + 2;
                }
            }
            else
            {
                // Cute 2px pixel squash on touchdown
                double restU = (cycle - 0.78) / 0.22;
                if (restU < 0.45)
                {
                    wMod = b.Size + 2;
                    hMod = Math.Max(4, b.Size - 2);
                    shadowScale = 1.15;
                }
            }

            double drawX = Math.Round((b.BaseX + (b.Size - wMod) * 0.5) / 2.0) * 2.0;
            double drawY = Math.Round((b.BaseY + (b.Size - hMod) - hopOffset) / 2.0) * 2.0;

            // Depth-calibrated ground shadow (soft far -> crisp near)
            double shW = Math.Max(4, Math.Round(b.Size * shadowScale / 2.0) * 2.0);
            double shX = Math.Round((b.BaseX + (b.Size - shW) * 0.5) / 2.0) * 2.0;
            double shY = b.BaseY + b.Size + (b.DepthTier == 2 ? 3 : 2);
            Brush shBr = b.DepthTier == 0 ? FarShadowBrush : (b.DepthTier == 1 ? MidShadowBrush : NearShadowBrush);
            dc.DrawRectangle(shBr, null, new Rect(shX, shY, shW, 2));

            // Hopping pixel square (uses pre-cached frozen Brush, zero per-frame allocations)
            Brush fill = b.Brush;
            if (b.Hollow)
            {
                double t = Math.Max(2, Math.Round(b.Size * 0.25));
                dc.DrawRectangle(fill, null, new Rect(drawX, drawY, wMod, t));
                dc.DrawRectangle(fill, null, new Rect(drawX, drawY + hMod - t, wMod, t));
                dc.DrawRectangle(fill, null, new Rect(drawX, drawY, t, hMod));
                dc.DrawRectangle(fill, null, new Rect(drawX + wMod - t, drawY, t, hMod));
            }
            else
            {
                dc.DrawRectangle(fill, null, new Rect(drawX, drawY, wMod, hMod));
                // Tiny top-left crisp pixel specular highlight
                if (wMod >= 8 && hMod >= 8)
                {
                    dc.DrawRectangle(GlintBrush, null, new Rect(drawX + 2, drawY + 2, 2, 2));
                }
            }
        }
    }

    private void EnsureLayout(double w, double h)
    {
        if (Math.Abs(_cachedW - w) < 0.5 && Math.Abs(_cachedH - h) < 0.5 && _bouncers.Length > 0)
        {
            return;
        }

        _cachedW = w;
        _cachedH = h;

        double scale = Math.Clamp(Math.Min(w, h) / 820.0, 0.72, 1.40);
        var list = new List<Bouncer>(Specs.Length);

        for (int i = 0; i < Specs.Length; i++)
        {
            var s = Specs[i];
            // Assign 3 depth planes (0=far small/slow/pale, 1=mid, 2=near chunky/lively/vivid) for true diorama depth
            int tier = s.Size <= 10 ? 0 : (s.Size >= 14 ? 2 : 1);
            double depthScale = tier == 0 ? 0.72 : (tier == 1 ? 1.0 : 1.24);
            double depthHop = tier == 0 ? 0.70 : (tier == 1 ? 1.0 : 1.22);
            double depthPeriod = tier == 0 ? 1.28 : (tier == 1 ? 1.0 : 0.88);

            double size = Math.Max(6, Math.Round(s.Size * scale * depthScale / 2.0) * 2.0);
            double hop = Math.Max(8, Math.Round(s.Hop * scale * depthHop / 2.0) * 2.0);
            double x = Math.Round((w * s.Rx) / 14.0) * 14.0;
            double y = Math.Round((h * s.Ry) / 14.0) * 14.0;
            x = Math.Clamp(x, 34, w - 34 - size);
            y = Math.Clamp(y, 44 + hop, h - 38 - size);
            int colIdx = s.Col % Palette.Length;
            Brush br = s.Hollow
                ? HollowPaletteBrushes[colIdx]
                : (tier == 0 ? FarSolidBrushes[colIdx] : (tier == 1 ? MidSolidBrushes[colIdx] : NearSolidBrushes[colIdx]));
            list.Add(new Bouncer(x, y, size, hop, s.Period * depthPeriod, s.Phase, tier, s.Hollow, br));
        }

        // Paint far -> mid -> near for true depth layering
        list.Sort(static (a, b) => a.DepthTier.CompareTo(b.DepthTier));
        _bouncers = list.ToArray();
    }

    private static Brush FreezeBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
