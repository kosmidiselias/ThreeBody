namespace ThreeBody.Core;

public enum IntegratorKind
{
    /// <summary>Adaptive 5th-order Runge–Kutta (Dormand–Prince) with error control: precise through close encounters.</summary>
    DormandPrince,
    /// <summary>Fixed-step 4th-order symplectic (Yoshida): fast and keeps energy bounded, but close encounters break it.</summary>
    Yoshida,
}

public interface IIntegrator
{
    IntegratorKind Kind { get; }

    /// <summary>
    /// Advances <paramref name="sys"/> towards <paramref name="tEnd"/>, calling <paramref name="onStep"/> after every step.
    /// Returns false if <paramref name="maxSteps"/> ran out before reaching it.
    /// A fixed-step integrator stops on its own time grid, at most one step short of <paramref name="tEnd"/>.
    /// </summary>
    bool AdvanceTo(DynamicalSystem sys, double tEnd, int maxSteps, Action<DynamicalSystem>? onStep = null);

    /// <summary>Forget cached derivatives. Call after changing the state from outside.</summary>
    void Invalidate();

    /// <summary>A fresh integrator with the same settings.</summary>
    IIntegrator CloneSettings();
}

/// <summary>
/// A system that moves itself exactly, with no numerical integration: a billiard ball runs in straight lines between
/// bounces. Every integrator hands such a system over to <see cref="FlowTo"/>.
/// </summary>
public interface IExactFlow
{
    /// <summary>Moves the system to time <paramref name="tEnd"/>, calling <paramref name="onStep"/> at every event (a bounce) and at the end.</summary>
    void FlowTo(double tEnd, Action<DynamicalSystem>? onStep);
}

public static class Integrators
{
    /// <param name="relTol">Relative error allowed per step of the adaptive method.</param>
    /// <param name="maxStep">Largest step of the adaptive method, in time units.</param>
    public static IIntegrator Create(IntegratorKind kind, double fixedStep = 1e-3, double relTol = 1e-12, double maxStep = 0.02) => kind switch
    {
        IntegratorKind.Yoshida => new Yoshida4(fixedStep),
        _ => new DormandPrince45(relTol, relTol * 1e-2, maxStep),
    };
}

/// <summary>Dormand–Prince 5(4) with adaptive step size and FSAL.</summary>
public sealed class DormandPrince45 : IIntegrator
{
    // Butcher tableau
    private const double A21 = 1.0 / 5;
    private const double A31 = 3.0 / 40, A32 = 9.0 / 40;
    private const double A41 = 44.0 / 45, A42 = -56.0 / 15, A43 = 32.0 / 9;
    private const double A51 = 19372.0 / 6561, A52 = -25360.0 / 2187, A53 = 64448.0 / 6561, A54 = -212.0 / 729;
    private const double A61 = 9017.0 / 3168, A62 = -355.0 / 33, A63 = 46732.0 / 5247, A64 = 49.0 / 176, A65 = -5103.0 / 18656;
    private const double B1 = 35.0 / 384, B3 = 500.0 / 1113, B4 = 125.0 / 192, B5 = -2187.0 / 6784, B6 = 11.0 / 84;
    // b - b* (5th minus 4th order weights) for the error estimate
    private const double E1 = 71.0 / 57600, E3 = -71.0 / 16695, E4 = 71.0 / 1920, E5 = -17253.0 / 339200, E6 = 22.0 / 525, E7 = -1.0 / 40;

    private double[] _k1 = [], _k2 = [], _k3 = [], _k4 = [], _k5 = [], _k6 = [], _k7 = [], _tmp = [], _ynew = [];
    private bool _k1Valid;
    private double _h;

    public DormandPrince45(double relTol = 1e-12, double absTol = 1e-14, double maxStep = 0.02)
    {
        RelTol = relTol;
        AbsTol = absTol;
        MaxStep = maxStep;
    }

    public IntegratorKind Kind => IntegratorKind.DormandPrince;
    public double RelTol { get; }
    public double AbsTol { get; }
    /// <summary>Upper bound on the step, so trails stay smooth on quiet stretches.</summary>
    public double MaxStep { get; }
    public long StepsTaken { get; private set; }
    public long StepsRejected { get; private set; }

    public void Invalidate() => _k1Valid = false;

    public IIntegrator CloneSettings() => new DormandPrince45(RelTol, AbsTol, MaxStep);

    private void Ensure(int n)
    {
        if (_k1.Length == n) return;
        _k1 = new double[n]; _k2 = new double[n]; _k3 = new double[n]; _k4 = new double[n];
        _k5 = new double[n]; _k6 = new double[n]; _k7 = new double[n]; _tmp = new double[n]; _ynew = new double[n];
        _k1Valid = false;
    }

