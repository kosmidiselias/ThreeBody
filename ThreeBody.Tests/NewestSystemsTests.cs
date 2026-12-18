using ThreeBody.Core;
using Xunit;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

/// <summary>The Kirkwood-gap asteroid, Lorenz-96 and the stadium billiard: the numbers their pages quote.</summary>
public class NewestSystemsTests(ITestOutputHelper output)
{
    private static double Lambda(DynamicalSystem sys, double t, double dt)
    {
        var est = new LyapunovEstimator(sys, new DormandPrince45(), 0);
        var integ = new DormandPrince45();
        for (double s = dt; s <= t + 1e-9; s += dt) { integ.AdvanceTo(sys, s, int.MaxValue); est.Advance(sys, int.MaxValue); }
        return est.Exponent;
    }

    [Fact]
    public void Stadium_is_chaotic_and_the_circle_is_not()
    {
        var ball = (StadiumBilliard)Scenarios.Get("stadium").Create();
        double stadium = Lambda(ball, 10_000, 0.05);
        double circle = Lambda(StadiumBilliard.Start(0, 1, 0.2, 0.1, Math.PI / 6), 10_000, 0.05);
        output.WriteLine($"λ stadium {stadium:F4}, circle {circle:F5}, bounces per unit {ball.Bounces / 10_000.0:F3}");
        Assert.InRange(stadium, 0.40, 0.47);
        Assert.True(Math.Abs(circle) < 0.005);
        Assert.InRange(ball.Bounces / 10_000.0, 0.44, 0.47);
        Assert.Equal(0.5, ball.Energy(), 12);
    }

    [Fact]
    public void Billiard_ball_stays_on_the_table_and_bounces_like_a_mirror()
    {
        var ball = StadiumBilliard.Start(1, 1, 0.3, -0.2, 1.0);
        int checks = 0;
        ball.FlowTo(2_000, b =>
        {
            double x = b.State[0], y = b.State[1];
            double cx = Math.Clamp(x, -1, 1);
            Assert.True((x - cx) * (x - cx) + y * y <= 1 + 1e-9, $"off the table at ({x}, {y})");
            checks++;
        });
        Assert.True(checks > 800);
        Assert.Equal(2_000, ball.Time, 9);
    }

    [Theory]
    [InlineData(1, 0, Math.PI / 2)]   // straight up into the corner where a straight wall meets a half-circle
    [InlineData(0, 0, 0.7853981633974483)]
    [InlineData(0, 0.999999999999, 0)] // grazing a straight wall: it then creeps round a half-circle in tiny chords
    [InlineData(0.5, 0.3, 0.6981317007977318)]
    public void Billiard_never_stalls_at_corners(double x, double y, double angle)
    {
        var ball = StadiumBilliard.Start(1, 1, x, y, angle);
        for (double t = 1; t <= 500; t++) ball.FlowTo(t, null);
        Assert.Equal(500, ball.Time, 9);
        Assert.True(ball.Bounces > 0);
        double cx = Math.Clamp(ball.State[0], -1, 1);
        Assert.True((ball.State[0] - cx) * (ball.State[0] - cx) + ball.State[1] * ball.State[1] <= 1 + 1e-12);
    }

    [Fact]
    public void Lorenz96_matches_its_published_exponent_and_measured_spread()
    {
        double lambda = Lambda(Lorenz96.Calm(0.01), 2_000, 0.05);
        output.WriteLine($"λ = {lambda:F4}");
        // Karimi & Paul (2010) and others: about 1.68 for K = 40, F = 8.
        Assert.InRange(lambda, 1.62, 1.75);

        var sys = Lorenz96.Calm(0.01);
        var integ = new DormandPrince45();
        integ.AdvanceTo(sys, 100, int.MaxValue);
        double sum = 0, sum2 = 0; long n = 0;
        for (double t = 100.1; t <= 20_100; t += 0.1)
        {
            integ.AdvanceTo(sys, t, int.MaxValue);
            foreach (var x in sys.State) { sum += x; sum2 += x * x; n++; }
        }
        double mean = sum / n, sd = Math.Sqrt(sum2 / n - mean * mean);
        output.WriteLine($"mean {mean:F4}, sd {sd:F4}");
        Assert.Equal(Lorenz96.ClimateSpread, sd, 1);
        Assert.Equal(2.34, mean, 1);
    }

    [Fact]
    public void Lorenz96_advection_conserves_energy()
    {
        var rng = new Random(3);
        var x = Enumerable.Range(0, Lorenz96.Sites).Select(_ => rng.NextDouble() * 10 - 3).ToArray();
        var dx = new double[x.Length];
        new Lorenz96(x).Derivative(x, dx);
        double dEdt = x.Zip(dx, (a, b) => a * b).Sum();
        double budget = Lorenz96.Forcing * x.Sum() - x.Sum(a => a * a);
        Assert.Equal(budget, dEdt, 9);
    }

    [Fact]
    public void Kirkwood_asteroid_sits_in_the_resonance_and_crosses_Mars()
    {
        Assert.Equal(2.50, KirkwoodGap.ResonanceA, 2);
        var sc = Scenarios.Get("kirkwood");
        var sys = (NBodySystem)sc.Create();
        // Jupiter's heliocentric orbit reproduces JPL's elements.
        var (a, e) = Elements(sys, 1, 1 + KirkwoodGap.JupiterMass);
        Assert.Equal(KirkwoodGap.JupiterA, a, 9);
        Assert.Equal(KirkwoodGap.JupiterE, e, 9);

        var exp = new ChaosExperiment(sc, new ExperimentSettings());
        double yr = 365.25 / SolarSystem.TimeUnitDays, crossed = double.NaN;
        for (double y = 10; y <= 14_000 && double.IsNaN(crossed); y += 10)
        {
            exp.RunUntil(y * yr, 10 * yr);
            var (aa, ea) = Elements((NBodySystem)exp.Primary.System, 2, 1);
            if (aa * (1 - ea) < KirkwoodGap.MarsAphelion) crossed = y;
        }
        output.WriteLine($"crosses Mars's orbit after {crossed} years; energy drift {exp.RelativeEnergyError:E1}");
        Assert.InRange(crossed, 12_300, 12_500);
        Assert.True(Math.Abs(exp.RelativeEnergyError) < 1e-7);
    }

    /// <summary>Heliocentric osculating semi-major axis and eccentricity of body <paramref name="i"/>.</summary>
    private static (double A, double E) Elements(NBodySystem s, int i, double mu)
    {
        int v = s.VelocityOffset, o = 3 * i;
        double x = s.State[o] - s.State[0], y = s.State[o + 1] - s.State[1];
        double vx = s.State[v + o] - s.State[v], vy = s.State[v + o + 1] - s.State[v + 1];
        double r = Math.Sqrt(x * x + y * y), h = x * vy - y * vx;
        double ex = vy * h / mu - x / r, ey = -vx * h / mu - y / r;
        return (1 / (2 / r - (vx * vx + vy * vy) / mu), Math.Sqrt(ex * ex + ey * ey));
    }
}
