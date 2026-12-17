using ThreeBody.Core;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

public class LorenzTests(ITestOutputHelper output)
{
    private static LorenzSystem Start() => (LorenzSystem)Scenarios.Get("lorenz").Create();

    [Fact]
    public void Starts_where_Lorenz_did_with_his_parameters()
    {
        var sys = Start();
        Assert.Equal([0.0, 1.0, 0.0], sys.State);
        Assert.Equal((10.0, 28.0, 8.0 / 3), (sys.Sigma, sys.Rho, sys.Beta));
        Assert.False(Scenarios.Get("lorenz").IsGravitational);
        Assert.DoesNotContain(Scenarios.Gravitational, s => s.Id == "lorenz");
    }

    [Fact]
    public void The_origin_and_both_wing_centres_are_fixed_points()
    {
        var sys = Start();
        var dy = new double[3];
        foreach (var (x, y, z) in new[] { (0.0, 0.0, 0.0), sys.FixedPoint(1), sys.FixedPoint(-1) })
        {
            sys.Derivative([x, y, z], dy);
            Assert.True(Math.Abs(dy[0]) + Math.Abs(dy[1]) + Math.Abs(dy[2]) < 1e-12, $"({x}, {y}, {z})");
        }
        Assert.Equal(-(10 + 1 + 8.0 / 3), sys.VolumeGrowthRate, 12);
    }

    [Fact]
    public void Paths_settle_on_a_bounded_two_winged_attractor()
    {
        var sys = Start();
        var dp = new DormandPrince45();
        dp.AdvanceTo(sys, 20, int.MaxValue); // the start (0, 1, 0) is off the attractor: let the transient die out
        var (cx, cy) = sys.ViewCenter();
        double maxX = 0, minZ = double.MaxValue, maxZ = 0, maxR = 0;
        int wingChanges = 0;
        double lastSign = Math.Sign(sys.State[0]);
        dp.AdvanceTo(sys, 520, int.MaxValue, s =>
        {
            var (x, z) = s.Position(0);
            maxX = Math.Max(maxX, Math.Abs(x));
            minZ = Math.Min(minZ, z);
            maxZ = Math.Max(maxZ, z);
            maxR = Math.Max(maxR, Math.Sqrt((x - cx) * (x - cx) + (z - cy) * (z - cy)));
            if (Math.Sign(x) != lastSign && x != 0) { wingChanges++; lastSign = Math.Sign(x); }
        });
        output.WriteLine($"|x| ≤ {maxX:F2}, z {minZ:F2}…{maxZ:F2}, farthest from centre {maxR:F2}, {wingChanges} wing changes");
        // Size used for framing and the 10 % threshold: |x| ≈ 19, z ≈ 3…46.
        Assert.InRange(maxX, 17, 21);
        Assert.InRange(maxZ - (sys.Rho - 1), 18, 22);
        Assert.InRange(sys.Rho - 1 - minZ, 20, 27);
        Assert.InRange(maxR, 0.8 * LorenzSystem.AttractorRadius, 1.15 * LorenzSystem.AttractorRadius);
        Assert.True(wingChanges > 100, "switches between the two wings over and over");
    }

    [Fact]
    public void Lyapunov_exponent_matches_the_known_value()
    {
        // The largest Lyapunov exponent for σ = 10, ρ = 28, β = 8/3 is about 0.906 (e.g. Sprott, Chaos and Time-Series Analysis, 2003).
        var exp = new ChaosExperiment(Scenarios.Get("lorenz"), new ExperimentSettings { Shadows = 4 });
        exp.RunUntil(500);
        output.WriteLine($"λ = {exp.Lyapunov.Exponent:F4}, prediction lost at t = {exp.DivergenceTime:F1}");
        Assert.InRange(exp.Lyapunov.Exponent, 0.86, 0.95);
    }

    [Fact]
    public void Shadows_diverge_but_stay_on_the_attractor()
    {
        // The contrast with gravity: in the Pythagorean problem a star leaves for good; here nothing ever leaves.
        var exp = new ChaosExperiment(Scenarios.Get("lorenz"), new ExperimentSettings { Shadows = 8 });
        exp.RunUntil(100);
        output.WriteLine($"prediction lost at t = {exp.DivergenceTime:F1}, separation now {exp.Separation:F1}");
        Assert.InRange(exp.DivergenceTime ?? double.NaN, 15, 40);
        Assert.True(exp.Separation > 1, "the shadows are scattered");
        var (cx, cy) = exp.Primary.System.ViewCenter();
        foreach (var s in exp.Shadows)
        {
            var (x, z) = s.System.Position(0);
            Assert.True(Math.Sqrt(x * x + (z - cy) * (z - cy)) < 1.15 * LorenzSystem.AttractorRadius, $"shadow at ({x:F1}, {z:F1})");
        }
        Assert.True(double.IsNaN(exp.RelativeEnergyError), "no energy to conserve");
    }

    [Fact]
    public void Symplectic_setting_falls_back_to_Runge_Kutta()
    {
        var exp = new ChaosExperiment(Scenarios.Get("lorenz"), new ExperimentSettings { Shadows = 2, Integrator = IntegratorKind.Yoshida });
        Assert.Equal(IntegratorKind.DormandPrince, exp.Settings.Integrator);
        exp.RunUntil(1);
        Assert.Equal(1, exp.Time, 9);
        Assert.All(exp.Shadows, s => Assert.Equal(exp.Time, s.Time, 12));
    }

    [Fact]
    public void Every_system_has_a_math_page_and_Lorenz_gets_its_own()
    {
        foreach (var s in Scenarios.All) Assert.NotEmpty(ScenarioMath.For(s, 7));
        var text = string.Join("\n", ScenarioMath.For(Scenarios.Get("lorenz"), 0).Select(b => b switch
        {
            MathHeading h => h.Text, MathText t => t.Text, MathFormula f => f.Text,
            MathValues v => string.Join("; ", v.Rows.Select(r => $"{r.Name} = {r.Value}")), _ => "",
        }));
        output.WriteLine(text);
        Assert.Contains("dx/dt = σ (y − x)", text);
        Assert.DoesNotContain("Newton", text);
        Assert.Contains("= -13.6667", text);   // divergence −(σ + 1 + β)
        Assert.Contains("24.7368", text);    // ρ where the two rolls lose stability
    }
}
