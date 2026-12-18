using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using SkiaSharp;
using SkiaSharp.Views.Blazor;
using ThreeBody.Core;
using ThreeBody.Rendering;

namespace ThreeBody.Web.Pages;

/// <summary>Chaos in the browser: the simulation, its readings, the control bar and Settings, as in the apps.</summary>
public partial class Home : IDisposable
{
    private enum Sheet { None, About, Math, Systems }

    [Inject] private IJSRuntime JS { get; set; } = null!;
    [Inject] private HttpClient Http { get; set; } = null!;
    [Inject] private NavigationManager Nav { get; set; } = null!;

    // With ?stats in the address, the console gets the average cost of a frame every 3 seconds.
    private bool _stats;
    private double _statMs, _statAdvanceMs;
    private int _statFrames;
    private TimeSpan _statSince;

    private readonly SceneRenderer _renderer = new();
    private readonly IntroRenderer _intro = new();
    private readonly Camera _camera = new();
    private readonly RenderOptions _render = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private WebSettings? _settings;
    private ChaosExperiment _exp = null!;
    private DotNetObjectReference<Home>? _self;
    private Sheet _sheet;
    private bool _running = true, _showSettings, _introDone, _musicStarted, _webGL;
    private float _pixelRatio = 1;
    private int _width, _height;
    private TimeSpan _lastFrame, _lastHud, _introStart = TimeSpan.MinValue;

    private Scenario Scenario => Scenarios.Get(_settings!.ScenarioId);

    protected override async Task OnInitializedAsync()
    {
        // Skia has no fonts in a browser: give it the app's own, plus a Chinese font cut down to the app's characters.
        SkiaText.Typeface ??= await LoadFont("fonts/OpenSans-Regular.ttf");
        if (SkiaText.ExtraFallbacks.Count == 0 && await LoadFont("fonts/NotoSansSC-Subset.otf") is { } zh)
            SkiaText.ExtraFallbacks.Add(zh);

        _stats = Nav.Uri.Contains("stats", StringComparison.OrdinalIgnoreCase);
        _pixelRatio = (float)await JS.InvokeAsync<double>("chaos.pixelRatio");
        _webGL = !Nav.Uri.Contains("cpu", StringComparison.OrdinalIgnoreCase) && await JS.InvokeAsync<bool>("chaos.webgl");
        var settings = await WebSettings.LoadAsync(JS);
        Loc.Set(settings.Language, await JS.InvokeAsync<string[]>("chaos.languages"));
        _self = DotNetObjectReference.Create(this);
        await JS.InvokeVoidAsync("chaos.keys", _self);
        await JS.InvokeVoidAsync("chaos.setLang", Loc.Code);
        _settings = settings;
        StartExperiment(newSeed: false);
    }

    private async Task<SKTypeface?> LoadFont(string path)
    {
        try
        {
            var bytes = await Http.GetByteArrayAsync(path);
            return SKTypeface.FromData(SKData.CreateCopy(bytes));
        }
        catch (HttpRequestException) { return null; }
    }

    // ───────────────────────────── simulation ─────────────────────────────

    private void StartExperiment(bool newSeed)
    {
        var s = _settings!;
        if (newSeed) s.Seed = Random.Shared.Next(1, 100_000);
        _exp = new ChaosExperiment(Scenario, new ExperimentSettings
        {
            Shadows = s.Shadows,
            Epsilon = Math.Pow(10, s.EpsilonExponent),
            Integrator = s.Integrator,
            Seed = s.Seed,
            // Cap the work per frame: during close encounters time slows down instead of the page freezing.
            MaxStepsPerAdvance = 4000,
        });
        _camera.Reset();
    }

    private void PaintGL(SKPaintGLSurfaceEventArgs e) => Paint(e.Surface.Canvas, e.Info.Size);

    private void PaintCpu(SKPaintSurfaceEventArgs e) => Paint(e.Surface.Canvas, e.Info.Size);

