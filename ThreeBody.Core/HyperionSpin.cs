namespace ThreeBody.Core;

/// <summary>
/// The spin of Saturn's moon Hyperion as it follows its elliptical orbit (Wisdom, Peale &amp; Mignard, "The chaotic
/// rotation of Hyperion", Icarus 58, 137–152, 1984). Saturn's pull is stronger on the near end of the elongated moon,
/// which gives a torque that tries to line the long axis up with Saturn. With the spin axis perpendicular to the orbit,
/// time in units of 1/n (n = the orbit's mean motion) and distance in units of the semi-major axis:
///   θ̈ = −(ω₀² / 2r³) sin 2(θ − f),   ω₀² = 3(B − A)/C
/// θ is the long axis' angle and f the true anomaly, both from the direction of periapsis; r and f come from Kepler's
/// equation, solved at every step. A, B, C are the principal moments of inertia.
/// </summary>
public sealed class HyperionSpin : DynamicalSystem
{
    public HyperionSpin(double eccentricity, double omega0Squared, double theta, double spin, double meanAnomaly = 0)
        : base([theta, spin, meanAnomaly])
    {
        E = eccentricity;
        Omega0Squared = omega0Squared;
    }

    /// <summary>Orbital eccentricity.</summary>
    public double E { get; }
    /// <summary>3(B − A)/C, the strength of the tidal torque.</summary>
    public double Omega0Squared { get; }

    public double Theta => State[0];
    /// <summary>dθ/dt in units of the orbital mean motion (1 = synchronous, always the same face to Saturn).</summary>
    public double Spin => State[1];
    public double MeanAnomaly => State[2];

    public override int Count => 1;

    public override HyperionSpin Clone() => new(E, Omega0Squared, State[0], State[1], State[2]) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        var (r, f) = Kepler.Solve(s[2], E);
        ds[0] = s[1];
        ds[1] = -Omega0Squared / (2 * r * r * r) * Math.Sin(2 * (s[0] - f));
        ds[2] = 1;
    }

    /// <summary>Where Hyperion is on its orbit, Saturn at the origin and periapsis along +x.</summary>
    public override (double X, double Y) Position(int i)
    {
        var (r, f) = Kepler.Solve(State[2], E);
        return (r * Math.Cos(f), r * Math.Sin(f));
    }

    public override (double X, double Y, double Z) Position3(int i)
    {
        var (x, y) = Position(i);
        return (x, y, 0);
    }

    public override double? Orientation(int i) => State[0];

    /// <summary>Shadows start with the angle and the spin rate nudged; the orbit itself is the same for all.</summary>
    public override void Perturb(int point, double dx, double dy)
    {
        State[0] += dx;
        State[1] += dy;
    }

    /// <summary>
    /// The angle between two copies' long axes, from 0 to 90° (the moon looks the same turned by half a turn).
    /// </summary>
    public override double DistanceTo(DynamicalSystem other) => Math.Abs(Math.IEEERemainder(State[0] - other.State[0], Math.PI));

    public override bool SeparationIsAngle => true;

    /// <summary>The largest possible difference, 90°: prediction is lost at 9°.</summary>
    public override double PredictionScale => Math.PI / 2;

    /// <summary>Saturn's tide keeps changing the spin's energy, but the motion is Hamiltonian: volume is kept.</summary>
    public override double VolumeGrowthRate => 0;
    public override string NoEnergyNote => "No conserved energy: Saturn's tide keeps changing the spin";

    public override double Extent() => 1 + E;
    /// <summary>The centre of the ellipse, a·e from Saturn.</summary>
    public override (double X, double Y) ViewCenter() => (-E, 0);

    /// <summary>Saturn's equatorial radius (60,268 km, 1 bar level) in units of Hyperion's semi-major axis.</summary>
    public override IReadOnlyList<Landmark> Landmarks =>
        [new("Saturn", 0, 0, 60268 / Scenarios.HyperionSemiMajorAxisKm, 0xE8C98A)];
}
