using System.Globalization;

namespace ThreeBody.Core;

/// <summary>One piece of a "math behind it" page.</summary>
public abstract record MathBlock;
public sealed record MathHeading(string Text) : MathBlock;
public sealed record MathText(string Text) : MathBlock;
/// <summary>An equation, shown on its own line.</summary>
public sealed record MathFormula(string Text) : MathBlock;
/// <summary>Name–value rows, e.g. the starting positions.</summary>
public sealed record MathValues(IReadOnlyList<(string Name, string Value)> Rows) : MathBlock;

/// <summary>
/// The math behind each system: its theory and sources, plus numbers computed from the exact starting state the app
/// integrates (masses, positions, velocities, energy, angular momentum, orbital elements).
/// </summary>
public static class ScenarioMath
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static IReadOnlyList<MathBlock> For(Scenario s, int seed)
    {
        if (s.Create(seed) is LorenzSystem lorenz) return Lorenz(lorenz);
        var sys = s.CreateBodies(seed);
        var b = new List<MathBlock>();

        b.Add(new MathHeading("Newton's equations"));
        b.Add(new MathText(
            "Every star is pulled by each of the others with a force proportional to both masses and falling off with the " +
            "square of the distance. For star i this gives its acceleration:"));
        b.Add(new MathFormula("r̈ᵢ = Σⱼ≠ᵢ G mⱼ (rⱼ − rᵢ) / |rⱼ − rᵢ|³"));
        b.Add(new MathText(
            "For three bodies that is nine coupled second-order equations (x, y and z of each). Unlike two bodies, they " +
            "have no general solution in closed form (Bruns 1887, Poincaré 1890), so the app integrates them numerically." +
            (s.Units is null ? " Units are chosen so that G = 1." : "")));

        b.AddRange(Specific(s, sys, seed));

        b.Add(new MathHeading("Starting values used"));
        b.Add(new MathText(s.Units is null
            ? "Exactly as integrated, in the centre-of-mass frame (G = 1):"
            : "Exactly as integrated, in the centre-of-mass frame of the three bodies. Units: masses in Sun masses, " +
              "lengths in au, velocities in au per time unit τ (see above):"));
        var rows = new List<(string, string)>();
        for (int i = 0; i < sys.Count; i++)
        {
            string n = BodyName(s, i);
            var (x, y, z) = sys.Position3(i);
            var (vx, vy, vz) = sys.Velocity3(i);
            rows.Add(($"m{Sub(i + 1)} ({n})", R(sys.Masses[i])));
            rows.Add(($"r{Sub(i + 1)}", z == 0 ? $"({R(x)}, {R(y)})" : $"({R(x)}, {R(y)}, {R(z)})"));
            rows.Add(($"v{Sub(i + 1)}", vz == 0 ? $"({R(vx)}, {R(vy)})" : $"({R(vx)}, {R(vy)}, {R(vz)})"));
        }
        b.Add(new MathValues(rows));

        b.Add(new MathHeading("What is conserved"));
        b.Add(new MathText("Gravity alone never changes these totals, so they test the calculation (the app shows the energy drift):"));
        b.Add(new MathFormula("E = Σ ½ mᵢ |vᵢ|² − Σᵢ<ⱼ G mᵢ mⱼ / |rᵢ − rⱼ|"));
        b.Add(new MathFormula("L = Σ mᵢ rᵢ × vᵢ        P = Σ mᵢ vᵢ = 0"));
        var (lx, ly, lz) = sys.AngularMomentum3();
        b.Add(new MathValues(
        [
            ("Energy E", R(sys.Energy())),
            ("Kinetic + potential", $"{R(sys.KineticEnergy())} + ({R(sys.PotentialEnergy())})"),
            ("Angular momentum L", lx == 0 && ly == 0 ? R(lz) : $"({R(lx)}, {R(ly)}, {R(lz)})"),
        ]));

        b.Add(new MathHeading("How the app solves it"));
        b.Add(new MathText(
            "Adaptive Runge–Kutta (Dormand & Prince 1980, order 5 with an order-4 error estimate): each step's error is " +
            "estimated and kept below 10⁻¹² of every coordinate (plus 10⁻¹⁴), so steps shrink automatically during close " +
            "passes. The alternative, Yoshida's 4th-order symplectic method (1990), uses a fixed step of 0.001 and keeps " +
            "the energy error bounded over long times."));

        b.Add(new MathHeading("Measuring chaos"));
        b.Add(new MathText(
            "Shadows start with one star moved a distance ε. Their separation δ(t) is tracked; in a chaotic system it grows " +
            "exponentially, δ ≈ ε e^{λt}, where λ is the largest Lyapunov exponent. The app estimates λ with Benettin's " +
            "method (1980): a twin starts d₀ = 10⁻⁸ away in positions and velocities, and after each frame its distance d " +
            "is measured and scaled back to d₀:"));
        b.Add(new MathFormula("λ ≈ (1/t) Σ ln(dₖ / d₀)"));
        b.Add(new MathText("Prediction is lost when δ reaches Δ, 10 % of the system's size, after about"));
        b.Add(new MathFormula("t ≈ (1/λ) ln(Δ / ε)"));
        b.Add(new MathText(
            "so measuring the start ten times more precisely only adds ln 10 / λ to the time a forecast stays useful."));
        return b;
    }

    /// <summary>The Lorenz comparison: not gravity, so a page of its own.</summary>
    private static IReadOnlyList<MathBlock> Lorenz(LorenzSystem sys)
    {
        double sg = sys.Sigma, rho = sys.Rho, bt = sys.Beta;
        var (cx, cy, cz) = sys.FixedPoint(1);
        double rhoHopf = sg * (sg + bt + 3) / (sg - bt - 1);
        double div = sys.VolumeGrowthRate;
        const double Lambda1 = 0.9056; // largest Lyapunov exponent for σ = 10, ρ = 28, β = 8/3 (Sprott 2003)
        double lambda3 = div - Lambda1; // the exponents add up to the divergence; the middle one is 0 for a flow
        var b = new List<MathBlock>
        {
            new MathHeading("Lorenz's equations"),
            new MathText(
                "Not gravity: Edward Lorenz (1963) cut a model of convection in a layer of fluid heated from below " +
                "(Saltzman 1962) down to three numbers. x is how fast the fluid rolls over, y the temperature difference " +
                "between rising and sinking fluid, and z how far the temperature profile is bent away from a straight line:"),
            new MathFormula("dx/dt = σ (y − x)"),
            new MathFormula("dy/dt = x (ρ − z) − y"),
            new MathFormula("dz/dt = x y − β z"),
            new MathText(
                "σ is the Prandtl number (how viscous the fluid is compared with how fast heat spreads), ρ the Rayleigh " +
                "number relative to the one where convection starts (how hard it is heated), and β a shape factor. " +
                "Lorenz used σ = 10, β = 8/3 and ρ = 28, and so does the app. The dot on screen is the whole state " +
                "(x, y, z), drawn side-on: x across, z up."),

            new MathHeading("Where it would rest"),
            new MathText(
                "The equations stand still at three points: the origin (no convection) and two steady rolls, one turning " +
                "each way, at the centres of the two wings:"),
            new MathFormula("C± = (±√(β(ρ − 1)), ±√(β(ρ − 1)), ρ − 1)"),
            new MathValues(
            [
                ("C+", $"({F(cx)}, {F(cy)}, {F(cz)})"),
                ("C−", $"({F(-cx)}, {F(-cy)}, {F(cz)})"),
            ]),
            new MathText(
                "The origin is unstable for ρ > 1, and the two rolls for ρ > σ(σ + β + 3)/(σ − β − 1) = " + F(rhoHopf) +
                ". At ρ = 28 all three repel, so the state can never settle: it spirals out around one roll until it is " +
                "thrown over to the other, a number of turns that never repeats."),

            new MathHeading("Why there is an attractor"),
            new MathText(
                "A small blob of starting states changes volume at the rate given by the divergence of the flow, which " +
                "here is the same constant everywhere:"),
            new MathFormula("∇·f = ∂ẋ/∂x + ∂ẏ/∂y + ∂ż/∂z = −(σ + 1 + β) = " + F(div)),
            new MathText(
                "So every volume shrinks by a factor e every " + F(-1 / div) + " time units, and all paths are squeezed " +
                "onto a set of zero volume: the strange attractor. Warwick Tucker (2002) proved with a computer-assisted " +
                "proof that it really exists (Smale's 14th problem). Gravity is the opposite: it conserves phase-space " +
                "volume (Liouville's theorem), so a three-body system has no attractor to fall onto."),

            new MathHeading("Measuring chaos"),
            new MathText(
                "Shadows start ε away and the twin of Benettin's method measures the growth rate, exactly as for the " +
                "three-body systems:"),
            new MathFormula("λ ≈ (1/t) Σ ln(dₖ / d₀)"),
            new MathText(
                "The three Lyapunov exponents of a flow like this are λ₁ > 0 (stretching along the attractor), 0 (along " +
                "the path) and λ₃ < 0 (squeezing onto it), and they add up to the divergence. That gives the attractor's " +
                "Kaplan–Yorke dimension, a fractal just over 2:"),
            new MathValues(
            [
                ("λ₁ (published)", F(Lambda1)),
                ("λ₃ = ∇·f − λ₁", F(lambda3)),
                ("Dimension 2 + λ₁/|λ₃|", F(2 + Lambda1 / -lambda3)),
            ]),
            new MathText(
                "Prediction is lost after about t ≈ (1/λ) ln(Δ/ε), as for the stars. Here Δ is 10 % of the attractor's " +
                "size, taken as a round " + R(LorenzSystem.AttractorRadius) + ". The shadows then spread over both wings " +
                "but never leave them, while in the Pythagorean problem a star is thrown out for good."),
            new MathText(
                "Lorenz met this himself: in 1961 he restarted a run of his weather model from numbers rounded to three " +
                "digits, and the new forecast soon had nothing to do with the old one. His 1972 talk asked whether the " +
                "flap of a butterfly's wings in Brazil could set off a tornado in Texas, which named the \"butterfly " +
                "effect\". (The Butterfly I three-body orbit is named for its shape.)"),

            new MathHeading("How the app solves it"),
            new MathText(
                "With the same adaptive Runge–Kutta (Dormand & Prince 1980, tolerance 10⁻¹²) as the stars. The symplectic " +
                "method is never used here: it is built to keep energy, and this system has none."),

            new MathHeading("Starting values used"),
            new MathText("Lorenz's own starting point from his 1963 paper:"),
            new MathValues(
            [
                ("(x, y, z)", $"({R(sys.State[0])}, {R(sys.State[1])}, {R(sys.State[2])})"),
                ("σ, ρ, β", $"{R(sg)}, {R(rho)}, 8/3"),
            ]),
        };
        return b;
    }

    private static IEnumerable<MathBlock> Specific(Scenario s, NBodySystem sys, int seed) => s.Id switch
    {
        "figure8" => Figure8(s),
        "lagrange" => Lagrange(s),
        "pythagorean" => Pythagorean(),
        "sunearthmoon" => SunEarthMoon(s, sys),
        "random" => RandomTriple(seed),
        _ when Published.ContainsKey(s.Id) => Suvakov(s, sys),
        _ => [],
    };

    private static IEnumerable<MathBlock> Figure8(Scenario s)
    {
        yield return new MathHeading("The figure-eight");
        yield return new MathText(
            "Found numerically by Cris Moore (1993) and proved to exist by Alain Chenciner and Richard Montgomery (2000), " +
            "who showed it minimises the action ∫(K − U) dt among paths with its symmetries. Three equal masses follow " +
            "one curve, a third of a period apart (a \"choreography\"):");
        yield return new MathFormula("r₂(t) = r₁(t + T/3),   r₃(t) = r₁(t + 2T/3)");
        yield return new MathText(
            "Total angular momentum is exactly zero. Carles Simó (2002) found it linearly stable, which is why the shadows " +
            "stay with it here, unlike the other periodic orbits.");
        yield return new MathText(
            "Start: the stars are in a line with star 3 in the middle, r₁ = −r₂ = (0.97000436, −0.24308753), r₃ = 0, " +
            "v₁ = v₂ = −v₃/2 with v₃ = (−0.93240737, −0.86473146) and T = 6.32591398 as published. Rounded to 8 digits " +
            "these leave the orbit open by about 10⁻⁷ after one turn, so v₃ and T were refined by Newton's method " +
            "(find v₃, T with state(T) = state(0)): v₃ changed by less than 2·10⁻⁹ and the orbit now closes to 10⁻¹².");
        yield return new MathValues([("Period T", R(s.Period!.Value))]);
    }

    private static IEnumerable<MathBlock> Lagrange(Scenario s)
    {
        double e = Scenarios.LagrangeEccentricity;
        yield return new MathHeading("Lagrange's triangle");
        yield return new MathText(
            "Joseph-Louis Lagrange (1772) found that three bodies on the corners of an equilateral triangle can keep that " +
            "shape forever. For equal masses m at distance r from the centre, the triangle's side is s = √3 r and the two " +
            "pulls of G m²/s² meet at 60°, adding up to one force towards the centre:");
        yield return new MathFormula("F = √3 G m² / s² = G m² / (√3 r²)");
        yield return new MathText(
            "That is an inverse-square force, so each star moves on a Kepler ellipse with μ = G m/√3 and the centre of mass " +
            "at a focus, while the triangle turns and breathes but stays equilateral (a homographic solution). Any " +
            "eccentricity works; here e = " + R(e) + " with a = 1, starting at the closest point:");
        yield return new MathFormula("r = a(1 − e),   v = √(μ (1 + e) / r),   T = 2π √(a³ / μ)");
        yield return new MathValues(
        [
            ("Closest distance a(1 − e)", R(1 - e)),
            ("Farthest distance a(1 + e)", R(1 + e)),
            ("Period T", R(s.Period!.Value)),
        ]);
        yield return new MathText(
            "Stability (Gascheau 1843, Routh 1875): the triangle survives small disturbances only if " +
            "27(m₁m₂ + m₂m₃ + m₃m₁) < (m₁ + m₂ + m₃)², which needs one mass to dominate (the Sun, Jupiter and its Trojan " +
            "asteroids). Equal masses give 81 > 9, and on elliptic orbits it is unstable for every e (Roberts 2002), so " +
            "the tiny rounding errors of the computer grow until the triangle breaks.");
    }

    private static IEnumerable<MathBlock> Pythagorean()
    {
        yield return new MathHeading("Burrau's problem");
        yield return new MathText(
            "Carl Burrau (1913) placed masses 3, 4 and 5 at rest on the corners of a right triangle with sides 3, 4 and 5, " +
            "each mass opposite the side of its own length. With nothing moving, total angular momentum is zero, so the " +
            "stars fall together and swing past each other in very close encounters (down to about 4·10⁻⁴ here), which " +
            "only an adaptive step can follow.");
        yield return new MathText(
            "Victor Szebehely and C. Frederick Peters (1967) integrated it to the end: after a long chaotic dance the " +
            "masses 4 and 5 form a tight binary and mass 3 is thrown out for good, the two moving apart in opposite " +
            "directions (momentum is conserved). In this app the escape happens at t ≈ 65.");
        yield return new MathFormula("E = −769/60 ≈ −12.8167");
    }

    private static IEnumerable<MathBlock> SunEarthMoon(Scenario s, NBodySystem sys)
    {
        double tau = SolarSystem.TimeUnitDays;
        yield return new MathHeading("Real data");
        yield return new MathText(
            "Positions and velocities of Earth and the Moon relative to the Sun at 1 January 2000, 12:00 TDB (J2000.0), " +
            "and each body's GM, come unrounded from NASA JPL Horizons (planetary ephemeris DE441), in the ecliptic frame " +
            "of J2000:");
        yield return new MathValues(
        [
            ("GM Sun", $"{R(SolarSystem.GmSun)} km³/s²"),
            ("GM Earth", $"{R(SolarSystem.GmEarth)} km³/s²"),
            ("GM Moon", $"{R(SolarSystem.GmMoon)} km³/s²"),
            ("1 au", $"{R(SolarSystem.AuKm)} km"),
        ]);
        yield return new MathText("To make G = 1, masses are in Sun masses, lengths in au, and time in τ with G M☉ = 1 au³/τ²:");
        yield return new MathFormula("τ = 1 / √(GM☉ in au³/day²) = " + R(tau) + " days");

        yield return new MathHeading("Kepler's laws, from the data");
        yield return new MathText(
            "With the other bodies switched off, a pair would follow a Kepler ellipse fixed by its relative position r and " +
            "velocity v (the osculating orbit). Kepler's laws come from these formulas:");
        yield return new MathFormula("μ = G(M + m),   a = 1 / (2/r − v²/μ),   T = 2π √(a³/μ)");
        yield return new MathFormula("e = |v × h / μ − r / r|,   h = r × v");
        var earth = Kepler.Osculating(sys, [0], [1, 2]);
        var moon = Kepler.Osculating(sys, [1], [2]);
        yield return new MathValues(
        [
            ("Earth–Moon around the Sun: a", $"{R(earth.A)} au"),
            ("e", R(earth.E)),
            ("perihelion / aphelion", $"{R(earth.PeriapsisDistance)} / {R(earth.ApoapsisDistance)} au"),
            ("period", $"{R(earth.Period * tau)} days"),
            ("Moon around Earth: a", $"{R(moon.A * SolarSystem.AuKm)} km"),
            ("e", R(moon.E)),
            ("perigee / apogee", $"{R(moon.PeriapsisDistance * SolarSystem.AuKm)} / {R(moon.ApoapsisDistance * SolarSystem.AuKm)} km"),
            ("period", $"{R(moon.Period * tau)} days"),
        ]);
        yield return new MathText(
            "Earth's orbit is an ellipse, but a nearly round one: its two axes differ by only 0.014 %. The Sun sits " +
            "a·e ≈ 2.5 million km from the ellipse's centre, so Earth is 5 million km closer in early January (perihelion) " +
            "than in early July (aphelion). The dashed line on screen joins those two points.");

        yield return new MathHeading("Why the Moon is not a simple ellipse");
        yield return new MathText(
            "The Moon stays well inside Earth's Hill sphere, the region where Earth's pull beats the Sun's tide:");
        double rHill = earth.A * Math.Cbrt((sys.Masses[1] + sys.Masses[2]) / (3 * sys.Masses[0])) * SolarSystem.AuKm;
        yield return new MathFormula("r_H = a ∛(m / 3M) = " + rHill.ToString("#,0", Inv) + " km");
        yield return new MathText(
            "But the Sun still pulls on it about twice as hard as Earth does, and the difference across the Moon's orbit " +
            "(the solar tide) keeps changing its orbit: it stretches and relaxes it (evection, every 31.8 days), turns " +
            "the long axis once in 8.85 years, and turns the tilted orbit's line of nodes once in 18.6 years. None of " +
            "this is programmed in: it appears because the app solves the full three-body equations. That is why the " +
            "perigee and apogee shown when you follow Earth keep changing.");

        yield return new MathHeading("What is left out");
        yield return new MathText(
            "The other planets (mainly Venus and Jupiter), Earth's flattening, tides and relativity. Compared with JPL, the " +
            "Earth–Moon distance still agrees within 1 km after 10 years, while Earth's position around the Sun drifts by " +
            "about 6,700 km a year because of the missing planets.");
    }

    private static readonly Dictionary<string, (double P1, double P2, double T)> Published = new()
    {
        ["butterfly"] = (0.306893, 0.125507, 6.2356),
        ["moth"] = (0.464445, 0.396060, 14.8939),
        ["yinyang"] = (0.513938, 0.304736, 17.3284),
        ["dragonfly"] = (0.080584, 0.588836, 21.2710),
        ["goggles"] = (0.083300, 0.127889, 10.4668),
    };

    private static IEnumerable<MathBlock> Suvakov(Scenario s, NBodySystem sys)
    {
        var (p1, p2, t) = Published[s.Id];
        // v₁ of the uncentred start is (p1, p2); the centre-of-mass shift does not change velocities here (P = 0).
        var (v1x, v1y, _) = sys.Velocity3(0);
        yield return new MathHeading("A periodic orbit found by computer");
        yield return new MathText(
            "Milovan Šuvakov and Veljko Dmitrašinović (2013) searched numerically for orbits that come back exactly to " +
            "where they started, and found 13 new distinct orbits in four classes; until then only three families were " +
            "known (Lagrange–Euler, Broucke–Hénon and the figure-eight). They all have three equal masses, zero angular momentum and the same kind of start: the stars " +
            "in a line, star 3 in the middle, and the outer two moving in parallel:");
        yield return new MathFormula("r₁ = (−1, 0),  r₂ = (1, 0),  r₃ = (0, 0)");
        yield return new MathFormula("v₁ = v₂ = (p₁, p₂),  v₃ = −2 (p₁, p₂)");
        yield return new MathText(
            "Orbits are classified by how they wind around the three collision points on the \"shape sphere\" " +
            "(the triangle's shape, ignoring size and rotation); " + s.Name + " is one class. The paper gives p₁, p₂ " +
            "and T to 6 digits, which leaves the orbit open by about 10⁻³ after one period, so they were refined with " +
            "Newton's method (find p₁, p₂, T with state(T) = state(0)) within that rounding:");
        yield return new MathValues(
        [
            ("published p₁, p₂, T", $"{R(p1)}, {R(p2)}, {R(t)}"),
            ("used p₁", R(v1x)),
            ("used p₂", R(v1y)),
            ("used T", R(s.Period!.Value)),
        ]);
        yield return new MathText(
            "The orbit closes to about 10⁻¹⁰ but it is unstable: any error, even rounding in the 16th digit, grows " +
            "exponentially, and after some tens of periods the stars leave it.");
    }

    private static IEnumerable<MathBlock> RandomTriple(int seed)
    {
        yield return new MathHeading("A random bound triple");
        yield return new MathText(
            $"This one (number {seed}) is generated, not taken from a paper: masses between 0.6 and 1.4, positions spread " +
            "round a circle, random velocities, then the centre of mass is put at rest and the velocities are scaled so " +
            "that the kinetic energy K is 30 % of the potential energy's size |U|. Then E = K + U < 0, so the system is " +
            "bound: no star can leave without another one falling deeper.");
        yield return new MathFormula("K = 0.3 |U|   (a settled system has ⟨K⟩ = ½ ⟨|U|⟩, the virial theorem)");
        yield return new MathText(
            "Starting colder than that, the triple first collapses and then shares energy chaotically in close " +
            "encounters. Almost every such system ends the same way: one star (usually the lightest) is thrown out and " +
            "the other two leave as a binary (Valtonen & Karttunen, The Three-Body Problem, 2006). Tap restart for a new " +
            "triple.");
    }

    private static string BodyName(Scenario s, int i) => s.Id switch
    {
        "sunearthmoon" => i switch { 0 => "Sun", 1 => "Earth", _ => "Moon" },
        _ => $"star {i + 1}",
    };

    private static string Sub(int i) => i switch { 1 => "₁", 2 => "₂", 3 => "₃", _ => i.ToString(Inv) };

    /// <summary>Round-trip formatting: the exact double, nothing rounded.</summary>
    private static string R(double v) => v.ToString("R", Inv);
    /// <summary>A derived value, to 4 decimals.</summary>
    private static string F(double v) => v.ToString("0.####", Inv);
}
