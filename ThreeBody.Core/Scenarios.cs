namespace ThreeBody.Core;

public enum Behaviour
{
    /// <summary>Nearby starts stay nearby (errors grow at most linearly).</summary>
    Regular,
    /// <summary>A periodic orbit that is unstable: tiny errors grow exponentially and it eventually breaks up.</summary>
    Unstable,
    /// <summary>Chaotic from the start.</summary>
    Chaotic,
    /// <summary>Chaotic, but dissipative: every path is pulled onto the same strange attractor (Lorenz). Not gravity.</summary>
    Attractor,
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
    Func<int, DynamicalSystem> Factory)
{
    /// <summary>Builds the initial system. <paramref name="seed"/> only matters for random scenarios.</summary>
    public DynamicalSystem Create(int seed = 0) => Factory(seed);

    /// <summary>The initial system of a scenario of stars or planets (an <see cref="NBodySystem"/>).</summary>
    public NBodySystem CreateBodies(int seed = 0) =>
        Create(seed) as NBodySystem ?? throw new InvalidOperationException($"{Id} is not a system of bodies.");

    /// <summary>Gravity at work (stars, planets, a spacecraft, Hyperion), as opposed to the pendulum, billiard and attractor comparisons.</summary>
    public bool IsGravitational => Behaviour != Behaviour.Attractor && Id is not ("pendulum" or "stadium");

    /// <summary>Freely moving bodies under their mutual gravity, integrated as an <see cref="NBodySystem"/>.</summary>
    public bool IsBodies => Create(1) is NBodySystem;

    public bool IsRandom => Id == "random";

    /// <summary>Real-world size of the units, for systems taken from measurements; null for dimensionless ones.</summary>
    public PhysicalUnits? Units { get; init; }

    /// <summary>Optional body colours (0xRRGGBB), e.g. a yellow Sun.</summary>
    public uint[]? Colors { get; init; }

    /// <summary>Two-body orbits worth marking with their closest and farthest points.</summary>
    public OrbitGuide[] Orbits { get; init; } = [];

    /// <summary>
    /// Relative error allowed per step of the adaptive Runge–Kutta method (10⁻¹² unless a system's time scale needs
    /// fewer steps: the asteroid runs for tens of thousands of years).
    /// </summary>
    public double Tolerance { get; init; } = 1e-12;

    /// <summary>Largest step of the adaptive method, in time units.</summary>
    public double MaxStep { get; init; } = 0.02;

    /// <summary>False where the fixed-step symplectic method would be far too slow (it is then never used).</summary>
    public bool AllowSymplectic { get; init; } = true;
}

public static class Scenarios
{
    // Figure-eight (Simó's values as quoted by Chenciner & Montgomery 2000): r1 = −r2 = (0.97000436, −0.24308753),
    // r3 = 0, v3 = (−0.93240737, −0.86473146), v1 = v2 = −v3/2, T = 6.32591398. Rounded to 8 digits they close only
    // to ~1e-7 after one period. Keeping the published positions (which fix the orbit's size and orientation), v3 and
    // T were refined by Newton shooting (adaptive RK at rtol 1e-14) so that the orbit closes to ~1e-13. The velocity
    // changes by under 2e-9, inside the rounding; T by 3e-8, because rounding the positions rescales the orbit.
    private const double Figure8Vx = -0.9324073681390068, Figure8Vy = -0.8647314618350125;
    private const double Figure8Period = 6.325914009782001;

