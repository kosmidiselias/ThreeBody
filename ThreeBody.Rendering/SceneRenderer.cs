using SkiaSharp;
using ThreeBody.Core;

namespace ThreeBody.Rendering;

public sealed class RenderOptions
{
    /// <summary>How many trail points of the main system to draw.</summary>
    public int TrailPoints { get; set; } = 2500;
    public bool ShowShadowTrails { get; set; } = true;
    public bool ShowChart { get; set; } = true;
    /// <summary>Canvas pixels per device-independent unit.</summary>
    public float Density { get; set; } = 1;
    /// <summary>Extra scale for the chart (larger on desktops).</summary>
    public float UiScale { get; set; } = 1;
}

/// <summary>Draws the stars, trails, shadows and the separation chart with SkiaSharp.</summary>
public sealed class SceneRenderer : IDisposable
{
    public static readonly SKColor[] BodyColors =
    [
        new(0xFF, 0x6B, 0x6B), // coral
        new(0x4D, 0xD9, 0xFF), // cyan
        new(0xFF, 0xD1, 0x66), // gold
        new(0xB3, 0x88, 0xFF),
        new(0x69, 0xF0, 0xAE),
    ];

    private static readonly SKColor Background = new(0x05, 0x07, 0x0D);
    private static readonly SKColor ChartLine = new(0x4D, 0xD9, 0xFF);
    private static readonly SKColor Danger = new(0xFF, 0x6B, 0x6B);
    private static readonly SKColor Muted = new(0x9A, 0xA6, 0xC8);

    private readonly (float X, float Y, float Size, byte Alpha)[] _stars;
    private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    private readonly SKPaint _glow = new() { IsAntialias = true, Style = SKPaintStyle.Fill, BlendMode = SKBlendMode.Plus };
    private readonly SKPaint _text = new() { IsAntialias = true, Color = Muted };
    private readonly SKFont _font = new() { Subpixel = true };
    private readonly SKPathBuilder _pb = new();

    public SceneRenderer()
    {
        var rng = new Random(42);
        _stars = new (float, float, float, byte)[260];
        for (int i = 0; i < _stars.Length; i++)
            _stars[i] = ((float)rng.NextDouble(), (float)rng.NextDouble(), 0.4f + 1.1f * (float)Math.Pow(rng.NextDouble(), 3), (byte)(30 + rng.Next(130)));
    }

    public static SKColor ColorOf(int body) => BodyColors[body % BodyColors.Length];

    /// <summary>A body's colour in this scenario: its own colours (a yellow Sun, a blue Earth) if it has them.</summary>
    public static SKColor ColorOf(Scenario scenario, int body) =>
        scenario.Colors is { } c && body < c.Length
            ? new SKColor((byte)(c[body] >> 16), (byte)(c[body] >> 8), (byte)c[body])
            : ColorOf(body);

    private Scenario? _scenario;
    private SKColor Col(int i) => _scenario is null ? ColorOf(i) : ColorOf(_scenario, i);

    /// <summary>Radius in device-independent units: grows with the cube root of mass (constant density).</summary>
    public static float BodyRadius(DynamicalSystem system, int i)
    {
        if (system is not NBodySystem sys) return 6f * (float)system.PointSize; // a state point (Lorenz) has no mass
        double max = sys.Masses.Max();
        return (float)(3.5 + 5.5 * Math.Cbrt(sys.Masses[i] / max));
    }

