using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AntigravitySplash;

/// <summary>
/// Shatters a frozen snapshot of the splash screen into ~72 jagged spiderweb 3D-tumbling glass shards
/// radiating from the black hole epicenter, revealing the live Antigravity window directly behind the cracks!
/// </summary>
public sealed class PixelGlassShatterCanvas : FrameworkElement
{
    private sealed class GlassShard
    {
        public required StreamGeometry LocalGeom;
        public required StreamGeometry SpecularGeom;
        public required double Cx;
        public required double Cy;
        public required double DirX;
        public required double DirY;
        public required double RingFrac;
        public required double BlastDelay;
        public required double Speed;
        public required double ZVel;
        public required double Gravity;
        public required double SpinZ;
        public required double TumbleRate;
        public required double TumbleAxis;
        public required double Phase;
        public required double FadeStart;
    }

    private readonly record struct CrackSeg(Point A, Point B, double RadialFrac, bool IsPrimary);

    private const double CrackStart = 0.045;
    private const double BoomStart = 0.175;
    private const double ShatterDuration = 1.15;

    // Pre-cached frozen brushes & pens (zero allocations during 60-180Hz shatter animation!)
    private static readonly Brush ShadowBrush = FreezeBrush(Color.FromArgb(95, 15, 23, 42));
    private static readonly Brush SpecularSoftBrush = FreezeBrush(Color.FromArgb(62, 224, 242, 254));
    private static readonly Brush SpecularFlashBrush = FreezeBrush(Color.FromArgb(148, 255, 255, 255));
    private static readonly Brush CrackGlowBrush = FreezeBrush(Color.FromArgb(220, 224, 242, 254));

    private static readonly Pen CrackDarkPen = FreezePen(Color.FromArgb(195, 15, 23, 42), 2.4);
    private static readonly Pen CrackBrightPen = FreezePen(Color.FromArgb(250, 255, 255, 255), 1.6);
    private static readonly Pen CrackCyanPen = FreezePen(Color.FromArgb(215, 56, 189, 248), 3.0);
    private static readonly Pen BevelOuterPen = FreezePen(Color.FromArgb(245, 255, 255, 255), 2.2);
    private static readonly Pen BevelCyanPen = FreezePen(Color.FromArgb(185, 125, 211, 252), 3.4);
    private static readonly Pen BevelInnerPen = FreezePen(Color.FromArgb(135, 30, 41, 59), 1.1);

    private BitmapSource? _backdropSnapshot;
    private double _snapW;
    private double _snapH;
    private double _emblemCenterOffsetY = -68.0;
    private double _exitTime = -1.0;

    private GlassShard[] _shards = Array.Empty<GlassShard>();
    private CrackSeg[] _crackSegs = Array.Empty<CrackSeg>();
    private double _meshW = -1;
    private double _meshH = -1;
    private double _meshOffsetY = double.NaN;

    public double EmblemCenterOffsetY
    {
        get => _emblemCenterOffsetY;
        set => _emblemCenterOffsetY = value;
    }

    public bool HasSnapshot => _backdropSnapshot != null;

