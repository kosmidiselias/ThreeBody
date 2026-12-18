namespace ThreeBody.Core;

/// <summary>
/// A periodically driven, lightly damped oscillator with a hardening cubic spring, in the form Yoshisuke Ueda studied
/// on an analogue computer from 1961 (Y. Ueda, "Randomly transitional phenomena in the system governed by Duffing's
/// equation", J. Stat. Phys. 20, 181–196, 1979):
///   ẍ + k ẋ + x³ = B cos t,   k = 0.05, B = 7.5
/// Its chaotic attractor is called Ueda's or the Japanese attractor. Drawn in the phase plane: x across, ẋ up.
/// The forcing's phase t is carried along as a third state variable.
/// </summary>
public sealed class DuffingOscillator(double x, double v, double phase = 0, double k = 0.05, double b = 7.5)
    : DynamicalSystem([x, v, phase])
{
    public double K { get; } = k;
    public double B { get; } = b;

    public override int Count => 1;

    public override DuffingOscillator Clone() => new(State[0], State[1], State[2], K, B) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], v = s[1];
        ds[0] = v;
        ds[1] = -K * v - x * x * x + B * Math.Cos(s[2]);
        ds[2] = 1;
    }

    /// <summary>Only the damping changes phase-space area: it shrinks by e every 1/k = 20 time units.</summary>
    public override double VolumeGrowthRate => -K;

    /// <summary>On the attractor x stays within ±3.39 and ẋ within ±6.16 (measured).</summary>
    public override double Extent() => 6.5;
    public override (double X, double Y) ViewCenter() => (0, 0);

    /// <summary>The distance between two copies in the phase plane (x, ẋ); the forcing phase is the same for all.</summary>
    public override double DistanceTo(DynamicalSystem other)
    {
        double dx = State[0] - other.State[0], dv = State[1] - other.State[1];
        return Math.Sqrt(dx * dx + dv * dv);
    }
}
