namespace ThreeBody.Core;

/// <summary>
/// A planar N-body system in units where G = 1.
/// State layout: positions first, then velocities — [x0, y0, x1, y1, …, vx0, vy0, vx1, vy1, …].
/// </summary>
public sealed class NBodySystem
{
    private readonly double _soft2;

    public NBodySystem(double[] masses, double[] state, double softening = 0)
    {
        if (masses.Length == 0) throw new ArgumentException("At least one body is required.", nameof(masses));
        if (state.Length != masses.Length * 4) throw new ArgumentException("State must hold 4 numbers per body.", nameof(state));
        Masses = masses;
        State = state;
        Softening = softening;
        _soft2 = softening * softening;
    }

    public int Count => Masses.Length;
    public double[] Masses { get; }
    public double[] State { get; }
    public double Softening { get; }
    public double Time { get; set; }

    /// <summary>Offset of the velocity block inside <see cref="State"/>.</summary>
    public int VelocityOffset => Count * 2;

    public (double X, double Y) Position(int i) => (State[2 * i], State[2 * i + 1]);
    public (double X, double Y) Velocity(int i) => (State[VelocityOffset + 2 * i], State[VelocityOffset + 2 * i + 1]);

    public NBodySystem Clone() =>
        new((double[])Masses.Clone(), (double[])State.Clone(), Softening) { Time = Time };

    /// <summary>Gravitational accelerations for the positions in <paramref name="pos"/> (2N numbers).</summary>
    public void Accelerations(ReadOnlySpan<double> pos, Span<double> acc)
    {
        int n = Count;
        acc[..(2 * n)].Clear();
        var m = Masses;
        for (int i = 0; i < n; i++)
        {
            double xi = pos[2 * i], yi = pos[2 * i + 1];
            for (int j = i + 1; j < n; j++)
            {
                double dx = pos[2 * j] - xi, dy = pos[2 * j + 1] - yi;
                double r2 = dx * dx + dy * dy + _soft2;
                double inv = 1.0 / (r2 * Math.Sqrt(r2));
                double fx = dx * inv, fy = dy * inv;
                acc[2 * i] += m[j] * fx;
                acc[2 * i + 1] += m[j] * fy;
                acc[2 * j] -= m[i] * fx;
                acc[2 * j + 1] -= m[i] * fy;
            }
        }
    }

    /// <summary>dy/dt for the full state: (velocities, accelerations).</summary>
    public void Derivative(ReadOnlySpan<double> y, Span<double> dy)
    {
        int v = VelocityOffset;
        y.Slice(v, v).CopyTo(dy);
        Accelerations(y[..v], dy.Slice(v, v));
    }

    public double KineticEnergy()
    {
        double e = 0;
        for (int i = 0; i < Count; i++)
        {
            var (vx, vy) = Velocity(i);
            e += 0.5 * Masses[i] * (vx * vx + vy * vy);
        }
        return e;
    }

    public double PotentialEnergy()
    {
        double e = 0;
        for (int i = 0; i < Count; i++)
        for (int j = i + 1; j < Count; j++)
        {
            double dx = State[2 * j] - State[2 * i], dy = State[2 * j + 1] - State[2 * i + 1];
            e -= Masses[i] * Masses[j] / Math.Sqrt(dx * dx + dy * dy + _soft2);
        }
        return e;
    }

    public double Energy() => KineticEnergy() + PotentialEnergy();

    /// <summary>Total angular momentum about the origin (z component).</summary>
    public double AngularMomentum()
    {
        double l = 0;
        for (int i = 0; i < Count; i++)
        {
            var (x, y) = Position(i);
            var (vx, vy) = Velocity(i);
            l += Masses[i] * (x * vy - y * vx);
        }
        return l;
    }

    public (double Px, double Py) Momentum()
    {
        double px = 0, py = 0;
        for (int i = 0; i < Count; i++)
        {
            var (vx, vy) = Velocity(i);
            px += Masses[i] * vx;
            py += Masses[i] * vy;
        }
        return (px, py);
    }

    public double TotalMass => Masses.Sum();

    public (double X, double Y) CenterOfMass()
    {
        double x = 0, y = 0;
        for (int i = 0; i < Count; i++)
        {
            x += Masses[i] * State[2 * i];
            y += Masses[i] * State[2 * i + 1];
        }
        double m = TotalMass;
        return (x / m, y / m);
    }

    /// <summary>Largest distance of any body from the centre of mass.</summary>
    public double Extent()
    {
        var (cx, cy) = CenterOfMass();
        double r = 0;
        for (int i = 0; i < Count; i++)
        {
            var (x, y) = Position(i);
            r = Math.Max(r, Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));
        }
        return r;
    }

    /// <summary>Moves the system so that the centre of mass is at rest at the origin.</summary>
    public void MoveToCenterOfMassFrame()
    {
        var (cx, cy) = CenterOfMass();
        var (px, py) = Momentum();
        double m = TotalMass;
        int v = VelocityOffset;
        for (int i = 0; i < Count; i++)
        {
            State[2 * i] -= cx;
            State[2 * i + 1] -= cy;
            State[v + 2 * i] -= px / m;
            State[v + 2 * i + 1] -= py / m;
        }
    }

    /// <summary>Root-mean-square distance between corresponding bodies of two systems.</summary>
    public static double PositionSeparation(NBodySystem a, NBodySystem b)
    {
        double s = 0;
        for (int i = 0; i < 2 * a.Count; i++)
        {
            double d = a.State[i] - b.State[i];
            s += d * d;
        }
        return Math.Sqrt(s / a.Count);
    }

    /// <summary>Euclidean distance between two systems in phase space (positions and velocities).</summary>
    public static double PhaseSeparation(NBodySystem a, NBodySystem b)
    {
        double s = 0;
        for (int i = 0; i < a.State.Length; i++)
        {
            double d = a.State[i] - b.State[i];
            s += d * d;
        }
        return Math.Sqrt(s);
    }
}