    public void Draw(SKCanvas canvas, int width, int height, ChaosExperiment exp, Camera camera, RenderOptions opt)
    {
        float d = opt.Density;
        if (SkiaText.Typeface is { } typeface && _font.Typeface != typeface) _font.Typeface = typeface;
        _scenario = exp.Scenario;
        canvas.Clear(Background);
        DrawStars(canvas, width, height, d);

        float scale = camera.Scale(width, height);
        SKPoint Map(double x, double y) => camera.ToScreen(x, y, width, height, scale);
        SKPoint MapP((double X, double Y) p) => camera.ToScreen(p.X, p.Y, width, height, scale);

        DrawOutlines(canvas, exp.Primary.System, Map, d);
        DrawLandmarks(canvas, exp.Primary.System, Map, scale, width, height, d);

        // Shadows first, faint, underneath the main system.
        int shadowTrail = Math.Min(opt.TrailPoints / 4, 600);
        foreach (var shadow in exp.Shadows)
        {
            var sys = shadow.System;
            for (int i = 0; i < sys.Count; i++)
            {
                var c = Col(i);
                var head = MapP(sys.Position(i));
                if (opt.ShowShadowTrails && shadowTrail > 1 && camera.FollowBody < 0 && sys.HasTrails)
                    DrawTrail(canvas, shadow.Trails[i], shadowTrail, c, 1.0f * d, 70, head, Map, chunks: 6);
                if (sys.Anchor(i) is { } anchor)
                {
                    _stroke.StrokeWidth = 1.2f * d;
                    _stroke.Color = c.WithAlpha(70);
                    canvas.DrawLine(MapP(anchor), head, _stroke);
                }
                if (sys.Orientation(i) is double angle)
                {
                    // A spinning body's shadows: their long axes, fanning out as the orientations part.
                    float l = OrientedLength * d;
                    float ux = (float)Math.Cos(angle) * l, uy = -(float)Math.Sin(angle) * l;
                    _stroke.StrokeWidth = 1.4f * d;
                    _stroke.Color = c.WithAlpha(120);
                    canvas.DrawLine(head.X - ux * 1.5f, head.Y - uy * 1.5f, head.X + ux * 1.5f, head.Y + uy * 1.5f, _stroke);
                    continue;
                }
                _fill.Color = c.WithAlpha(150);
                canvas.DrawCircle(head, Math.Max(1.6f, BodyRadius(sys, i) * 0.45f) * d, _fill);
            }
        }

        var primary = exp.Primary.System;
        var heads = new SKPoint[primary.Count];
        int f = camera.FollowBody;
        bool relative = f >= 0 && f < primary.Count && exp.Primary.Frames is not null;
        for (int i = 0; i < primary.Count; i++)
        {
            heads[i] = MapP(primary.Position(i));
            if (opt.TrailPoints <= 1 || !primary.HasTrails) continue;
            if (relative)
            {
                // Seen from the followed body: each path is drawn relative to where that body was at the same moment.
                if (i == f) continue;
                var frames = exp.Primary.Frames!;
                var (fx, fy) = primary.Position(f);
                int body = i;
                DrawPath(canvas, frames.Count, k =>
                {
                    var (x, y) = frames[k, body];
                    var (ox, oy) = frames[k, f];
                    return Map(fx + x - ox, fy + y - oy);
                }, opt.TrailPoints, Col(i), 2.0f * d, 230, heads[i], chunks: 24);
            }
            else
                DrawTrail(canvas, exp.Primary.Trails[i], opt.TrailPoints, Col(i), 2.0f * d, 230, heads[i], Map, chunks: 24);
        }

        DrawOrbitGuides(canvas, exp, Map, width, height, d);

        for (int i = 0; i < primary.Count; i++)
        {
            if (primary.Anchor(i) is not { } anchor) continue;
            _stroke.StrokeWidth = 2.5f * d;
            _stroke.Color = new SKColor(0xD8, 0xE2, 0xFF, 200);
            canvas.DrawLine(MapP(anchor), heads[i], _stroke);
        }

        for (int i = 0; i < primary.Count; i++)
        {
            if (primary.Orientation(i) is double angle)
                DrawOrientedBody(canvas, heads[i], angle, Col(i), camera.FollowBody == i, d);
            else
                DrawBody(canvas, heads[i], BodyRadius(primary, i) * d, Col(i), camera.FollowBody == i, d);
        }

        DrawOffscreenArrows(canvas, width, height, heads, d);

        if (opt.ShowChart && exp.Shadows.Count > 0)
            DrawChart(canvas, width, height, exp, d * opt.UiScale);
    }

