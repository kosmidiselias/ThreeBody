namespace ThreeBody.Core;

public sealed record ExperimentSettings
{
    /// <summary>Number of shadow copies drawn next to the main system.</summary>
    public int Shadows { get; init; } = 8;
    /// <summary>How far each shadow's perturbed body starts from the original, in world units.</summary>
    public double Epsilon { get; init; } = 1e-8;
    public IntegratorKind Integrator { get; init; } = IntegratorKind.DormandPrince;
    /// <summary>Step of the fixed-step integrator.</summary>
    public double FixedStep { get; init; } = 1e-3;
    public int Seed { get; init; } = 1;
    public int TrailCapacity { get; init; } = 6000;
    public int ShadowTrailCapacity { get; init; } = 600;
    /// <summary>Integration steps allowed per system per call to <see cref="ChaosExperiment.Advance"/>.</summary>
    public int MaxStepsPerAdvance { get; init; } = 40_000;
}

/// <summary>
/// The main system plus shadow copies that start a hair's breadth away, and a Lyapunov-exponent estimate.
/// Exponential growth of the shadows' separation is the signature of chaos.
/// </summary>
public sealed class ChaosExperiment
{
    private const int MaxHistory = 4000;
    private double _historyInterval = 0.02;
    private double _lastHistoryTime = double.NegativeInfinity;

    public ChaosExperiment(Scenario scenario, ExperimentSettings settings)
    {
        var initial = scenario.Create(settings.Seed);
        Scenario = scenario;
        // The symplectic integrator is for bodies under gravity only; anything else always uses Runge–Kutta.
        Settings = initial is NBodySystem && scenario.AllowSymplectic ? settings : settings with { Integrator = IntegratorKind.DormandPrince };

        InitialExtent = Math.Max(initial.Extent(), 1e-6);
        Threshold = 0.1 * initial.PredictionScale;
        InitialEnergy = initial.Energy();
        InitialAngularMomentum = initial.AngularMomentum();
        double spacing = InitialExtent * 0.002;

        Primary = new Simulation(initial.Clone(), NewIntegrator(), settings.TrailCapacity, spacing, settings.TrailCapacity);

        int body = Math.Clamp(scenario.PerturbedBody, 0, initial.Count - 1);
        for (int k = 0; k < settings.Shadows; k++)
        {
            // Fan the perturbations out evenly in direction, all with the same size ε.
            double a = 2 * Math.PI * k / settings.Shadows + 0.3;
            var copy = initial.Clone();
            copy.Perturb(body, settings.Epsilon * Math.Cos(a), settings.Epsilon * Math.Sin(a));
            Shadows.Add(new Simulation(copy, NewIntegrator(), settings.ShadowTrailCapacity, spacing * 2));
        }

        Lyapunov = new LyapunovEstimator(initial, NewIntegrator(), body);
        RecordHistory(force: true);
    }

    public Scenario Scenario { get; }
    public ExperimentSettings Settings { get; }
    public Simulation Primary { get; }
    public List<Simulation> Shadows { get; } = [];
    public LyapunovEstimator Lyapunov { get; }

    public double Time => Primary.Time;
    public double InitialExtent { get; }
    public double InitialEnergy { get; }
    public double InitialAngularMomentum { get; }

    /// <summary>Separation at which the prediction is considered lost: 10 % of the system's initial size (its <see cref="DynamicalSystem.PredictionScale"/>).</summary>
    public double Threshold { get; }

    /// <summary>Geometric mean of the shadows' RMS distance from the main system.</summary>
    public double Separation { get; private set; }

    /// <summary>First time the separation passed <see cref="Threshold"/>, or null.</summary>
    public double? DivergenceTime { get; private set; }

    /// <summary>(time, log10 separation) samples for the chart.</summary>
    public List<(double T, double Log10Sep)> History { get; } = [];

    /// <summary>True while the integrators keep up with the requested time.</summary>
    public bool KeepingUp { get; private set; } = true;

    /// <summary>Relative change of the total energy; NaN for a system that has no conserved energy.</summary>
    public double RelativeEnergyError =>
        Math.Abs((Primary.System.Energy() - InitialEnergy) / (InitialEnergy == 0 ? 1 : InitialEnergy));

