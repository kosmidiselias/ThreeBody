namespace ThreeBody.Core;

public enum Behaviour
{
    /// <summary>Nearby starts stay nearby (errors grow at most linearly).</summary>
    Regular,
    /// <summary>A periodic orbit that is unstable: tiny errors grow exponentially and it eventually breaks up.</summary>
    Unstable,
    /// <summary>Chaotic from the start.</summary>
    Chaotic,
}

/// <summary>A named set of initial conditions.</summary>
public sealed record Scenario(
    string Id,
    string Name,
    string Description,
    Behaviour Behaviour,
    double Speed,
    double? Period,
    int PerturbedBody,
    Func<int, NBodySystem> Factory)
{
    /// <summary>Builds the initial system. <paramref name="seed"/> only matters for random scenarios.</summary>
    public NBodySystem Create(int seed = 0) => Factory(seed);

    public bool IsRandom => Id == "random";
}

public static class Scenarios
{
    public static IReadOnlyList<Scenario> All { get; } =
    [
        new("figure8", "Figure-eight",
            "Three equal stars chase each other around one figure-eight (Moore 1993, Chenciner & Montgomery 2000). A rare stable choreography: the shadows stay together for a long time.",
            Behaviour.Regular, 1.0, 6.32591398, 0,
            _ => Build([1, 1, 1],
                [(0.97000436, -0.24308753), (-0.97000436, 0.24308753), (0, 0)],
                [(0.46620368, 0.43236573), (0.46620368, 0.43236573), (-0.93240737, -0.86473146)])),

        new("lagrange", "Lagrange triangle",
            "An equilateral triangle that turns as one rigid body (Lagrange 1772). For equal masses it is unstable: rounding errors alone eventually tear it apart.",
            Behaviour.Unstable, 1.5, 2 * Math.PI / Math.Sqrt(1 / Math.Sqrt(3)), 0,
            _ => Lagrange()),

        new("pythagorean", "Pythagorean problem",
            "Masses 3, 4 and 5 start at rest on the corners of a 3-4-5 right triangle (Burrau 1913). Violent close encounters follow, until one star is flung away for good (Szebehely & Peters 1967).",
            Behaviour.Chaotic, 2.0, null, 0,
            _ => Build([3, 4, 5], [(1, 3), (-2, -1), (1, -1)], [(0, 0), (0, 0), (0, 0)])),

        Suvakov("butterfly", "Butterfly I", 0.3068934204662031, 0.12550656701482568, 6.234674838757405, 1.0),
        Suvakov("moth", "Moth I", 0.4644451728183122, 0.39606001465268165, 14.894305175059811, 1.5),
        Suvakov("yinyang", "Yin-yang Ia", 0.5139385374621022, 0.3047359193464677, 17.32883401873753, 2.0),
        Suvakov("dragonfly", "Dragonfly", 0.08058422554080723, 0.5888360897780155, 21.272337394722346, 2.0),
        Suvakov("goggles", "Goggles", 0.08330007185042615, 0.1278892555201388, 10.46484952595475, 1.5),

        new("hierarchical", "Star, planet and moon",
            "A hierarchical triple: a Jupiter-mass planet on an ellipse as eccentric as Mercury's (e = 0.21), and a moon that starts with our Moon's eccentricity (e = 0.055). The star's pull then stretches the moon's ellipse (e up to 0.27) and slowly turns it. Well-separated scales keep it orderly: shadows drift apart only slowly. Tap the planet to follow it and zoom in on the moon.",
            Behaviour.Regular, 1.0, 2 * Math.PI / Math.Sqrt(1.001001), 2,
            _ => Hierarchical()),

        new("random", "Random triple",
            "Three random stars, bound together with no net momentum. Almost every such system is chaotic: watch the shadows peel away. Restart for a new one.",
            Behaviour.Chaotic, 1.0, null, 0,
            Random),
    ];