    private void DrawStars(SKCanvas canvas, int width, int height, float d)
    {
        foreach (var (x, y, size, alpha) in _stars)
        {
            _fill.Color = new SKColor(0xD8, 0xE2, 0xFF, alpha);
            canvas.DrawCircle(x * width, y * height, size * d, _fill);
        }
    }

    /// <summary>Trail that fades from transparent (oldest) to <paramref name="maxAlpha"/> (newest), ending at the body.</summary>
    private void DrawTrail(SKCanvas canvas, Trail trail, int maxPoints, SKColor color, float strokeWidth, byte maxAlpha,
        SKPoint head, Func<double, double, SKPoint> map, int chunks) =>
        DrawPath(canvas, trail.Count, k => { var (x, y) = trail[k]; return map(x, y); }, maxPoints, color, strokeWidth, maxAlpha, head, chunks);

    /// <summary>A fading path through points 0 … total−1 (oldest first), ending at the body.</summary>
    private void DrawPath(SKCanvas canvas, int total, Func<int, SKPoint> at, int maxPoints, SKColor color, float strokeWidth,
        byte maxAlpha, SKPoint head, int chunks)
    {
        int count = Math.Min(total, maxPoints);
        if (count < 1) return;
        int first = total - count;
        int per = Math.Max(1, (int)Math.Ceiling(count / (double)chunks));
        _stroke.StrokeWidth = strokeWidth;
        int k = 0;
        int nChunks = (int)Math.Ceiling(count / (double)per);
        for (int from = first; from < total; from += per, k++)
        {
            int to = Math.Min(from + per, total - 1); // overlap by one point so chunks join
            bool last = from + per >= total;
            _pb.Reset();
            _pb.MoveTo(at(from));
            for (int i = from + 1; i <= to; i++) _pb.LineTo(at(i));
            if (last) _pb.LineTo(head);
            float f = (k + 1) / (float)nChunks;
            _stroke.Color = color.WithAlpha((byte)(maxAlpha * f * f));
            DrawBuilt(canvas, _stroke);
        }
    }

    /// <summary>
    /// Marks the closest and farthest points of the scenario's two-body orbits (e.g. perihelion and aphelion), joined
    /// through the focus, with their real distances. Shown only when the orbit is a sensible size on screen.
    /// </summary>
    private void DrawOrbitGuides(SKCanvas canvas, ChaosExperiment exp, Func<double, double, SKPoint> map, int width, int height, float d)
    {
        var sc = exp.Scenario;
        if (exp.Primary.System is not NBodySystem bodies) return; // orbits need bodies (not the Lorenz system)
        _font.Size = 11 * d;
        foreach (var g in sc.Orbits)
        {
            var o = Kepler.Osculating(bodies, g.Central, g.Orbiter);
            if (!o.IsBound) continue;
            var p = map(o.Periapsis.X, o.Periapsis.Y);
            var q = map(o.Apoapsis.X, o.Apoapsis.Y);
            float len = SKPoint.Distance(p, q);
            if (len < 90 * d || len > 3 * Math.Max(width, height)) continue;

            using (var dash = SKPathEffect.CreateDash([3 * d, 5 * d], 0))
            {
                _stroke.PathEffect = dash;
                _stroke.StrokeWidth = 1 * d;
                _stroke.Color = new SKColor(0x9A, 0xA6, 0xC8, 110);
                canvas.DrawLine(p, q, _stroke);
                _stroke.PathEffect = null;
            }
            _fill.Color = new SKColor(0xF2, 0xF5, 0xFF, 200);
            canvas.DrawCircle(p, 2.5f * d, _fill);
            canvas.DrawCircle(q, 2.5f * d, _fill);
            Label(p, q, $"{Loc.Phrase(g.NearName)} {Readout.Length(sc, o.PeriapsisDistance)}");
            Label(q, p, $"{Loc.Phrase(g.FarName)} {Readout.Length(sc, o.ApoapsisDistance)}");
        }

        void Label(SKPoint at, SKPoint other, string text)
        {
            // Just beyond the point, away from the other end, kept on screen.
            float dx = at.X - other.X, dy = at.Y - other.Y, l = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
            float x = at.X + dx / l * 10 * d, y = at.Y + dy / l * 10 * d + 4 * d;
            var align = dx >= 0 ? SKTextAlign.Left : SKTextAlign.Right;
            float w = SkiaText.Measure(text, _font);
            x = align == SKTextAlign.Left ? Math.Clamp(x, 4 * d, width - w - 4 * d) : Math.Clamp(x, w + 4 * d, width - 4 * d);
            y = Math.Clamp(y, 14 * d, height - 4 * d);
            _text.Color = new SKColor(0xC8, 0xD0, 0xE8, 210);
            SkiaText.Draw(canvas, text, x, y, align, _font, _text);
        }
    }

