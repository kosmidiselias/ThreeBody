using System.Globalization;

namespace ThreeBody.Core;

/// <summary>Formats simulation numbers for display, in real units when the scenario has them.</summary>
public static class Readout
{
    private static readonly CultureInfo Culture = CultureInfo.CurrentCulture;

    /// <summary>A plain number: fixed for moderate sizes, scientific otherwise.</summary>
    public static string Number(double v) =>
        v == 0 ? "0" : Math.Abs(v) >= 0.01 && Math.Abs(v) < 1000 ? v.ToString("0.###", Culture) : v.ToString("0.0e0", Culture);

    /// <summary>A time or a duration: "t = 12.34", or days and years for real systems.</summary>
    public static string Time(Scenario s, double t)
    {
        if (s.Units is not { } u) return t.ToString("0.00", Culture);
        double days = t * u.TimeDays;
        return Math.Abs(days) < 730 ? $"{days.ToString("0.0", Culture)} days" : $"{(days / 365.25).ToString("0.00", Culture)} years";
    }

    /// <summary>How much simulated time passes each real second, for real systems ("58.1 days per second").</summary>
    public static string Pace(Scenario s, double unitsPerSecond) => $"{Time(s, unitsPerSecond)} per second";

    /// <summary>A distance: a plain number, or km / au for real systems.</summary>
    public static string Length(Scenario s, double l)
    {
        if (s.Units is not { } u) return Number(l);
        double km = l * u.LengthKm;
        if (km < 1e-3) return $"{(km * 1e6).ToString("0.###", Culture)} mm";
        if (km < 1) return $"{(km * 1000).ToString("0.###", Culture)} m";
        if (km < 1e7) return $"{km.ToString(km < 100 ? "0.###" : "#,0", Culture)} km";
        return $"{(km / SolarSystem.AuKm).ToString("0.####", Culture)} au";
    }

    /// <summary>The Lyapunov exponent: per time unit, or per year for real systems.</summary>
    public static string Rate(Scenario s, double lambda, string format)
    {
        if (s.Units is not { } u) return lambda.ToString(format, Culture);
        return $"{(lambda * 365.25 / u.TimeDays).ToString(format, Culture)} per year";
    }
}
