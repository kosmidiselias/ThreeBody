namespace ThreeBody.Core;

/// <summary>
/// A ball rolling without friction on a stadium-shaped table: two half-circles of radius R joined by straight walls of
/// length 2A, bouncing off the walls like light off a mirror (angle in = angle out). Leonid Bunimovich proved in 1979
/// ("On the ergodic properties of nowhere dispersing billiards", Commun. Math. Phys. 65, 295) that every such table
/// with A &gt; 0 is chaotic, although its walls never curve inwards; on a round table (A = 0) the motion is regular.
/// The ball moves exactly: straight lines between bounces, each bounce found by solving for where the line meets the
/// wall, so no numerical integration is involved (<see cref="IExactFlow"/>).
/// State: [x, y, 0, vx, vy, 0].
/// </summary>
public sealed class StadiumBilliard(double halfLength, double radius, double x, double y, double vx, double vy)
    : DynamicalSystem([x, y, 0, vx, vy, 0]), IExactFlow
{
    /// <summary>Half the length of each straight wall.</summary>
    public double A { get; } = halfLength;

    /// <summary>Radius of the two half-circles (and half the table's width).</summary>
    public double R { get; } = radius;

    /// <summary>Bounces so far.</summary>
    public long Bounces { get; private set; }

    /// <summary>A ball at (x, y) moving at unit speed in direction <paramref name="angle"/> (radians from the long axis).</summary>
    public static StadiumBilliard Start(double halfLength, double radius, double x, double y, double angle) =>
        new(halfLength, radius, x, y, Math.Cos(angle), Math.Sin(angle));

    public override int Count => 1;

    public override StadiumBilliard Clone()
    {
        var c = new StadiumBilliard(A, R, 0, 0, 0, 0) { Time = Time, Bounces = Bounces };
        State.CopyTo(c.State, 0);
        return c;
    }

    /// <summary>Free motion between bounces (the bounces themselves are handled by <see cref="FlowTo"/>).</summary>
    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        ds[0] = s[3]; ds[1] = s[4];
        ds[2] = ds[3] = ds[4] = ds[5] = 0;
    }

    public void FlowTo(double tEnd, Action<DynamicalSystem>? onStep)
    {
        var s = State;
        // A ball meets a wall within a few table lengths, so a frame needs a handful of bounces; the cap only guards
        // against a loop that never advances time (it would freeze the app).
        for (int guard = 0; Time < tEnd && guard < 100_000; guard++)
        {
            double dt = NextBounce(out double nx, out double ny);
            if (Time + dt >= tEnd)
            {
                Move(tEnd - Time);
                Time = tEnd;
                break;
            }
            Move(dt);
            Time += dt;
            // Mirror reflection: v' = v − 2 (v·n) n.
            double vn = s[3] * nx + s[4] * ny;
            s[3] -= 2 * vn * nx;
            s[4] -= 2 * vn * ny;
            Bounces++;
            onStep?.Invoke(this);
        }
        onStep?.Invoke(this);
    }

    private void Move(double dt)
    {
        State[0] += State[3] * dt;
        State[1] += State[4] * dt;
    }

    /// <summary>Time until the ball meets the wall, and the wall's outward unit normal there.</summary>
    private double NextBounce(out double nx, out double ny)
    {
        double x = State[0], y = State[1], vx = State[3], vy = State[4];
        double best = double.PositiveInfinity;
        nx = ny = 0;

        // Every real bounce meets the wall moving outwards (v·n > 0). Requiring it means a ball that has just bounced
        // can never be sent straight back into the same wall in zero time, even where rounding leaves it a hair
        // outside, or where a straight wall meets a half-circle. A hit slightly behind (rounding) counts as now.

        // The straight walls y = ±R, for |x| ≤ A: n = (0, ±1), so v·n = |vy| > 0.
        if (vy != 0)
        {
            double wall = vy > 0 ? R : -R;
            double t = Math.Max((wall - y) / vy, 0);
            if (Math.Abs(x + vx * t) <= A && t < best) { best = t; nx = 0; ny = Math.Sign(vy); }
        }

        // The half-circles around (±A, 0), the right one for x ≥ A and the left one for x ≤ −A (on a round table,
        // A = 0, the two halves of one circle): the ball leaves the disc at the larger root of |p + t v − c|² = R².
        foreach (double side in (ReadOnlySpan<double>)[1, -1])
        {
            double cx = side * A;
            double dx = x - cx, qa = vx * vx + vy * vy, qb = dx * vx + y * vy, qc = dx * dx + y * y - R * R;
            double disc = qb * qb - qa * qc;
            if (qa == 0 || disc < 0) continue;
            double t = Math.Max((-qb + Math.Sqrt(disc)) / qa, 0);
            double hx = x + vx * t, hy = y + vy * t;
            double cnx = (hx - cx) / R, cny = hy / R;
            if (side * (hx - cx) >= 0 && vx * cnx + vy * cny > 0 && t < best)
            {
                best = t;
                nx = cnx;
                ny = cny;
            }
        }
        return best;
    }

    /// <summary>Two balls can be compared only when they have bounced equally often (between their bounces they move apart at speed 2).</summary>
    public override bool ComparableWith(DynamicalSystem other) => other is StadiumBilliard b && b.Bounces == Bounces;

    /// <summary>The ball's kinetic energy ½|v|² (mass 1): bounces never change it.</summary>
    public override bool ConservesEnergy => true;
    public override double Energy() => (State[3] * State[3] + State[4] * State[4]) / 2;
    public override double VolumeGrowthRate => 0;

    /// <summary>Half the table's length.</summary>
    public override double Extent() => A + R;
    public override (double X, double Y) ViewCenter() => (0, 0);

    private IReadOnlyList<Outline>? _outlines;

    /// <summary>The table's wall.</summary>
    public override IReadOnlyList<Outline> Outlines => _outlines ??= [new Outline(Wall(), 0x9AA6C8, Dashed: false)];

    private List<(double, double)> Wall()
    {
        var p = new List<(double, double)>();
        const int n = 90;
        for (int k = 0; k <= n; k++) { double a = Math.PI / 2 - Math.PI * k / n; p.Add((A + R * Math.Cos(a), R * Math.Sin(a))); }
        for (int k = 0; k <= n; k++) { double a = -Math.PI / 2 - Math.PI * k / n; p.Add((-A + R * Math.Cos(a), R * Math.Sin(a))); }
        p.Add(p[0]);
        return p;
    }
}
