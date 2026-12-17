namespace ThreeBody.Core;

/// <summary>
/// Anything the chaos experiment can run: a state vector y that evolves by dy/dt = f(y).
/// The state starts with the 3D positions of the points that are drawn: point i is at State[3i … 3i+2].
/// </summary>
public abstract class DynamicalSystem(double[] state)
{
    /// <summary>Numbers per position (and, for bodies, per velocity).</summary>
    public const int Dim = 3;

    public double[] State { get; } = state;
    public double Time { get; set; }

    /// <summary>Number of points drawn: the bodies, or the single state point of a flow such as Lorenz's.</summary>
    public abstract int Count { get; }

    public abstract DynamicalSystem Clone();

    /// <summary>dy/dt for the state <paramref name="y"/>.</summary>
    public abstract void Derivative(ReadOnlySpan<double> y, Span<double> dy);

    /// <summary>Point <paramref name="i"/> projected on the plane the app draws (for bodies: the x–y plane, a top-down view).</summary>
    public virtual (double X, double Y) Position(int i) => (State[Dim * i], State[Dim * i + 1]);

    public (double X, double Y, double Z) Position3(int i) => (State[Dim * i], State[Dim * i + 1], State[Dim * i + 2]);

    /// <summary>The system's size. It sets the automatic framing and the 10 % "prediction lost" threshold.</summary>
    public abstract double Extent();

    /// <summary>Where the automatic view is centred, in the drawn plane.</summary>
    public abstract (double X, double Y) ViewCenter();

    /// <summary>True if <see cref="Energy"/> is a conserved quantity, so its drift measures the integration error.</summary>
    public virtual bool ConservesEnergy => false;

    /// <summary>Total energy, or NaN for a system that has none.</summary>
    public virtual double Energy() => double.NaN;

    /// <summary>Size of the total angular momentum, or NaN for a system that has none.</summary>
    public virtual double AngularMomentum() => double.NaN;

    /// <summary>
    /// How fast a small blob of starting states grows in volume, d(ln V)/dt (the divergence of the flow).
    /// 0 for gravity, which conserves phase-space volume (Liouville's theorem); negative for a dissipative system,
    /// whose states are squeezed onto an attractor.
    /// </summary>
    public abstract double VolumeGrowthRate { get; }

    /// <summary>Root-mean-square distance between corresponding points of two systems.</summary>
    public static double PositionSeparation(DynamicalSystem a, DynamicalSystem b)
    {
        double s = 0;
        for (int i = 0; i < Dim * a.Count; i++)
        {
            double d = a.State[i] - b.State[i];
            s += d * d;
        }
        return Math.Sqrt(s / a.Count);
    }

    /// <summary>Euclidean distance between two systems in phase space (the whole state).</summary>
    public static double PhaseSeparation(DynamicalSystem a, DynamicalSystem b)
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