    /// <summary>Half the drawn length of an elongated body (Hyperion), in device-independent units: hugely enlarged.</summary>
    private const float OrientedLength = 20;

    /// <summary>Hyperion's 361.8 × 258.0 km outline (Thomas et al.), as an ellipse turned to its long-axis angle.</summary>
    private void DrawOrientedBody(SKCanvas canvas, SKPoint p, double angle, SKColor color, bool followed, float d)
    {
        float a = OrientedLength * d, b = a * (258.0f / 361.8f);
        using (var glow = SKShader.CreateRadialGradient(p, a * 2.6f,
                   [color.WithAlpha(90), color.WithAlpha(25), color.WithAlpha(0)], [0, 0.4f, 1], SKShaderTileMode.Clamp))
        {
            _glow.Shader = glow;
            canvas.DrawCircle(p, a * 2.6f, _glow);
            _glow.Shader = null;
        }
        canvas.Save();
        canvas.Translate(p.X, p.Y);
        canvas.RotateDegrees((float)(-angle * 180 / Math.PI)); // world angles turn anticlockwise; screen y points down
        var rect = new SKRect(-a, -b, a, b);
        using (var shade = SKShader.CreateRadialGradient(new SKPoint(-a * 0.3f, -b * 0.3f), a * 1.2f,
                   [SKColors.White.WithAlpha(230), color, color.WithAlpha(200)], [0, 0.45f, 1], SKShaderTileMode.Clamp))
        {
            _fill.Shader = shade;
            canvas.DrawOval(rect, _fill);
            _fill.Shader = null;
        }
        // A few craters, so the turning is easy to see.
        _fill.Color = new SKColor(0x40, 0x30, 0x20, 90);
        canvas.DrawCircle(a * 0.45f, -b * 0.15f, b * 0.28f, _fill);
        canvas.DrawCircle(-a * 0.35f, b * 0.3f, b * 0.22f, _fill);
        canvas.DrawCircle(-a * 0.05f, -b * 0.45f, b * 0.15f, _fill);
        canvas.Restore();
        if (followed)
        {
            _stroke.StrokeWidth = 1.5f * d;
            _stroke.Color = SKColors.White.WithAlpha(160);
            canvas.DrawCircle(p, a + 6 * d, _stroke);
        }
    }