    private void Paint(SKCanvas canvas, SKSizeI size)
    {
        var now = _clock.Elapsed;
        double seconds = Math.Min((now - _lastFrame).TotalSeconds, 0.1);
        _lastFrame = now;
        _width = size.Width;
        _height = size.Height;

        if (!_introDone)
        {
            if (_introStart == TimeSpan.MinValue) _introStart = now;
            float t = (float)(now - _introStart).TotalSeconds;
            if (t < IntroRenderer.Duration)
            {
                _intro.Draw(canvas, size, t);
                return;
            }
            FinishIntro();
        }

        long t0 = Stopwatch.GetTimestamp();
        if (_running && _settings is { } s) _exp.Advance(seconds * s.Speed * Scenario.Speed);
        long t1 = Stopwatch.GetTimestamp();
        _camera.Update(_exp, seconds);
        _render.Density = _pixelRatio;
        _render.TrailPoints = _settings!.TrailPoints;
        _render.ShowChart = _settings.ShowChart;
        _render.ShowShadowTrails = _settings.ShowShadowTrails;
        _renderer.Draw(canvas, _width, _height, _exp, _camera, _render);
        if (_stats)
        {
            _statFrames++;
            _statAdvanceMs += Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
            _statMs += Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            if (now - _statSince > TimeSpan.FromSeconds(3))
            {
                Console.WriteLine($"CHAOS_STATS {(_webGL ? "webgl" : "cpu")} {Scenario.Id} {_width}x{_height} frames={_statFrames} frame={_statMs / _statFrames:0.0}ms physics={_statAdvanceMs / _statFrames:0.0}ms t={_exp.Time:0.00}");
                _statSince = now;
                _statFrames = 0;
                _statMs = _statAdvanceMs = 0;
            }
        }

        // The readings are HTML: refresh them five times a second.
        if ((now - _lastHud).TotalMilliseconds > 200)
        {
            _lastHud = now;
            InvokeAsync(StateHasChanged);
        }
    }

    private void FinishIntro()
    {
        if (_introDone) return;
        _introDone = true;
        InvokeAsync(StateHasChanged);
    }

    // ───────────────────────────── pointer ─────────────────────────────

    private readonly Dictionary<long, SKPoint> _pointers = [];
    private SKPoint _tapStart;
    private TimeSpan _tapStartTime, _lastTapTime;
    private bool _tapCandidate;

    private SKPoint At(PointerEventArgs e) => new((float)e.OffsetX * _pixelRatio, (float)e.OffsetY * _pixelRatio);

    private async Task OnPointerDown(PointerEventArgs e)
    {
        await StartMusicOnFirstTouch();
        if (_showSettings) { CloseSettings(); return; }
        if (!_introDone) { FinishIntro(); return; }
        var p = At(e);
        _pointers[e.PointerId] = p;
        if (_pointers.Count == 1)
        {
            _tapCandidate = true;
            _tapStart = p;
            _tapStartTime = _clock.Elapsed;
        }
        else _tapCandidate = false;
    }

    private void OnPointerMove(PointerEventArgs e)
    {
        if (!_pointers.TryGetValue(e.PointerId, out var prev)) return;
        var p = At(e);
        if (_pointers.Count == 1)
        {
            if (Distance(p, _tapStart) > 10 * _pixelRatio) _tapCandidate = false;
            if (!_tapCandidate) _camera.Pan(p.X - prev.X, p.Y - prev.Y);
        }
        else if (_pointers.Count == 2)
        {
            var other = _pointers.First(kv => kv.Key != e.PointerId).Value;
            float before = Distance(prev, other), after = Distance(p, other);
            if (before > 1)
            {
                var mid = new SKPoint((p.X + other.X) / 2, (p.Y + other.Y) / 2);
                var prevMid = new SKPoint((prev.X + other.X) / 2, (prev.Y + other.Y) / 2);
                _camera.Pan(mid.X - prevMid.X, mid.Y - prevMid.Y);
                _camera.ZoomAt(after / before, mid.X, mid.Y, _width, _height);
            }
        }
        _pointers[e.PointerId] = p;
    }

    private void OnPointerUp(PointerEventArgs e)
    {
        var now = _clock.Elapsed;
        if (_tapCandidate && _pointers.Count == 1 && _pointers.ContainsKey(e.PointerId) && (now - _tapStartTime).TotalMilliseconds < 350)
        {
            if ((now - _lastTapTime).TotalMilliseconds < 350)
            {
                _camera.ResetView();
                _lastTapTime = TimeSpan.Zero;
            }
            else
            {
                OnTap(At(e));
                _lastTapTime = now;
            }
        }
        _pointers.Remove(e.PointerId);
        _tapCandidate = false;
    }

    private void OnPointerCancel(PointerEventArgs e)
    {
        _pointers.Remove(e.PointerId);
        _tapCandidate = false;
    }

    private void OnWheel(WheelEventArgs e) =>
        _camera.ZoomAt(Math.Pow(1.0015, -e.DeltaY), (float)e.OffsetX * _pixelRatio, (float)e.OffsetY * _pixelRatio, _width, _height);

