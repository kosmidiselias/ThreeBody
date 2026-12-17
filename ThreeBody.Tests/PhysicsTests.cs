using ThreeBody.Core;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

public class PhysicsTests(ITestOutputHelper output)
{
    private static NBodySystem Run(string scenario, double t, IntegratorKind kind = IntegratorKind.DormandPrince, double step = 1e-3)
    {
        var sys = Scenarios.Get(scenario).CreateBodies();
        var integrator = Integrators.Create(kind, step);
        Assert.True(integrator.AdvanceTo(sys, t, int.MaxValue));
        return sys;
    }

    private static double PositionDistance(NBodySystem a, NBodySystem b) => NBodySystem.PositionSeparation(a, b);

    [Fact]
    public void Every_scenario_starts_at_rest_in_the_centre_of_mass_frame()
    {
        foreach (var s in Scenarios.Gravitational)
        {
            var sys = s.CreateBodies(7);
            var (cx, cy, cz) = sys.CenterOfMass();
            var (px, py, pz) = sys.Momentum();
            Assert.True(Math.Abs(cx) + Math.Abs(cy) + Math.Abs(cz) < 1e-12, s.Id);
            Assert.True(Math.Abs(px) + Math.Abs(py) + Math.Abs(pz) < 1e-12, s.Id);
            Assert.True(sys.Energy() < 0, $"{s.Id} should be bound");
        }
    }

    [Fact]
    public void Figure_eight_returns_to_its_start_after_one_period()
    {
        var s = Scenarios.Get("figure8");
        var start = s.CreateBodies();
        var end = Run("figure8", s.Period!.Value);
        double d = PositionDistance(start, end);
        output.WriteLine($"figure-8 return error {d:E2}");
        // Refined initial conditions close to ~1e-13 at rtol 1e-14; the app integrates at 1e-12.
        Assert.True(d < 1e-9, $"return error {d}");
    }

    [Theory]
    [InlineData("butterfly")]
    [InlineData("moth")]
    [InlineData("yinyang")]
    [InlineData("goggles")]
    [InlineData("dragonfly")]
    public void Suvakov_orbits_close_after_one_period(string id)
    {
        var s = Scenarios.Get(id);
        var start = s.CreateBodies();
        var end = Run(id, s.Period!.Value);
        double d = PositionDistance(start, end);
        output.WriteLine($"{id} return error {d:E2}");
        // Refined initial conditions: the orbit closes to ~1e-11 at rtol 1e-13; the app integrates at 1e-12.
        Assert.True(d < 1e-7, $"return error {d}");
    }

    [Fact]
    public void Lagrange_triangle_keeps_its_shape_for_one_turn()
    {
        var s = Scenarios.Get("lagrange");
        var start = s.CreateBodies();
        var end = Run("lagrange", s.Period!.Value);
        double d = PositionDistance(start, end);
        output.WriteLine($"lagrange return error {d:E2}");
        Assert.True(d < 1e-6, $"return error {d}");
        // Halfway round each star is at the far end of its ellipse: r = a(1 + e) = 1.5, three times the start.
        var half = Run("lagrange", s.Period!.Value / 2);
        var (x, y) = half.Position(0);
        Assert.InRange(Math.Sqrt(x * x + y * y), 1.5 - 1e-6, 1.5 + 1e-6);
    }

    [Fact]
    public void Adaptive_integrator_conserves_energy_and_angular_momentum_through_close_encounters()
    {
        var start = Scenarios.Get("pythagorean").CreateBodies();
        var end = Run("pythagorean", 30);
        double dE = Math.Abs((end.Energy() - start.Energy()) / start.Energy());
        double dL = Math.Abs(end.AngularMomentum() - start.AngularMomentum());
        output.WriteLine($"pythagorean t=30: dE/E {dE:E2}, dL {dL:E2}");
        Assert.True(dE < 1e-8, $"energy error {dE}");
        Assert.True(dL < 1e-7, $"angular momentum error {dL}");
    }

    [Fact]
    public void Symplectic_integrator_keeps_energy_bounded_on_a_smooth_orbit()
    {
        var start = Scenarios.Get("figure8").CreateBodies();
        var end = Run("figure8", 60, IntegratorKind.Yoshida, 1e-3);
        double dE = Math.Abs((end.Energy() - start.Energy()) / start.Energy());
        output.WriteLine($"yoshida figure-8 t=60: dE/E {dE:E2}");
        Assert.True(dE < 1e-9, $"energy error {dE}");
        Assert.Equal(60, end.Time, 9);
    }

    [Fact]
    public void Pythagorean_problem_ends_with_the_lightest_star_escaping()
    {
        var end = Run("pythagorean", 90);
        var (cx, cy, _) = end.CenterOfMass();
        double Dist(int i) { var (x, y) = end.Position(i); return Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)); }
        var (x1, y1) = end.Position(1);
        var (x2, y2) = end.Position(2);
        double binary = Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
        output.WriteLine($"t=90: mass-3 star at {Dist(0):F2}, 4-5 binary separation {binary:F2}");
        Assert.True(Dist(0) > 5, "the mass-3 star should have escaped");
        Assert.True(binary < 1, "masses 4 and 5 should form a tight binary");
    }
}
