namespace ThreeBody.Core;

/// <summary>
/// The Lorenz system, a model of convection in a layer of fluid heated from below:
/// dx/dt = σ(y − x),  dy/dt = x(ρ − z) − y,  dz/dt = xy − βz
/// (E. N. Lorenz, "Deterministic nonperiodic flow", J. Atmos. Sci. 20, 130–141, 1963), with Lorenz's values
/// σ = 10, ρ = 28, β = 8/3. Here for comparison: it is chaotic like the three-body problem, but dissipative,
/// so every path is drawn onto one attractor instead of wandering or escaping.
/// </summary>
public sealed class LorenzSystem(double x, double y, double z, double sigma = 10, double rho = 28, double beta = 8.0 / 3)
    : DynamicalSystem([x, y, z])
{
    /// <summary>
    /// Size of the attractor seen side-on: x stays within about ±19 and z runs from about 3 to 46 (19 above and 24 below
    /// <see cref="ViewCenter"/>), so no point is more than about 26 from the centre (measured in the tests).
    /// A round convention, like the 10 % threshold built on it.
    /// </summary>
    public const double AttractorRadius = 25;

    public double Sigma { get; } = sigma;
    public double Rho { get; } = rho;
    public double Beta { get; } = beta;

    /// <summary>One point: the state (x, y, z) itself. Nothing here has a mass.</summary>
    public override int Count => 1;

    public override LorenzSystem Clone() => new(State[0], State[1], State[2], Sigma, Rho, Beta) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], y = s[1], z = s[2];
        ds[0] = Sigma * (y - x);
        ds[1] = x * (Rho - z) - y;
        ds[2] = x * y - Beta * z;
    }

    /// <summary>Drawn side-on, as in Lorenz's own figures and most pictures since: x across, z up.</summary>
    public override (double X, double Y) Position(int i) => (State[0], State[2]);

    /// <summary>Centred at the height ρ − 1 of the two fixed points that the wings wind around.</summary>
    public override (double X, double Y) ViewCenter() => (0, Rho - 1);

    public override double Extent() => AttractorRadius;

    /// <summary>The divergence of the flow, −(σ + 1 + β): every volume of states shrinks by e every 0.073 time units.</summary>
    public override double VolumeGrowthRate => -(Sigma + 1 + Beta);

    /// <summary>The fixed points C± = (±√(β(ρ−1)), ±√(β(ρ−1)), ρ − 1) at the centres of the two wings.</summary>
    public (double X, double Y, double Z) FixedPoint(int sign)
    {
        double a = Math.Sign(sign) * Math.Sqrt(Beta * (Rho - 1));
        return (a, a, Rho - 1);
    }
}
