namespace ThreeBody.Core;

/// <summary>
/// The real Sun, Earth and Moon. Every number is copied unrounded from NASA JPL Horizons (ephemeris DE441,
/// https://ssd.jpl.nasa.gov/horizons/), queried 2026-12-17:
/// heliocentric state vectors (centre 500@10, the Sun's body centre) in the ecliptic and equinox of J2000.0,
/// in au and au/day, at 2000-01-01 12:00 TDB (J2000.0, JD 2451545.0), and each body's GM in km³/s².
/// </summary>
public static class SolarSystem
{
    /// <summary>The astronomical unit in km (IAU 2012, exact).</summary>
    public const double AuKm = 149597870.7;
    public const double DaySeconds = 86400;

    // GM, km³/s² (Horizons physical data for bodies 10, 399 and 301).
    public const double GmSun = 132712440041.93938;
    public const double GmEarth = 398600.435436;
    public const double GmMoon = 4902.800066;

    /// <summary>Julian date (TDB) of the starting state.</summary>
    public const double EpochJd = 2451545.0;

    // Heliocentric position (au) and velocity (au/day) at J2000.0, ecliptic J2000.
    public static readonly double[] EarthJ2000 =
    [
        -1.771350992727098E-01, 9.672416867665306E-01, -4.085281582511366E-06,
        -1.720762506872895E-02, -3.158782144324866E-03, 1.049888594613343E-07,
    ];

    public static readonly double[] MoonJ2000 =
    [
        -1.790843809223965E-01, 9.654035607264573E-01, 2.383726922995396E-04,
        -1.683595459141215E-02, -3.580960720855671E-03, -6.540550604528720E-06,
    ];

    /// <summary>The Sun's GM in au³/day².</summary>
    public static double GmSunAuDay => GmSun * DaySeconds * DaySeconds / (AuKm * AuKm * AuKm);

    /// <summary>
    /// The app works in units where G·M_sun = 1 au³/τ² (G = 1, masses in solar masses, lengths in au):
    /// one time unit τ is 1/√(GM_sun) days ≈ 58.13 days, so a year is ≈ 2π time units.
    /// </summary>
    public static double TimeUnitDays => 1 / Math.Sqrt(GmSunAuDay);

    public static PhysicalUnits Units => new(AuKm, TimeUnitDays);

    /// <summary>Sun, Earth and Moon at J2000.0, moved to their own centre of mass (other planets left out).</summary>
    public static NBodySystem SunEarthMoon()
    {
        double tau = TimeUnitDays;
        double[] masses = [1, GmEarth / GmSun, GmMoon / GmSun];
        var state = new double[3 * 2 * NBodySystem.Dim];
        int v = 3 * NBodySystem.Dim;
        // The Sun starts at the origin at rest: the vectors are relative to it.
        double[][] bodies = [[0, 0, 0, 0, 0, 0], EarthJ2000, MoonJ2000];
        for (int b = 0; b < 3; b++)
        for (int k = 0; k < 3; k++)
        {
            state[3 * b + k] = bodies[b][k];
            state[v + 3 * b + k] = bodies[b][3 + k] * tau; // au/day → au/τ
        }
        var sys = new NBodySystem(masses, state);
        sys.MoveToCenterOfMassFrame();
        return sys;
    }
}

/// <summary>
/// What one length unit and one time unit are in the real world. A <paramref name="LengthKm"/> of 0 means the lengths
/// are not distances (Lorenz-96's variables) and are shown as plain numbers.
/// </summary>
public sealed record PhysicalUnits(double LengthKm, double TimeDays);
