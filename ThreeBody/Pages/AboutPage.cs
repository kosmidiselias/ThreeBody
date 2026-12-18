using ThreeBody.Core;

namespace ThreeBody.Pages;

/// <summary>What every reading and setting means, where the math comes from, and how to get help, in the current language.</summary>
public sealed class AboutPage : ContentPage
{
    public const string SupportUrl = "https://github.com/kosmidiselias/ThreeBody/issues";

    private static readonly Color Primary = Color.FromArgb("#F2F5FF");
    private static readonly Color Secondary = Color.FromArgb("#9AA6C8");
    private static readonly Color Accent = Color.FromArgb("#4DD9FF");

    public AboutPage()
    {
        BackgroundColor = Color.FromArgb("#05070D");
        bool desktop = DeviceInfo.Idiom == DeviceIdiom.Desktop;
        double k = desktop ? 1.25 : 1;

        var content = new VerticalStackLayout { Spacing = 6 * k, Padding = new Thickness(20, 8, 20, 32), MaximumWidthRequest = 680 * k };

        // ── Header
        content.Add(new Label { Text = "Chaos", FontFamily = "OpenSansSemibold", FontSize = 26 * k });
        content.Add(new Label
        {
            Text = Loc.F("about.version", AppInfo.Current.VersionString, AppInfo.Current.BuildString),
            FontSize = 13 * k, TextColor = Secondary,
        });
        content.Add(Paragraph(Loc.T("about.intro"), k));

        var support = new Button { Text = Loc.T("about.support"), Margin = new Thickness(0, 6 * k, 0, 0), FontSize = 14 * k };
        support.Clicked += async (_, _) => await OpenSupportAsync();
        content.Add(support);
        content.Add(Small(Loc.T("about.supportNote"), k));

        // ── Readouts
        content.Add(Heading(Loc.T("about.readings"), k));
        content.Add(Small(Loc.T("about.readingsNote"), k));
        Item(Loc.T("about.time.title"), Loc.T("about.time"));
        Item(Loc.T("about.lyapunov.title"), Loc.T("about.lyapunov"));
        Item(Loc.T("about.apart.title"), Loc.T("about.apart"));
        Item(Loc.T("about.lost.title"), Loc.T("about.lost"));
        Item(Loc.T("about.energy.title"), Loc.T("about.energy"));
        Item(Loc.T("about.chart.title"), Loc.T("about.chart"));

        // ── Settings
        content.Add(Heading(Loc.T("settings.title"), k));
        Item(Loc.T("about.shadows.title"), Loc.T("about.shadows"));
        Item(Loc.T("about.epsilon.title"), Loc.T("about.epsilon"));
        Item(Loc.T("about.speed.title"), Loc.T("about.speed"));
        Item(Loc.T("about.trail.title"), Loc.T("about.trail"));
        Item(Loc.T("about.integrator.title"), Loc.T("about.integrator"));
        Item(Loc.T("settings.chart"), Loc.T("about.chartSetting"));
        Item(Loc.T("settings.shadowTrails"), Loc.T("about.shadowTrails"));
        Item(Loc.T("settings.music"), Loc.T("about.music"));
        Item(Loc.T("settings.language"), Loc.T("about.language"));

        // ── Controls
        content.Add(Heading(Loc.T("about.controls"), k));
        content.Add(Paragraph(Loc.T("about.controlsText"), k));

        // ── Math
        content.Add(Heading(Loc.T("about.math"), k));
        content.Add(Paragraph(Loc.T("about.mathText"), k));

        // ── Comparison
        content.Add(Heading(Loc.T("about.kinds"), k));
        content.Add(Paragraph(Loc.T("about.kindsText"), k));

        // ── Music
        content.Add(Heading(Loc.T("about.musicTitle"), k));
        content.Add(Paragraph(Loc.T("about.musicText1"), k));
        content.Add(Paragraph(Loc.T("about.musicText2"), k));

        // ── Privacy
        content.Add(Heading(Loc.T("about.privacy"), k));
        content.Add(Paragraph(Loc.T("about.privacyText"), k));

        var close = new Button { Text = Loc.T("common.done"), Padding = new Thickness(18, 4), MinimumHeightRequest = 36, FontSize = 14 * k };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var bar = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            Padding = new Thickness(20, 12, 20, 4),
        };
        bar.Add(new Label { Text = Loc.T("about.title"), FontFamily = "OpenSansSemibold", FontSize = 17 * k, VerticalOptions = LayoutOptions.Center });
        bar.Add(close, 1);

        var root = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };
        root.Add(bar);
        root.Add(new ScrollView { Content = content }, 0, 1);
        Content = root;

        void Item(string title, string text)
        {
            content.Add(new Label { Text = title, FontFamily = "OpenSansSemibold", FontSize = 14 * k, Margin = new Thickness(0, 6 * k, 0, 0) });
            content.Add(new Label { Text = text, FontSize = 13 * k, TextColor = Secondary, LineHeight = 1.2 });
        }
    }

    private async Task OpenSupportAsync()
    {
        try { await Launcher.Default.OpenAsync(new Uri(SupportUrl)); }
        catch (Exception) { await DisplayAlertAsync(Loc.T("about.linkError"), SupportUrl, Loc.T("common.ok")); }
    }

    private static Label Heading(string text, double k) => new()
    {
        Text = text, FontFamily = "OpenSansSemibold", FontSize = 18 * k, TextColor = Accent, Margin = new Thickness(0, 18 * k, 0, 0),
    };

    private static Label Paragraph(string text, double k) => new() { Text = text, FontSize = 14 * k, LineHeight = 1.2, TextColor = Primary };

    private static Label Small(string text, double k) => new() { Text = text, FontSize = 12 * k, TextColor = Secondary };
}
