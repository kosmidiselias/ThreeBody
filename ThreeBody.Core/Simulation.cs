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

/// <summary>A system, its integrator and the trails its bodies leave behind.</summary>
public sealed class Simulation
{
    private readonly Action<NBodySystem> _record;

    public Simulation(NBodySystem system, IIntegrator integrator, int trailCapacity, double trailSpacing)
    {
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

    public NBodySystem System { get; }
    public IIntegrator Integrator { get; }
    public Trail[] Trails { get; }
    /// <summary>Minimum distance between stored trail points, in world units.</summary>
    public double TrailSpacing { get; }
    public double Time => System.Time;

    public bool AdvanceTo(double tEnd, int maxSteps) => Integrator.AdvanceTo(System, tEnd, maxSteps, _record);

    private void Record(NBodySystem sys)
    {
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
