using System.Globalization;

namespace ThreeBody.Core;

/// <summary>Formats simulation numbers for display, in real units when the scenario has them.</summary>
public static class Readout
{
    private static CultureInfo Culture => Loc.Culture;

    /// <summary>A plain number: fixed for moderate sizes, scientific otherwise.</summary>
    public static string Number(double v) =>
        v == 0 ? "0" : Math.Abs(v) >= 0.01 && Math.Abs(v) < 1000 ? v.ToString("0.###", Culture) : v.ToString("0.0e0", Culture);

    /// <summary>A time or a duration: "t = 12.34", or seconds, minutes, hours, days or years for real systems.</summary>
    public static string Time(Scenario s, double t)
    {
        if (s.Units is not { } u) return t.ToString("0.00", Culture);
        double days = t * u.TimeDays, sec = Math.Abs(days * 86400);
        if (sec < 120) return $"{(days * 86400).ToString("0.0", Culture)} s";
        if (sec < 7200) return $"{(days * 1440).ToString("0.0", Culture)} min";
        if (sec < 172800) return $"{(days * 24).ToString("0.0", Culture)} h";
        if (Math.Abs(days) < 730) return Loc.F("unit.days", days.ToString("0.0", Culture));
        double years = days / 365.25;
        return Loc.F("unit.years", years.ToString(Math.Abs(years) < 100 ? "0.00" : "#,0", Culture));
    }

    /// <summary>How much simulated time passes each real second, for real systems ("58.1 days per second", "real time").</summary>
    public static string Pace(Scenario s, double unitsPerSecond) =>
        s.Units is { } u && Math.Abs(unitsPerSecond * u.TimeDays * 86400 - 1) < 1e-9 ? Loc.T("unit.realtime") : Loc.F("unit.perSecond", Time(s, unitsPerSecond));

    /// <summary>A distance: a plain number, or nm … au for real systems.</summary>
    public static string Length(Scenario s, double l)
    {
        if (s.Units is not { } u || u.LengthKm <= 0) return Number(l);
        double km = l * u.LengthKm;
        if (km < 1e-9) return $"{(km * 1e12).ToString("0.###", Culture)} nm";
        if (km < 1e-6) return $"{(km * 1e9).ToString("0.###", Culture)} µm";
        if (km < 1e-3) return $"{(km * 1e6).ToString("0.###", Culture)} mm";
        if (km < 1) return $"{(km * 1000).ToString("0.###", Culture)} m";
        if (km < 1e7) return $"{km.ToString(km < 100 ? "0.###" : "#,0", Culture)} km";
        return $"{(km / SolarSystem.AuKm).ToString("0.####", Culture)} au";
    }

    /// <summary>The Lyapunov exponent: per time unit, or per second, day or year for real systems (whichever suits).</summary>
    public static string Rate(Scenario s, double lambda, string format)
    {
        if (s.Units is not { } u) return lambda.ToString(format, Culture);
        double unitSeconds = u.TimeDays * 86400;
        if (unitSeconds < 3600) return Loc.F("unit.perSecond", (lambda / unitSeconds).ToString(format, Culture));
        if (u.TimeDays < 30) return Loc.F("unit.perDay", (lambda / u.TimeDays).ToString(format, Culture));
        double perYear = lambda * 365.25 / u.TimeDays;
        // The asteroid's errors grow over thousands of years: per year the number would round to 0.000.
        return Math.Abs(perYear) >= 0.01 || perYear == 0
            ? Loc.F("unit.perYear", perYear.ToString(format, Culture))
            : Loc.F("unit.perKyr", (perYear * 1000).ToString(format, Culture));
    }

    /// <summary>The shadows' separation: a length, or an angle in degrees for a spinning body (Hyperion).</summary>
    public static string Separation(Scenario s, DynamicalSystem sys, double v)
    {
        if (!sys.SeparationIsAngle) return Length(s, v);
        double deg = v * 180 / Math.PI;
        return deg >= 0.01 ? $"{deg.ToString("0.##", Culture)}°" : $"{deg.ToString("0.0e0", Culture)}°";
    }
}
