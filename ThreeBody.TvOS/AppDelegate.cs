using Foundation;
using UIKit;

namespace ThreeBody.TvOS;

public static class Program
{
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

[Register("AppDelegate")]
public sealed class AppDelegate : UIApplicationDelegate
{
    public override UIWindow? Window { get; set; }

    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        Window = new UIWindow(UIScreen.MainScreen.Bounds)
        {
            RootViewController = new SimulationViewController(),
        };
        Window.MakeKeyAndVisible();
        // It's meant to be watched: no screen saver while it runs.
        UIApplication.SharedApplication.IdleTimerDisabled = true;
        return true;
    }
}
