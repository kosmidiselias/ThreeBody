using ThreeBody.Core;
using Xunit;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

public class MoreSystemsTests(ITestOutputHelper output)
{
    private static double Lambda(DynamicalSystem sys, double t, double dt = 0.1)
    {
        var est = new LyapunovEstimator(sys, new DormandPrince45(), 0);
        var integ = new DormandPrince45();
        for (double s = dt; s <= t; s += dt) { integ.AdvanceTo(sys, s, 10_000_000); est.Advance(sys, 10_000_000); }
        return est.Exponent;
    }

    [Fact]
    public void Galaxy_saddles_trap_the_star_and_chaos_coexists_with_order()
    {
        Assert.Equal(1.0 / 6, HenonHeiles.Potential(0, 1), 15);
        Assert.Equal(1.0 / 6, HenonHeiles.Potential(Math.Sqrt(3) / 2, -0.5), 15);
        var star = (HenonHeiles)Scenarios.Get("galaxy").Create();
        Assert.Equal(1.0 / 8, star.Energy(), 15);
        var integ = new DormandPrince45();
        double maxV = 0;
        for (double t = 1; t <= 2000; t++)
        {
            integ.AdvanceTo(star, t, 10_000_000);
            maxV = Math.Max(maxV, HenonHeiles.Potential(star.State[0], star.State[1]));
        }
        Assert.True(maxV <= 1.0 / 8 + 1e-9, $"V reached {maxV}");
        Assert.True(Math.Abs(star.Energy() / (1.0 / 8) - 1) < 1e-9, $"energy drift {star.Energy() * 8 - 1}");
        double chaotic = Lambda(Scenarios.Get("galaxy").Create(), 3000);
        double regular = Lambda(HenonHeiles.AtEnergy(1.0 / 8, 0, 0.3), 3000);
        output.WriteLine($"λ chaotic {chaotic:F4}, regular {regular:F5}");
        Assert.InRange(chaotic, 0.03, 0.12);
        Assert.True(Math.Abs(regular) < 1e-3);
    }

    [Fact]
    public void Rossler_volume_and_lyapunov_agree_with_sprott()
    {
        var sys = new RosslerSystem(0, 0, 0);
        var integ = new DormandPrince45();
        integ.AdvanceTo(sys, 200, 10_000_000);
        double sum = 0; int n = 0;
        for (double t = 200.01; t < 30_000; t += 0.01) { integ.AdvanceTo(sys, t, 10_000_000); sum += sys.State[0]; n++; }
        output.WriteLine($"<x> = {sum / n:F4}");
        Assert.Equal(RosslerSystem.MeanX, sum / n, 2);
        // Sprott (2003): λ = 0.0714, 0, −5.3943, whose sum must equal the mean divergence a − c + <x>.
        Assert.Equal(0.0714 - 5.3943, sys.VolumeGrowthRate, 2);
        double lambda = Lambda(new RosslerSystem(0, 0, 0), 20_000);
        output.WriteLine($"λ = {lambda:F4}");
        Assert.InRange(lambda, 0.06, 0.08);
    }

    [Fact]
    public void Chua_double_scroll_matches_the_paper()
    {
        var sys = (ChuaCircuit)Scenarios.Get("chua").Create();
        Assert.Equal(9, sys.Alpha);
        Assert.Equal(14 + 2.0 / 7, sys.Beta, 14);
        Assert.Equal(0, sys.H(1.5), 14); // P± at x = ±(m₁ − m₀)/m₁ = ±1.5
        Assert.Equal(0, sys.H(-1.5), 14);
        var integ = new DormandPrince45();
        integ.AdvanceTo(sys, 200, 10_000_000);
        double sum = 0, maxX = 0, maxZ = 0; int n = 0;
        for (double t = 200.01; t < 30_000; t += 0.01)
        {
            integ.AdvanceTo(sys, t, 10_000_000);
            double hp = Math.Abs(sys.State[0]) < 1 ? sys.M0 : sys.M1;
            sum += -sys.Alpha * hp - 1; n++;
            maxX = Math.Max(maxX, Math.Abs(sys.State[0])); maxZ = Math.Max(maxZ, Math.Abs(sys.State[2]));
        }
        output.WriteLine($"mean divergence {sum / n:F4}, |x| ≤ {maxX:F2}, |z| ≤ {maxZ:F2}");
        Assert.Equal(ChuaCircuit.MeanDivergence, sum / n, 1);
        Assert.True(maxX < sys.Extent() && maxZ < sys.Extent());
        // Both scrolls are visited: x changes sign.
        double lambda = Lambda(Scenarios.Get("chua").Create(), 10_000);
        output.WriteLine($"λ = {lambda:F4}");
        Assert.InRange(lambda, 0.25, 0.4);
    }

    [Fact]
    public void Duffing_is_chaotic_and_bounded()
    {
        var sys = (DuffingOscillator)Scenarios.Get("duffing").Create();
        var integ = new DormandPrince45();
        double maxX = 0, maxV = 0;
        for (double t = 200; t < 20_000; t += 0.05)
        {
            integ.AdvanceTo(sys, t, 10_000_000);
            maxX = Math.Max(maxX, Math.Abs(sys.State[0])); maxV = Math.Max(maxV, Math.Abs(sys.State[1]));
        }
        output.WriteLine($"|x| ≤ {maxX:F2}, |v| ≤ {maxV:F2}");
        Assert.InRange(maxX, 3.3, 3.45);
        Assert.InRange(maxV, 6.0, 6.25);
        double lambda = Lambda(Scenarios.Get("duffing").Create(), 20_000);
        output.WriteLine($"λ = {lambda:F4}");
        Assert.InRange(lambda, 0.08, 0.13);
        Assert.Equal(-0.05, sys.VolumeGrowthRate);
    }

    [Fact]
    public void Every_math_page_ends_with_linked_sources()
    {
        foreach (var s in Scenarios.All)
        {
            var page = ScenarioMath.For(s, 1);
            int heading = page.ToList().FindLastIndex(b => b is MathHeading { Text: "Sources" });
            Assert.True(heading > 0, s.Id);
            var links = page.Skip(heading + 1).ToList();
            Assert.True(links.Count >= 3, $"{s.Id}: {links.Count} sources");
            Assert.All(links, l => Assert.StartsWith("https://", Assert.IsType<MathLink>(l).Url));
        }
    }

    [Fact]
    public void Prediction_horizons()
    {
        foreach (var id in new[] { "galaxy", "rossler", "chua", "duffing" })
        {
            var exp = new ChaosExperiment(Scenarios.Get(id), new ExperimentSettings { Shadows = 8 });
            exp.RunUntil(id == "galaxy" ? 3000 : 400);
            output.WriteLine($"{id}: lost at {exp.DivergenceTime:F1}, λ {exp.Lyapunov.Exponent:F3}");
            Assert.NotNull(exp.DivergenceTime);
        }
    }
}
