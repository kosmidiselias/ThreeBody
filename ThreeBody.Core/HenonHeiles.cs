namespace ThreeBody.Core;

/// <summary>
/// A star moving in the meridian plane of an axisymmetric galaxy, in the simplified potential of Hénon &amp; Heiles
/// ("The applicability of the third integral of motion: some numerical experiments", Astron. J. 69, 73, 1964):
///   V(x, y) = (x² + y²)/2 + x²y − y³/3,   ẍ = −x − 2xy,   ÿ = −y − x² + y²
/// Dimensionless, as in their paper. Below the escape energy 1/6 the star is trapped inside a curved triangle; at low
/// energy its motion is regular, and above about 1/9 most of it becomes chaotic.
/// </summary>
public sealed class HenonHeiles(double x, double y, double vx, double vy) : DynamicalSystem([x, y, 0, vx, vy, 0])
{
    /// <summary>The energy of the three saddles, where the triangle opens and a star can escape.</summary>
    public const double EscapeEnergy = 1.0 / 6;

    public override int Count => 1;

    public override HenonHeiles Clone() => new(State[0], State[1], State[3], State[4]) { Time = Time };

    public static double Potential(double x, double y) => (x * x + y * y) / 2 + x * x * y - y * y * y / 3;

    /// <summary>
    /// Starts at (x, y) moving in the +x direction with the speed that gives total energy <paramref name="energy"/>,
    /// as on Hénon and Heiles' surface of section x = 0.
    /// </summary>
    public static HenonHeiles AtEnergy(double energy, double x, double y, double vy = 0)
    {
        double vx = Math.Sqrt(2 * (energy - Potential(x, y)) - vy * vy);
        return new HenonHeiles(x, y, vx, vy);
    }

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], y = s[1];
        ds[0] = s[3]; ds[1] = s[4]; ds[2] = 0; ds[5] = 0;
        ds[3] = -x - 2 * x * y;
        ds[4] = -y - x * x + y * y;
    }

    public override bool ConservesEnergy => true;
    public override double Energy() => (State[3] * State[3] + State[4] * State[4]) / 2 + Potential(State[0], State[1]);
    public override double VolumeGrowthRate => 0;

    /// <summary>The triangle's corners are 1 from the centre.</summary>
    public override double Extent() => 1;
    public override (double X, double Y) ViewCenter() => (0, 0);

    /// <summary>The three saddle points at the corners of the escape triangle.</summary>
    public override IReadOnlyList<Landmark> Landmarks =>
    [
        new("saddle", 0, 1, 0, 0x9AA6C8, Labelled: false),
        new("saddle", -Math.Sqrt(3) / 2, -0.5, 0, 0x9AA6C8, Labelled: false),
        new("saddle", Math.Sqrt(3) / 2, -0.5, 0, 0x9AA6C8, Labelled: false),
    ];

    /// <summary>
    /// The curve V = E that the star can never cross (where all its energy would be potential), and the escape
    /// triangle V = 1/6, whose sides are the straight lines y = −1/2 and y = 1 ± √3 x.
    /// </summary>
    // The energy is conserved, so the wall is computed once, from the starting energy.
    private IReadOnlyList<Outline>? _outlines;

    public override IReadOnlyList<Outline> Outlines => _outlines ??= ComputeOutlines(Energy());

    private static IReadOnlyList<Outline> ComputeOutlines(double e)
    {
        {
            var wall = new (double, double)[361];
            for (int k = 0; k <= 360; k++)
            {
                double a = k * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
                double lo = 0, hi = 0;
                while (Potential(hi * c, hi * s) < e && hi < 2) hi += 0.01;
                for (int it = 0; it < 50; it++)
                {
                    double mid = (lo + hi) / 2;
                    if (Potential(mid * c, mid * s) < e) lo = mid; else hi = mid;
                }
                wall[k] = (lo * c, lo * s);
            }
            double h = Math.Sqrt(3) / 2;
            return
            [
                new Outline(wall, 0x6FA8FF, Dashed: false),
                new Outline([(0, 1), (-h, -0.5), (h, -0.5), (0, 1)], 0x9AA6C8, Dashed: true),
            ];
        }
    }
}