    public PixelGlassShatterCanvas()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = false;
    }

    /// <summary>
    /// Captures the live splash backdrop into a frozen GPU-friendly bitmap so the explosion shatters
    /// the exact pixels currently on screen (pastel grid, bouncing squares, title, 100% rainbow bar).
    /// </summary>
    public void CaptureBackdrop(FrameworkElement sourceElement, double width, double height)
    {
        if (width <= 1 || height <= 1) return;

        int pxW = Math.Max(1, (int)Math.Round(width));
        int pxH = Math.Max(1, (int)Math.Round(height));
        var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(sourceElement);
        rtb.Freeze();

        _backdropSnapshot = rtb;
        _snapW = width;
        _snapH = height;
        EnsureMesh(width, height);
    }

    public void ClearSnapshot()
    {
        _backdropSnapshot = null;
        _exitTime = -1.0;
        InvalidateVisual();
    }

    public void SetExitTime(double exitTime)
    {
        _exitTime = exitTime;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 1 || h <= 1 || _exitTime < CrackStart) return;

        EnsureMesh(w, h);

        // ------------------------------------------------------------------
        // Phase A (0.045s -> 0.175s): Rapid spiderweb glass fracture cracks racing from epicenter to edges!
        // ------------------------------------------------------------------
        if (_exitTime < BoomStart)
        {
            double cp = Math.Clamp((_exitTime - CrackStart) / (BoomStart - CrackStart), 0.0, 1.0);
            // Fast initial impact radial crack burst, reaching all 4 corners just before detonation
            double reach = Math.Pow(cp, 0.72) * 1.12;
            double crackIntensity = SmoothStep(0.0, 0.25, cp);
            Point center = new(w * 0.5, h * 0.5 + _emblemCenterOffsetY);

            dc.PushOpacity(crackIntensity);
            for (int i = 0; i < _crackSegs.Length; i++)
            {
                var seg = _crackSegs[i];
                if (seg.RadialFrac > reach) continue;

                double localP = Math.Clamp((reach - seg.RadialFrac) / 0.18, 0.0, 1.0);
                Point endPt = localP >= 0.99
                    ? seg.B
                    : new Point(seg.A.X + (seg.B.X - seg.A.X) * localP, seg.A.Y + (seg.B.Y - seg.A.Y) * localP);

                // Double-edge refractive glass crack (cyan energy bleed + dark fracture seam + razor white edge!)
                if (seg.IsPrimary && cp > 0.35)
                {
                    dc.DrawLine(CrackCyanPen, seg.A, endPt);
                }
                dc.DrawLine(CrackDarkPen, new Point(seg.A.X + 1.2, seg.A.Y + 1.2), new Point(endPt.X + 1.2, endPt.Y + 1.2));
                dc.DrawLine(CrackBrightPen, seg.A, endPt);
            }

            // Blinding stress-fracture highlight ring right at the impact epicenter
            if (cp > 0.42)
            {
                double glowR = Math.Min(w, h) * (0.04 + (cp - 0.42) * 0.16);
                dc.DrawEllipse(null, CrackCyanPen, center, glowR, glowR);
                dc.DrawEllipse(null, CrackBrightPen, center, glowR * 0.72, glowR * 0.72);
            }
            dc.Pop();
            return;
        }

        // ------------------------------------------------------------------
        // Phase B (0.175s -> 1.32s): SCREEN SHATTERS INTO 3D FLYING TEXTURED GLASS SHARDS!
        // ------------------------------------------------------------------
        if (_backdropSnapshot == null) return;

        double bt = _exitTime - BoomStart;
        if (bt > ShatterDuration) return;

        double diag = Math.Sqrt(w * w + h * h);
        double focal = Math.Max(420.0, diag * 0.78);
        double gravityAccel = h * 1.15;

        // Render shards from outer/background to inner/foreground so close-to-camera splinters fly in front!
        for (int i = _shards.Length - 1; i >= 0; i--)
        {
            var sh = _shards[i];
            double t = bt - sh.BlastDelay;

            if (t <= 0.0)
            {
                // Shard hasn't broken loose yet (outer ripple delay of 15-75ms): render intact in place with glowing crack edges!
                dc.PushTransform(new TranslateTransform(sh.Cx, sh.Cy));
                dc.PushClip(sh.LocalGeom);
                dc.DrawImage(_backdropSnapshot, new Rect(-sh.Cx, -sh.Cy, _snapW, _snapH));
                dc.Pop();
                dc.DrawGeometry(null, BevelCyanPen, sh.LocalGeom);
                dc.DrawGeometry(null, BevelOuterPen, sh.LocalGeom);
                dc.Pop();
                continue;
            }

            double normT = Math.Clamp(t / (ShatterDuration - sh.BlastDelay), 0.0, 1.0);
            if (normT >= 0.995) continue;

            // Ballistic 3D displacement: explosive initial pop with realistic air-drag hang-time + weighty downward glass cascade!
            double travelCurve = (1.0 - Math.Exp(-t * 2.55)) / 2.55 + t * 0.22;
            double dx = sh.DirX * sh.Speed * travelCurve;
            double dy = sh.DirY * sh.Speed * travelCurve + 0.5 * gravityAccel * sh.Gravity * t * t;
            double dz = sh.ZVel * travelCurve;

            // Skip shards that flew past the camera lens
            if (dz >= focal * 0.80) continue;

            double persp = focal / (focal - dz);
            double sx = sh.Cx + dx * persp;
            double sy = sh.Cy + dy * persp;

            // Fast off-screen cull
            if (sx < -w * 0.45 || sx > w * 1.45 || sy < -h * 0.45 || sy > h * 1.55) continue;

            // Crisp alpha: stay solid crystalline glass for most of flight, then smoothly fade at very end
            double alpha = (1.0 - SmoothStep(sh.FadeStart, 0.99, normT)) * (t < 0.04 ? 1.0 : 0.94);
            if (alpha <= 0.02) continue;

            // 3D tumbling matrix: in-plane spin + out-of-plane foreshortening tilt along shard's tumble axis!
            double rotZ = sh.SpinZ * t;
            double flipAng = sh.TumbleRate * t;
            double cosFlip = Math.Cos(flipAng);
            // Keep a minimum sliver thickness so flipping glass panes visibly flash edge-on instead of vanishing
            double tiltScaleY = Math.Sign(cosFlip == 0 ? 1 : cosFlip) * Math.Max(0.14, Math.Abs(cosFlip));

            Matrix m = Matrix.Identity;
            m.Rotate(sh.TumbleAxis);
            m.Scale(persp, persp * tiltScaleY);
            m.Rotate(-sh.TumbleAxis + rotZ);
            m.Translate(sx, sy);

            // Offset detached 3D shadow underneath the lifted glass pane so depth over the chat UI is unmistakable!
            double lift = Math.Min(1.0, t / 0.14);
            double shOffX = 4.0 + lift * 12.0 * persp;
            double shOffY = 6.0 + lift * 16.0 * persp;

            Matrix sm = m;
            sm.OffsetX += shOffX;
            sm.OffsetY += shOffY;

            dc.PushOpacity(alpha);

            // 1) Detached 3D cast shadow on the emerging Antigravity UI underneath
            dc.PushTransform(new MatrixTransform(sm));
            dc.DrawGeometry(ShadowBrush, null, sh.LocalGeom);
            dc.Pop();

            // 2) Textured 3D tumbling glass shard + dynamic specular glint + thick crystal beveled rim!
            dc.PushTransform(new MatrixTransform(m));
            dc.PushClip(sh.LocalGeom);
            dc.DrawImage(_backdropSnapshot, new Rect(-sh.Cx, -sh.Cy, _snapW, _snapH));

            // Realistic glass reflection sheen (flashes bright crystal-white right as the 3D angle catches the blast light!)
            double glint = Math.Pow(Math.Abs(Math.Sin(flipAng * 1.5 + sh.Phase)), 3.0);
            if (glint > 0.32 || t < 0.14)
            {
                dc.DrawGeometry(glint > 0.65 ? SpecularFlashBrush : SpecularSoftBrush, null, sh.SpecularGeom);
            }
            if (t < 0.10)
            {
                double flashFade = 1.0 - (t / 0.10);
                dc.PushOpacity(flashFade * 0.45);
                dc.DrawGeometry(CrackGlowBrush, null, sh.LocalGeom);
                dc.Pop();
            }
            dc.Pop(); // pop clip

            // Thick refractive glass edge highlights (cyan refraction halo + crisp white bevel + inner shadow edge)
            dc.DrawGeometry(null, BevelCyanPen, sh.LocalGeom);
            dc.DrawGeometry(null, BevelOuterPen, sh.LocalGeom);
            dc.DrawGeometry(null, BevelInnerPen, sh.LocalGeom);

            dc.Pop(); // pop transform
            dc.Pop(); // pop opacity
        }
    }

    private void EnsureMesh(double w, double h)
    {
        if (Math.Abs(_meshW - w) < 0.5 && Math.Abs(_meshH - h) < 0.5 && Math.Abs(_meshOffsetY - _emblemCenterOffsetY) < 0.5 && _shards.Length > 0)
        {
            return;
        }

        _meshW = w;
        _meshH = h;
        _meshOffsetY = _emblemCenterOffsetY;

        Point center = new(w * 0.5, h * 0.5 + _emblemCenterOffsetY);
        double diag = Math.Sqrt(w * w + h * h);

        // 14 strict clockwise boundary anchors hitting ALL 4 exact screen corners for 100.00% gap-free coverage!
        Point[] rim =
        {
            new(0, 0),
            new(w * 0.26, 0),
            new(w * 0.51, 0),
            new(w * 0.76, 0),
            new(w, 0),
            new(w, h * 0.34),
            new(w, h * 0.68),
            new(w, h),
            new(w * 0.74, h),
            new(w * 0.49, h),
            new(w * 0.24, h),
            new(0, h),
            new(0, h * 0.67),
            new(0, h * 0.33),
        };

        int sectors = rim.Length;
        double[] baseRings = { 0.13, 0.31, 0.56, 0.81, 1.00 };
        int rings = baseRings.Length;
        var grid = new Point[sectors, rings];

        for (int s = 0; s < sectors; s++)
        {
            double dx = rim[s].X - center.X;
            double dy = rim[s].Y - center.Y;
            for (int r = 0; r < rings; r++)
            {
                if (r == rings - 1)
                {
                    grid[s, r] = rim[s];
                }
                else
                {
                    double j = (Hash(s * 31 + r * 17) - 0.5) * 0.065;
                    double f = Math.Clamp(baseRings[r] + j, 0.08, 0.93);
                    // Slight angular jag along each spoke so fracture rays look like real jagged broken glass
                    double perpJ = (Hash(s * 53 + r * 29 + 7) - 0.5) * 0.055;
                    double rx = center.X + dx * f - dy * perpJ;
                    double ry = center.Y + dy * f + dx * perpJ;
                    grid[s, r] = new Point(Math.Clamp(rx, 0, w), Math.Clamp(ry, 0, h));
                }
            }
        }

        var shardList = new List<GlassShard>(88);
        var crackList = new List<CrackSeg>(180);

        // Record primary radial spiderweb fracture rays
        for (int s = 0; s < sectors; s++)
        {
            Point prev = center;
            for (int r = 0; r < rings; r++)
            {
                double startFrac = r == 0 ? 0.0 : baseRings[r - 1];
                crackList.Add(new CrackSeg(prev, grid[s, r], startFrac, IsPrimary: true));
                prev = grid[s, r];
            }
        }

        // Record concentric stress rings & build shards from inner core outward!
        int shardId = 0;

        // Ring 0 (center -> ring 0): 14 razor-sharp triangular splinters right around the black hole blast core
        for (int s = 0; s < sectors; s++)
        {
            int sn = (s + 1) % sectors;
            Point a = center, b = grid[s, 0], c = grid[sn, 0];
            crackList.Add(new CrackSeg(b, c, baseRings[0], IsPrimary: false));
            shardList.Add(BuildShard(new[] { a, b, c }, center, diag, ringFrac: 0.07, shardId++));
        }

        // Rings 1..4: mix of dramatic jagged triangles and crystalline quad glass panes
        for (int r = 1; r < rings; r++)
        {
            double ringFrac = (baseRings[r - 1] + baseRings[r]) * 0.5;
            for (int s = 0; s < sectors; s++)
            {
                int sn = (s + 1) % sectors;
                Point p0 = grid[s, r - 1];
                Point p1 = grid[sn, r - 1];
                Point p2 = grid[sn, r];
                Point p3 = grid[s, r];

                if (r < rings - 1)
                {
                    crackList.Add(new CrackSeg(p3, p2, baseRings[r], IsPrimary: false));
                }

                // Split inner/mid rings into jagged triangles ~60% of the time for sharp broken-glass silhouette
                bool splitDiag = (r <= 2) || ((s + r) % 3 == 0);
                if (splitDiag)
                {
                    if ((s + r) % 2 == 0)
                    {
                        crackList.Add(new CrackSeg(p0, p2, baseRings[r - 1] + 0.04, IsPrimary: false));
                        shardList.Add(BuildShard(new[] { p0, p1, p2 }, center, diag, ringFrac, shardId++));
                        shardList.Add(BuildShard(new[] { p0, p2, p3 }, center, diag, ringFrac, shardId++));
                    }
                    else
                    {
                        crackList.Add(new CrackSeg(p1, p3, baseRings[r - 1] + 0.04, IsPrimary: false));
                        shardList.Add(BuildShard(new[] { p0, p1, p3 }, center, diag, ringFrac, shardId++));
                        shardList.Add(BuildShard(new[] { p1, p2, p3 }, center, diag, ringFrac, shardId++));
                    }
                }
                else
                {
                    shardList.Add(BuildShard(new[] { p0, p1, p2, p3 }, center, diag, ringFrac, shardId++));
                }
            }
        }

        // Already ordered inner -> outer; OnRender iterates backwards so outer panes sit behind flying inner splinters!
        _shards = shardList.ToArray();
        _crackSegs = crackList.ToArray();
    }

    private static GlassShard BuildShard(Point[] pts, Point center, double diag, double ringFrac, int id)
    {
        double cx = 0, cy = 0;
        for (int i = 0; i < pts.Length; i++)
        {
            cx += pts[i].X;
            cy += pts[i].Y;
        }
        cx /= pts.Length;
        cy /= pts.Length;

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(new Point(pts[0].X - cx, pts[0].Y - cy), isFilled: true, isClosed: true);
            for (int i = 1; i < pts.Length; i++)
            {
                ctx.LineTo(new Point(pts[i].X - cx, pts[i].Y - cy), isStroked: true, isSmoothJoin: false);
            }
        }
        geom.Freeze();

        // Diagonal specular highlight facet across half of the shard for authentic bevel glass glint
        var specGeom = new StreamGeometry();
        using (var ctx = specGeom.Open())
        {
            Point m0 = new((pts[0].X + pts[1].X) * 0.5 - cx, (pts[0].Y + pts[1].Y) * 0.5 - cy);
            Point v1 = new(pts[1].X - cx, pts[1].Y - cy);
            Point m2 = new((pts[1].X + pts[pts.Length - 1].X) * 0.5 - cx, (pts[1].Y + pts[pts.Length - 1].Y) * 0.5 - cy);
            ctx.BeginFigure(m0, isFilled: true, isClosed: true);
            ctx.LineTo(v1, isStroked: false, isSmoothJoin: false);
            ctx.LineTo(m2, isStroked: false, isSmoothJoin: false);
        }
        specGeom.Freeze();

        double vx = cx - center.X;
        double vy = cy - center.Y;
        double len = Math.Max(1.0, Math.Sqrt(vx * vx + vy * vy));
        double dirX = vx / len;
        double dirY = vy / len;

        double h1 = Hash(id * 37 + 11);
        double h2 = Hash(id * 71 + 23);
        double h3 = Hash(id * 97 + 41);

        // Inner splinters launch immediately and blast fast toward camera; outer glass panes ripple loose 25-120ms later and tumble down!
        double blastDelay = Math.Max(0.0, (ringFrac - 0.08) * 0.135);
        double baseSpeed = diag * (0.76 - ringFrac * 0.30) * (0.82 + h1 * 0.42);
        // Positive ZVel flies dramatically toward camera on inner/mid shards; some outer shards peel slightly back/forward
        double zVel = ringFrac < 0.45
            ? diag * (0.48 + h2 * 0.52)
            : diag * (-0.12 + h2 * 0.55);
        double gravity = 0.58 + ringFrac * 0.52 + h3 * 0.32;
        double spinZ = (h1 > 0.5 ? 1.0 : -1.0) * (95.0 + (1.0 - ringFrac) * 210.0 + h2 * 145.0);
        double tumbleRate = (h2 > 0.5 ? 1.0 : -1.0) * (2.2 + (1.0 - ringFrac) * 3.8 + h3 * 2.4);
        double tumbleAxis = h3 * 180.0;
        double fadeStart = 0.64 + (1.0 - ringFrac) * 0.12 + h1 * 0.14;

        return new GlassShard
        {
            LocalGeom = geom,
            SpecularGeom = specGeom,
            Cx = cx,
            Cy = cy,
            DirX = dirX,
            DirY = dirY,
            RingFrac = ringFrac,
            BlastDelay = blastDelay,
            Speed = baseSpeed,
            ZVel = zVel,
            Gravity = gravity,
            SpinZ = spinZ,
            TumbleRate = tumbleRate,
            TumbleAxis = tumbleAxis,
            Phase = h1 * Math.PI * 2.0,
            FadeStart = Math.Min(0.88, fadeStart),
        };
    }

    private static double Hash(int n)
    {
        uint x = (uint)(n * 747796405 + 2891336453);
        x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
        x = (x >> 22) ^ x;
        return (x & 0xFFFF) / 65535.0;
    }

    private static Brush FreezeBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen FreezePen(Color c, double thickness)
    {
        var p = new Pen(FreezeBrush(c), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Bevel,
        };
        p.Freeze();
        return p;
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }
}
