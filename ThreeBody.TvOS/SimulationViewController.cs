using ThreeBody.Core;
using AVFoundation;
using Foundation;
using UIKit;

namespace ThreeBody.TvOS;

/// <summary>
/// Hosts the simulator and the intro, and maps the Siri Remote:
/// swipe or press left/right = previous/next system, up/down = faster/slower,
/// click = restart (a new random triple), play/pause = pause, hold play/pause = music on/off.
/// Menu leaves the app as usual.
/// </summary>
public sealed class SimulationViewController : UIViewController
{
    private SimulationView _sim = null!;
    private IntroView? _intro;
    private AVAudioPlayer? _music;
    private const string MusicOffKey = "musicOff";
    private const double HoldSeconds = 0.8;
    private NSTimer? _holdTimer;
    private bool _held;

    private static bool MusicOn
    {
        get => !NSUserDefaults.StandardUserDefaults.BoolForKey(MusicOffKey);
        set => NSUserDefaults.StandardUserDefaults.SetBool(!value, MusicOffKey);
    }

    public override void LoadView()
    {
        var bounds = UIScreen.MainScreen.Bounds;
        View = new UIView(bounds) { BackgroundColor = UIColor.FromRGB(0x05, 0x07, 0x0D) };
        _sim = new SimulationView(bounds) { AutoresizingMask = UIViewAutoresizing.FlexibleDimensions };
        View.AddSubview(_sim);
        _intro = new IntroView(bounds) { AutoresizingMask = UIViewAutoresizing.FlexibleDimensions };
        _intro.Finished += OnIntroFinished;
        View.AddSubview(_intro);

        foreach (var (dir, act) in new (UISwipeGestureRecognizerDirection, Action)[]
                 {
                     (UISwipeGestureRecognizerDirection.Left, () => _sim.NextScenario(-1)),
                     (UISwipeGestureRecognizerDirection.Right, () => _sim.NextScenario(+1)),
                     (UISwipeGestureRecognizerDirection.Up, () => _sim.ChangeSpeed(1.5)),
                     (UISwipeGestureRecognizerDirection.Down, () => _sim.ChangeSpeed(1 / 1.5)),
                 })
        {
            View.AddGestureRecognizer(new UISwipeGestureRecognizer(() => { if (_intro is null) act(); }) { Direction = dir });
        }
    }

    public override void ViewDidAppear(bool animated)
    {
        base.ViewDidAppear(animated);
        StartMusic();
        if (_intro is not null) _intro.Start();
        else _sim.Start();
    }

    /// <summary>The music of the spheres (music.m4a from tools/MusicGen), looping and faded in.</summary>
    private void StartMusic()
    {
        if (_music is not null || !MusicOn) return;
        try
        {
            AVAudioSession.SharedInstance().SetCategory(AVAudioSessionCategory.Ambient);
            AVAudioSession.SharedInstance().SetActive(true);
            var url = NSBundle.MainBundle.GetUrlForResource("music", "m4a");
            if (url is null) return;
            _music = AVAudioPlayer.FromUrl(url, out _);
            if (_music is null) return;
            _music.NumberOfLoops = -1;
            _music.Volume = 0;
            _music.Play();
            _music.SetVolume(0.55f, 3);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Music: {e.Message}");
        }
    }

    private void ToggleMusic()
    {
        MusicOn = !MusicOn;
        if (MusicOn)
        {
            if (_music is null) StartMusic();
            else
            {
                _music.Volume = 0;
                _music.Play();
                _music.SetVolume(0.55f, 2);
            }
        }
        else _music?.Pause();
        _sim.Notify(Loc.T(MusicOn ? "tv.musicOn" : "tv.musicOff"));
    }

    private void OnIntroFinished()
    {
        _intro?.RemoveFromSuperview();
        _intro?.Dispose();
        _intro = null;
        _sim.Start();
    }

    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        bool handled = false;
        foreach (var press in presses)
        {
            if (_intro is not null)
            {
                // Any button but Menu skips the intro.
                if (press.Type != UIPressType.Menu) { _intro.Skip(); handled = true; }
                continue;
            }
            switch (press.Type)
            {
                case UIPressType.LeftArrow: _sim.NextScenario(-1); handled = true; break;
                case UIPressType.RightArrow: _sim.NextScenario(+1); handled = true; break;
                case UIPressType.UpArrow: _sim.ChangeSpeed(1.5); handled = true; break;
                case UIPressType.DownArrow: _sim.ChangeSpeed(1 / 1.5); handled = true; break;
                case UIPressType.Select: _sim.Restart(newSeed: true); handled = true; break;
                case UIPressType.PlayPause:
                    // Decided on release: a short press pauses, holding toggles the music.
                    _held = false;
                    _holdTimer?.Invalidate();
                    _holdTimer = NSTimer.CreateScheduledTimer(HoldSeconds, false, _ => { _held = true; _holdTimer = null; ToggleMusic(); });
                    handled = true;
                    break;
            }
        }
        if (!handled) base.PressesBegan(presses, evt);
    }

    public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        bool handled = false;
        foreach (var press in presses)
        {
            if (press.Type != UIPressType.PlayPause || _intro is not null) continue;
            if (_holdTimer is not null)
            {
                _holdTimer.Invalidate();
                _holdTimer = null;
                if (!_held) _sim.TogglePause();
            }
            handled = true;
        }
        if (!handled) base.PressesEnded(presses, evt);
    }

    public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        _holdTimer?.Invalidate();
        _holdTimer = null;
        base.PressesCancelled(presses, evt);
    }
}
