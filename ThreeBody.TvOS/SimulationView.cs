using System.Diagnostics;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using SkiaSharp;
using SkiaSharp.Views.tvOS;
using ThreeBody.Core;
using ThreeBody.Rendering;

namespace ThreeBody.TvOS;

/// <summary>
/// The simulator on the TV: the shared scene renderer plus a text overlay drawn with Skia at TV sizes.
/// Drawn at 1080p (the CPU draws, 4K is too slow to animate); tvOS scales it up.
/// </summary>
public sealed class SimulationView : SKCanvasView
{
    private const string ScenarioKey = "scenario", SpeedKey = "speed";
    private static readonly SKColor Text = new(0xF2, 0xF5, 0xFF);
    private static readonly SKColor Muted = new(0x9A, 0xA6, 0xC8);
    private static readonly SKColor Green = new(0x69, 0xF0, 0xAE);
    private static readonly SKColor Gold = new(0xFF, 0xD1, 0x66);
    private static readonly SKColor Coral = new(0xFF, 0x6B, 0x6B);
    private static readonly SKColor Violet = new(0xC5, 0x9B, 0xFF);

    private readonly SceneRenderer _renderer = new();
    private readonly Camera _camera = new();
    private readonly RenderOptions _options = new() { Density = 1.6f, UiScale = 1.25f, TrailPoints = 3000 };
    private readonly Stopwatch _clock = new();
    private readonly SKPaint _text = new() { IsAntialias = true };
    private readonly SKFont _title = new(SKTypeface.FromFamilyName(null, SKFontStyle.Bold), 54) { Subpixel = true };
    private readonly SKFont _bold = new(SKTypeface.FromFamilyName(null, SKFontStyle.Bold), 26) { Subpixel = true };
    private readonly SKFont _body = new(SKTypeface.FromFamilyName(null, SKFontStyle.Normal), 28) { Subpixel = true };
    private readonly SKFont _small = new(SKTypeface.FromFamilyName(null, SKFontStyle.Normal), 24) { Subpixel = true };
    private CADisplayLink? _link;
    private ChaosExperiment _exp = null!;
    private TimeSpan _lastTick;
    private TimeSpan _lastInput;
    private int _scenarioIndex;
    private int _seed = 1;
    private double _speed;
    private bool _running = true;

    public SimulationView(CGRect frame) : base(frame)
    {
        Opaque = true;
        ContentScaleFactor = 1;
        var defaults = NSUserDefaults.StandardUserDefaults;
        _scenarioIndex = Math.Clamp((int)defaults.IntForKey(ScenarioKey), 0, Scenarios.All.Count - 1);
        _speed = defaults.DoubleForKey(SpeedKey) is var s and > 0 ? s : 1;
        PaintSurface += OnPaint;
        Restart(newSeed: true);
    }

    private Scenario Scenario => Scenarios.All[_scenarioIndex];

    public void Start()
    {
        if (_link is not null) return;
        _clock.Start();
        _lastTick = _clock.Elapsed;
        _lastInput = _clock.Elapsed;
        _link = CADisplayLink.Create(Tick);
        _link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
    }

    // ───────────────────────────── remote actions ─────────────────────────────

    public void NextScenario(int step)
    {
        _scenarioIndex = (_scenarioIndex + step + Scenarios.All.Count) % Scenarios.All.Count;
        NSUserDefaults.StandardUserDefaults.SetInt(_scenarioIndex, ScenarioKey);
        Restart(newSeed: true);
    }

    public void ChangeSpeed(double factor)
    {
        _speed = Math.Clamp(_speed * factor, 0.1, 20);
        NSUserDefaults.StandardUserDefaults.SetDouble(_speed, SpeedKey);
        Touched();
    }

    public void TogglePause()
    {
        _running = !_running;
        Touched();
    }

    public void Restart(bool newSeed)
    {
        if (newSeed) _seed = Random.Shared.Next(1, 100_000);
        _exp = new ChaosExperiment(Scenario, new ExperimentSettings
        {
            Shadows = 12,
            Epsilon = 1e-8,
            Seed = _seed,
            MaxStepsPerAdvance = 4000,
        });
        _camera.Reset();
        _running = true;
        Touched();
    }

    private void Touched() => _lastInput = _clock.Elapsed;

    private string? _notice;
    private TimeSpan _noticeAt;

    /// <summary>Shows a short message (e.g. "Music off") in the middle of the screen for a few seconds.</summary>
    public void Notify(string text)
    {
        _notice = text;
        _noticeAt = _clock.Elapsed;
        Touched();
    }

    // ───────────────────────────── frame loop ─────────────────────────────

