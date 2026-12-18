using ThreeBody.Core;

namespace ThreeBody.Pages;

/// <summary>What the app shows, what every reading and setting means, where the math comes from, and how to get help.</summary>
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
            Text = $"Version {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString}) · by kosmilab",
            FontSize = 13 * k, TextColor = Secondary,
        });
        content.Add(Paragraph(
            "Three stars pulled together by Newton's law of gravity. There is no practical formula for where they will be, so " +
            "the app works it out step by step, very precisely. Some systems repeat forever. Others are chaotic: a change in " +
            "the starting position of one part in a hundred million grows until it decides everything. This app lets you " +
            "watch that happen.", k));

        var support = new Button { Text = "Get support or report a problem", Margin = new Thickness(0, 6 * k, 0, 0), FontSize = 14 * k };
        support.Clicked += async (_, _) => await OpenSupportAsync();
        content.Add(support);
        content.Add(Small("Opens the project's issues page on GitHub.", k));

        // ── Readouts
        content.Add(Heading("The readings at the top", k));
        content.Add(Small("The ⓘ button shows or hides them.", k));
        Item("t and speed",
            "Time inside the simulation, in the system's own units (gravitational constant G = 1), or in days and years for " +
            "the Sun, Earth and Moon. Speed is how much of that time passes each second. For a periodic orbit the period is shown too. \"Slow motion\" means the stars are so close " +
            "that the integrator needs very small steps and can't keep up in real time.");
        Item("Lyapunov exponent λ",
            "How fast small errors grow: they are multiplied by e (about 2.7) every 1/λ time units. It is measured with a hidden " +
            "twin system started 10⁻⁸ away and rescaled after every frame. λ near 0 means regular motion; clearly positive means " +
            "chaos. It is an average over the run, so it needs a while to settle.");
        Item("Shadows apart",
            "Shadows are faint copies of the system that start a tiny distance ε away. This is their typical distance from the real " +
            "system now, next to the distance they started at. For Hyperion it is the angle between their long axes.");
        Item("Prediction lost",
            "The moment the shadows are off by more than 10 % of the system's size. A forecast made with the starting position " +
            "known to within ε is no longer useful after this. \"Still predictable\" means it hasn't happened yet.");
        Item("Energy drift",
            "Total energy should never change. The drift shows how far the computer's answer has strayed from that, which is a " +
            "check on the accuracy of the calculation. For the spacecraft the conserved quantity is Jacobi's constant (energy " +
            "seen from the frame that turns with Earth and the Moon). Hyperion has none: Saturn's tide keeps changing its spin's " +
            "energy. The Lorenz, Rössler, Chua and driven-spring systems have no energy either; instead the line shows how fast " +
            "they squeeze every blob of starting states (Lorenz by e every 0.073 time units), which is why they have attractors.");
        Item("Chart",
            "Separation of the shadows over time on a logarithmic scale. Chaos appears as a straight rising line; the dashed line " +
            "is the 10 % limit, and the thin line is the growth λ predicts.");

        // ── Settings
        content.Add(Heading("Settings", k));
        Item("Shadows",
            "How many perturbed copies to run next to the real system (0–24). In each one, a star starts ε away from where it " +
            "really is, each time in a different direction. More shadows give a better average but cost more battery. Changing it restarts the run.");
        Item("Starting offset ε",
            "How far the shadows start from the real system, from 10⁻¹⁴ to 10⁻². In chaos, each step of 10× smaller ε buys the same " +
            "extra amount of predictable time, so a perfect measurement still runs out soon. Changing it restarts the run.");
        Item("Speed",
            "How much simulated time passes each second, from ×0.1 to ×20 (for the Sun, Earth and Moon, ×1 is 58 days a second). The same as the ◀◀ and ▶▶ buttons. It changes only how fast " +
            "you watch, not the result.");
        Item("Trail length",
            "How much of each star's past path is drawn. Off draws only the stars.");
        Item("Integrator",
            "The method that advances the stars in time. Adaptive Runge–Kutta (Dormand–Prince 5(4), tolerance 10⁻¹²) takes " +
            "tiny steps during close passes and is the precise choice. Symplectic (Yoshida 4th order, fixed step 0.001) is " +
            "faster and keeps energy steady over long times, but it is less accurate when stars pass very close. " +
            "Changing it restarts the run. It applies to the systems of stars; every other system always uses Runge–Kutta.");
        Item("Separation chart", "Shows or hides the chart.");
        Item("Shadow trails", "Draws the recent paths of the shadows, so you can see them peel away from the real stars.");
        Item("Music of the spheres", "Turns the background music on or off (it also follows the silent switch).");

        // ── Controls
        content.Add(Heading("Controls", k));
        content.Add(Paragraph(
            "Tap the system's name to choose another one. ⏸ pauses, ↻ restarts (a random system gets a new set of stars), " +
            "◀◀ and ▶▶ change the speed. Drag to move the view, pinch or scroll to zoom, tap a star, craft or bob to follow it, and " +
            "double-tap to go back to the automatic view. While you follow a body, the others' paths are drawn as seen from " +
            "it: follow Earth to see the Moon's orbit around it.", k));

        // ── Systems
        content.Add(Heading("The systems", k));
        foreach (var s in Scenarios.All)
        {
            string kind = s.Behaviour switch
            {
                Behaviour.Regular => "regular",
                Behaviour.Unstable => "unstable periodic",
                Behaviour.Attractor => "chaotic attractor, for comparison",
                _ => "chaotic",
            };
            Item($"{s.Name} ({kind})", s.Description);
        }

        // ── Math
        content.Add(Heading("The math is real", k));
        content.Add(Paragraph(
            "Nothing on screen is animated by hand: every position comes from solving the equations of motion (Newton's, for " +
            "the stars, as point masses in three dimensions). The Sun, Earth and Moon start from NASA JPL's measured positions, velocities and masses " +
            "(ephemeris DE441, 1 January 2000); the app's tests check that after ten years the Earth–Moon distance still " +
            "matches JPL to within a kilometre. The other systems use the published starting conditions: Lagrange (1772), " +
            "Burrau's Pythagorean problem (1913), the figure-eight of Chenciner and Montgomery (2000) and the orbits found by " +
            "Šuvakov and Dmitrašinović (2013). Published values are rounded (to 8 and 6 digits), which leaves the periodic " +
            "orbits slightly open, so they were refined within that rounding until each one closes to 10⁻¹⁰ or better. The " +
            "spacecraft uses Arenstorf's orbit (1963), re-solved for today's Earth/Moon mass ratio from JPL; Hyperion uses the " +
            "model of Wisdom, Peale and Mignard (1984) with its JPL orbit and Cassini-based moments of inertia; the double " +
            "pendulum uses standard gravity, 9.80665 m/s². The galaxy, Rössler, Chua and driven-spring systems use the equations " +
            "and values of their published papers. The ∑ button shows the equations and numbers for each one, and ends with " +
            "its sources: tap one to open it.", k));

        // ── Comparison
        content.Add(Heading("Two kinds of chaos", k));
        content.Add(Paragraph(
            "Chaos was discovered in the three-body problem: Poincaré found it around 1890. Lorenz found it again in 1963 in a " +
            "weather model, which gave us the \"butterfly effect\". Both blow small errors up exponentially, and the app measures " +
            "them the same way. The difference is what happens next. Gravity keeps energy and phase-space volume, so the stars " +
            "have nothing to settle onto: they wander, and a star can be thrown out for good. The Lorenz system loses volume, so " +
            "every path is drawn onto the same strange attractor and the shadows, however far apart, stay on its two wings. " +
            "(The Butterfly I orbit is named for its shape, not for Lorenz.) The double pendulum is the everyday version: " +
            "no stars, just Newton's laws, energy kept, and a forecast good for about twenty seconds. The star in a galaxy shows " +
            "both kinds of orbit side by side: below a certain energy stars move regularly, above it most turn chaotic. Rössler's " +
            "attractor, Chua's electronic circuit and Ueda's driven spring are more attractors like Lorenz's, each found in a " +
            "different corner of science.", k));

        // ── Music
        content.Add(Heading("The music", k));
        content.Add(Paragraph(
            "The background music is the real Solar System from 1 January 2000, played the way Johannes Kepler imagined " +
            "in Harmonices Mundi (1619): each planet, Mercury to Saturn, sings a tone proportional to its angular speed " +
            "around the Sun, rising as it nears the Sun and falling as it moves away, moved by whole octaves into hearing " +
            "range. A soft bell rings whenever a planet passes perihelion. Orbits are JPL's Keplerian elements. The " +
            "intervals are Kepler's own: Earth swings by a semitone (16:15), Mars by nearly a fifth, Jupiter a minor " +
            "third, Saturn a major third.", k));
        content.Add(Paragraph(
            "It is shaped to relax, following research on music and the body: it swells and ebbs every 10 seconds, about " +
            "six times a minute, because crescendos raise heart rate and breathing and decrescendos lower them, and " +
            "10-second phrases fall in step with the body's own slow 0.1 Hz rhythm (Bernardi et al., Circulation 2009). " +
            "It changes slowly (a year lasts 3 minutes), stays low and soft, and rests on a consonant chord, the features " +
            "reviews link with lower stress. It is tuned to A = 432 Hz; the evidence for that is weak (one small trial " +
            "found a slightly larger heart-rate drop than 443 Hz, not a significant difference), so it is used only as " +
            "the reference pitch. No binaural beats: their evidence is mixed and they need headphones.", k));

        // ── Privacy
        content.Add(Heading("Privacy", k));
        content.Add(Paragraph("The app collects nothing and needs no network. Your settings stay on this device.", k));

        var close = new Button { Text = "Done", Padding = new Thickness(18, 4), MinimumHeightRequest = 36, FontSize = 14 * k };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var bar = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            Padding = new Thickness(20, 12, 20, 4),
        };
        bar.Add(new Label { Text = "About", FontFamily = "OpenSansSemibold", FontSize = 17 * k, VerticalOptions = LayoutOptions.Center });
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
        catch (Exception) { await DisplayAlertAsync("Couldn't open the link", SupportUrl, "OK"); }
    }

    private static Label Heading(string text, double k) => new()
    {
        Text = text, FontFamily = "OpenSansSemibold", FontSize = 18 * k, TextColor = Accent, Margin = new Thickness(0, 18 * k, 0, 0),
    };

    private static Label Paragraph(string text, double k) => new() { Text = text, FontSize = 14 * k, LineHeight = 1.2, TextColor = Primary };

    private static Label Small(string text, double k) => new() { Text = text, FontSize = 12 * k, TextColor = Secondary };
}
