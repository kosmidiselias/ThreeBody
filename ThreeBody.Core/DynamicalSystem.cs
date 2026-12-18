namespace ThreeBody.Core;

/// <summary>A fixed thing drawn for reference, such as Earth in the rotating frame or a pendulum's pivot.</summary>
/// <param name="Radius">Its real radius in world units (drawn at least a few pixels wide).</param>
public sealed record Landmark(string Name, double X, double Y, double Radius, uint Color, bool Labelled = true);

/// <summary>A fixed curve drawn for reference, such as the wall a star cannot cross, in world coordinates.</summary>
public sealed record Outline(IReadOnlyList<(double X, double Y)> Points, uint Color, bool Dashed);

/// <summary>
/// Anything the chaos experiment can run: a state vector y that evolves by dy/dt = f(y).
/// By default the state starts with the 3D positions of the points that are drawn (point i at State[3i … 3i+2]);
/// a system whose state holds angles instead (a pendulum, a spinning moon) overrides how points are placed,
/// nudged and compared.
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

    public virtual (double X, double Y, double Z) Position3(int i) => (State[Dim * i], State[Dim * i + 1], State[Dim * i + 2]);

    /// <summary>
    /// Moves point <paramref name="point"/> by (dx, dy) in state space: how a shadow is started a hair's breadth away.
    /// By default its x and y coordinates; a system of angles nudges its angle and angular speed.
    /// </summary>
    public virtual void Perturb(int point, double dx, double dy)
    {
        State[Dim * point] += dx;
        State[Dim * point + 1] += dy;
    }

    /// <summary>How far apart two copies of this system are, as the shadows' separation: by default the RMS distance between corresponding points.</summary>
    public virtual double DistanceTo(DynamicalSystem other) => PositionSeparation(this, other);

    /// <summary>
    /// False while two nearby copies cannot be compared fairly: a billiard ball and its twin bounce a hair's breadth
    /// apart in time, and in between their velocities point opposite ways. Lyapunov's estimate waits for the next frame.
    /// </summary>
    public virtual bool ComparableWith(DynamicalSystem other) => true;

    /// <summary>True when <see cref="DistanceTo"/> is an angle (radians) rather than a length.</summary>
    public virtual bool SeparationIsAngle => false;

    /// <summary>The size against which "prediction lost" is judged (10 % of it). By default <see cref="Extent"/>.</summary>
    public virtual double PredictionScale => Extent();

    /// <summary>Fixed reference points to draw (Earth and Moon, Lagrange points, Saturn, a pivot).</summary>
    public virtual IReadOnlyList<Landmark> Landmarks => [];

    /// <summary>Fixed curves to draw (the wall a star cannot cross, a triangle of escape routes).</summary>
    public virtual IReadOnlyList<Outline> Outlines => [];

    /// <summary>The point that point <paramref name="i"/> hangs from (a pendulum rod is drawn between them), or null.</summary>
    public virtual (double X, double Y)? Anchor(int i) => null;

    /// <summary>False when the points' paths are not worth drawing (Lorenz-96's sites only move in and out along a line).</summary>
    public virtual bool HasTrails => true;

    /// <summary>How big the points are drawn, relative to the usual size (smaller for a system of many points).</summary>
    public virtual double PointSize => 1;

    /// <summary>The angle of point <paramref name="i"/>'s long axis if it is drawn as an elongated body (Hyperion), or null.</summary>
    public virtual double? Orientation(int i) => null;

    /// <summary>What the conserved <see cref="Energy"/> is called on screen ("Energy", "Jacobi constant").</summary>
    public virtual string EnergyName => "Energy";

    /// <summary>Shown instead of the energy drift when nothing is conserved and phase-space volume is kept.</summary>
    public virtual string NoEnergyNote => "No conserved energy";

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
