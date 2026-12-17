using System.Diagnostics;
using SkiaSharp.Views.Maui.Controls;
using ThreeBody.Rendering;

namespace ThreeBody.Pages;

/// <summary>
/// The opening splash after the launch image: three stars race round the figure-eight and "kosmilab" is written
/// underneath (<see cref="IntroRenderer"/>). Plays by itself; a tap skips it.
/// </summary>
public sealed class IntroPage : ContentPage
{
    private readonly IntroRenderer _renderer = new();
    private readonly Stopwatch _clock = new();   // starts with the first frame, so a slow launch doesn't eat the intro
    private readonly Stopwatch _waiting = new();
    private readonly SKCanvasView _canvas = new() { IgnorePixelScaling = false };
    private readonly Action _finished;
    private IDispatcherTimer? _timer;
    private bool _done;

    /// <param name="finished">Called once, when the intro has played or was skipped: show the app.</param>
    public IntroPage(Action finished)
    {
        _finished = finished;
        BackgroundColor = Color.FromArgb("#05070D");
        SafeAreaEdges = SafeAreaEdges.None; // the picture goes under the notch and the home indicator
        SemanticProperties.SetDescription(_canvas, "Three-Body Chaos by kosmilab. Tap to skip.");
        _canvas.PaintSurface += (_, e) =>
        {
            if (!_clock.IsRunning) _clock.Start();
            _renderer.Draw(e.Surface.Canvas, e.Info.Size, (float)_clock.Elapsed.TotalSeconds);
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Finish();
        _canvas.GestureRecognizers.Add(tap);
        Content = _canvas;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_timer is not null || _done) return;
        _waiting.Start();
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / 60);
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        // Never get stuck here, even if nothing is ever drawn.
        if (_clock.Elapsed.TotalSeconds >= IntroRenderer.Duration || (!_clock.IsRunning && _waiting.Elapsed.TotalSeconds > 4)) Finish();
        else _canvas.InvalidateSurface();
    }

    private void Finish()
    {
        if (_done) return;
        _done = true;
        _timer?.Stop();
        _finished();
        _renderer.Dispose();
    }
}