    /// <summary>
    /// Fixed reference points: real-size discs (Earth, the Moon, Saturn), at least a few pixels across, and small
    /// labelled marks for points without size (the Lagrange points).
    /// </summary>
    /// <summary>Fixed reference curves, such as the wall a star in the galaxy can never cross.</summary>
    private void DrawOutlines(SKCanvas canvas, DynamicalSystem sys, Func<double, double, SKPoint> map, float d)
    {
        var outlines = sys.Outlines;
        if (outlines.Count == 0) return;
        foreach (var o in outlines)
        {
            if (o.Points.Count < 2) continue;
            using var path = new SKPath();
            var p0 = map(o.Points[0].X, o.Points[0].Y);
            path.MoveTo(p0);
            for (int i = 1; i < o.Points.Count; i++) { var p = map(o.Points[i].X, o.Points[i].Y); path.LineTo(p); }
            _stroke.Color = new SKColor((byte)(o.Color >> 16), (byte)(o.Color >> 8), (byte)o.Color, o.Dashed ? (byte)90 : (byte)120);
            _stroke.StrokeWidth = 1.2f * d;
            using var dash = o.Dashed ? SKPathEffect.CreateDash([5 * d, 5 * d], 0) : null;
            _stroke.PathEffect = dash;
            canvas.DrawPath(path, _stroke);
            _stroke.PathEffect = null;
        }
    }

    private void DrawLandmarks(SKCanvas canvas, DynamicalSystem sys, Func<double, double, SKPoint> map, float scale, int width, int height, float d)
    {
        var marks = sys.Landmarks;
        if (marks.Count == 0) return;
        _font.Size = 11 * d;
        foreach (var m in marks)
        {
            var p = map(m.X, m.Y);
            if (p.X < -50 * d || p.Y < -50 * d || p.X > width + 50 * d || p.Y > height + 50 * d) continue;
            var c = new SKColor((byte)(m.Color >> 16), (byte)(m.Color >> 8), (byte)m.Color);
            float r;
            if (m.Radius > 0)
            {
                r = Math.Max((float)(m.Radius * scale), 2.5f * d);
                DrawBody(canvas, p, r, c, false, d);
            }
            else
            {
                r = 2.5f * d;
                _stroke.StrokeWidth = 1.2f * d;
                _stroke.Color = c.WithAlpha(170);
                canvas.DrawLine(p.X - r, p.Y, p.X + r, p.Y, _stroke);
                canvas.DrawLine(p.X, p.Y - r, p.X, p.Y + r, _stroke);
            }
            if (!m.Labelled) continue;
            if (m.Radius > 0)
            {
                // Bodies: labelled above right.
                _text.Color = new SKColor(0xC8, 0xD0, 0xE8, 210);
                SkiaText.Draw(canvas, Loc.Phrase(m.Name), p.X + r + 4 * d, p.Y - r - 3 * d, SKTextAlign.Left, _font, _text);
            }
            else
            {
                // Points: labelled underneath, so they keep clear of the bodies' labels.
                _text.Color = new SKColor(0xC8, 0xD0, 0xE8, 150);
                SkiaText.Draw(canvas, Loc.Phrase(m.Name), p.X, p.Y + r + 12 * d, SKTextAlign.Center, _font, _text);
            }
        }
    }

    private void DrawBody(SKCanvas canvas, SKPoint p, float r, SKColor color, bool followed, float d)
    {
        using (var glow = SKShader.CreateRadialGradient(p, r * 4.5f,
                   [color.WithAlpha(120), color.WithAlpha(35), color.WithAlpha(0)], [0, 0.35f, 1], SKShaderTileMode.Clamp))
        {
            _glow.Shader = glow;
            canvas.DrawCircle(p, r * 4.5f, _glow);
            _glow.Shader = null;
        }
        using (var core = SKShader.CreateRadialGradient(new SKPoint(p.X - r * 0.25f, p.Y - r * 0.25f), r * 1.1f,
                   [SKColors.White, color, color.WithAlpha(230)], [0, 0.55f, 1], SKShaderTileMode.Clamp))
        {
            _fill.Shader = core;
            canvas.DrawCircle(p, r, _fill);
            _fill.Shader = null;
        }
        if (followed)
        {
            _stroke.StrokeWidth = 1.5f * d;
            _stroke.Color = SKColors.White.WithAlpha(160);
            canvas.DrawCircle(p, r + 6 * d, _stroke);
        }
    }

