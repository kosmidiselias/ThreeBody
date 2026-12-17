using ThreeBody.Core;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

/// <summary>The spacecraft (restricted three-body problem), Hyperion's spin and the double pendulum.</summary>
public class NewSystemsTests(ITestOutputHelper output)
{
    private static T Run<T>(T sys, double t, double rtol = 1e-13) where T : DynamicalSystem
    {
        new DormandPrince45(rtol, rtol * 1e-2, 0.002).AdvanceTo(sys, t, int.MaxValue);
        return sys;
    }

    // ── Spacecraft

    [Fact]
    public void Arenstorf_published_orbit_closes_with_his_mass_ratio()
    {
        // The integrator test problem of Hairer, Nørsett & Wanner: returns to its start after the published period.
        var sys = new RestrictedThreeBody(Scenarios.ArenstorfMu, Scenarios.EarthMoonDistanceKm, Scenarios.ArenstorfX, 0, 0, Scenarios.ArenstorfVy);
        var start = (double[])sys.State.Clone();
        Run(sys, Scenarios.ArenstorfPeriod, 1e-14);
        double err = Math.Sqrt(Enumerable.Range(0, 6).Sum(i => (sys.State[i] - start[i]) * (sys.State[i] - start[i])));
        output.WriteLine($"closure {err:e2}");
        Assert.True(err < 1e-8, $"closure {err}");
    }

    [Fact]
    public void Spacecraft_orbit_for_todays_mass_ratio_closes_and_keeps_Jacobi_constant()
    {
        var sys = (RestrictedThreeBody)Scenarios.Get("spacecraft").Create();
        Assert.Equal(SolarSystem.GmMoon / (SolarSystem.GmEarth + SolarSystem.GmMoon), sys.Mu, 15);
        var start = (double[])sys.State.Clone();
        double c0 = sys.JacobiConstant();
        Run(sys, Scenarios.SpacecraftPeriod, 1e-14);
        double err = Math.Sqrt(Enumerable.Range(0, 6).Sum(i => (sys.State[i] - start[i]) * (sys.State[i] - start[i])));
        output.WriteLine($"closure {err:e2}, ΔC {sys.JacobiConstant() - c0:e2}, period {Scenarios.SpacecraftPeriod * Scenarios.EarthMoonTimeUnitDays:F3} d");
        Assert.True(err < 1e-8, $"closure {err}");
        Assert.True(Math.Abs(sys.JacobiConstant() - c0) < 1e-11);
        Assert.False(sys.Crashed);
    }

    [Fact]
    public void Lagrange_points_are_equilibria()
    {
        var sys = (RestrictedThreeBody)Scenarios.Get("spacecraft").Create();
        var ds = new double[6];
        foreach (var (x, y) in sys.LagrangePoints)
        {
            sys.Derivative([x, y, 0, 0, 0, 0], ds);
            Assert.True(Math.Abs(ds[3]) + Math.Abs(ds[4]) < 1e-12, $"({x}, {y}): {ds[3]}, {ds[4]}");
        }
        // L1 is about 58,000 km from the Moon's centre, L2 about 64,500 km beyond it.
        double km = sys.DistanceKm;
        Assert.InRange((1 - sys.Mu - sys.LagrangePoints[0].X) * km, 57000, 59000);
        Assert.InRange((sys.LagrangePoints[1].X - 1 + sys.Mu) * km, 63500, 65500);
    }

    [Fact]
    public void Time_unit_gives_a_lunar_month_close_to_the_real_one()
    {
        // Kepler's third law with the DE441 masses and the mean distance: 27.28 days (real sidereal month 27.32).
        Assert.InRange(2 * Math.PI * Scenarios.EarthMoonTimeUnitDays, 27.2, 27.35);
    }

    // ── Hyperion

