using System.Text.Json;
using Microsoft.JSInterop;
using ThreeBody.Core;

namespace ThreeBody.Web;

/// <summary>The user's choices, kept in the browser's local storage (the same ones as the apps).</summary>
public sealed class WebSettings
{
    private const string Key = "chaos.settings";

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
    /// <summary>The language chosen in Settings, or null to follow the browser.</summary>
    public string? Language { get; set; }

    public static async Task<WebSettings> LoadAsync(IJSRuntime js)
    {
        WebSettings s;
        try { s = JsonSerializer.Deserialize<WebSettings>(await js.InvokeAsync<string?>("chaos.load", Key) ?? "{}") ?? new(); }
        catch (JsonException) { s = new(); }
        s.Shadows = Math.Clamp(s.Shadows, 0, 24);
        s.EpsilonExponent = Math.Clamp(s.EpsilonExponent, -14, -2);
        s.Speed = Math.Clamp(s.Speed, 0.1, 20);
        s.TrailPoints = Math.Clamp(s.TrailPoints, 0, 6000);
        return s;
    }

    public ValueTask SaveAsync(IJSRuntime js) => js.InvokeVoidAsync("chaos.save", Key, JsonSerializer.Serialize(this));
}