    /// <summary>Bodies outside the view get a small arrow at the edge pointing to them.</summary>
    private void DrawOffscreenArrows(SKCanvas canvas, int width, int height, SKPoint[] heads, float d)
    {
        float m = 16 * d;
        var rect = new SKRect(m, m, width - m, height - m);
        var c = new SKPoint(width / 2f, height / 2f);
        for (int i = 0; i < heads.Length; i++)
        {
            var p = heads[i];
            if (rect.Contains(p)) continue;
            float dx = p.X - c.X, dy = p.Y - c.Y;
            float t = Math.Min(
                dx == 0 ? float.MaxValue : (dx > 0 ? rect.Right - c.X : rect.Left - c.X) / dx,
                dy == 0 ? float.MaxValue : (dy > 0 ? rect.Bottom - c.Y : rect.Top - c.Y) / dy);
            var e = new SKPoint(c.X + dx * t, c.Y + dy * t);
            float len = MathF.Sqrt(dx * dx + dy * dy);
            float ux = dx / len, uy = dy / len;
            float s = 9 * d;
            _pb.Reset();
            _pb.MoveTo(e.X + ux * s, e.Y + uy * s);
            _pb.LineTo(e.X - ux * s - uy * s * 0.7f, e.Y - uy * s + ux * s * 0.7f);
            _pb.LineTo(e.X - ux * s + uy * s * 0.7f, e.Y - uy * s - ux * s * 0.7f);
            _pb.Close();
            _fill.Color = Col(i);
            DrawBuilt(canvas, _fill);
        }
    }