    private void Tick()
    {
        var now = _clock.Elapsed;
        double seconds = Math.Min((now - _lastTick).TotalSeconds, 0.1);
        _lastTick = now;
        if (_running) _exp.Advance(seconds * _speed * Scenario.Speed);
        _camera.Update(_exp, seconds);
        SetNeedsDisplay();
    }

    private void OnPaint(object? sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        int w = e.Info.Width, h = e.Info.Height;
        _options.Density = 1.6f * h / 1080f;
        _options.UiScale = 1.25f;
        _renderer.Draw(canvas, w, h, _exp, _camera, _options);
        DrawHud(canvas, w, h);
    }

    private void DrawHud(SKCanvas canvas, int w, int h)
    {
        float k = h / 1080f;
        canvas.Save();
        canvas.Scale(k);
        float x = 90, y = 110;
        var s = Scenario;
        var exp = _exp;

        Line(s.IsRandom ? $"{s.Name} #{_seed}" : s.Name, _title, Text, 0);
        y += 14;
        var (label, color) = s.Behaviour switch
        {
            Behaviour.Regular => ("REGULAR · nearby starts stay close", Green),
            Behaviour.Unstable => ("UNSTABLE PERIODIC ORBIT · errors grow exponentially", Gold),
            Behaviour.Attractor => ("CHAOTIC ATTRACTOR · not gravity, for comparison", Violet),
            _ => ("CHAOTIC", Coral),
        };
        Line(label, _bold, color, 44);
        y += 10;

        string time = s.Units is not null
            ? $"t = {Readout.Time(s, exp.Time)}    {Readout.Pace(s, _speed * s.Speed)}"
            : $"t = {exp.Time:0.0}    speed ×{_speed:0.##}";
        if (!_running) time += "  · paused";
        else if (!exp.KeepingUp) time += "  · close encounter, slow motion";
        Line(time, _body, Text, 44);

        double lambda = exp.Lyapunov.Exponent;
        Line(exp.Time < 0.5 ? "Lyapunov exponent λ: measuring…"
            : exp.Time < 15 ? $"Lyapunov exponent λ ≈ {Readout.Rate(s, lambda, "0.00")}   (still settling…)"
            : $"Lyapunov exponent λ ≈ {Readout.Rate(s, lambda, "0.000")}" +
              (double.IsInfinity(exp.Lyapunov.LyapunovTime) ? "" : $"   (errors ×e every {Readout.Time(s, exp.Lyapunov.LyapunovTime)})"),
            _body, Text, 42);
        Line($"{exp.Shadows.Count} shadows, now {Readout.Separation(s, exp.Primary.System, exp.Separation)} apart (started {Readout.Separation(s, exp.Primary.System, exp.Settings.Epsilon)})", _body, Text, 42);
        if (exp.DivergenceTime is double td) Line($"Prediction lost at t = {Readout.Time(s, td)}", _bold, Coral, 44);
        else Line("Still predictable", _bold, Green, 44);

        // Remote hints: shown after any button, then fade away.
        double idle = (_clock.Elapsed - _lastInput).TotalSeconds;
        float alpha = (float)Math.Clamp(1 - (idle - 8) / 2, 0, 1);
        if (alpha > 0)
        {
            _text.Color = Muted.WithAlpha((byte)(220 * alpha));
            canvas.DrawText("Swipe ◀ ▶  change system      Swipe ▲ ▼  speed      Click  restart      ▶❚❚  pause      Hold ▶❚❚  music on/off",
                x, 1080 - 70, SKTextAlign.Left, _small, _text);
        }
        if (_notice is not null)
        {
            double age = (_clock.Elapsed - _noticeAt).TotalSeconds;
            float na = (float)Math.Clamp(1 - (age - 2) / 0.6, 0, 1);
            if (na <= 0) _notice = null;
            else
            {
                _text.Color = Text.WithAlpha((byte)(255 * na));
                canvas.DrawText(_notice, 1920 / 2f, 1080 - 150, SKTextAlign.Center, _title, _text);
            }
        }
        canvas.Restore();

        void Line(string text, SKFont font, SKColor c, float dy)
        {
            y += dy;
            _text.Color = c;
            canvas.DrawText(text, x, y, SKTextAlign.Left, font, _text);
        }
    }

    private static string Sci(double v) => v == 0 ? "0" : v >= 0.01 && v < 1000 ? v.ToString("0.###") : v.ToString("0.0e0");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _link?.Invalidate();
            _renderer.Dispose();
            _text.Dispose();
            _title.Dispose();
            _bold.Dispose();
            _body.Dispose();
            _small.Dispose();
        }
        base.Dispose(disposing);
    }
}
