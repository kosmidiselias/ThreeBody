using SkiaSharp;
using ThreeBody.Core;

namespace ThreeBody.Rendering;

/// <summary>
/// The opening splash: three stars move round the figure-eight orbit, then "kosmilab" is written
/// underneath with a swash. Shared by the MAUI app and the Apple TV app; all vector, so it is sharp at any size.
/// The orbit is the real figure-eight solution, integrated once with the app's integrator, and the stars move along
/// it in true (scaled) time. Only the camera zoom and the fades are animation.
/// </summary>
public sealed class IntroRenderer : IDisposable
{
    /// <summary>Length of the whole intro in seconds. The last part fades to the app's background colour.</summary>
    public const float Duration = 3.8f;

    private const float FadeIn = 0.25f, FadeOut = 0.45f;
    private const float RaceTime = 2.0f;   // the camera zooms in and the orbit fades in over this long
    private const float PeriodsPerSecond = 0.30f;
    private const float SignAt = 1.25f, SignTime = 1.05f, SwashAt = SignAt + 0.85f, SwashTime = 0.45f;
    private const int Samples = 720;

    private static readonly SKColor Bg = new(0x05, 0x07, 0x0D);
    private static readonly SKColor Ink = new(0xF2, 0xF5, 0xFF);
    private static readonly SKColor Cyan = new(0x4D, 0xD9, 0xFF);

    /// <summary>Body 0's path over one period; body k runs k/3 of a period behind.</summary>
    private static readonly (float X, float Y)[] Orbit = ComputeOrbit();

    /// <summary>Body 0 of the figure-eight over one period, sampled evenly in time (for icons and art).</summary>
    public static IReadOnlyList<(float X, float Y)> FigureEightOrbit => Orbit;

    private readonly SKPath _signature = LoadSignature();
    /// <summary>The swash under the signature, 1 unit wide.</summary>
    private readonly SKPath _swash = SKPath.ParseSvgPathData("M0 0.012 C0.22 -0.040 0.50 0.052 0.76 0.016 C0.88 0 0.95 -0.028 1 -0.048 C0.96 -0.012 0.89 0.022 0.77 0.038 C0.50 0.078 0.22 -0.018 0 0.012 Z");
    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    private readonly SKPaint _glow = new() { IsAntialias = true, Style = SKPaintStyle.Fill, BlendMode = SKBlendMode.Plus };
    private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    private readonly (float X, float Y, float Size, byte Alpha)[] _stars;

    public IntroRenderer()
    {
        var rng = new Random(7);
        _stars = new (float, float, float, byte)[220];
        for (int i = 0; i < _stars.Length; i++)
            _stars[i] = ((float)rng.NextDouble(), (float)rng.NextDouble(), 0.4f + 1.1f * (float)Math.Pow(rng.NextDouble(), 3), (byte)(30 + rng.Next(130)));
    }

    /// <summary>Draws the intro at <paramref name="t"/> seconds.</summary>
    public void Draw(SKCanvas canvas, SKSizeI size, float t)
    {
        float w = size.Width, h = size.Height;
        if (w <= 0 || h <= 0) return;
        canvas.Clear(Bg);

        // One layout unit fits a tall phone as well as a wide TV.
        float unit = MathF.Min(w * 0.90f, h * 0.88f);
        float px = unit / 900f; // "pixels" of a 900-unit design
        float cx = w / 2, cy = h * 0.5f - unit * 0.10f;

        float settle = EaseOut(t / RaceTime);
        float scale = unit * 0.42f * (0.72f + 0.28f * settle);
        // Real motion: the orbit samples are evenly spaced in time, so a steady phase rate is the true dynamics
        // (one period of 6.33 time units every 3.3 s); the stars speed up and slow down only as gravity makes them.
        float phase = 0.08f + t * PeriodsPerSecond;

        // Background stars twinkle in.
        float sky = Math.Clamp(t / 1.2f, 0, 1);
        foreach (var (x, y, s, a) in _stars)
        {
            _fill.Color = new SKColor(0xD8, 0xE2, 0xFF, (byte)(a * sky));
            canvas.DrawCircle(x * w, y * h, s * px * 1.6f, _fill);
        }

        SKPoint Map((float X, float Y) p) => new(cx + p.X * scale, cy - p.Y * scale);

        // The whole orbit appears faintly as the stars settle onto it.
        float ghost = 0.30f * settle;
        if (ghost > 0.01f)
        {
            using var b = new SKPathBuilder();
            b.MoveTo(Map(Orbit[0]));
            for (int i = 1; i < Samples; i++) b.LineTo(Map(Orbit[i]));
            b.Close();
            using var path = b.Detach();
            _stroke.StrokeWidth = 2.2f * px;
            _stroke.Color = new SKColor(0x8F, 0xA3, 0xD6, (byte)(255 * ghost));
            canvas.DrawPath(path, _stroke);
        }

        // Trails: the last 30 % of a period behind each star, brightest near it.
        const float trail = 0.30f;
        for (int k = 0; k < 3; k++)
        {
            float head = phase - k / 3f;
            var color = SceneRenderer.ColorOf(k);
            const int segments = 28;
            _stroke.StrokeWidth = 3.2f * px;
            for (int s = 0; s < segments; s++)
            {
                float a0 = head - trail * (1 - s / (float)segments), a1 = head - trail * (1 - (s + 1) / (float)segments);
                using var b = new SKPathBuilder();
                b.MoveTo(Map(At(a0)));
                for (int j = 1; j <= 4; j++) b.LineTo(Map(At(a0 + (a1 - a0) * j / 4)));
                using var path = b.Detach();
                float f = (s + 1) / (float)segments;
                _stroke.Color = color.WithAlpha((byte)(230 * f * f));
                canvas.DrawPath(path, _stroke);
            }
        }

        for (int k = 0; k < 3; k++)
            DrawStar(canvas, Map(At(phase - k / 3f)), 16 * px, SceneRenderer.ColorOf(k));

        DrawSignature(canvas, cx, cy + unit * 0.40f, unit * 0.56f, t);

        // From and to the plain background of the launch image and the app.
        float cover = MathF.Max(1 - t / FadeIn, (t - (Duration - FadeOut)) / FadeOut);
        if (cover > 0)
        {
            _fill.Color = Bg.WithAlpha(Alpha(cover));
            canvas.DrawRect(0, 0, w, h, _fill);
        }
    }