    public bool AdvanceTo(DynamicalSystem sys, double tEnd, int maxSteps, Action<DynamicalSystem>? onStep = null)
    {
        if (sys is IExactFlow exact) { exact.FlowTo(tEnd, onStep); return true; }
        var y = sys.State;
        int n = y.Length;
        Ensure(n);
        if (_h <= 0) _h = Math.Min(1e-3, MaxStep);
        if (!_k1Valid) { sys.Derivative(y, _k1); _k1Valid = true; }

        int steps = 0;
        while (sys.Time < tEnd)
        {
            if (steps++ >= maxSteps) return false;

            double remaining = tEnd - sys.Time;
            double h = Math.Min(_h, MaxStep);
            bool truncated = false;
            if (h >= remaining) { h = remaining; truncated = true; }
            double hMin = 1e-14 * Math.Max(1.0, Math.Abs(sys.Time));
            if (remaining <= hMin) { sys.Time = tEnd; break; }

            for (int i = 0; i < n; i++) _tmp[i] = y[i] + h * A21 * _k1[i];
            sys.Derivative(_tmp, _k2);
            for (int i = 0; i < n; i++) _tmp[i] = y[i] + h * (A31 * _k1[i] + A32 * _k2[i]);
            sys.Derivative(_tmp, _k3);
            for (int i = 0; i < n; i++) _tmp[i] = y[i] + h * (A41 * _k1[i] + A42 * _k2[i] + A43 * _k3[i]);
            sys.Derivative(_tmp, _k4);
            for (int i = 0; i < n; i++) _tmp[i] = y[i] + h * (A51 * _k1[i] + A52 * _k2[i] + A53 * _k3[i] + A54 * _k4[i]);
            sys.Derivative(_tmp, _k5);
            for (int i = 0; i < n; i++) _tmp[i] = y[i] + h * (A61 * _k1[i] + A62 * _k2[i] + A63 * _k3[i] + A64 * _k4[i] + A65 * _k5[i]);
            sys.Derivative(_tmp, _k6);
            for (int i = 0; i < n; i++) _ynew[i] = y[i] + h * (B1 * _k1[i] + B3 * _k3[i] + B4 * _k4[i] + B5 * _k5[i] + B6 * _k6[i]);
            sys.Derivative(_ynew, _k7);

            double err = 0;
            for (int i = 0; i < n; i++)
            {
                double e = h * (E1 * _k1[i] + E3 * _k3[i] + E4 * _k4[i] + E5 * _k5[i] + E6 * _k6[i] + E7 * _k7[i]);
                double scale = AbsTol + RelTol * Math.Max(Math.Abs(y[i]), Math.Abs(_ynew[i]));
                err = Math.Max(err, Math.Abs(e) / scale);
            }

            double factor = err == 0 ? 5 : Math.Clamp(0.9 * Math.Pow(err, -0.2), 0.2, 5);
            if (err <= 1 || h <= hMin)
            {
                Array.Copy(_ynew, y, n);
                (_k1, _k7) = (_k7, _k1); // FSAL: last stage is the next step's first
                sys.Time = truncated ? tEnd : sys.Time + h;
                StepsTaken++;
                // A step shortened to land on tEnd says little about the natural step size: keep the larger one.
                _h = truncated && factor >= 1 ? Math.Max(_h, h * factor) : h * factor;
                onStep?.Invoke(sys);
            }
            else
            {
                StepsRejected++;
                _h = h * Math.Min(factor, 1);
            }
        }
        return true;
    }
}

/// <summary>Yoshida's 4th-order symplectic integrator (drift–kick composition), fixed step.</summary>
public sealed class Yoshida4 : IIntegrator
{
    private static readonly double W1 = 1 / (2 - Math.Cbrt(2));
    private static readonly double W0 = -Math.Cbrt(2) / (2 - Math.Cbrt(2));
    private static readonly double[] C = [W1 / 2, (W0 + W1) / 2, (W0 + W1) / 2, W1 / 2];
    private static readonly double[] D = [W1, W0, W1];

    private double[] _acc = [];
    private long _stepIndex;

    public Yoshida4(double step)
    {
        if (step <= 0) throw new ArgumentOutOfRangeException(nameof(step));
        Step = step;
    }

    public IntegratorKind Kind => IntegratorKind.Yoshida;
    public double Step { get; }

    public void Invalidate() { }

    public IIntegrator CloneSettings() => new Yoshida4(Step);

    public bool AdvanceTo(DynamicalSystem system, double tEnd, int maxSteps, Action<DynamicalSystem>? onStep = null)
    {
        if (system is IExactFlow exact) { exact.FlowTo(tEnd, onStep); return true; }
        // A drift–kick scheme needs positions, velocities and forces; it is made for systems that conserve energy.
        if (system is not NBodySystem sys) throw new NotSupportedException("The symplectic integrator works only for bodies under gravity.");
        int n = sys.Count;
        int dn = NBodySystem.Dim * n;
        if (_acc.Length != dn) _acc = new double[dn];
        // Time on the grid is index * step, so every copy of a system lands on exactly the same times.
        _stepIndex = (long)Math.Round(sys.Time / Step);
        var y = sys.State;
        int v = sys.VelocityOffset;
        int steps = 0;
        while ((_stepIndex + 1) * Step <= tEnd + 1e-12)
        {
            if (steps++ >= maxSteps) return false;
            double dt = Step;
            for (int s = 0; s < 4; s++)
            {
                double c = C[s] * dt;
                for (int i = 0; i < dn; i++) y[i] += c * y[v + i];
                if (s == 3) break;
                sys.Accelerations(y.AsSpan(0, dn), _acc);
                double d = D[s] * dt;
                for (int i = 0; i < dn; i++) y[v + i] += d * _acc[i];
            }
            _stepIndex++;
            sys.Time = _stepIndex * Step;
            onStep?.Invoke(sys);
        }
        return true;
    }
}