    private IIntegrator NewIntegrator() => Integrators.Create(Settings.Integrator, Settings.FixedStep, Scenario.Tolerance, Scenario.MaxStep);

    /// <summary>Advances every system by <paramref name="dt"/> time units.</summary>
    public void Advance(double dt)
    {
        if (dt <= 0) return;
        int budget = Settings.MaxStepsPerAdvance;
        KeepingUp = Primary.AdvanceTo(Primary.Time + dt, budget);
        double t = Primary.Time;
        foreach (var s in Shadows) KeepingUp &= s.AdvanceTo(t, budget);
        Lyapunov.Advance(Primary.System, budget);
        RecordHistory(force: false);
    }

    /// <summary>Runs until <paramref name="t"/> without drawing — for tests and for skipping ahead.</summary>
    public void RunUntil(double t, double chunk = 0.05)
    {
        while (Time < t - 1e-12)
        {
            double before = Time;
            Advance(Math.Min(chunk, t - Time));
            // A fixed-step integrator can stop just short of the target; don't spin forever.
            if (Time <= before && Time >= t - Settings.FixedStep) break;
        }
    }

    private void RecordHistory(bool force)
    {
        if (Shadows.Count == 0) { Separation = 0; return; }
        double t = Primary.Time;
        double logSum = 0;
        int n = 0;
        foreach (var s in Shadows)
        {
            if (Math.Abs(s.Time - t) > 1e-9) continue; // shadow still catching up
            double d = Primary.System.DistanceTo(s.System);
            logSum += Math.Log10(Math.Max(d, 1e-300));
            n++;
        }
        if (n == 0) return;
        double log10 = logSum / n;
        Separation = Math.Pow(10, log10);
        if (DivergenceTime is null && Separation >= Threshold) DivergenceTime = t;

        if (!force && t - _lastHistoryTime < _historyInterval) return;
        _lastHistoryTime = t;
        History.Add((t, log10));
        if (History.Count > MaxHistory)
        {
            // Keep every other sample and halve the sampling rate from now on.
            for (int i = 0; i < History.Count / 2; i++) History[i] = History[2 * i];
            History.RemoveRange(History.Count / 2, History.Count - History.Count / 2);
            _historyInterval *= 2;
        }
    }
}

/// <summary>
/// Benettin's method: a twin starts d₀ away in phase space, and after every advance the gap d is measured,
/// ln(d/d₀) is added up, and the twin is pulled back to distance d₀ along the same direction.
/// The running average growth rate is the (finite-time) largest Lyapunov exponent.
/// </summary>
public sealed class LyapunovEstimator
{
    private const double D0 = 1e-8;
    private readonly DynamicalSystem _twin;
    private readonly IIntegrator _integrator;
    private double _sum;

    public LyapunovEstimator(DynamicalSystem reference, IIntegrator integrator, int perturbedBody)
    {
        _twin = reference.Clone();
        _twin.Perturb(perturbedBody, D0, 0);
        _integrator = integrator;
    }

    /// <summary>Largest Lyapunov exponent estimate, in 1/time units.</summary>
    public double Exponent => _twin.Time > 0 ? _sum / _twin.Time : 0;

    /// <summary>Time for errors to grow e-fold (1/λ); infinite when λ ≤ 0.</summary>
    public double LyapunovTime => Exponent > 1e-9 ? 1 / Exponent : double.PositiveInfinity;

    public void Advance(DynamicalSystem reference, int maxSteps)
    {
        _integrator.AdvanceTo(_twin, reference.Time, maxSteps);
        if (Math.Abs(_twin.Time - reference.Time) > 1e-9) return;
        if (!reference.ComparableWith(_twin)) return;

        double d = DynamicalSystem.PhaseSeparation(reference, _twin);
        if (d <= 0 || double.IsNaN(d)) return;
        _sum += Math.Log(d / D0);
        double f = D0 / d;
        var r = reference.State;
        var s = _twin.State;
        for (int i = 0; i < s.Length; i++) s[i] = r[i] + (s[i] - r[i]) * f;
        _integrator.Invalidate();
    }
}