    [Fact]
    public void Kepler_solver_satisfies_Keplers_equation_and_second_law()
    {
        const double e = Scenarios.HyperionEccentricity;
        for (double m = -7; m < 7; m += 0.37)
        {
            var (r, f) = Kepler.Solve(m, e);
            // r from the true anomaly must match the conic r = (1 − e²)/(1 + e cos f)
            Assert.Equal((1 - e * e) / (1 + e * Math.Cos(f)), r, 12);
            // f stays on the same turn as M: the equation of the centre, f − M ≈ 2e sin M + (5/4)e² sin 2M + …
            Assert.True(Math.Abs(f - m) < 2 * e + 1.25 * e * e + e * e * e, $"M {m} f {f}");
        }
    }

    [Fact]
    public void Hyperion_uses_measured_values_and_its_spin_is_chaotic()
    {
        var sys = (HyperionSpin)Scenarios.Get("hyperion").Create();
        Assert.Equal(3 * (0.474 - 0.314) / 0.542, sys.Omega0Squared, 12);
        Assert.Equal(0.1230061, sys.E);
        var exp = new ChaosExperiment(Scenarios.Get("hyperion"), new ExperimentSettings { Shadows = 8, MaxStepsPerAdvance = 1_000_000 });
        exp.RunUntil(300, 0.1);
        double lyapunovDays = Scenarios.HyperionPeriodDays / (2 * Math.PI) / exp.Lyapunov.Exponent;
        output.WriteLine($"λ = {exp.Lyapunov.Exponent:F4}/unit, Lyapunov time {lyapunovDays:F1} d, lost at {exp.DivergenceTime}");
        Assert.NotNull(exp.DivergenceTime);
        Assert.InRange(lyapunovDays, 15, 60);
    }

    [Fact]
    public void Hyperion_spinning_fast_is_regular()
    {
        // Above the chaotic zone (spin rates ~0.7 … 2.5 turns per orbit) the spin is regular: λ → 0.
        var sys = new HyperionSpin(Scenarios.HyperionEccentricity, Scenarios.HyperionOmega0Squared, 0, 3.0);
        var est = new LyapunovEstimator(sys, new DormandPrince45(), 0);
        var integ = new DormandPrince45();
        for (double t = 0.1; t <= 1500; t += 0.1) { integ.AdvanceTo(sys, t, 1_000_000); est.Advance(sys, 1_000_000); }
        Assert.True(Math.Abs(est.Exponent) < 0.01, $"λ {est.Exponent}");
    }

    // ── Double pendulum

    [Fact]
    public void Small_swings_follow_the_normal_modes()
    {
        // In-phase mode for equal masses and rods: θ₂ = √2 θ₁, period 2π / √((g/l)(2 − √2)).
        const double a = 1e-4;
        var sys = new DoublePendulum(a, Math.Sqrt(2) * a);
        double period = 2 * Math.PI / Math.Sqrt(DoublePendulum.StandardGravity * (2 - Math.Sqrt(2)));
        Run(sys, period);
        Assert.Equal(a, sys.State[0], 9);
        Assert.Equal(Math.Sqrt(2) * a, sys.State[1], 9);
        Assert.InRange(period, 2.62, 2.63);
    }

    [Fact]
    public void Pendulum_conserves_energy_and_is_chaotic()
    {
        var exp = new ChaosExperiment(Scenarios.Get("pendulum"), new ExperimentSettings { Shadows = 8, MaxStepsPerAdvance = 1_000_000 });
        Assert.Equal(3 * DoublePendulum.StandardGravity, exp.InitialEnergy, 12);
        exp.RunUntil(60);
        output.WriteLine($"λ = {exp.Lyapunov.Exponent:F3}/s, lost at {exp.DivergenceTime:F2} s, drift {exp.RelativeEnergyError:e2}");
        Assert.True(exp.RelativeEnergyError < 1e-9);
        Assert.InRange(exp.DivergenceTime ?? double.NaN, 10, 45);
        Assert.InRange(exp.Lyapunov.Exponent, 0.5, 1.5);
    }

    [Fact]
    public void Every_system_has_a_math_page()
    {
        foreach (var s in Scenarios.All)
            Assert.NotEmpty(ScenarioMath.For(s, 1));
    }
}
