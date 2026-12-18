namespace ThreeBody.Core;

/// <summary>
/// Rössler's attractor (O. E. Rössler, "An equation for continuous chaos", Phys. Lett. A 57, 397–398, 1976), the
/// simplest flow he could find with chaos: one nonlinear term, zx.
///   dx/dt = −y − z,   dy/dt = x + a y,   dz/dt = b + z (x − c),   a = b = 0.2, c = 5.7
/// Seen from above (x across, y up): the path spirals outwards in the x–y plane until z flares up and folds it back in.
/// </summary>
public sealed class RosslerSystem(double x, double y, double z, double a = 0.2, double b = 0.2, double c = 5.7)
    : DynamicalSystem([x, y, z])
{
    /// <summary>
    /// The long-run average of x on the attractor for a = b = 0.2, c = 5.7, measured by the app (and checked in the
    /// tests, over 10⁵ time units). The flow's divergence a + x − c averages to this plus a − c.
    /// </summary>
    public const double MeanX = 0.1772;

    public double A { get; } = a;
    public double B { get; } = b;
    public double C { get; } = c;

    public override int Count => 1;

    public override RosslerSystem Clone() => new(State[0], State[1], State[2], A, B, C) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], y = s[1], z = s[2];
        ds[0] = -y - z;
        ds[1] = x + A * y;
        ds[2] = B + z * (x - C);
    }

    /// <summary>
    /// The divergence ∂ẋ/∂x + ∂ẏ/∂y + ∂ż/∂z = a + x − c changes sign along the path (volumes grow briefly while z
    /// flares up); on average it is a − c + ⟨x⟩.
    /// </summary>
    public override double VolumeGrowthRate => A - C + MeanX;

    /// <summary>The attractor spans x from about −9 to 11 and y from about −11 to 8 (seen from above).</summary>
    public override double Extent() => 11;
    public override (double X, double Y) ViewCenter() => (1, -1.5);
}
