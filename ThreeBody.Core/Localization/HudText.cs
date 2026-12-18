namespace ThreeBody.Core;

/// <summary>The readings shown over the simulation, in the current language; shared by the phone and TV apps.</summary>
public static class HudText
{
    /// <summary>The system's kind, e.g. "CHAOTIC".</summary>
    public static string Behaviour(Scenario s) => Loc.T(s.Behaviour switch
    {
        Core.Behaviour.Regular => "behaviour.regular",
        Core.Behaviour.Unstable => "behaviour.unstable",
        Core.Behaviour.Attractor => "behaviour.attractor",
        _ => "behaviour.chaotic",
    });

    /// <summary>"t = 12.34    speed ×1  · paused".</summary>
    public static string Time(ChaosExperiment exp, double speedSetting, bool running, bool withPeriod)
    {
        var sc = exp.Scenario;
        string speed = sc.Units is not null ? Readout.Pace(sc, speedSetting * sc.Speed) : Loc.F("hud.speed", speedSetting.ToString("0.##", Loc.Culture));
        string text = $"t = {Readout.Time(sc, exp.Time)}    {speed}";
        if (!running) text += "  · " + Loc.T("hud.paused");
        else if (!exp.KeepingUp) text += "  · " + Loc.T("hud.slow");
        if (withPeriod && sc.Period is double p) text += "    " + Loc.F("hud.period", Readout.Time(sc, p));
        return text;
    }

    /// <summary>The measured Lyapunov exponent; the running average needs time to settle.</summary>
    public static string Lyapunov(ChaosExperiment exp)
    {
        var sc = exp.Scenario;
        double lambda = exp.Lyapunov.Exponent;
        if (exp.Time < 0.5) return Loc.T("hud.lyapunov.measuring");
        if (exp.Time < 15) return Loc.F("hud.lyapunov.settling", Readout.Rate(sc, lambda, "0.00"));
        string text = Loc.F("hud.lyapunov", Readout.Rate(sc, lambda, "0.000"));
        if (!double.IsInfinity(exp.Lyapunov.LyapunovTime))
            text += "   " + Loc.F("hud.lyapunov.time", Readout.Time(sc, exp.Lyapunov.LyapunovTime));
        return text;
    }

    /// <summary>How far apart the shadows are now, and where they started.</summary>
    public static string Shadows(ChaosExperiment exp)
    {
        if (exp.Shadows.Count == 0) return Loc.T("hud.noshadows");
        var sc = exp.Scenario;
        var sys = exp.Primary.System;
        return Loc.F("hud.shadows", exp.Shadows.Count, Readout.Separation(sc, sys, exp.Separation), Readout.Separation(sc, sys, exp.Settings.Epsilon));
    }

    /// <summary>"Prediction lost at t = …" (and true), or "Still predictable" (and false); empty with no shadows.</summary>
    public static (string Text, bool Lost) Prediction(ChaosExperiment exp)
    {
        if (exp.Shadows.Count == 0) return ("", false);
        return exp.DivergenceTime is double td
            ? (Loc.F("hud.lost", Readout.Time(exp.Scenario, td)), true)
            : (Loc.T("hud.predictable"), false);
    }

    /// <summary>The energy check, or for a system without energy how fast it squeezes phase space, then the integrator.</summary>
    public static string Energy(ChaosExperiment exp)
    {
        string method = Loc.T(exp.Primary.System is IExactFlow ? "hud.method.exact"
            : exp.Settings.Integrator == IntegratorKind.DormandPrince ? "hud.method.rk" : "hud.method.symplectic");
        var system = exp.Primary.System;
        string text = system.ConservesEnergy
            ? Loc.F("hud.drift", Loc.Phrase(system.EnergyName), Readout.Number(exp.RelativeEnergyError))
            : system.VolumeGrowthRate < 0
                ? Loc.F("hud.volume", Readout.Time(exp.Scenario, -1 / system.VolumeGrowthRate))
                : Loc.Phrase(system.NoEnergyNote);
        return $"{text}  ·  {method}";
    }
}
