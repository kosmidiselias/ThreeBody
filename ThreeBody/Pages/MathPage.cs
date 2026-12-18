using ThreeBody.Core;

namespace ThreeBody.Pages;

/// <summary>The math behind one system: theory, sources, and the exact numbers the app starts from.</summary>
public sealed class MathPage : ContentPage
{
    private static readonly Color Primary = Color.FromArgb("#F2F5FF");
    private static readonly Color Secondary = Color.FromArgb("#9AA6C8");
    private static readonly Color Accent = Color.FromArgb("#4DD9FF");
    private static readonly Color FormulaFill = Color.FromArgb("#101830");

    public MathPage(Scenario scenario, int seed)
    {
        BackgroundColor = Color.FromArgb("#05070D");
        double k = DeviceInfo.Idiom == DeviceIdiom.Desktop ? 1.25 : 1;
        string mono = DeviceInfo.Platform == DevicePlatform.Android ? "monospace" : DeviceInfo.Platform == DevicePlatform.WinUI ? "Consolas" : "Menlo";

        var content = new VerticalStackLayout { Spacing = 6 * k, Padding = new Thickness(20, 8, 20, 32), MaximumWidthRequest = 720 * k };
        content.Add(new Label
        {
            Text = Loc.Title(scenario, seed),
            FontFamily = "OpenSansSemibold", FontSize = 24 * k, TextColor = Primary,
        });
        content.Add(new Label { Text = Loc.Description(scenario), FontSize = 13 * k, TextColor = Secondary, LineHeight = 1.2 });
        if (Loc.T("math.englishNote") is { Length: > 0 } note)
            content.Add(new Label { Text = note, FontSize = 12 * k, TextColor = Secondary, FontAttributes = FontAttributes.Italic, Margin = new Thickness(0, 4 * k, 0, 0) });

        foreach (var block in ScenarioMath.For(scenario, seed))
        {
            switch (block)
            {
                case MathHeading h:
                    content.Add(new Label { Text = h.Text, FontFamily = "OpenSansSemibold", FontSize = 18 * k, TextColor = Accent, Margin = new Thickness(0, 16 * k, 0, 0) });
                    break;
                case MathText t:
                    content.Add(new Label { Text = t.Text, FontSize = 14 * k, TextColor = Primary, LineHeight = 1.2 });
                    break;
                case MathFormula f:
                    content.Add(new Border
                    {
                        BackgroundColor = FormulaFill, StrokeThickness = 0, Padding = new Thickness(12, 10), Margin = new Thickness(0, 2),
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                        Content = new Label { Text = f.Text, FontSize = 15 * k, TextColor = Primary, HorizontalTextAlignment = TextAlignment.Center },
                    });
                    break;
                case MathLink link:
                    var linkLabel = new Label
                    {
                        FormattedText = new FormattedString
                        {
                            Spans =
                            {
                                new Span { Text = link.Citation, FontSize = 13 * k, TextColor = Primary },
                                new Span { Text = "\n" + link.Url, FontSize = 12 * k, TextColor = Accent, TextDecorations = TextDecorations.Underline },
                            },
                        },
                        LineHeight = 1.15, Margin = new Thickness(0, 2, 0, 4),
                    };
                    var tap = new TapGestureRecognizer();
                    tap.Tapped += async (_, _) =>
                    {
                        try { await Launcher.Default.OpenAsync(new Uri(link.Url)); }
                        catch (Exception) { /* no browser available */ }
                    };
                    linkLabel.GestureRecognizers.Add(tap);
                    SemanticProperties.SetHint(linkLabel, Loc.T("math.linkHint"));
                    content.Add(linkLabel);
                    break;
                case MathValues v:
                    var grid = new VerticalStackLayout { Spacing = 4 * k, Margin = new Thickness(0, 2) };
                    foreach (var (name, value) in v.Rows)
                    {
                        grid.Add(new Label
                        {
                            FormattedText = new FormattedString
                            {
                                Spans =
                                {
                                    new Span { Text = name + "  ", FontSize = 13 * k, TextColor = Secondary },
                                    new Span { Text = value, FontSize = 12.5 * k, TextColor = Primary, FontFamily = mono },
                                },
                            },
                            LineBreakMode = LineBreakMode.WordWrap,
                        });
                    }
                    content.Add(grid);
                    break;
            }
        }

        var close = new Button { Text = Loc.T("common.done"), Padding = new Thickness(18, 4), MinimumHeightRequest = 36, FontSize = 14 * k };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var bar = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            Padding = new Thickness(20, 12, 20, 4),
        };
        bar.Add(new Label { Text = Loc.T("math.title"), FontFamily = "OpenSansSemibold", FontSize = 17 * k, TextColor = Primary, VerticalOptions = LayoutOptions.Center });
        bar.Add(close, 1);

        var root = new Grid { RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)] };
        root.Add(bar);
        root.Add(new ScrollView { Content = content }, 0, 1);
        Content = root;
    }
}
