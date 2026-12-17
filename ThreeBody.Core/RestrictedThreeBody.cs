namespace ThreeBody.Core;

/// <summary>
/// The circular restricted three-body problem: a spacecraft too light to pull on anything, moving under Earth and the
/// Moon, which circle their common centre of mass. Seen in the frame that turns with them (Earth at (−μ, 0), the Moon
/// at (1 − μ, 0)), with the Earth–Moon distance as the unit of length and 1/n (n = their angular speed) as the unit of
/// time, the craft obeys
///   ẍ − 2ẏ = ∂Ω/∂x,   ÿ + 2ẋ = ∂Ω/∂y,   Ω = (x² + y²)/2 + (1 − μ)/r₁ + μ/r₂
/// (Szebehely, Theory of Orbits, 1967). The 2ẏ, 2ẋ terms are the Coriolis force, x and y in Ω the centrifugal force.
/// Its one conserved quantity is Jacobi's constant C = 2Ω − v².
/// </summary>
public sealed class RestrictedThreeBody : DynamicalSystem
{
    /// <summary>IAU mean radii (Archinal et al. 2018), km.</summary>
    public const double EarthRadiusKm = 6371.0084, MoonRadiusKm = 1737.4;

    public RestrictedThreeBody(double mu, double distanceKm, double x, double y, double vx, double vy)
        : base([x, y, 0, vx, vy, 0])
    {
        Mu = mu;
        DistanceKm = distanceKm;
        EarthRadius = EarthRadiusKm / distanceKm;
        MoonRadius = MoonRadiusKm / distanceKm;
        LagrangePoints = ComputeLagrangePoints(mu);
    }

    /// <summary>The Moon's share of the total mass, m_Moon / (m_Earth + m_Moon).</summary>
    public double Mu { get; }
    /// <summary>The Earth–Moon distance, the unit of length, in km.</summary>
    public double DistanceKm { get; }
    public double EarthRadius { get; }
    public double MoonRadius { get; }
    /// <summary>L1 … L5, where a craft could hover at rest in the turning frame (Euler 1767, Lagrange 1772).</summary>
    public (double X, double Y)[] LagrangePoints { get; }

    public (double X, double Y) Earth => (-Mu, 0);
    public (double X, double Y) Moon => (1 - Mu, 0);

    public override int Count => 1;

    public override RestrictedThreeBody Clone()
    {
        var c = new RestrictedThreeBody(Mu, DistanceKm, 0, 0, 0, 0) { Time = Time };
        State.CopyTo(c.State, 0);
        return c;
    }

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], y = s[1], vx = s[3], vy = s[4];
        double dx1 = x + Mu, dx2 = x - 1 + Mu, y2 = y * y;
        double r1sq = dx1 * dx1 + y2, r2sq = dx2 * dx2 + y2;
        ds[0] = vx; ds[1] = vy; ds[2] = 0; ds[5] = 0;
        if (r1sq < EarthRadius * EarthRadius || r2sq < MoonRadius * MoonRadius)
        {
            // Crashed: the craft stays where it hit, turning with Earth or the Moon.
            ds[0] = ds[1] = ds[3] = ds[4] = 0;
            return;
        }
        double k1 = (1 - Mu) / (r1sq * Math.Sqrt(r1sq)), k2 = Mu / (r2sq * Math.Sqrt(r2sq));
        ds[3] = x + 2 * vy - k1 * dx1 - k2 * dx2;
        ds[4] = y - 2 * vx - k1 * y - k2 * y;
    }

    /// <summary>The effective potential Ω (gravity plus the centrifugal term) at (x, y).</summary>
    public double Omega(double x, double y)
    {
        double r1 = Math.Sqrt((x + Mu) * (x + Mu) + y * y), r2 = Math.Sqrt((x - 1 + Mu) * (x - 1 + Mu) + y * y);
        return (x * x + y * y) / 2 + (1 - Mu) / r1 + Mu / r2;
    }

    /// <summary>Jacobi's constant C = 2Ω − v², conserved along every path.</summary>
    public double JacobiConstant()
    {
        double vx = State[3], vy = State[4];
        return 2 * Omega(State[0], State[1]) - (vx * vx + vy * vy);
    }

    /// <summary>The craft has hit Earth or the Moon.</summary>
    public bool Crashed => DistanceToEarth < EarthRadius || DistanceToMoon < MoonRadius;

    public double DistanceToEarth => Math.Sqrt((State[0] + Mu) * (State[0] + Mu) + State[1] * State[1]);
    public double DistanceToMoon => Math.Sqrt((State[0] - 1 + Mu) * (State[0] - 1 + Mu) + State[1] * State[1]);

    /// <summary>Jacobi's constant is the energy here: its drift measures the integration error.</summary>
    public override bool ConservesEnergy => !Crashed;
    public override double Energy() => JacobiConstant();
    public override string EnergyName => "Jacobi constant";
    public override string NoEnergyNote => DistanceToMoon < MoonRadius ? "The craft hit the Moon" : "The craft hit Earth";

    /// <summary>A Hamiltonian system: phase-space volume is conserved.</summary>
    public override double VolumeGrowthRate => 0;

    /// <summary>
    /// The size of the Arenstorf orbit: it spans x from −1.245 to 0.994 and y within ±1.143 (measured), so about 1.2
    /// either way from the centre of that box. Prediction is lost at a tenth of it, 0.12 (46,000 km).
    /// </summary>
    public override double Extent() => 1.2;
    public override (double X, double Y) ViewCenter() => (-0.125, 0);

    public override IReadOnlyList<Landmark> Landmarks
    {
        get
        {
            var l = new List<Landmark>
            {
                new("Earth", -Mu, 0, EarthRadius, 0x4D9FFF),
                new("Moon", 1 - Mu, 0, MoonRadius, 0xC8CCD6),
            };
            for (int i = 0; i < 5; i++)
                l.Add(new($"L{i + 1}", LagrangePoints[i].X, LagrangePoints[i].Y, 0, 0x9AA6C8));
            return l;
        }
    }

    /// <summary>
    /// L4 and L5 make equilateral triangles with Earth and the Moon; L1, L2, L3 lie on the line through them, where
    /// ∂Ω/∂x = 0 (solved here by Newton's method to machine precision).
    /// </summary>
    public static (double X, double Y)[] ComputeLagrangePoints(double mu)
    {
        double DOmega(double x)
        {
            double a = x + mu, b = x - 1 + mu;
            return x - (1 - mu) * a / Math.Pow(Math.Abs(a), 3) - mu * b / Math.Pow(Math.Abs(b), 3);
        }
        double Solve(double x)
        {
            for (int k = 0; k < 100; k++)
            {
                double h = 1e-7, f = DOmega(x), df = (DOmega(x + h) - DOmega(x - h)) / (2 * h);
                double step = f / df;
                x -= step;
                if (Math.Abs(step) < 1e-16) break;
            }
            return x;
        }
        double hill = Math.Cbrt(mu / 3);
        return
        [
            (Solve(1 - mu - hill), 0),
            (Solve(1 - mu + hill), 0),
            (Solve(-1 - 5 * mu / 12), 0),
            (0.5 - mu, Math.Sqrt(3) / 2),
            (0.5 - mu, -Math.Sqrt(3) / 2),
        ];
    }
}
