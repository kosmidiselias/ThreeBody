namespace ThreeBody.Core;

/// <summary>
/// Lorenz's 1996 toy atmosphere ("Predictability – a problem partly solved", ECMWF seminar 1995, published 1996): K
/// numbers X₁ … X_K stand for some weather quantity at K places equally spaced around a circle of latitude, and
///   dX_k/dt = (X_{k+1} − X_{k−2}) X_{k−1} − X_k + F     (indices wrap around the circle)
/// The product term carries disturbances along (advection), −X_k damps them, and the constant F drives them.
/// As in Lorenz &amp; Emanuel (1998), K = 40 and F = 8, and one time unit stands for 5 days.
/// Drawn as a ring: place k sits at its longitude, as far out as its value (the dashed circle is X = 0).
/// </summary>
public sealed class Lorenz96(double[] x) : DynamicalSystem(x)
{
    public const int Sites = 40;
    public const double Forcing = 8;

    /// <summary>Radius at which X = 0 is drawn; X adds to it.</summary>
    public const double RingRadius = 20;

    /// <summary>
    /// The typical size of the weather's swings: the standard deviation of X over a long run (measured by the app,
    /// 100,000 time units after spin-up). Prediction counts as lost when the shadows are off by 10 % of it.
    /// </summary>
    public const double ClimateSpread = 3.64;

    /// <summary>Calm weather, X = F everywhere (a steady state, but an unstable one), with place 1 raised by <paramref name="nudge"/>.</summary>
    public static Lorenz96 Calm(double nudge)
    {
        var x = new double[Sites];
        Array.Fill(x, Forcing);
        x[0] += nudge;
        return new Lorenz96(x);
    }

    public double F => Forcing;
    public override int Count => State.Length;

    public override Lorenz96 Clone() => new((double[])State.Clone()) { Time = Time };

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        int k = s.Length;
        for (int i = 0; i < k; i++)
        {
            double ip1 = s[i + 1 < k ? i + 1 : i + 1 - k];
            double im1 = s[i >= 1 ? i - 1 : i - 1 + k];
            double im2 = s[i >= 2 ? i - 2 : i - 2 + k];
            ds[i] = (ip1 - im2) * im1 - s[i] + Forcing;
        }
    }

    /// <summary>Place <paramref name="i"/>'s longitude, going round anticlockwise from the top.</summary>
    private double Angle(int i) => Math.PI / 2 + 2 * Math.PI * i / Count;

    public override (double X, double Y) Position(int i)
    {
        double r = RingRadius + State[i], a = Angle(i);
        return (r * Math.Cos(a), r * Math.Sin(a));
    }

    public override (double X, double Y, double Z) Position3(int i)
    {
        var (x, y) = Position(i);
        return (x, y, 0);
    }

    /// <summary>A shadow's first place gets dx and its neighbour dy, so every shadow starts the same distance ε away.</summary>
    public override void Perturb(int point, double dx, double dy)
    {
        State[point % Count] += dx;
        State[(point + 1) % Count] += dy;
    }

    /// <summary>The root-mean-square difference between the two runs' values, over all places.</summary>
    public override double DistanceTo(DynamicalSystem other)
    {
        double s = 0;
        for (int i = 0; i < State.Length; i++)
        {
            double d = State[i] - other.State[i];
            s += d * d;
        }
        return Math.Sqrt(s / State.Length);
    }

    public override double PredictionScale => ClimateSpread;

    /// <summary>Each place is joined to the one before it, so the values form one closed curve.</summary>
    public override (double X, double Y)? Anchor(int i) => Position(i == 0 ? Count - 1 : i - 1);

    public override bool HasTrails => false;
    public override double PointSize => 0.5;

    /// <summary>∂(dX_k/dt)/∂X_k = −1 for every k: volumes shrink at the rate K.</summary>
    public override double VolumeGrowthRate => -Count;

    /// <summary>The ring with room for nearly all values (over 100,000 time units they stayed between −11.4 and 16.7).</summary>
    public override double Extent() => RingRadius + 14;
    public override (double X, double Y) ViewCenter() => (0, 0);

    private IReadOnlyList<Outline>? _outlines;

    /// <summary>The circle X = 0, dashed.</summary>
    public override IReadOnlyList<Outline> Outlines => _outlines ??=
    [
        new Outline(Circle(RingRadius), 0x6B7899, Dashed: true),
    ];

    private static List<(double, double)> Circle(double r)
    {
        var p = new List<(double, double)>();
        for (int k = 0; k <= 180; k++) p.Add((r * Math.Cos(k * Math.PI / 90), r * Math.Sin(k * Math.PI / 90)));
        return p;
    }
}