    public static IReadOnlyList<Scenario> All { get; } =
    [
        new("figure8", "Figure-eight",
            "Three equal stars chase each other around one figure-eight (Moore 1993, Chenciner & Montgomery 2000). A rare stable choreography: the shadows stay together for a long time.",
            Behaviour.Regular, 1.0, Figure8Period, 0,
            _ => Build([1, 1, 1],
                [(0.97000436, -0.24308753), (-0.97000436, 0.24308753), (0, 0)],
                [(-Figure8Vx / 2, -Figure8Vy / 2), (-Figure8Vx / 2, -Figure8Vy / 2), (Figure8Vx, Figure8Vy)])),

        new("lagrange", "Lagrange triangle",
            "Lagrange's exact solution (1772): the stars stay on the corners of an equilateral triangle that turns and breathes, each one tracing a Kepler ellipse (here e = 0.5) around the centre of mass. For equal masses it is unstable: rounding errors alone eventually tear it apart.",
            Behaviour.Unstable, 1.5, LagrangePeriod, 0,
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

        new("sunearthmoon", "Sun, Earth and Moon",
            "The real Sun, Earth and Moon, starting from their measured positions and velocities on 1 January 2000 with their measured masses (NASA JPL, ephemeris DE441). Earth's orbit is slightly elliptical (e = 0.017) and the Moon's orbit is tilted 5°; the view looks down on Earth's orbital plane. Only these three bodies are simulated, so over the years Earth slowly drifts from where the other planets would really put it. Tap Earth to follow it and zoom in to see the Moon.",
            Behaviour.Regular, 1.0, null, 2,
            _ => SolarSystem.SunEarthMoon())
        {
            Units = SolarSystem.Units,
            Colors = [0xFFD166, 0x4D9FFF, 0xC8CCD6],
            Orbits =
            [
                new("Earth and Moon around the Sun", [0], [1, 2], "perihelion", "aphelion"),
                new("Moon around Earth", [1], [2], "perigee", "apogee"),
            ],
        },

        new("spacecraft", "Spacecraft, Earth and Moon",
            "A spacecraft coasting between Earth and the Moon, seen in the frame that turns with them: Arenstorf's 1963 periodic orbit, the kind of free-return path studied for Apollo, recomputed for today's measured Earth/Moon mass ratio (JPL DE441). It loops round the far side of Earth, swings past the Moon 630 km above its surface and repeats every 74.1 days. The pass near the Moon makes it so sensitive that starting a few metres off eventually sends the craft somewhere else entirely. Earth, Moon and the five Lagrange points are drawn to scale.",
            Behaviour.Unstable, 1.0, SpacecraftPeriod, 0,
            _ => new RestrictedThreeBody(EarthMoonMu, EarthMoonDistanceKm, ArenstorfX, 0, 0, SpacecraftVy))
        {
            Units = new PhysicalUnits(EarthMoonDistanceKm, EarthMoonTimeUnitDays),
            Colors = [0x69F0AE],
        },

        new("hyperion", "Hyperion's tumble",
            "Saturn's moon Hyperion, a 360 km sponge-like potato, cannot settle into a steady spin: on its elliptical orbit Saturn's tide pulls on its long axis harder near Saturn than far away, and the spin becomes chaotic (Wisdom, Peale & Mignard 1984; confirmed by Voyager and Cassini). This is their model with Hyperion's real orbit (e = 0.123) and Cassini-based moments of inertia, starting the way tides leave most moons: the long axis facing Saturn and turning once per orbit. The moon is drawn hugely enlarged; the shadows show its orientation.",
            Behaviour.Chaotic, 3.0, null, 0,
            _ => new HyperionSpin(HyperionEccentricity, HyperionOmega0Squared, theta: 0, spin: 1))
        {
            Units = new PhysicalUnits(HyperionSemiMajorAxisKm, HyperionPeriodDays / (2 * Math.PI)),
            Colors = [0xD9B38C],
        },

        new("kirkwood", "Asteroid in a Kirkwood gap",
            "Real Solar System chaos: an asteroid 2.50 au from the Sun, where it goes round three times for every orbit of Jupiter (the 3:1 resonance). Jack Wisdom showed in 1982 that such orbits are chaotic: they stay nearly round for long stretches, then stretch out until they cross Mars's orbit (dashed), and sooner or later Mars throws them out. That is why the asteroid belt has a gap here, and one way meteorites reach Earth. Jupiter follows its real orbit, about 400 years pass every second, and this asteroid first crosses Mars's orbit after about 12,400 years. Its chaos is slow: the shadows stay together far longer than anyone will watch.",
            Behaviour.Chaotic, KirkwoodSpeed, null, 2,
            _ => KirkwoodGap.Create())
        {
            Units = SolarSystem.Units,
            Colors = [0xFFD166, 0xE0A86B, 0xD8D2C4],
            Orbits = [new("Asteroid around the Sun", [0], [2], "perihelion", "aphelion")],
            Tolerance = KirkwoodTolerance,
            MaxStep = 2,
            AllowSymplectic = false,
        },

        new("galaxy", "A star in a galaxy",
            "One star orbiting inside a galaxy, in the potential Michel Hénon and Carl Heiles used in 1964 to ask whether stars obey a hidden third conservation law. They found that at low energy they do and the motion is regular, but at higher energy most orbits turn chaotic. This star has energy 1/8, where both kinds coexist, and starts in the chaotic part. It can never cross the solid curve (all its energy would be potential there); the dashed triangle is the edge it could escape through at energy 1/6.",
            Behaviour.Chaotic, 6.0, null, 0,
            _ => HenonHeiles.AtEnergy(GalaxyEnergy, 0, GalaxyStartY))
        {
            Colors = [0xFFE08A],
        },

        new("random", "Random triple",
            "Three random stars, bound together with no net momentum. Almost every such system is chaotic: watch the shadows peel away. Restart for a new one.",
            Behaviour.Chaotic, 1.0, null, 0,
            Random),

        new("pendulum", "Double pendulum",
            "Not astronomy, for comparison: a pendulum hanging from a pendulum, two 1 kg bobs on 1 m rods under standard gravity, released from rest with both arms horizontal. It follows Newton's laws as exactly as the planets do, conserves its energy, and runs in real time, yet within seconds its shadows swing differently: the textbook example of chaos you can build on a desk.",
            Behaviour.Chaotic, 1.0, null, 1,
            _ => new DoublePendulum(Math.PI / 2, Math.PI / 2))
        {
            Units = new PhysicalUnits(0.001, 1.0 / 86400),
            Colors = [0x4DD9FF, 0xFF6B6B],
        },

        new("stadium", "Stadium billiard",
            "Not gravity, for comparison: a ball rolling without friction on a stadium-shaped table, bouncing off the walls like light off a mirror. Leonid Bunimovich proved in 1979 that this simple table is chaotic: the half-circles focus nearby paths, and the straight sides give them room to spread apart again. On a round table the motion would be perfectly regular. The ball moves exactly, with no approximation, and its shadows part after about 40 time units, some 20 bounces.",
            Behaviour.Chaotic, 3.0, null, 0,
            _ => StadiumBilliard.Start(StadiumHalfLength, StadiumRadius, StadiumX, StadiumY, StadiumAngleDeg * Math.PI / 180))
        {
            Colors = [0xFFE08A],
        },

        new("duffing", "Driven spring (Ueda)",
            "Not gravity, for comparison: a weight on a spring that stiffens as it stretches, with a little friction, pushed back and forth by a steady rhythm. In 1961 Yoshisuke Ueda saw this circuit on an analogue computer swing irregularly forever, one of the first sightings of chaos (published 1979). Drawn as position across and speed up. Friction pulls every start onto the same tangled attractor, so the shadows spread over it rather than flying apart.",
            Behaviour.Attractor, 3.0, null, 0,
            _ => new DuffingOscillator(0, 0))
        {
            Colors = [0x7CFFB2],
        },

        new("chua", "Chua's circuit",
            "Not gravity, for comparison: a real electronic circuit, two capacitors, a coil, a resistor and one nonlinear part (Chua's diode), whose voltages never settle into a repeating pattern. Its double-scroll attractor was seen in 1984 and proved chaotic in 1986 (Chua, Komuro & Matsumoto); you can build one on a breadboard. Drawn as the first capacitor's voltage across and the coil's current up; the path winds round one marked point, then the other, switching unpredictably.",
            Behaviour.Attractor, 2.0, null, 0,
            _ => new ChuaCircuit(0.1, 0, 0))
        {
            Colors = [0xFF8FA3],
        },

        new("rossler", "Rössler attractor",
            "Not gravity, for comparison: Otto Rössler's 1976 search for the simplest equations with chaos, three equations with a single nonlinear term (a = b = 0.2, c = 5.7). Seen from above: the path spirals outwards until it flares up out of the plane and is folded back in near the middle, a stretch-and-fold that repeats forever without repeating exactly.",
            Behaviour.Attractor, 3.0, null, 0,
            _ => new RosslerSystem(0, 0, 0))
        {
            Colors = [0xFFB86B],
        },

        new("lorenz", "Lorenz attractor",
            "For comparison, a different kind of chaos, and not gravity: Lorenz's 1963 model of convection in a fluid heated from below (σ = 10, ρ = 28, β = 8/3), starting where Lorenz did, at (0, 1, 0), and seen side-on (x across, z up). The dot is the state of the whole fluid, not a star. Its shadows separate as fast as in a chaotic triple (λ ≈ 0.91), but the system loses volume in phase space, so every path is pulled onto the same butterfly-shaped attractor: the shadows end up scattered over the wings, never flung away, and there is no energy to conserve.",
            Behaviour.Attractor, 0.6, null, 0,
            _ => new LorenzSystem(0, 1, 0))
        {
            Colors = [0xC59BFF],
        },

        new("lorenz96", "Lorenz-96 weather",
            "Edward Lorenz's 1996 toy atmosphere: 40 numbers stand for the weather at 40 places around a circle of latitude, each carried along by its neighbours like wind, damped, and driven by a constant forcing F = 8. Each dot is one place, drawn farther out the higher its value (the dashed circle is zero). It starts calm with one place nudged by 0.01 and breaks into travelling waves within about 5 days. Errors double about every 2 days (one time unit is 5 days), so even a start wrong by 10⁻⁸ gives a useless forecast after about a month: the reason forecasts stop at about two weeks.",
            Behaviour.Attractor, 0.4, null, 0,
            _ => Lorenz96.Calm(0.01))
        {
            Units = new PhysicalUnits(0, Lorenz96DayLength),
            Colors = Enumerable.Repeat(0x7FD8FFu, Lorenz96.Sites).ToArray(),
        },
    ];

    // ── Spacecraft between Earth and the Moon (circular restricted three-body problem)
    /// <summary>The Moon's semi-major axis (mean Earth–Moon distance), km (Simon et al. 1994).</summary>
    public const double EarthMoonDistanceKm = 384399;
    /// <summary>m_Moon / (m_Earth + m_Moon) from the JPL DE441 GM values (Park et al. 2021).</summary>
    public static double EarthMoonMu => SolarSystem.GmMoon / (SolarSystem.GmEarth + SolarSystem.GmMoon);
    /// <summary>The unit of time 1/n, n = √(G(M + m)/a³), in days: the sidereal month of the model divided by 2π.</summary>
    // Computed properties, not static fields: All (above) is built first and reads them.
    public static double EarthMoonTimeUnitDays =>
        Math.Sqrt(Math.Pow(EarthMoonDistanceKm, 3) / (SolarSystem.GmEarth + SolarSystem.GmMoon)) / 86400;
    /// <summary>Arenstorf's published orbit (as in Hairer, Nørsett &amp; Wanner 1993, for μ = 0.012277471).</summary>
    public const double ArenstorfMu = 0.012277471, ArenstorfX = 0.994, ArenstorfVy = -2.00158510637908252240537862224,
        ArenstorfPeriod = 17.0652165601579625588917206249;
    /// <summary>
    /// The same orbit for today's μ. Arenstorf's x₀ is kept; v₀ and T were re-solved by Newton's method using the
    /// orbit's mirror symmetry (y = 0 and ẋ = 0 again at T/2), stepping μ from Arenstorf's value to today's in 200
    /// steps (adaptive RK, rtol 1e-14). The same procedure reproduces Arenstorf's own v₀ and T to 3e-14. The orbit
    /// closes to 8e-10 after a full period, as Arenstorf's does with its own μ.
    /// </summary>
    public const double SpacecraftVy = -2.0117041225305705, SpacecraftPeriod = 17.066292489090365;

    // ── Hyperion (JPL mean orbital elements; moments of inertia from the Cassini shape, Harbison et al. 2011)
    public const double HyperionSemiMajorAxisKm = 1481009, HyperionEccentricity = 0.1230061, HyperionPeriodDays = 21.276609;
    public const double HyperionA = 0.314, HyperionB = 0.474, HyperionC = 0.542;
    /// <summary>ω₀² = 3(B − A)/C.</summary>
    public const double HyperionOmega0Squared = 3 * (HyperionB - HyperionA) / HyperionC;

    // ── Hénon–Heiles galaxy: energy 1/8 (one of Hénon & Heiles' three energies), starting on their surface of section
    // x = 0 at y = −0.1 with ẏ = 0, in the chaotic sea (the app measures λ ≈ 0.06; from y = 0.3 at the same energy the
    // orbit is regular, λ < 10⁻³).
    public const double GalaxyEnergy = 1.0 / 8, GalaxyStartY = -0.1;

    // ── Asteroid in the 3:1 Kirkwood gap (see KirkwoodGap). Tens of thousands of years must pass, so the adaptive
    // method runs at 10⁻⁹ instead of 10⁻¹² (the app checked that the asteroid's eccentricity follows the same path to
    // four digits over 30,000 years at both). 2,500 time units a second is about 400 years.
    public const double KirkwoodTolerance = 1e-9, KirkwoodSpeed = 2500;

    // ── Stadium billiard: Bunimovich's table with straight walls as long as the half-circles' diameter (A = R = 1);
    // the ball starts at (0.5, 0.3) moving at 40° to the long axis, at speed 1. (From the centre at 30° it would sit on
    // the unstable "bow-tie" periodic orbit for its first 40 time units.)
    public const double StadiumHalfLength = 1, StadiumRadius = 1, StadiumX = 0.5, StadiumY = 0.3, StadiumAngleDeg = 40;

    // ── Lorenz-96: one time unit stands for 5 days (Lorenz & Emanuel 1998).
    public const double Lorenz96DayLength = 5;

    /// <summary>The systems under gravity: everything except the pendulum and Lorenz comparisons.</summary>
    public static IEnumerable<Scenario> Gravitational => All.Where(s => s.IsGravitational);

    /// <summary>The systems of freely moving stars and planets (N-body), whose state is all positions and velocities.</summary>
    public static IEnumerable<Scenario> Bodies => All.Where(s => s.IsBodies);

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
            $"A periodic orbit found by Šuvakov & Dmitrašinović (2013) with a computer search. It repeats every {period.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} time units — until the shadows reveal it is unstable.",
            Behaviour.Unstable, speed, period, 0,
            _ => Build([1, 1, 1], [(-1, 0), (1, 0), (0, 0)], [(p1, p2), (p1, p2), (-2 * p1, -2 * p2)]));

