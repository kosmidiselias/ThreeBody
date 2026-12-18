using ThreeBody.Core;

namespace ThreeBody.Services;

/// <summary>User choices, kept between launches.</summary>
public sealed class AppSettings
{
    public string ScenarioId { get; set; } = "figure8";
    public int Seed { get; set; } = 1;
    public int Shadows { get; set; } = 8;
    public int EpsilonExponent { get; set; } = -8;
    public double Speed { get; set; } = 1;
    public int TrailPoints { get; set; } = 2500;
    public IntegratorKind Integrator { get; set; } = IntegratorKind.DormandPrince;
    public bool ShowChart { get; set; } = true;
    public bool ShowShadowTrails { get; set; } = true;
    public bool ShowInfo { get; set; } = true;
    public bool Music { get; set; } = true;
    /// <summary>The language chosen in Settings ("fr", "el", …), or null to follow the device.</summary>
    public string? Language { get; set; }

    /// <summary>The device's languages, most preferred first (on Apple devices this includes a language set for this app alone).</summary>
    public static IReadOnlyList<string> DeviceLanguages()
    {
#if IOS || MACCATALYST
        return Foundation.NSLocale.PreferredLanguages;
#elif ANDROID
        var list = Android.OS.LocaleList.Default;
        return Enumerable.Range(0, list.Size()).Select(i => list.Get(i)!.ToLanguageTag()).ToList();
#else
        return [System.Globalization.CultureInfo.CurrentUICulture.Name];
#endif
    }

    public static AppSettings Load()
    {
        var p = Preferences.Default;
        var d = new AppSettings();
        return new AppSettings
        {
            ScenarioId = p.Get(nameof(ScenarioId), d.ScenarioId),
            Seed = p.Get(nameof(Seed), d.Seed),
            Shadows = Math.Clamp(p.Get(nameof(Shadows), d.Shadows), 0, 24),
            EpsilonExponent = Math.Clamp(p.Get(nameof(EpsilonExponent), d.EpsilonExponent), -14, -2),
            Speed = Math.Clamp(p.Get(nameof(Speed), d.Speed), 0.1, 20),
            TrailPoints = Math.Clamp(p.Get(nameof(TrailPoints), d.TrailPoints), 0, 6000),
            Integrator = Enum.TryParse<IntegratorKind>(p.Get(nameof(Integrator), d.Integrator.ToString()), out var k) ? k : d.Integrator,
            ShowChart = p.Get(nameof(ShowChart), d.ShowChart),
            ShowShadowTrails = p.Get(nameof(ShowShadowTrails), d.ShowShadowTrails),
            ShowInfo = p.Get(nameof(ShowInfo), d.ShowInfo),
            Music = p.Get(nameof(Music), d.Music),
            Language = p.Get(nameof(Language), "") is { Length: > 0 } lang ? lang : null,
        };
    }

    public void Save()
    {
        var p = Preferences.Default;
        p.Set(nameof(ScenarioId), ScenarioId);
        p.Set(nameof(Seed), Seed);
        p.Set(nameof(Shadows), Shadows);
        p.Set(nameof(EpsilonExponent), EpsilonExponent);
        p.Set(nameof(Speed), Speed);
        p.Set(nameof(TrailPoints), TrailPoints);
        p.Set(nameof(Integrator), Integrator.ToString());
        p.Set(nameof(ShowChart), ShowChart);
        p.Set(nameof(ShowShadowTrails), ShowShadowTrails);
        p.Set(nameof(ShowInfo), ShowInfo);
        p.Set(nameof(Music), Music);
        p.Set(nameof(Language), Language ?? "");
    }
}
