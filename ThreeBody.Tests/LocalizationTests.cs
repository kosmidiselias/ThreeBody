using System.Text.RegularExpressions;
using ThreeBody.Core;
using Xunit;

namespace ThreeBody.Tests;

[CollectionDefinition("Language", DisableParallelization = true)]
public class LanguageCollection;

/// <summary>Changes the app-wide language, so it runs on its own.</summary>
[Collection("Language")]
public class LocalizationTests
{
    public static TheoryData<string> Translations => new(Loc.Languages.Select(l => l.Code).Where(c => c != "en"));

    private static IEnumerable<string> Placeholders(string s) =>
        Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).Distinct().OrderBy(p => p);

    [Theory, MemberData(nameof(Translations))]
    public void Every_language_has_every_text_with_the_same_placeholders(string code)
    {
        var en = Loc.Table("en");
        var t = Loc.Table(code);
        Assert.Empty(en.Keys.Except(t.Keys));
        Assert.Empty(t.Keys.Except(en.Keys));
        foreach (var (key, english) in en)
        {
            Assert.Equal(Placeholders(english), Placeholders(t[key]));
            // Only the empty note (English has none) and a few names and symbols may match English.
            if (english.Length > 0 && !key.StartsWith("~") && key is not ("common.ok" or "name.yinyang" or "settings.integrator" or "about.integrator.title"))
                Assert.True(code == "zh" || english != t[key] || english.Length < 12, $"{code}: {key} is not translated");
        }
    }

    [Fact]
    public void Every_system_has_a_name_and_description_in_every_language()
    {
        foreach (var (code, _) in Loc.Languages)
        {
            Loc.Set(code);
            foreach (var s in Scenarios.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(Loc.Name(s)));
                Assert.False(string.IsNullOrWhiteSpace(Loc.Description(s)));
                Assert.DoesNotContain("name.", Loc.Name(s));
                Assert.DoesNotContain("desc.", Loc.Description(s));
            }
        }
        Loc.Set("en");
        // The English tables match the scenario list itself.
        foreach (var s in Scenarios.All)
        {
            Assert.Equal(s.Name, Loc.Name(s));
            Assert.Equal(s.Description, Loc.Description(s));
        }
        Loc.Set(null);
    }

    [Fact]
    public void Labels_from_the_physics_code_are_translated()
    {
        var phrases = new List<string>();
        foreach (var s in Scenarios.All)
        {
            var sys = s.Create(1);
            phrases.AddRange(sys.Landmarks.Where(l => l.Labelled && !Regex.IsMatch(l.Name, @"^[LP][\d+−]")).Select(l => l.Name));
            phrases.Add(sys.EnergyName);
            phrases.Add(sys.NoEnergyNote);
            foreach (var g in s.Orbits) { phrases.Add(g.NearName); phrases.Add(g.FarName); }
        }
        phrases.AddRange(["The craft hit the Moon", "The craft hit Earth"]);
        foreach (var (code, _) in Loc.Languages)
            foreach (var p in phrases.Distinct())
                Assert.True(Loc.Table(code).ContainsKey("~" + p), $"{code}: no translation of \"{p}\"");
    }

    [Theory]
    [InlineData(new[] { "it-IT", "el-GR", "en-US" }, "el")]
    [InlineData(new[] { "zh-Hans-CN" }, "zh")]
    [InlineData(new[] { "de_AT" }, "de")]
    [InlineData(new[] { "ja-JP" }, "en")]
    public void Follows_the_first_supported_device_language(string[] preferred, string expected) =>
        Assert.Equal(expected, Loc.Detect(preferred));

    [Fact]
    public void Every_text_the_code_asks_for_exists()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/") && !f.Contains("Localization/Strings."));
        var en = Loc.Table("en");
        int found = 0;
        foreach (var f in files)
            foreach (Match m in Regex.Matches(File.ReadAllText(f), @"Loc\.[TF]\(""([^""]+)"""))
            {
                found++;
                Assert.True(en.ContainsKey(m.Groups[1].Value), $"{Path.GetFileName(f)} asks for missing text \"{m.Groups[1].Value}\"");
            }
        Assert.True(found > 50, $"only {found} texts found");
    }

    [Fact]
    public void WebChineseFontCoversTheChineseTexts()
    {
        // The web app ships only the characters the Chinese texts use (a subset of Noto Sans CJK SC):
        // a new text with a new character has to be added to that subset (see README, Web).
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        using var font = SkiaSharp.SKTypeface.FromFile(Path.Combine(root, "ThreeBody.Web/wwwroot/fonts/NotoSansSC-Subset.otf"));
        Assert.NotNull(font);
        var missing = Loc.Table("zh").Values
            .SelectMany(text => text.EnumerateRunes())
            .Where(r => r.Value >= 0x2E80) // CJK and its punctuation; Latin comes from Open Sans
            .Distinct()
            .Where(r => !font.ContainsGlyph(r.Value))
            .Select(r => r.ToString());
        Assert.Equal("", string.Concat(missing));
    }
}
