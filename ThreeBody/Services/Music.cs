#if IOS || MACCATALYST
using AVFoundation;
using Foundation;
#endif

namespace ThreeBody.Services;

/// <summary>
/// Plays the looping background music (Resources/Raw/music.m4a, written by tools/MusicGen): the planets' real
/// orbits sonified as Kepler's music of the spheres. On iPhone it follows the silent switch and mixes with other
/// apps' audio; it pauses while the app is in the background.
/// </summary>
public static class Music
{
    private const float Volume = 0.55f;
    private static bool _enabled, _foreground = true;

#if IOS || MACCATALYST
    private static AVAudioPlayer? _player;
#elif ANDROID
    private static Android.Media.MediaPlayer? _player;
#elif WINDOWS
    private static Windows.Media.Playback.MediaPlayer? _player;
#endif

    public static bool Enabled
    {
        get => _enabled;
        set { _enabled = value; Update(); }
    }

    /// <summary>Call when the app goes to or comes back from the background.</summary>
    public static void SetForeground(bool foreground)
    {
        _foreground = foreground;
        Update();
    }

    private static void Update()
    {
        try
        {
            if (_enabled && _foreground) Play();
            else Pause();
        }
        catch (Exception e)
        {
            // Music is a nicety: never let an audio problem take the app down.
            System.Diagnostics.Debug.WriteLine($"Music: {e.Message}");
        }
    }

#if IOS || MACCATALYST
    private static void Play()
    {
        if (_player is null)
        {
            AVAudioSession.SharedInstance().SetCategory(AVAudioSessionCategory.Ambient);
            AVAudioSession.SharedInstance().SetActive(true);
            var url = NSBundle.MainBundle.GetUrlForResource("music", "m4a");
            if (url is null) return;
            _player = AVAudioPlayer.FromUrl(url, out var error);
            if (_player is null) { System.Diagnostics.Debug.WriteLine($"Music: {error}"); return; }
            _player.NumberOfLoops = -1;
            _player.PrepareToPlay();
        }
        if (_player.Playing) return;
        _player.Volume = 0;
        _player.Play();
        _player.SetVolume(Volume, 3); // fade in
    }

    private static void Pause() => _player?.Pause();
#elif ANDROID
    private static void Play()
    {
        if (_player is null)
        {
            var afd = Android.App.Application.Context.Assets!.OpenFd("music.m4a");
            var player = new Android.Media.MediaPlayer();
            player.SetAudioAttributes(new Android.Media.AudioAttributes.Builder()
                .SetUsage(Android.Media.AudioUsageKind.Game)!
                .SetContentType(Android.Media.AudioContentType.Music)!
                .Build()!);
            player.SetDataSource(afd.FileDescriptor, afd.StartOffset, afd.Length);
            afd.Close();
            player.Looping = true;
            player.Prepare();
            _player = player;
        }
        if (_player.IsPlaying) return;
        _player.SetVolume(Volume, Volume);
        _player.Start();
    }

    private static void Pause()
    {
        if (_player?.IsPlaying == true) _player.Pause();
    }
#elif WINDOWS
    private static void Play()
    {
        _player ??= new Windows.Media.Playback.MediaPlayer
        {
            Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri("ms-appx:///music.m4a")),
            IsLoopingEnabled = true,
            Volume = Volume,
        };
        _player.Play();
    }

    private static void Pause() => _player?.Pause();
#else
    private static void Play() { }
    private static void Pause() { }
#endif
}
