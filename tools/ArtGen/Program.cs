using System.Text.Json;
using SkiaSharp;
using ThreeBody.Rendering;

// Apple TV brand assets: a two-layer parallax icon (space behind, orbit and stars in front) in two sizes,
// and the Top Shelf images (the end of the intro: orbit, stars and the kosmilab signature).
var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
var brand = Path.Combine(root, "ThreeBody.TvOS/Assets.xcassets/App Icon & Top Shelf Image.brandassets");
var orbit = IntroRenderer.FigureEightOrbit;
SKColor[] colors = [SceneRenderer.ColorOf(0), SceneRenderer.ColorOf(1), SceneRenderer.ColorOf(2)];

void Save(SKSurface surface, string path)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using var img = surface.Snapshot();
    using var data = img.Encode(SKEncodedImageFormat.Png, 100);
    File.WriteAllBytes(path, data.ToArray());
}

void Back(SKCanvas c, int w, int h)
{
    using var p = new SKPaint { IsAntialias = true };
    using (var sh = SKShader.CreateRadialGradient(new(w * 0.5f, h * 0.42f), MathF.Max(w, h) * 0.75f,
               [SKColor.Parse("#16203A"), SKColor.Parse("#05070D")], SKShaderTileMode.Clamp))
    { p.Shader = sh; c.DrawRect(0, 0, w, h, p); p.Shader = null; }
    var rng = new Random(3);
    for (int i = 0; i < w * h / 2500; i++)
    {
        p.Color = new SKColor(0xD8, 0xE2, 0xFF, (byte)(40 + rng.Next(140)));
        c.DrawCircle((float)rng.NextDouble() * w, (float)rng.NextDouble() * h, (0.5f + 1.4f * MathF.Pow((float)rng.NextDouble(), 3)) * h / 480f, p);
    }
}

void Front(SKCanvas c, int w, int h, float zoom)
{
    float scale = MathF.Min(w * 0.40f, h * 0.95f) * zoom, cx = w / 2f, cy = h / 2f;
    SKPoint Map((float X, float Y) q) => new(cx + q.X * scale, cy - q.Y * scale);
    using var stroke = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeWidth = h / 110f };
    using (var b = new SKPathBuilder())
    {
        b.MoveTo(Map(orbit[0]));
        foreach (var q in orbit.Skip(1)) b.LineTo(Map(q));
        b.Close();
        using var path = b.Detach();
        stroke.Color = SKColor.Parse("#8FA3D6").WithAlpha(120);
        c.DrawPath(path, stroke);
    }
    int n = orbit.Count;
    for (int k = 0; k < 3; k++)
    {
        int head = (int)((0.98 - k / 3.0 + 1) % 1 * n);
        for (int s = 0; s < 40; s++) // trail
        {
            int i0 = (head - (int)(0.3 * n) + s * (int)(0.3 * n) / 40 + n) % n, i1 = (i0 + (int)(0.3 * n) / 40) % n;
            stroke.Color = colors[k].WithAlpha((byte)(240 * MathF.Pow((s + 1) / 40f, 2)));
            c.DrawLine(Map(orbit[i0]), Map(orbit[i1]), stroke);
        }
        var p = Map(orbit[head]);
        float r = h / 22f;
        using var glow = new SKPaint { IsAntialias = true };
        using (var sh = SKShader.CreateRadialGradient(p, r * 4, [colors[k].WithAlpha(150), colors[k].WithAlpha(40), colors[k].WithAlpha(0)], [0, 0.35f, 1], SKShaderTileMode.Clamp))
        { glow.Shader = sh; c.DrawCircle(p, r * 4, glow); }
        using (var sh = SKShader.CreateRadialGradient(new(p.X - r * 0.25f, p.Y - r * 0.25f), r * 1.1f, [SKColors.White, colors[k], colors[k].WithAlpha(230)], [0, 0.55f, 1], SKShaderTileMode.Clamp))
        { glow.Shader = sh; c.DrawCircle(p, r, glow); }
    }
}

void Icon(string stack, int w, int h, string scale)
{
    using (var s = SKSurface.Create(new SKImageInfo(w, h))) { Back(s.Canvas, w, h); Save(s, Path.Combine(brand, stack, "Back.imagestacklayer/Content.imageset", $"back@{scale}.png")); }
    using (var s = SKSurface.Create(new SKImageInfo(w, h))) { s.Canvas.Clear(SKColors.Transparent); Front(s.Canvas, w, h, 0.95f); Save(s, Path.Combine(brand, stack, "Front.imagestacklayer/Content.imageset", $"front@{scale}.png")); }
}

void TopShelf(string set, string name, int w, int h)
{
    using var s = SKSurface.Create(new SKImageInfo(w, h));
    using var intro = new IntroRenderer();
    intro.Draw(s.Canvas, new SKSizeI(w, h), 3.2f); // fully written, before the fade-out
    Save(s, Path.Combine(brand, set, name));
}

Icon("App Icon - Large.imagestack", 1280, 768, "1x");
Icon("App Icon - Small.imagestack", 400, 240, "1x");
Icon("App Icon - Small.imagestack", 800, 480, "2x");
TopShelf("Top Shelf Image.imageset", "topshelf@1x.png", 1920, 720);
TopShelf("Top Shelf Image.imageset", "topshelf@2x.png", 3840, 1440);
TopShelf("Top Shelf Image Wide.imageset", "topshelf_wide@1x.png", 2320, 720);
TopShelf("Top Shelf Image Wide.imageset", "topshelf_wide@2x.png", 4640, 1440);
Console.WriteLine($"wrote {brand}");