    /// <summary>Eccentricity of each star's ellipse in the Lagrange solution (any 0 ≤ e < 1 is an exact solution).</summary>
    public const double LagrangeEccentricity = 0.5;

    /// <summary>
    /// Equal masses m on the corners of an equilateral triangle, distance r from the centre: the two pulls of G m²/s²
    /// (side s = √3 r) meet at 60°, so each star feels G m²/(√3 r²) towards the centre, an inverse-square force with
    /// μ = m/√3. Each star then moves on a Kepler ellipse with that μ and the triangle stays equilateral (homographic
    /// solution). They start at the closest point, r = a(1 − e), at the Kepler speed √(μ(1 + e)/r); a = 1.
    /// </summary>
    private static NBodySystem Lagrange()
    {
        const double m = 1, a = 1, e = LagrangeEccentricity;
        double mu = m / Math.Sqrt(3), r = a * (1 - e);
        double v = Math.Sqrt(mu * (1 + e) / r);
        var pos = new (double, double)[3];
        var vel = new (double, double)[3];
        for (int i = 0; i < 3; i++)
        {
            double ang = Math.PI / 2 + i * 2 * Math.PI / 3;
            pos[i] = (r * Math.Cos(ang), r * Math.Sin(ang));
            vel[i] = (-v * Math.Sin(ang), v * Math.Cos(ang));
        }
        return Build([m, m, m], pos, vel);
    }

    /// <summary>Kepler's third law with μ = m/√3 and a = 1: T = 2π √(a³/μ).</summary>
    private static double LagrangePeriod => 2 * Math.PI * Math.Sqrt(Math.Sqrt(3));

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
        // A planar system: z and its velocity stay 0.
        int n = masses.Length, d = NBodySystem.Dim;
        var state = new double[2 * d * n];
        for (int i = 0; i < n; i++)
        {
            state[d * i] = pos[i].X;
            state[d * i + 1] = pos[i].Y;
            state[d * n + d * i] = vel[i].X;
            state[d * n + d * i + 1] = vel[i].Y;
        }
        var sys = new NBodySystem(masses, state);
        sys.MoveToCenterOfMassFrame();
        return sys;
    }
}
