namespace ThreeBody.Core;

/// <summary>
/// An N-body system in three dimensions, in units where G = 1.
/// State layout: positions first, then velocities — [x0, y0, z0, x1, y1, z1, …, vx0, vy0, vz0, …].
/// Planar systems simply keep z = 0: with no force out of the plane, z stays exactly 0.
/// </summary>
public sealed class NBodySystem
{
    /// <summary>Numbers per position or velocity.</summary>
    public const int Dim = 3;

    private readonly double _soft2;

    public NBodySystem(double[] masses, double[] state, double softening = 0)
    {
        if (masses.Length == 0) throw new ArgumentException("At least one body is required.", nameof(masses));
        if (state.Length != masses.Length * 2 * Dim) throw new ArgumentException("State must hold 6 numbers per body.", nameof(state));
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
    public int VelocityOffset => Count * Dim;

    /// <summary>Position projected on the x–y plane (the plane the app draws: top-down view).</summary>
    public (double X, double Y) Position(int i) => (State[Dim * i], State[Dim * i + 1]);
    public (double X, double Y, double Z) Position3(int i) => (State[Dim * i], State[Dim * i + 1], State[Dim * i + 2]);
    public (double X, double Y, double Z) Velocity3(int i)
    {
        int o = VelocityOffset + Dim * i;
        return (State[o], State[o + 1], State[o + 2]);
    }

    public NBodySystem Clone() =>
        new((double[])Masses.Clone(), (double[])State.Clone(), Softening) { Time = Time };

    /// <summary>Gravitational accelerations for the positions in <paramref name="pos"/> (3N numbers).</summary>
    public void Accelerations(ReadOnlySpan<double> pos, Span<double> acc)
    {
        int n = Count;
        acc[..(Dim * n)].Clear();
        var m = Masses;
        for (int i = 0; i < n; i++)
        {
            int a = Dim * i;
            double xi = pos[a], yi = pos[a + 1], zi = pos[a + 2];
            for (int j = i + 1; j < n; j++)
            {
                int b = Dim * j;
                double dx = pos[b] - xi, dy = pos[b + 1] - yi, dz = pos[b + 2] - zi;
                double r2 = dx * dx + dy * dy + dz * dz + _soft2;
                double inv = 1.0 / (r2 * Math.Sqrt(r2));
                double fx = dx * inv, fy = dy * inv, fz = dz * inv;
                acc[a] += m[j] * fx;
                acc[a + 1] += m[j] * fy;
                acc[a + 2] += m[j] * fz;
                acc[b] -= m[i] * fx;
                acc[b + 1] -= m[i] * fy;
                acc[b + 2] -= m[i] * fz;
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
            var (vx, vy, vz) = Velocity3(i);
            e += 0.5 * Masses[i] * (vx * vx + vy * vy + vz * vz);
        }
        return e;
    }

    public double PotentialEnergy()
    {
        double e = 0;
        for (int i = 0; i < Count; i++)
        for (int j = i + 1; j < Count; j++)
        {
            var (xi, yi, zi) = Position3(i);
            var (xj, yj, zj) = Position3(j);
            double dx = xj - xi, dy = yj - yi, dz = zj - zi;
            e -= Masses[i] * Masses[j] / Math.Sqrt(dx * dx + dy * dy + dz * dz + _soft2);
        }
        return e;
    }

    public double Energy() => KineticEnergy() + PotentialEnergy();

    /// <summary>Total angular momentum about the origin.</summary>
    public (double Lx, double Ly, double Lz) AngularMomentum3()
    {
        double lx = 0, ly = 0, lz = 0;
        for (int i = 0; i < Count; i++)
        {
            var (x, y, z) = Position3(i);
            var (vx, vy, vz) = Velocity3(i);
            double m = Masses[i];
            lx += m * (y * vz - z * vy);
            ly += m * (z * vx - x * vz);
            lz += m * (x * vy - y * vx);
        }
        return (lx, ly, lz);
    }

    /// <summary>Size of the total angular momentum (for planar systems, its z component's magnitude).</summary>
    public double AngularMomentum()
    {
        var (lx, ly, lz) = AngularMomentum3();
        return Math.Sqrt(lx * lx + ly * ly + lz * lz);
    }

    public (double Px, double Py, double Pz) Momentum()
    {
        double px = 0, py = 0, pz = 0;
        for (int i = 0; i < Count; i++)
        {
            var (vx, vy, vz) = Velocity3(i);
            px += Masses[i] * vx;
            py += Masses[i] * vy;
            pz += Masses[i] * vz;
        }
        return (px, py, pz);
    }

    public double TotalMass => Masses.Sum();

    public (double X, double Y, double Z) CenterOfMass()
    {
        double x = 0, y = 0, z = 0;
        for (int i = 0; i < Count; i++)
        {
            var (xi, yi, zi) = Position3(i);
            x += Masses[i] * xi;
            y += Masses[i] * yi;
            z += Masses[i] * zi;
        }
        double m = TotalMass;
        return (x / m, y / m, z / m);
    }

    /// <summary>Largest distance of any body from the centre of mass.</summary>
    public double Extent()
    {
        var (cx, cy, cz) = CenterOfMass();
        double r = 0;
        for (int i = 0; i < Count; i++)
        {
            var (x, y, z) = Position3(i);
            r = Math.Max(r, Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) + (z - cz) * (z - cz)));
        }
        return r;
    }

    /// <summary>Smallest distance between any two bodies.</summary>
    public double MinimumSeparation()
    {
        double r = double.PositiveInfinity;
        for (int i = 0; i < Count; i++)
        for (int j = i + 1; j < Count; j++)
        {
            var (xi, yi, zi) = Position3(i);
            var (xj, yj, zj) = Position3(j);
            r = Math.Min(r, Math.Sqrt((xj - xi) * (xj - xi) + (yj - yi) * (yj - yi) + (zj - zi) * (zj - zi)));
        }
        return r;
    }

    /// <summary>Moves the system so that the centre of mass is at rest at the origin.</summary>
    public void MoveToCenterOfMassFrame()
    {
        var (cx, cy, cz) = CenterOfMass();
        var (px, py, pz) = Momentum();
        double m = TotalMass;
        int v = VelocityOffset;
        for (int i = 0; i < Count; i++)
        {
            int a = Dim * i;
            State[a] -= cx;
            State[a + 1] -= cy;
            State[a + 2] -= cz;
            State[v + a] -= px / m;
            State[v + a + 1] -= py / m;
            State[v + a + 2] -= pz / m;
        }
    }

    /// <summary>Root-mean-square distance between corresponding bodies of two systems.</summary>
    public static double PositionSeparation(NBodySystem a, NBodySystem b)
    {
        double s = 0;
        for (int i = 0; i < Dim * a.Count; i++)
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
