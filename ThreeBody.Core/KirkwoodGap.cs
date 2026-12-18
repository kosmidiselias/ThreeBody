namespace ThreeBody.Core;

/// <summary>
/// An asteroid in the 3:1 resonance with Jupiter (it goes round the Sun three times while Jupiter goes round once), the
/// model Jack Wisdom used to explain the 3:1 Kirkwood gap at 2.50 au (Astron. J. 87, 577, 1982; Icarus 56, 51, 1983):
/// the Sun and Jupiter on Jupiter's real, slightly elliptical orbit, and an asteroid too light to pull on either
/// (the planar elliptic restricted three-body problem). Orbits in the resonance can be chaotic: their eccentricity
/// climbs until the asteroid crosses Mars's orbit, and encounters with Mars then remove it, which empties the gap.
///
/// Units as for the Sun, Earth and Moon (<see cref="SolarSystem.Units"/>): au, solar masses, G = 1.
/// </summary>
public static class KirkwoodGap
{
    /// <summary>GM of the Jupiter system (planet and moons), km³/s², from JPL's DE440 (ssd.jpl.nasa.gov/astro_par.html).</summary>
    public const double GmJupiterSystem = 126712764.1;

    /// <summary>Jupiter's mass in solar masses.</summary>
    public static double JupiterMass => GmJupiterSystem / SolarSystem.GmSun;

    // Mean orbital elements at J2000 (Standish & Williams; JPL "Approximate Positions of the Planets", Table 1):
    // semi-major axis (au), eccentricity, longitude of perihelion ϖ and mean longitude L (degrees). Inclinations
    // (1.3° for Jupiter, 1.8° for Mars) are left out: the model is flat.
    public const double JupiterA = 5.20288700, JupiterE = 0.04838624, JupiterVarpiDeg = 14.72847983, JupiterLDeg = 34.39644051;
    public const double MarsA = 1.52371034, MarsE = 0.09339410, MarsVarpiDeg = -23.94362959;
    public const double EarthA = 1.00000261, EarthE = 0.01671123, EarthVarpiDeg = 102.93768193;

    /// <summary>
    /// The asteroid starts at a = 0.481 a_Jupiter with e = 0.05, the example orbit inside the resonance shown by Lecar
    /// et al. (2001, Fig. 1). Its perihelion points opposite Jupiter's and it starts 150° past perihelion. Of 48 such
    /// starts (perihelion every 90°, start every 30°) the app picked this one: its eccentricity carries it across Mars's
    /// orbit after 12,420 years, and its Lyapunov exponent stays near 0.12 per 1,000 years over 500,000 years, as for a
    /// chaotic orbit (a regular one's keeps falling).
    /// </summary>
    public const double AsteroidAOverJupiter = 0.481, AsteroidE = 0.05, AsteroidVarpiFromJupiterDeg = 180, AsteroidMeanAnomalyDeg = 150;

    /// <summary>Where an asteroid's period would be exactly a third of Jupiter's (Kepler's third law), au.</summary>
    public static double ResonanceA => JupiterA * Math.Pow(1.0 / 3, 2.0 / 3) / Math.Cbrt(1 + JupiterMass);

    /// <summary>Mars's farthest distance from the Sun, au: an asteroid whose perihelion is closer can meet Mars.</summary>
    public static double MarsAphelion => MarsA * (1 + MarsE);

    private static double Rad(double deg) => deg * Math.PI / 180;

    /// <summary>
    /// Position and velocity on a Kepler ellipse in the plane, from its semi-major axis, eccentricity, longitude of
    /// perihelion and mean anomaly, around a centre of gravitational parameter <paramref name="mu"/>.
    /// </summary>
    public static (double X, double Y, double Vx, double Vy) Orbit(double a, double e, double varpi, double meanAnomaly, double mu)
    {
        var (r1, f) = Kepler.Solve(meanAnomaly, e);
        double r = a * r1, th = f + varpi, h = Math.Sqrt(mu * a * (1 - e * e));
        double vr = mu / h * e * Math.Sin(f), vt = h / r;
        return (r * Math.Cos(th), r * Math.Sin(th), vr * Math.Cos(th) - vt * Math.Sin(th), vr * Math.Sin(th) + vt * Math.Cos(th));
    }

    /// <summary>Sun, Jupiter and the massless asteroid, moved to the centre-of-mass frame.</summary>
    public static NBodySystem Create()
    {
        double mJ = JupiterMass;
        double varpiJ = Rad(JupiterVarpiDeg), varpiA = varpiJ + Rad(AsteroidVarpiFromJupiterDeg);
        var j = Orbit(JupiterA, JupiterE, varpiJ, Rad(JupiterLDeg) - varpiJ, 1 + mJ);
        var a = Orbit(AsteroidAOverJupiter * JupiterA, AsteroidE, varpiA, Rad(AsteroidMeanAnomalyDeg), 1);
        var state = new double[3 * 2 * NBodySystem.Dim];
        int v = 3 * NBodySystem.Dim;
        // Heliocentric: the Sun starts at the origin at rest.
        state[3] = j.X; state[4] = j.Y; state[v + 3] = j.Vx; state[v + 4] = j.Vy;
        state[6] = a.X; state[7] = a.Y; state[v + 6] = a.Vx; state[v + 7] = a.Vy;
        var sys = new NBodySystem([1, mJ, 0], state)
        {
            Paths =
            [
                new Outline(Ellipse(MarsA, MarsE, Rad(MarsVarpiDeg)), 0xE07A5F, Dashed: true),
                new Outline(Ellipse(EarthA, EarthE, Rad(EarthVarpiDeg)), 0x4D9FFF, Dashed: true),
            ],
            Marks =
            [
                Label("Mars's orbit", MarsA, MarsE, Rad(MarsVarpiDeg), 0xE07A5F),
                Label("Earth's orbit", EarthA, EarthE, Rad(EarthVarpiDeg), 0x4D9FFF),
            ],
        };
        sys.MoveToCenterOfMassFrame();
        return sys;
    }

    /// <summary>A planet's orbit around the Sun (drawn around the centre of mass, which is within 0.005 au of the Sun).</summary>
    private static List<(double, double)> Ellipse(double a, double e, double varpi)
    {
        var p = new List<(double, double)>();
        for (int k = 0; k <= 180; k++)
        {
            double f = k * Math.PI / 90, r = a * (1 - e * e) / (1 + e * Math.Cos(f));
            p.Add((r * Math.Cos(f + varpi), r * Math.Sin(f + varpi)));
        }
        return p;
    }

    /// <summary>A label on the orbit, at its farthest point from the Sun.</summary>
    private static Landmark Label(string name, double a, double e, double varpi, uint color)
    {
        double r = a * (1 + e);
        return new Landmark(name, -r * Math.Cos(varpi), -r * Math.Sin(varpi), 0, color);
    }
}