    /// <summary>Click a star to keep it centred; click it again to frame the whole system.</summary>
    private void OnTap(SKPoint p)
    {
        var sys = _exp.Primary.System;
        float scale = _camera.Scale(_width, _height);
        int hit = -1;
        float best = 28 * _pixelRatio;
        for (int i = 0; i < sys.Count; i++)
        {
            var (x, y) = sys.Position(i);
            float dist = Distance(p, _camera.ToScreen(x, y, _width, _height, scale));
            if (dist < best) { best = dist; hit = i; }
        }
        if (hit >= 0 && hit != _camera.FollowBody)
        {
            double zoom = _camera.UserZoom;
            _camera.ResetView();
            _camera.ZoomAt(zoom, _width / 2f, _height / 2f, _width, _height);
            _camera.FollowBody = hit;
        }
        else if (hit >= 0) _camera.FollowBody = -1;
    }

    private static float Distance(SKPoint a, SKPoint b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // ───────────────────────────── controls ─────────────────────────────

    [JSInvokable]
    public async Task Key(string key)
    {
        if (_sheet != Sheet.None)
        {
            if (key == "Escape") _sheet = Sheet.None;
            StateHasChanged();
            return;
        }
        await StartMusicOnFirstTouch();
        switch (key)
        {
            case " ": _running = !_running; break;
            case "r" or "R": Restart(); break;
            case "ArrowUp": SetSpeed(_settings!.Speed * 1.5); break;
            case "ArrowDown": SetSpeed(_settings!.Speed / 1.5); break;
            case "ArrowRight" or "ArrowLeft":
                var all = Scenarios.All;
                int i = all.ToList().FindIndex(s => s.Id == Scenario.Id);
                Pick(all[(i + (key == "ArrowRight" ? 1 : all.Count - 1)) % all.Count]);
                break;
            case "Escape": _showSettings = false; break;
        }
        StateHasChanged();
    }

    private void Pick(Scenario s)
    {
        _sheet = Sheet.None;
        _settings!.ScenarioId = s.Id;
        StartExperiment(newSeed: s.IsRandom);
        _running = true;
        Save();
    }

    private void Restart()
    {
        StartExperiment(newSeed: Scenario.IsRandom);
        _running = true;
        Save();
    }

    private void SetSpeed(double speed)
    {
        _settings!.Speed = Math.Round(Math.Clamp(speed, 0.1, 20), 2);
        Save();
    }

    private void OnSpeedSlider(ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            _settings!.Speed = Math.Round(Math.Pow(10, v), 2);
    }

    private static int Int(ChangeEventArgs e) => int.TryParse(e.Value?.ToString(), out var v) ? v : 0;

    private void RestartIfChanged()
    {
        var s = _exp.Settings;
        if (s.Shadows != _settings!.Shadows || Math.Abs(Math.Log10(s.Epsilon) - _settings.EpsilonExponent) > 1e-9 || s.Integrator != _settings.Integrator)
            StartExperiment(newSeed: false);
        Save();
    }

    private void OnIntegrator(ChangeEventArgs e)
    {
        _settings!.Integrator = (IntegratorKind)Int(e);
        RestartIfChanged();
    }

    private async Task OnMusic(ChangeEventArgs e)
    {
        _settings!.Music = (bool)e.Value!;
        _musicStarted = true;
        await JS.InvokeVoidAsync("chaos.music", _settings.Music);
        Save();
    }

    private async Task StartMusicOnFirstTouch()
    {
        if (_musicStarted || _settings is null) return;
        _musicStarted = true;
        if (_settings.Music) await JS.InvokeVoidAsync("chaos.music", true);
    }

    private async Task OnLanguage(ChangeEventArgs e)
    {
        string code = e.Value?.ToString() ?? "";
        _settings!.Language = code.Length > 0 ? code : null;
        Loc.Set(_settings.Language, await JS.InvokeAsync<string[]>("chaos.languages"));
        await JS.InvokeVoidAsync("chaos.setLang", Loc.Code);
        Save();
    }

    private void ToggleInfo()
    {
        _settings!.ShowInfo = !_settings.ShowInfo;
        Save();
    }

    private void ToggleSettings()
    {
        if (_showSettings) CloseSettings();
        else _showSettings = true;
    }

    private void CloseSettings()
    {
        _showSettings = false;
        RestartIfChanged();
    }

    private void Save() => _ = _settings!.SaveAsync(JS);

    private static string KindColor(Scenario s) => s.Behaviour switch
    {
        Behaviour.Regular => "var(--green)",
        Behaviour.Unstable => "var(--gold)",
        Behaviour.Attractor => "var(--violet)",
        _ => "var(--coral)",
    };

    public void Dispose()
    {
        _renderer.Dispose();
        _intro.Dispose();
        _self?.Dispose();
    }
}