    /// <summary>log₁₀ of the shadows' separation against time, with the prediction threshold and e^{λt}.</summary>
    private void DrawChart(SKCanvas canvas, int width, int height, ChaosExperiment exp, float d)
    {
        float cw = Math.Clamp(width * 0.42f, 170 * d, 340 * d);
        float ch = cw * 0.48f;
        float m = 12 * d;
        var box = new SKRect(width - m - cw, height - m - ch, width - m, height - m);

        _fill.Color = new SKColor(0x0B, 0x12, 0x22, 215);
        canvas.DrawRoundRect(box, 10 * d, 10 * d, _fill);
        _stroke.StrokeWidth = 1 * d;
        _stroke.Color = new SKColor(0x2A, 0x36, 0x56);
        canvas.DrawRoundRect(box, 10 * d, 10 * d, _stroke);

        _font.Size = 10.5f * d;
        _text.Color = Muted;
        SkiaText.Draw(canvas, Loc.T("chart.title"), box.Left + 10 * d, box.Top + 15 * d, SKTextAlign.Left, _font, _text);

        var plot = new SKRect(box.Left + 34 * d, box.Top + 24 * d, box.Right - 10 * d, box.Bottom - 18 * d);
        double yMin = Math.Floor(Math.Log10(exp.Settings.Epsilon)) - 1;
        double yMax = Math.Ceiling(Math.Log10(exp.InitialExtent)) + 1;
        double tMax = NiceCeiling(Math.Max(exp.Time, 5) * 1.05);

        float X(double t) => plot.Left + (float)(t / tMax) * plot.Width;
        float Y(double v) => plot.Bottom - (float)((Math.Clamp(v, yMin, yMax) - yMin) / (yMax - yMin)) * plot.Height;

        // Decade grid with labels
        int stepDec = Math.Max(1, (int)Math.Ceiling((yMax - yMin) / 3.0)); // about three labels
        _font.Size = 9 * d;
        for (int e = (int)Math.Ceiling(yMin); e <= yMax; e++)
        {
            if ((e - (int)yMax) % stepDec != 0) continue;
            float y = Y(e);
            _stroke.Color = new SKColor(0x2A, 0x36, 0x56, 160);
            _stroke.StrokeWidth = 1;
            canvas.DrawLine(plot.Left, y, plot.Right, y, _stroke);
            canvas.DrawText(e == 0 ? "1" : $"1e{e}", plot.Left - 4 * d, y + 3 * d, SKTextAlign.Right, _font, _text);
        }
        canvas.DrawText("0", plot.Left, box.Bottom - 6 * d, SKTextAlign.Left, _font, _text);
        SkiaText.Draw(canvas, _scenario?.Units is null ? $"t = {tMax.ToString("0.#", Loc.Culture)}" : $"t = {Readout.Time(_scenario, tMax)}", plot.Right, box.Bottom - 6 * d, SKTextAlign.Right, _font, _text);

        // Prediction threshold
        float yt = Y(Math.Log10(exp.Threshold));
        using (var dash = SKPathEffect.CreateDash([5 * d, 4 * d], 0))
        {
            _stroke.PathEffect = dash;
            _stroke.Color = Danger.WithAlpha(190);
            _stroke.StrokeWidth = 1.2f * d;
            canvas.DrawLine(plot.Left, yt, plot.Right, yt, _stroke);

            // Exponential growth predicted by the Lyapunov exponent: log10 d = log10 ε + λ t / ln 10
            double lambda = exp.Lyapunov.Exponent;
            if (lambda > 1e-3)
            {
                double y0 = Math.Log10(exp.Settings.Epsilon);
                double tHit = Math.Min(tMax, (yMax - y0) * Math.Log(10) / lambda);
                _stroke.Color = SKColors.White.WithAlpha(70);
                canvas.DrawLine(X(0), Y(y0), X(tHit), Y(y0 + lambda * tHit / Math.Log(10)), _stroke);
            }
            _stroke.PathEffect = null;
        }
        _text.Color = Danger.WithAlpha(220);
        SkiaText.Draw(canvas, Loc.T("chart.lost"), plot.Right, yt - 4 * d, SKTextAlign.Right, _font, _text);
        _text.Color = Muted;

        if (exp.DivergenceTime is double td)
        {
            _stroke.Color = Danger.WithAlpha(120);
            _stroke.StrokeWidth = 1 * d;
            canvas.DrawLine(X(td), plot.Top, X(td), plot.Bottom, _stroke);
        }

        // The measured curve
        var h = exp.History;
        if (h.Count > 1)
        {
            _pb.Reset();
            _pb.MoveTo(X(h[0].T), Y(h[0].Log10Sep));
            int stride = Math.Max(1, h.Count / (int)Math.Max(plot.Width / d, 50));
            for (int i = stride; i < h.Count; i += stride) _pb.LineTo(X(h[i].T), Y(h[i].Log10Sep));
            _pb.LineTo(X(h[^1].T), Y(h[^1].Log10Sep));
            _stroke.Color = ChartLine;
            _stroke.StrokeWidth = 1.8f * d;
            canvas.Save();
            canvas.ClipRect(plot);
            DrawBuilt(canvas, _stroke);
            canvas.Restore();
            _fill.Color = ChartLine;
            canvas.DrawCircle(X(h[^1].T), Y(h[^1].Log10Sep), 2.6f * d, _fill);
        }
    }

    /// <summary>Draws the path built so far and empties the builder.</summary>
    private void DrawBuilt(SKCanvas canvas, SKPaint paint)
    {
        using var path = _pb.Detach();
        canvas.DrawPath(path, paint);
    }

    private static double NiceCeiling(double v)
    {
        double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1, 2, 2.5, 5, 10 })
            if (m * p >= v) return m * p;
        return 10 * p;
    }

    public void Dispose()
    {
        _stroke.Dispose();
        _fill.Dispose();
        _glow.Dispose();
        _text.Dispose();
        _font.Dispose();
        _pb.Dispose();
    }
}
