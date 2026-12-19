using System.Diagnostics;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using ThreeBody.Core;
using ThreeBody.Rendering;
using ThreeBody.Services;

namespace ThreeBody;

public partial class MainPage : ContentPage
{
    private readonly SceneRenderer _renderer = new();
    private readonly Camera _camera = new();
    private readonly RenderOptions _render = new();
    private readonly Stopwatch _clock = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private IDispatcherTimer? _timer;
    private ChaosExperiment _exp = null!;
    private TimeSpan _lastTick, _lastHud;
    private bool _running = true;
    private bool _loadingUi;
    private int _canvasWidth, _canvasHeight;

    // Touch state (canvas pixels)
    private readonly Dictionary<long, SKPoint> _touches = [];
    private SKPoint _tapStart;
    private TimeSpan _tapStartTime, _lastTapTime;
    private bool _tapCandidate;

    public MainPage()
    {
        InitializeComponent();
        ApplyDebugHooks();
        ApplyLanguage();
        LoadSettingsIntoUi();
        // Phones have room for the readings but not the description; the ∑ page starts with it.
        DescriptionLabel.IsVisible = DeviceInfo.Idiom != DeviceIdiom.Phone;
        ApplyInfoVisibility();
        if (DeviceInfo.Idiom == DeviceIdiom.Desktop) EnlargeForDesktop();
        if (DeviceInfo.Idiom == DeviceIdiom.Phone) RemoveSpeedButtons();
        StartExperiment(newSeed: false);
        if (DebugHooks.Get("SKIP") is { } skip && double.TryParse(skip, System.Globalization.CultureInfo.InvariantCulture, out var t))
            _exp.RunUntil(t);
        if (DebugHooks.Get("SETTINGS") == "1") SettingsPanel.IsVisible = true;
        if (DebugHooks.Get("PAUSED") == "1") SetRunning(false);
        if (DebugHooks.Get("CAPTURE") is { } cap && double.TryParse(cap, System.Globalization.CultureInfo.InvariantCulture, out var delay))
            _ = CaptureAfter(delay);
    }

    /// <summary>DEBUG: saves a screenshot of the page to the cache folder and logs where.</summary>
    private async Task CaptureAfter(double seconds)
    {
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        var path = Path.Combine(FileSystem.CacheDirectory, "threebody-capture.png");
#if IOS || MACCATALYST
        // MAUI's CaptureAsync misses the Skia layer on Apple platforms: snapshot the native window instead.
        if (Window?.Handler?.PlatformView is UIKit.UIWindow window)
        {
            var renderer = new UIKit.UIGraphicsImageRenderer(window.Bounds.Size);
            var image = renderer.CreateImage(_ => window.DrawViewHierarchy(window.Bounds, true));
            image.AsPNG()!.Save(path, true);
            Console.WriteLine($"THREEBODY_CAPTURE {path}");
            return;
        }
#endif
        var shot = await this.CaptureAsync();
        if (shot is null) { Console.WriteLine("THREEBODY_CAPTURE failed"); return; }
        await using (var file = File.Create(path))
            await shot.CopyToAsync(file, ScreenshotFormat.Png);
        Console.WriteLine($"THREEBODY_CAPTURE {path}");
    }

    /// <summary>Mac Catalyst shows iPad layouts at 77 %; make the text and chart readable on desktops.</summary>
    private void EnlargeForDesktop()
    {
        const double k = 1.3;
        foreach (var label in Hud.Children.OfType<Label>()) label.FontSize *= k;
        Hud.MaximumWidthRequest *= k;
        ScenarioButton.FontSize *= 1.15;
        _render.UiScale = 1.25f;
    }

    private Scenario Scenario => Scenarios.Get(_settings.ScenarioId);

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _clock.Start();
        _timer ??= Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(15);
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    protected override void OnDisappearing()
    {
        _timer?.Stop();
        _settings.Save();
        base.OnDisappearing();
    }

