namespace ThreeBody.Core;

/// <summary>
/// Two point masses on light rigid rods, the first hanging from a fixed pivot and the second from the first, swinging
/// in a vertical plane under gravity. Angles θ₁, θ₂ are measured from straight down. From Lagrange's equations
/// (with Δ = θ₁ − θ₂, M = m₁ + m₂, D = 2m₁ + m₂ − m₂ cos 2Δ):
///   θ̈₁ = [−g(2m₁ + m₂) sin θ₁ − m₂ g sin(θ₁ − 2θ₂) − 2 sin Δ · m₂ (θ̇₂² l₂ + θ̇₁² l₁ cos Δ)] / (l₁ D)
///   θ̈₂ = [2 sin Δ (θ̇₁² l₁ M + g M cos θ₁ + θ̇₂² l₂ m₂ cos Δ)] / (l₂ D)
/// SI units: metres, seconds, kilograms.
/// </summary>
public sealed class DoublePendulum : DynamicalSystem
{
    /// <summary>Standard gravity, exact by definition (3rd CGPM, 1901), m/s².</summary>
    public const double StandardGravity = 9.80665;

    public DoublePendulum(double theta1, double theta2, double omega1 = 0, double omega2 = 0,
        double m1 = 1, double m2 = 1, double l1 = 1, double l2 = 1, double g = StandardGravity)
        : base([theta1, theta2, omega1, omega2])
    {
        M1 = m1; M2 = m2; L1 = l1; L2 = l2; G = g;
    }

    public double M1 { get; }
    public double M2 { get; }
    public double L1 { get; }
    public double L2 { get; }
    public double G { get; }

    public override int Count => 2;

    public override DoublePendulum Clone() => new(State[0], State[1], State[2], State[3], M1, M2, L1, L2, G) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double t1 = s[0], t2 = s[1], w1 = s[2], w2 = s[3];
        double d = t1 - t2, sd = Math.Sin(d), cd = Math.Cos(d);
        double m = M1 + M2;
        double den = 2 * M1 + M2 - M2 * Math.Cos(2 * d);
        ds[0] = w1;
        ds[1] = w2;
        ds[2] = (-G * (2 * M1 + M2) * Math.Sin(t1) - M2 * G * Math.Sin(t1 - 2 * t2)
                 - 2 * sd * M2 * (w2 * w2 * L2 + w1 * w1 * L1 * cd)) / (L1 * den);
        ds[3] = 2 * sd * (w1 * w1 * L1 * m + G * m * Math.Cos(t1) + w2 * w2 * L2 * M2 * cd) / (L2 * den);
    }

    /// <summary>Bob 0 hangs from the pivot at the origin, bob 1 from bob 0; y points up.</summary>
    public override (double X, double Y) Position(int i)
    {
        double x1 = L1 * Math.Sin(State[0]), y1 = -L1 * Math.Cos(State[0]);
        return i == 0 ? (x1, y1) : (x1 + L2 * Math.Sin(State[1]), y1 - L2 * Math.Cos(State[1]));
    }

    public override (double X, double Y, double Z) Position3(int i)
    {
        var (x, y) = Position(i);
        return (x, y, 0);
    }

    public override (double X, double Y)? Anchor(int i) => i == 0 ? (0, 0) : Position(0);

    /// <summary>A shadow starts with bob <paramref name="point"/>'s angle and angular speed nudged.</summary>
    public override void Perturb(int point, double dx, double dy)
    {
        State[point] += dx;
        State[2 + point] += dy;
    }

    /// <summary>RMS distance between corresponding bobs, in metres.</summary>
    public override double DistanceTo(DynamicalSystem other)
    {
        double s = 0;
        for (int i = 0; i < 2; i++)
        {
            var (ax, ay) = Position(i);
            var (bx, by) = other.Position(i);
            s += (ax - bx) * (ax - bx) + (ay - by) * (ay - by);
        }
        return Math.Sqrt(s / 2);
    }

    public override bool ConservesEnergy => true;

    /// <summary>Kinetic plus potential energy in joules, heights measured from where each bob hangs at rest.</summary>
    public override double Energy()
    {
        double t1 = State[0], t2 = State[1], w1 = State[2], w2 = State[3];
        double kinetic = 0.5 * M1 * L1 * L1 * w1 * w1
                         + 0.5 * M2 * (L1 * L1 * w1 * w1 + L2 * L2 * w2 * w2 + 2 * L1 * L2 * w1 * w2 * Math.Cos(t1 - t2));
        double potential = (M1 + M2) * G * L1 * (1 - Math.Cos(t1)) + M2 * G * L2 * (1 - Math.Cos(t2));
        return kinetic + potential;
    }

    public override double VolumeGrowthRate => 0;

    /// <summary>The bobs never get further from the pivot than the two rods together.</summary>
    public override double Extent() => L1 + L2;
    public override (double X, double Y) ViewCenter() => (0, 0);

    public override IReadOnlyList<Landmark> Landmarks => [new("pivot", 0, 0, 0, 0x9AA6C8, Labelled: false)];
}
