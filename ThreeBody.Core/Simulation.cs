namespace ThreeBody.Core;

/// <summary>Ring buffer of recent positions of one body.</summary>
public sealed class Trail
{
    private readonly float[] _x, _y;
    private int _start, _count;

    public Trail(int capacity)
    {
        _x = new float[capacity];
        _y = new float[capacity];
    }

    public int Capacity => _x.Length;
    public int Count => _count;

    public void Clear() { _start = 0; _count = 0; }

    public void Add(double x, double y)
    {
        int idx = (_start + _count) % Capacity;
        _x[idx] = (float)x;
        _y[idx] = (float)y;
        if (_count < Capacity) _count++;
        else _start = (_start + 1) % Capacity;
    }

    /// <summary>Point <paramref name="i"/>, 0 = oldest.</summary>
    public (float X, float Y) this[int i]
    {
        get
        {
            int idx = (_start + i) % Capacity;
            return (_x[idx], _y[idx]);
        }
    }

    public (float X, float Y) Last => this[_count - 1];
}

/// <summary>
/// Snapshots of all bodies at the same moments, a fixed time apart. Unlike <see cref="Trail"/> (spaced by distance,
/// one per body) these line up in time, so a path can be shown as seen from any one body, e.g. the Moon around Earth.
/// </summary>
public sealed class FrameTrail
{
    private readonly double[] _xy;
    private readonly int _bodies;
    private int _start, _count;

    public FrameTrail(int capacity, int bodies, double interval)
    {
        _bodies = bodies;
        _xy = new double[Math.Max(capacity, 1) * bodies * 2];
        Capacity = Math.Max(capacity, 1);
        Interval = interval;
    }

    public int Capacity { get; }
    public int Count => _count;
    /// <summary>Time between snapshots.</summary>
    public double Interval { get; }
    public double LastTime { get; private set; } = double.NegativeInfinity;

    public void Add(DynamicalSystem sys)
    {
        int idx = (_start + _count) % Capacity;
        for (int i = 0; i < _bodies; i++)
        {
            var (x, y) = sys.Position(i);
            _xy[(idx * _bodies + i) * 2] = x;
            _xy[(idx * _bodies + i) * 2 + 1] = y;
        }
        if (_count < Capacity) _count++;
        else _start = (_start + 1) % Capacity;
        LastTime = sys.Time;
    }

    /// <summary>Body <paramref name="body"/> in snapshot <paramref name="k"/>, 0 = oldest.</summary>
    public (double X, double Y) this[int k, int body]
    {
        get
        {
            int idx = ((_start + k) % Capacity * _bodies + body) * 2;
            return (_xy[idx], _xy[idx + 1]);
        }
    }

    /// <summary>
    /// A snapshot interval that resolves the fastest orbit: 1/100 of the orbital period of the closest pair at the
    /// start (2π √(r³ / (m₁ + m₂))), and at most 0.02 time units.
    /// </summary>
    public static double IntervalFor(DynamicalSystem system)
    {
        double t = 0.02;
        if (system is not NBodySystem sys) return t;
        for (int i = 0; i < sys.Count; i++)
        for (int j = i + 1; j < sys.Count; j++)
        {
            var (xi, yi, zi) = sys.Position3(i);
            var (xj, yj, zj) = sys.Position3(j);
            double r = Math.Sqrt((xj - xi) * (xj - xi) + (yj - yi) * (yj - yi) + (zj - zi) * (zj - zi));
            double m = sys.Masses[i] + sys.Masses[j];
            if (m > 0 && r > 0) t = Math.Min(t, 2 * Math.PI * Math.Sqrt(r * r * r / m) / 100);
        }
        return t;
    }
}

/// <summary>A system, its integrator and the trails its bodies leave behind.</summary>
public sealed class Simulation
{
    private readonly Action<DynamicalSystem> _record;

    public Simulation(DynamicalSystem system, IIntegrator integrator, int trailCapacity, double trailSpacing, int frameCapacity = 0)
    {
        if (frameCapacity > 0)
        {
            Frames = new FrameTrail(frameCapacity, system.Count, FrameTrail.IntervalFor(system));
            Frames.Add(system);
        }
        System = system;
        Integrator = integrator;
        TrailSpacing = trailSpacing;
        Trails = new Trail[system.Count];
        for (int i = 0; i < system.Count; i++)
        {
            Trails[i] = new Trail(trailCapacity);
            var (x, y) = system.Position(i);
            Trails[i].Add(x, y);
        }
        _record = Record;
    }

    public DynamicalSystem System { get; }
    public IIntegrator Integrator { get; }
    public Trail[] Trails { get; }
    /// <summary>Time-aligned snapshots of every body, if this simulation keeps them (the main system does).</summary>
    public FrameTrail? Frames { get; }
    /// <summary>Minimum distance between stored trail points, in world units.</summary>
    public double TrailSpacing { get; }
    public double Time => System.Time;

    public bool AdvanceTo(double tEnd, int maxSteps) => Integrator.AdvanceTo(System, tEnd, maxSteps, _record);

    private void Record(DynamicalSystem sys)
    {
        if (Frames is { } f && sys.Time - f.LastTime >= f.Interval) f.Add(sys);
        if (!sys.HasTrails) return;
        double s2 = TrailSpacing * TrailSpacing;
        for (int i = 0; i < sys.Count; i++)
        {
            var (x, y) = sys.Position(i);
            var trail = Trails[i];
            var (lx, ly) = trail.Last;
            double dx = x - lx, dy = y - ly;
            if (dx * dx + dy * dy >= s2) trail.Add(x, y);
        }
    }
}