    public static Scenario Get(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    /// <summary>
    /// Periodic orbits found by Šuvakov & Dmitrašinović (2013): bodies at (−1,0), (1,0), (0,0),
    /// velocities (p1,p2), (p1,p2), (−2p1,−2p2). Periodic, but unstable.
    /// The paper gives p1, p2 to 6 digits, which closes the orbit only to ~1e-3. The values here were refined from
    /// the published ones by Newton shooting (adaptive RK at rtol 1e-13: find p1, p2, T with state(T) = state(0)).
    /// They differ from the paper by at most 5e-7, inside its rounding, and the orbits close to ~1e-11.
    /// The paper's periods are 6.2356, 14.8939, 17.3284, 21.2710 and 10.4668; the corrected ones differ by up to 0.002.
    /// </summary>
    private static Scenario Suvakov(string id, string name, double p1, double p2, double period, double speed) =>
        new(id, name,
            $"A periodic orbit found by Šuvakov & Dmitrašinović (2013) with a computer search. It repeats every {period:0.##} time units — until the shadows reveal it is unstable.",
            Behaviour.Unstable, speed, period, 0,
            _ => Build([1, 1, 1], [(-1, 0), (1, 0), (0, 0)], [(p1, p2), (p1, p2), (-2 * p1, -2 * p2)]));

    private static NBodySystem Lagrange()
    {
        // Equal masses on a unit circle: each feels a net pull of m/(√3 r²) towards the centre.
        double v = Math.Sqrt(1 / Math.Sqrt(3));
        var pos = new (double, double)[3];
        var vel = new (double, double)[3];
        for (int i = 0; i < 3; i++)
        {
            double a = Math.PI / 2 + i * 2 * Math.PI / 3;
            pos[i] = (Math.Cos(a), Math.Sin(a));
            vel[i] = (-v * Math.Sin(a), v * Math.Cos(a));
        }
        return Build([1, 1, 1], pos, vel);
    }

    /// <summary>
    /// A Jupiter-mass planet (10⁻³ of the star) on an orbit as eccentric as Mercury's (e = 0.2056), with a light moon
    /// whose orbit has our Moon's eccentricity (e = 0.0549). Both start at their closest point (periapsis); the moon's
    /// ellipse points a quarter turn away from the planet's. The star's tide then makes the moon's eccentricity swing
    /// between 0.055 and 0.27 and its ellipse turn (checked bound and stable for 5000 time units, ~800 planet orbits).
    /// The moon is at 0.29 of the planet's Hill radius (0.069 a), inside the stability limit for prograde moons,
    /// 0.4895 (1 − 1.0305 e_planet − 0.2738 e_moon) ≈ 0.38 Hill radii (Domingos, Winter & Yokoyama 2006).
    /// </summary>
    private static NBodySystem Hierarchical()
    {
        const double mStar = 1, mPlanet = 1e-3, mMoon = 1e-6;
        const double aPlanet = 1, ePlanet = 0.2056;
        const double aMoon = 0.02, eMoon = 0.0549;
        // Planet + moon barycentre at the planet's periapsis, moving at the Kepler periapsis speed v = √(μ(1+e)/r).
        double muPlanet = mStar + mPlanet + mMoon, rPlanet = aPlanet * (1 - ePlanet);
        double vPlanet = Math.Sqrt(muPlanet * (1 + ePlanet) / rPlanet);
        // Moon relative to the planet: at its periapsis, a quarter turn round, prograde.
        double muMoon = mPlanet + mMoon, rMoon = aMoon * (1 - eMoon);
        double vMoon = Math.Sqrt(muMoon * (1 + eMoon) / rMoon);
        (double X, double Y) rel = (0, rMoon), relV = (-vMoon, 0);
        double fPlanet = mMoon / muMoon, fMoon = mPlanet / muMoon;
        return Build([mStar, mPlanet, mMoon],
            [(0, 0), (rPlanet - fPlanet * rel.X, -fPlanet * rel.Y), (rPlanet + fMoon * rel.X, fMoon * rel.Y)],
            [(0, 0), (-fPlanet * relV.X, vPlanet - fPlanet * relV.Y), (fMoon * relV.X, vPlanet + fMoon * relV.Y)]);
    }

    private static NBodySystem Random(int seed)
    {
        var rng = new Random(seed);
        double[] m = [0.6 + 0.8 * rng.NextDouble(), 0.6 + 0.8 * rng.NextDouble(), 0.6 + 0.8 * rng.NextDouble()];
        var pos = new (double, double)[3];
        var vel = new (double, double)[3];
        for (int i = 0; i < 3; i++)
        {
            // Spread the stars around a circle so no two start on top of each other.
            double a = i * 2 * Math.PI / 3 + (rng.NextDouble() - 0.5) * 1.6;
            double r = 0.4 + 0.6 * rng.NextDouble();
            pos[i] = (r * Math.Cos(a), r * Math.Sin(a));
            vel[i] = (rng.NextDouble() - 0.5, rng.NextDouble() - 0.5);
        }
        var sys = Build(m, pos, vel);
        // Bound system: kinetic energy = 30 % of |potential| (virial ratio 0.3), so total energy is negative.
        double scale = Math.Sqrt(0.3 * -sys.PotentialEnergy() / Math.Max(sys.KineticEnergy(), 1e-12));
        for (int i = sys.VelocityOffset; i < sys.State.Length; i++) sys.State[i] *= scale;
        return sys;
    }

    private static NBodySystem Build(double[] masses, (double X, double Y)[] pos, (double X, double Y)[] vel)
    {
        int n = masses.Length;
        var state = new double[4 * n];
        for (int i = 0; i < n; i++)
        {
            state[2 * i] = pos[i].X;
            state[2 * i + 1] = pos[i].Y;
            state[2 * n + 2 * i] = vel[i].X;
            state[2 * n + 2 * i + 1] = vel[i].Y;
        }
        var sys = new NBodySystem(masses, state);
        sys.MoveToCenterOfMassFrame();
        return sys;
    }
}
