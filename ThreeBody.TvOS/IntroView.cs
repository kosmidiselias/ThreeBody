using System.Diagnostics;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using ThreeBody.Rendering;
using SkiaSharp.Views.tvOS;

namespace ThreeBody.TvOS;

/// <summary>The kosmilab intro over the simulator. Raises <see cref="Finished"/> once.</summary>
public sealed class IntroView : SKCanvasView
{
    private readonly IntroRenderer _renderer = new();
    private readonly Stopwatch _clock = new();
    private CADisplayLink? _link;
    private bool _started, _finished;

    public event Action? Finished;

    public IntroView(CGRect frame) : base(frame)
    {
        Opaque = true;
        ContentScaleFactor = 1; // 1080p: drawn by the CPU, and 4K is too slow to animate
        PaintSurface += (_, e) =>
        {
            if (_started && !_clock.IsRunning) _clock.Start(); // with the first frame, so a slow launch doesn't eat the intro
            _renderer.Draw(e.Surface.Canvas, e.Info.Size, (float)_clock.Elapsed.TotalSeconds);
        };
    }

    /// <summary>Plays the intro. Call when the view is on screen: tvOS covers a launching app with its own animation.</summary>
    public void Start()
    {
        if (_started) return;
        _started = true;
        _link = CADisplayLink.Create(Tick);
        _link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
    }

    private void Tick()
    {
        if (_clock.Elapsed.TotalSeconds >= IntroRenderer.Duration) Finish();
        else SetNeedsDisplay();
    }

    public void Skip() => Finish();

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        _link?.Invalidate();
        _link = null;
        Finished?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _link?.Invalidate();
            _renderer.Dispose();
        }
        base.Dispose(disposing);
    }
}