    private bool? _narrow;

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        // On narrow screens the settings panel spans the width, and speed lives only in Settings
        // so the scenario name has room. Change things only when they really change: every change lays the
        // page out again.
        bool narrow = width < 520;
        double panel = narrow ? width - 24 : 360;
        if (Math.Abs(SettingsPanel.WidthRequest - panel) > 0.5) SettingsPanel.WidthRequest = panel;
        if (_narrow == narrow || DeviceInfo.Idiom == DeviceIdiom.Phone) return;
        _narrow = narrow;
        SlowerButton.IsVisible = FasterButton.IsVisible = !narrow;
    }

    /// <summary>
    /// Phones never have room for the speed buttons (speed is in Settings). They are taken out of the bar, not
    /// just hidden: on iOS a hidden button kept its column's width, which squeezed the system's name to 14 points,
    /// and shortening a long name (Greek "Λιβελούλα") to fit that froze the app at its first layout.
    /// </summary>
    private void RemoveSpeedButtons()
    {
        ControlBar.Children.Remove(SlowerButton);
        ControlBar.Children.Remove(FasterButton);
        ControlBar.ColumnDefinitions.RemoveAt(5);
        ControlBar.ColumnDefinitions.RemoveAt(3);
        Grid.SetColumn(PlayButton, 3);
        Grid.SetColumn(RestartButton, 4);
        Grid.SetColumn(SettingsButton, 5);
    }

    // ───────────────────────────── simulation ─────────────────────────────

    private void StartExperiment(bool newSeed)
    {
        if (newSeed) _settings.Seed = Random.Shared.Next(1, 100_000);
        var s = Scenario;
        _exp = new ChaosExperiment(s, new ExperimentSettings
        {
            Shadows = _settings.Shadows,
            Epsilon = Math.Pow(10, _settings.EpsilonExponent),
            Integrator = _settings.Integrator,
            Seed = _settings.Seed,
            // Cap the work per frame: during violent close encounters time slows down instead of the app freezing.
            MaxStepsPerAdvance = 4000,
        });
        _camera.Reset();
        ShowScenarioTexts();
        UpdateHud();
        Canvas.InvalidateSurface();
    }

    /// <summary>The system's name, kind and description, in the current language.</summary>
    private void ShowScenarioTexts()
    {
        var s = Scenario;
        TitleLabel.Text = Loc.Title(s, _settings.Seed);
        ScenarioButton.Text = Loc.Name(s) + "  ▾";
        DescriptionLabel.Text = Loc.Description(s);
        BehaviourLabel.Text = HudText.Behaviour(s);
        BehaviourLabel.TextColor = Color.FromArgb(s.Behaviour switch
        {
            Behaviour.Regular => "#69F0AE",
            Behaviour.Unstable => "#FFD166",
            Behaviour.Attractor => "#C59BFF",
            _ => "#FF6B6B",
        });
    }

    /// <summary>Sets the language (the one chosen in Settings, or the device's) and every fixed text on this page.</summary>
    private void ApplyLanguage()
    {
        Loc.Set(_settings.Language, AppSettings.DeviceLanguages());
        SettingsTitle.Text = Loc.T("settings.title");
        AboutButton.Text = Loc.T("settings.about");
        DoneButton.Text = Loc.T("common.done");
        IntegratorLabel.Text = Loc.T("settings.integrator");
        ChartLabel.Text = Loc.T("settings.chart");
        ShadowTrailsLabel.Text = Loc.T("settings.shadowTrails");
        MusicLabel.Text = Loc.T("settings.music");
        LanguageLabel.Text = Loc.T("settings.language");
        SettingsNote.Text = Loc.T("settings.note");
        SemanticProperties.SetDescription(InfoButton, Loc.T("a11y.info"));
        SemanticProperties.SetDescription(MathButton, Loc.T("a11y.math"));
        SemanticProperties.SetDescription(SlowerButton, Loc.T("a11y.slower"));
        SemanticProperties.SetDescription(PlayButton, Loc.T("a11y.play"));
        SemanticProperties.SetDescription(FasterButton, Loc.T("a11y.faster"));
        SemanticProperties.SetDescription(RestartButton, Loc.T("a11y.restart"));
        SemanticProperties.SetDescription(SettingsButton, Loc.T("a11y.settings"));

        bool wasLoading = _loadingUi;
        _loadingUi = true;
        IntegratorPicker.ItemsSource = new[] { Loc.T("settings.integrator.rk"), Loc.T("settings.integrator.symplectic") };
        IntegratorPicker.SelectedIndex = _settings.Integrator == IntegratorKind.Yoshida ? 1 : 0;
        LanguagePicker.ItemsSource = new[] { Loc.T("settings.language.auto") }.Concat(Loc.Languages.Select(l => l.Name)).ToList();
        LanguagePicker.SelectedIndex = Loc.Chosen is { } chosen ? 1 + Loc.Languages.ToList().FindIndex(l => l.Code == chosen) : 0;
        _loadingUi = wasLoading;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (_loadingUi || LanguagePicker.SelectedIndex < 0) return;
        int i = LanguagePicker.SelectedIndex;
        _settings.Language = i == 0 ? null : Loc.Languages[i - 1].Code;
        _settings.Save();
        ApplyLanguage();
        RefreshSettingLabels();
        ShowScenarioTexts();
        UpdateHud();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed;
        double seconds = Math.Min((now - _lastTick).TotalSeconds, 0.1);
        _lastTick = now;

        if (_running)
            _exp.Advance(seconds * _settings.Speed * Scenario.Speed);
        _camera.Update(_exp, seconds);
        Canvas.InvalidateSurface();

        if ((now - _lastHud).TotalMilliseconds > 200)
        {
            _lastHud = now;
            UpdateHud();
        }
    }

    private void UpdateHud()
    {
        var exp = _exp;
        TimeLabel.Text = HudText.Time(exp, _settings.Speed, _running, withPeriod: true);
        LyapunovLabel.Text = HudText.Lyapunov(exp);
        SeparationLabel.Text = HudText.Shadows(exp);
        var (prediction, lost) = HudText.Prediction(exp);
        PredictionLabel.Text = prediction;
        PredictionLabel.TextColor = Color.FromArgb(lost ? "#FF6B6B" : "#69F0AE");
        EnergyLabel.Text = HudText.Energy(exp);
    }


    // ───────────────────────────── drawing ─────────────────────────────

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        _canvasWidth = e.Info.Width;
        _canvasHeight = e.Info.Height;
        _render.Density = Canvas.Width > 0 ? (float)(e.Info.Width / Canvas.Width) : 1;
        _render.TrailPoints = _settings.TrailPoints;
        _render.ShowChart = _settings.ShowChart;
        _render.ShowShadowTrails = _settings.ShowShadowTrails;
        _renderer.Draw(e.Surface.Canvas, e.Info.Width, e.Info.Height, _exp, _camera, _render);
    }

    // ───────────────────────────── touch ─────────────────────────────

    private void OnCanvasTouch(object? sender, SKTouchEventArgs e)
    {
        var now = _clock.Elapsed;
        switch (e.ActionType)
        {
            case SKTouchAction.Pressed:
                _touches[e.Id] = e.Location;
                if (_touches.Count == 1)
                {
                    _tapCandidate = true;
                    _tapStart = e.Location;
                    _tapStartTime = now;
                }
                else _tapCandidate = false;
                break;

            case SKTouchAction.Moved when _touches.ContainsKey(e.Id):
                if (_touches.Count == 1)
                {
                    var prev = _touches[e.Id];
                    if (Distance(e.Location, _tapStart) > 10 * _render.Density) _tapCandidate = false;
                    if (!_tapCandidate) _camera.Pan(e.Location.X - prev.X, e.Location.Y - prev.Y);
                }
                else if (_touches.Count == 2)
                {
                    var other = _touches.First(kv => kv.Key != e.Id).Value;
                    var prev = _touches[e.Id];
                    float before = Distance(prev, other), after = Distance(e.Location, other);
                    if (before > 1)
                    {
                        var mid = new SKPoint((e.Location.X + other.X) / 2, (e.Location.Y + other.Y) / 2);
                        var prevMid = new SKPoint((prev.X + other.X) / 2, (prev.Y + other.Y) / 2);
                        _camera.Pan(mid.X - prevMid.X, mid.Y - prevMid.Y);
                        _camera.ZoomAt(after / before, mid.X, mid.Y, _canvasWidth, _canvasHeight);
                    }
                }
                _touches[e.Id] = e.Location;
                break;

            case SKTouchAction.Released:
            case SKTouchAction.Cancelled:
                if (e.ActionType == SKTouchAction.Released && _tapCandidate && _touches.Count == 1 &&
                    (now - _tapStartTime).TotalMilliseconds < 350)
                {
                    if ((now - _lastTapTime).TotalMilliseconds < 350)
                    {
                        _camera.ResetView();
                        _lastTapTime = TimeSpan.Zero;
                    }
                    else
                    {
                        OnTap(e.Location);
                        _lastTapTime = now;
                    }
                }
                _touches.Remove(e.Id);
                _tapCandidate = false;
                break;

            case SKTouchAction.WheelChanged:
                _camera.ZoomAt(Math.Pow(1.0015, e.WheelDelta), e.Location.X, e.Location.Y, _canvasWidth, _canvasHeight);
                break;
        }
        e.Handled = true;
    }

    /// <summary>Tap a star to keep it centred; tap it again (or empty space) to frame the whole system.</summary>
    private void OnTap(SKPoint p)
    {
        var sys = _exp.Primary.System;
        float scale = _camera.Scale(_canvasWidth, _canvasHeight);
        int hit = -1;
        float best = 28 * _render.Density;
        for (int i = 0; i < sys.Count; i++)
        {
            var (x, y) = sys.Position(i);
            var s = _camera.ToScreen(x, y, _canvasWidth, _canvasHeight, scale);
            float dist = Distance(p, new SKPoint(s.X, s.Y));
            if (dist < best) { best = dist; hit = i; }
        }
        if (hit >= 0 && hit != _camera.FollowBody)
        {
            double zoom = _camera.UserZoom;
            _camera.ResetView();
            _camera.ZoomAt(zoom, _canvasWidth / 2f, _canvasHeight / 2f, _canvasWidth, _canvasHeight);
            _camera.FollowBody = hit;
        }
        else if (hit >= 0)
        {
            _camera.FollowBody = -1;
        }
    }

    private static float Distance(SKPoint a, SKPoint b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // ───────────────────────────── controls ─────────────────────────────

    private async void OnPickScenario(object? sender, EventArgs e)
    {
        var names = Scenarios.All.Select(Loc.Name).ToArray();
        var choice = await DisplayActionSheetAsync(Loc.T("pick.title"), Loc.T("common.cancel"), null, names);
        var picked = Scenarios.All.FirstOrDefault(s => Loc.Name(s) == choice);
        if (picked is null) return;
        _settings.ScenarioId = picked.Id;
        _settings.Save();
        StartExperiment(newSeed: picked.IsRandom);
        SetRunning(true);
    }

    private void OnPlayPause(object? sender, EventArgs e) => SetRunning(!_running);

    private void SetRunning(bool running)
    {
        _running = running;
        PlayButton.Source = running ? "ic_pause.png" : "ic_play.png";
        UpdateHud();
    }

    private void OnRestart(object? sender, EventArgs e)
    {
        StartExperiment(newSeed: Scenario.IsRandom);
        SetRunning(true);
    }

    private void OnSlower(object? sender, EventArgs e) => SetSpeed(_settings.Speed / 1.5);
    private void OnFaster(object? sender, EventArgs e) => SetSpeed(_settings.Speed * 1.5);

    private void SetSpeed(double speed)
    {
        _settings.Speed = Math.Clamp(speed, 0.1, 20);
        _loadingUi = true;
        SpeedSlider.Value = Math.Log10(_settings.Speed);
        _loadingUi = false;
        SpeedLabel.Text = Loc.F("settings.speed", _settings.Speed.ToString("0.##", Loc.Culture));
        UpdateHud();
    }

    private void OnMusicToggled(object? sender, ToggledEventArgs e)
    {
        if (_loadingUi) return;
        _settings.Music = e.Value;
        _settings.Save();
        Music.Enabled = e.Value;
    }

    private void OnToggleInfo(object? sender, EventArgs e)
    {
        _settings.ShowInfo = !_settings.ShowInfo;
        _settings.Save();
        ApplyInfoVisibility();
    }

    /// <summary>The ⓘ button shows or hides the whole block of readings at the top; dimmed while they are hidden.</summary>
    private void ApplyInfoVisibility()
    {
        Hud.IsVisible = _settings.ShowInfo;
        InfoButton.Opacity = _settings.ShowInfo ? 1 : 0.45;
    }

    private async void OnAbout(object? sender, EventArgs e) => await Navigation.PushModalAsync(new Pages.AboutPage());

    private async void OnShowMath(object? sender, EventArgs e) => await Navigation.PushModalAsync(new Pages.MathPage(Scenario, _settings.Seed));

    private void OnToggleSettings(object? sender, EventArgs e) => SettingsPanel.IsVisible = !SettingsPanel.IsVisible;

    private void OnCloseSettings(object? sender, EventArgs e)
    {
        SettingsPanel.IsVisible = false;
        _settings.Save();
        RestartIfSettingsChanged();
    }

    private void LoadSettingsIntoUi()
    {
        _loadingUi = true;
        ShadowsSlider.Value = _settings.Shadows;
        EpsilonSlider.Value = _settings.EpsilonExponent;
        SpeedSlider.Value = Math.Log10(_settings.Speed);
        TrailSlider.Value = _settings.TrailPoints;
        ChartSwitch.IsToggled = _settings.ShowChart;
        ShadowTrailsSwitch.IsToggled = _settings.ShowShadowTrails;
        MusicSwitch.IsToggled = _settings.Music;
        _loadingUi = false;
        RefreshSettingLabels();
    }

    private void RefreshSettingLabels()
    {
        ShadowsLabel.Text = Loc.F("settings.shadows", _settings.Shadows);
        EpsilonLabel.Text = Loc.F("settings.epsilon", _settings.EpsilonExponent);
        SpeedLabel.Text = Loc.F("settings.speed", _settings.Speed.ToString("0.##", Loc.Culture));
        TrailLabel.Text = _settings.TrailPoints == 0 ? Loc.T("settings.trails.off") : Loc.F("settings.trails", _settings.TrailPoints);
    }

    private void OnShadowsChanged(object? sender, ValueChangedEventArgs e)
    {
        if (_loadingUi) return;
        _settings.Shadows = (int)Math.Round(e.NewValue);
        RefreshSettingLabels();
        if (!SliderIsBeingDragged) RestartIfSettingsChanged();
    }

    private void OnEpsilonChanged(object? sender, ValueChangedEventArgs e)
    {
        if (_loadingUi) return;
        _settings.EpsilonExponent = (int)Math.Round(e.NewValue);
        RefreshSettingLabels();
        if (!SliderIsBeingDragged) RestartIfSettingsChanged();
    }

    // Desktop sliders change value without a drag gesture; mobile ones restart when the drag ends.
    private static bool SliderIsBeingDragged => DeviceInfo.Idiom != DeviceIdiom.Desktop;

    private void OnRestartSettingCommitted(object? sender, EventArgs e) => RestartIfSettingsChanged();

    private void RestartIfSettingsChanged()
    {
        var s = _exp.Settings;
        if (s.Shadows != _settings.Shadows ||
            Math.Abs(Math.Log10(s.Epsilon) - _settings.EpsilonExponent) > 1e-9 ||
            s.Integrator != _settings.Integrator)
        {
            _settings.Save();
            StartExperiment(newSeed: false);
        }
    }

    private void OnSpeedChanged(object? sender, ValueChangedEventArgs e)
    {
        if (_loadingUi) return;
        _settings.Speed = Math.Round(Math.Pow(10, e.NewValue), 2);
        RefreshSettingLabels();
    }

    private void OnTrailChanged(object? sender, ValueChangedEventArgs e)
    {
        if (_loadingUi) return;
        _settings.TrailPoints = (int)(Math.Round(e.NewValue / 100) * 100);
        RefreshSettingLabels();
    }

    private void OnIntegratorChanged(object? sender, EventArgs e)
    {
        if (_loadingUi) return;
        _settings.Integrator = IntegratorPicker.SelectedIndex == 1 ? IntegratorKind.Yoshida : IntegratorKind.DormandPrince;
        RestartIfSettingsChanged();
    }

    private void OnChartToggled(object? sender, ToggledEventArgs e)
    {
        if (_loadingUi) return;
        _settings.ShowChart = e.Value;
    }

    private void OnShadowTrailsToggled(object? sender, ToggledEventArgs e)
    {
        if (_loadingUi) return;
        _settings.ShowShadowTrails = e.Value;
    }

    /// <summary>Environment overrides for screenshots and testing (DEBUG builds only).</summary>
    private void ApplyDebugHooks()
    {
        if (DebugHooks.Get("SCENARIO") is { } id) _settings.ScenarioId = Scenarios.Get(id).Id;
        if (DebugHooks.Get("SEED") is { } seed && int.TryParse(seed, out var sd)) _settings.Seed = sd;
        if (DebugHooks.Get("LANG") is { } lang) _settings.Language = lang;
        if (DebugHooks.Get("SPEED") is { } sp && double.TryParse(sp, System.Globalization.CultureInfo.InvariantCulture, out var v)) _settings.Speed = v;
    }
}
