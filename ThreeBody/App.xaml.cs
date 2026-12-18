namespace ThreeBody;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Dark;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window { Title = "Chaos" };
		ThreeBody.Core.Loc.Set(Services.AppSettings.Load().Language, Services.AppSettings.DeviceLanguages());
		// Music of the spheres: starts with the intro, pauses in the background.
		Services.Music.Enabled = Services.AppSettings.Load().Music && Services.DebugHooks.Get("NO_MUSIC") != "1";
		window.Stopped += (_, _) => Services.Music.SetForeground(false);
		window.Resumed += (_, _) => Services.Music.SetForeground(true);
		// The kosmilab intro plays first (skip it with THREEBODY_NO_INTRO=1 in DEBUG builds).
		window.Page = Services.DebugHooks.Get("NO_INTRO") == "1"
			? new MainPage()
			: new Pages.IntroPage(() => window.Page = new MainPage());
		if (DeviceInfo.Idiom == DeviceIdiom.Desktop)
		{
			window.Width = 1280;
			window.Height = 820;
			window.MinimumWidth = 640;
			window.MinimumHeight = 520;
		}
		return window;
	}
}
