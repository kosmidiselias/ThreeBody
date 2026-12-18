using SkiaSharp;
using ThreeBody.Core;

namespace ThreeBody.Rendering;

/// <summary>
/// Draws text with fallback fonts: Skia does not fall back by itself, so Chinese (or any character the font lacks)
/// would show as boxes. Characters the font has are drawn with it; the rest with a system font that has them.
/// </summary>
public static class SkiaText
{
    private static readonly Dictionary<(string? Family, int Weight, int CodePoint, string Lang), SKTypeface?> Fallbacks = [];

    /// <summary>The typeface for labels, where the platform has no usable default (a web browser has no fonts for Skia).</summary>
    public static SKTypeface? Typeface { get; set; }

    /// <summary>Fonts tried before the system's, e.g. a Chinese font shipped with the web app.</summary>
    public static List<SKTypeface> ExtraFallbacks { get; } = [];

    public static void Draw(SKCanvas canvas, string text, float x, float y, SKTextAlign align, SKFont font, SKPaint paint)
    {
        if (font.ContainsGlyphs(text))
        {
            canvas.DrawText(text, x, y, align, font, paint);
            return;
        }
        var runs = Runs(text, font);
        try
        {
            float width = runs.Sum(r => r.Font.MeasureText(r.Text));
            float cx = align switch { SKTextAlign.Center => x - width / 2, SKTextAlign.Right => x - width, _ => x };
            foreach (var (part, f) in runs)
            {
                canvas.DrawText(part, cx, y, SKTextAlign.Left, f, paint);
                cx += f.MeasureText(part);
            }
        }
        finally { Dispose(runs, font); }
    }

    public static float Measure(string text, SKFont font)
    {
        if (font.ContainsGlyphs(text)) return font.MeasureText(text);
        var runs = Runs(text, font);
        try { return runs.Sum(r => r.Font.MeasureText(r.Text)); }
        finally { Dispose(runs, font); }
    }

    private static void Dispose(List<(string Text, SKFont Font)> runs, SKFont font)
    {
        foreach (var f in runs.Select(r => r.Font).Distinct())
            if (!ReferenceEquals(f, font)) f.Dispose();
    }

    /// <summary>Splits the text into pieces that one typeface can draw.</summary>
    private static List<(string Text, SKFont Font)> Runs(string text, SKFont font)
    {
        var runs = new List<(string, SKFont)>();
        var fonts = new Dictionary<SKTypeface, SKFont>();
        var sb = new System.Text.StringBuilder();
        SKFont? current = null;
        foreach (var rune in text.EnumerateRunes())
        {
            SKFont f = font;
            if (!font.ContainsGlyph(rune.Value) && Fallback(font, rune.Value) is { } tf)
            {
                if (!fonts.TryGetValue(tf, out var ff))
                    fonts[tf] = ff = new SKFont(tf, font.Size) { Subpixel = font.Subpixel, Edging = font.Edging };
                f = ff;
            }
            // Spaces and punctuation stay with the run they are in.
            if (current is not null && f != current && (System.Text.Rune.IsWhiteSpace(rune) || ReferenceEquals(f, font) && current.ContainsGlyph(rune.Value)))
                f = current;
            if (current is not null && f != current)
            {
                runs.Add((sb.ToString(), current));
                sb.Clear();
            }
            current = f;
            sb.Append(rune.ToString());
        }
        if (current is not null && sb.Length > 0) runs.Add((sb.ToString(), current));
        return runs;
    }

    private static SKTypeface? Fallback(SKFont font, int codePoint)
    {
        foreach (var extra in ExtraFallbacks)
            if (extra.ContainsGlyph(codePoint)) return extra;
        var tf = font.Typeface ?? SKTypeface.Default;
        string lang = Loc.Code == "zh" ? "zh-Hans" : Loc.Code;
        var key = (tf.FamilyName, tf.FontWeight, codePoint, lang);
        lock (Fallbacks)
        {
            if (!Fallbacks.TryGetValue(key, out var found))
                Fallbacks[key] = found = SKFontManager.Default.MatchCharacter(tf.FamilyName, tf.FontStyle, [lang], codePoint);
            return found;
        }
    }
}
