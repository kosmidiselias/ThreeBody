using ThreeBody.Core;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

public class ChaosTests(ITestOutputHelper output)
{
    private ChaosExperiment Run(string id, double t, IntegratorKind kind = IntegratorKind.DormandPrince)
    {
        var exp = new ChaosExperiment(Scenarios.Get(id), new ExperimentSettings { Shadows = 4, Integrator = kind });
        exp.RunUntil(t);
        output.WriteLine($"{id} t={exp.Time:F1}: separation {exp.Separation:E2}, λ {exp.Lyapunov.Exponent:F3}, " +
                         $"diverged at {exp.DivergenceTime?.ToString("F1") ?? "-"}, dE/E {exp.RelativeEnergyError:E1}");
        return exp;
    }

    [Theory]
    [InlineData("pythagorean", 80)]
    [InlineData("random", 60)]
    public void Chaotic_systems_lose_predictability(string id, double t)
    {
        var exp = Run(id, t);
        Assert.NotNull(exp.DivergenceTime);
        Assert.True(exp.Lyapunov.Exponent > 0.1, $"λ = {exp.Lyapunov.Exponent}");
    }

    [Theory]
    [InlineData("butterfly", 300)]
    [InlineData("lagrange", 150)]
    public void Unstable_periodic_orbits_eventually_break_up(string id, double limit)
    {
        // Stop at the break-up: the close encounters that follow are slow to integrate and prove nothing more.
        var exp = new ChaosExperiment(Scenarios.Get(id), new ExperimentSettings { Shadows = 4 });
        while (exp.DivergenceTime is null && exp.Time < limit) exp.RunUntil(exp.Time + 1);
        output.WriteLine($"{id}: prediction lost at t = {exp.DivergenceTime?.ToString("F1") ?? "-"}, λ {exp.Lyapunov.Exponent:F3}");
        Assert.NotNull(exp.DivergenceTime);
    }

    [Theory]
    [InlineData("figure8", 60)]
    [InlineData("sunearthmoon", 60)]
    public void Regular_systems_stay_predictable(string id, double t)
    {
        var exp = Run(id, t);
        Assert.Null(exp.DivergenceTime);
        Assert.True(exp.Separation < 1e-5, $"separation {exp.Separation}");
    }

    [Fact]
    public void Shadows_stay_in_step_with_the_main_system()
    {
        foreach (var kind in new[] { IntegratorKind.DormandPrince, IntegratorKind.Yoshida })
        {
            var exp = Run("figure8", 3.3, kind);
            Assert.All(exp.Shadows, s => Assert.Equal(exp.Time, s.Time, 12));
        }
    }

    [Fact]
    public void History_is_decimated_instead_of_growing_forever()
    {
        var exp = new ChaosExperiment(Scenarios.Get("figure8"), new ExperimentSettings { Shadows = 1 });
        exp.RunUntil(200, chunk: 0.02);
        Assert.InRange(exp.History.Count, 100, 4000);
        Assert.True(exp.History.Zip(exp.History.Skip(1)).All(p => p.First.T < p.Second.T));
    }

    [Fact]
    public void Trails_record_the_path()
    {
        var exp = Run("figure8", 6.3);
        var trail = exp.Primary.Trails[0];
        Assert.True(trail.Count > 500, $"{trail.Count} points");
        var (x, y) = exp.Primary.System.Position(0);
        var last = trail.Last;
        Assert.True(Math.Abs(last.X - x) + Math.Abs(last.Y - y) < 0.01);
    }
}