    private static (float X, float Y) At(float phase)
    {
        float p = phase - MathF.Floor(phase);
        float idx = p * Samples;
        int i = (int)idx % Samples, j = (i + 1) % Samples;
        float f = idx - MathF.Floor(idx);
        return (Orbit[i].X + (Orbit[j].X - Orbit[i].X) * f, Orbit[i].Y + (Orbit[j].Y - Orbit[i].Y) * f);
    }

    private void DrawStar(SKCanvas canvas, SKPoint p, float r, SKColor color)
    {
        using (var glow = SKShader.CreateRadialGradient(p, r * 4.5f,
                   [color.WithAlpha(130), color.WithAlpha(40), color.WithAlpha(0)], [0, 0.35f, 1], SKShaderTileMode.Clamp))
        {
            _glow.Shader = glow;
            canvas.DrawCircle(p, r * 4.5f, _glow);
            _glow.Shader = null;
        }
        using var core = SKShader.CreateRadialGradient(new SKPoint(p.X - r * 0.25f, p.Y - r * 0.25f), r * 1.1f,
            [SKColors.White, color, color.WithAlpha(230)], [0, 0.55f, 1], SKShaderTileMode.Clamp);
        _fill.Shader = core;
        canvas.DrawCircle(p, r, _fill);
        _fill.Shader = null;
    }

    /// <summary>Writes the signature from left to right, then draws the swash under it.</summary>
    private void DrawSignature(SKCanvas canvas, float cx, float y, float width, float t)
    {
        float written = EaseInOut((t - SignAt) / SignTime);
        if (written <= 0) return;
        var b = _signature.Bounds;
        float k = width / b.Width;

        canvas.Save();
        canvas.Translate(cx - width / 2, y);
        canvas.Scale(k);
        canvas.Translate(-b.Left, 0);
        // The edge of the ink leans like the letters do (Snell Roundhand slants about 30 degrees).
        float lean = b.Height * 0.6f, edge = b.Left + (b.Width + lean) * written;
        using (var builder = new SKPathBuilder())
        {
            builder.MoveTo(b.Left - lean, b.Top - 5);
            builder.LineTo(edge, b.Top - 5);
            builder.LineTo(edge - lean, b.Bottom + 5);
            builder.LineTo(b.Left - lean, b.Bottom + 5);
            builder.Close();
            using var ink = builder.Detach();
            canvas.ClipPath(ink, antialias: true);
        }
        _fill.Color = Ink;
        canvas.DrawPath(_signature, _fill);
        canvas.Restore();

        float swash = EaseInOut((t - SwashAt) / SwashTime);
        if (swash <= 0) return;
        float sw = width * 0.86f;
        canvas.Save();
        canvas.Translate(cx - sw / 2, y + width * 0.105f);
        canvas.Scale(sw);
        canvas.ClipRect(new SKRect(0, -0.1f, swash, 0.15f));
        _fill.Color = Cyan;
        canvas.DrawPath(_swash, _fill);
        canvas.Restore();
    }

    private static (float X, float Y)[] ComputeOrbit()
    {
        var scenario = Scenarios.Get("figure8");
        double period = scenario.Period!.Value;
        var sys = scenario.CreateBodies();
        var integrator = new DormandPrince45(1e-10, 1e-12);
        var orbit = new (float, float)[Samples];
        for (int i = 0; i < Samples; i++)
        {
            integrator.AdvanceTo(sys, period * i / Samples, int.MaxValue);
            var (x, y) = sys.Position(0);
            orbit[i] = ((float)x, (float)y);
        }
        return orbit;
    }

    private static SKPath LoadSignature()
    {
        using var stream = typeof(IntroRenderer).Assembly.GetManifestResourceStream("signature.svg")!;
        var svg = new StreamReader(stream).ReadToEnd();
        int start = svg.IndexOf(" d=\"", StringComparison.Ordinal) + 4;
        return SKPath.ParseSvgPathData(svg[start..svg.IndexOf('"', start)]);
    }

    /// <summary>Bounds of the signature outline, in its own units (for the static splash image).</summary>
    public static SKRect SignatureBounds()
    {
        using var p = LoadSignature();
        return p.Bounds;
    }

    private static byte Alpha(float a) => (byte)(Math.Clamp(a, 0f, 1f) * 255);
    private static float EaseOut(float p) { p = 1 - Math.Clamp(p, 0, 1); return 1 - p * p * p; }
    private static float EaseInOut(float p) { p = Math.Clamp(p, 0, 1); return p * p * (3 - 2 * p); }

    public void Dispose()
    {
        _signature.Dispose();
        _swash.Dispose();
        _fill.Dispose();
        _glow.Dispose();
        _stroke.Dispose();
    }
}
