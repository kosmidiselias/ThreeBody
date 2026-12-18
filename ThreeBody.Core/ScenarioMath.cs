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
/// <summary>A source, shown as its citation and opened at its link when tapped.</summary>
public sealed record MathLink(string Citation, string Url) : MathBlock;

/// <summary>
/// The math behind each system: its theory and sources, plus numbers computed from the exact starting state the app
/// integrates (masses, positions, velocities, energy, angular momentum, orbital elements).
/// </summary>
public static class ScenarioMath
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The page for a system: its math, then its sources with links.</summary>
    public static IReadOnlyList<MathBlock> For(Scenario s, int seed)
    {
        var page = new List<MathBlock>(Body(s, seed)) { new MathHeading("Sources") };
        page.AddRange(ScenarioSources.For(s).Select(src => new MathLink(src.Citation, src.Url)));
        return page;
    }

    private static IReadOnlyList<MathBlock> Body(Scenario s, int seed)
    {
        if (s.Id == "kirkwood") return Kirkwood(s, s.CreateBodies(seed));
        switch (s.Create(seed))
        {
            case Lorenz96 weather: return Weather(s, weather);
            case StadiumBilliard ball: return Stadium(ball);
            case LorenzSystem lorenz: return Lorenz(lorenz);
            case HenonHeiles star: return Galaxy(star);
            case RosslerSystem rossler: return Rossler(rossler);
            case DuffingOscillator spring: return Duffing(spring);
            case ChuaCircuit chua: return Chua(chua);
            case RestrictedThreeBody craft: return Spacecraft(s, craft);
            case HyperionSpin hyperion: return Hyperion(s, hyperion);
            case DoublePendulum pendulum: return Pendulum(s, pendulum);
        }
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

    /// <summary>The shadows, Benettin's λ and the forecast horizon, worded for systems other than free stars.</summary>
    private static IEnumerable<MathBlock> Chaos(string nudge, string threshold) =>
    [
        new MathHeading("Measuring chaos"),
        new MathText(
            "Shadows start with " + nudge + " changed by ε = 10⁻⁸. Their separation δ(t) grows like δ ≈ ε e^{λt} when the " +
            "motion is chaotic, where λ is the largest Lyapunov exponent. The app estimates λ with Benettin's method (1980): " +
            "a twin starts d₀ = 10⁻⁸ away in the whole state, and after each frame its distance d is measured and scaled " +
            "back to d₀:"),
        new MathFormula("λ ≈ (1/t) Σ ln(dₖ / d₀)"),
        new MathText("Prediction is lost when δ reaches Δ, " + threshold + ", after about"),
        new MathFormula("t ≈ (1/λ) ln(Δ / ε)"),
    ];

    private static IReadOnlyList<MathBlock> Spacecraft(Scenario s, RestrictedThreeBody sys)
    {
        double mu = sys.Mu, a = sys.DistanceKm, tu = Scenarios.EarthMoonTimeUnitDays;
        double vUnit = a / (tu * 86400); // km/s
        var lp = sys.LagrangePoints;
        double c = sys.JacobiConstant();
        double CAt(int i) => 2 * sys.Omega(lp[i].X, lp[i].Y);
        string Km(double units) => $"{units * a:#,0} km";
        var b = new List<MathBlock>
        {
            new MathHeading("The restricted three-body problem"),
            new MathText(
                "A spacecraft is far too light to pull Earth or the Moon, so they circle their common centre of mass as a " +
                "two-body pair and only the craft has to be solved for (Euler 1767; Poincaré called it the restricted " +
                "problem). In the frame that turns with Earth and the Moon both stand still: Earth at (−μ, 0), the Moon at " +
                "(1 − μ, 0), with the Earth–Moon distance as the unit of length and 1/n as the unit of time (n is their " +
                "angular speed). The craft then obeys"),
            new MathFormula("ẍ − 2ẏ = ∂Ω/∂x,     ÿ + 2ẋ = ∂Ω/∂y"),
            new MathFormula("Ω = (x² + y²)/2 + (1 − μ)/r₁ + μ/r₂"),
            new MathText(
                "r₁ and r₂ are the distances to Earth and the Moon. The 2ẏ and 2ẋ terms are the Coriolis force and the " +
                "x² + y² in Ω the centrifugal force, both caused by watching from a turning frame."),

            new MathHeading("Real numbers"),
            new MathText(
                "μ is the Moon's share of the mass, from the gravitational parameters of JPL's ephemeris DE441 (Park et al. " +
                "2021). The unit of time follows from Kepler's third law, n² a³ = G(M + m), with the Moon's mean distance a:"),
            new MathFormula("μ = GM_Moon / (GM_Earth + GM_Moon)"),
            new MathValues(
            [
                ("GM Earth, GM Moon", $"{R(SolarSystem.GmEarth)}, {R(SolarSystem.GmMoon)} km³/s²"),
                ("μ", R(mu)),
                ("a (unit of length)", $"{a:#,0} km"),
                ("1/n (unit of time)", $"{F(tu)} days"),
                ("Unit of speed", $"{F(vUnit)} km/s"),
                ("Month of the model 2π/n", $"{F(2 * Math.PI * tu)} days"),
            ]),
            new MathText(
                "The real sidereal month is 27.3217 days: the Sun's pull stretches it, one of the things this model leaves out."),

            new MathHeading("Jacobi's constant and the Lagrange points"),
            new MathText(
                "In the turning frame energy is not conserved, but Jacobi's combination is (Jacobi 1836), and the app checks " +
                "its drift:"),
            new MathFormula("C = 2Ω − (ẋ² + ẏ²)"),
            new MathText(
                "Where ∂Ω/∂x = ∂Ω/∂y = 0 a craft could float at rest: the five Lagrange points. L1, L2 and L3 lie on the " +
                "Earth–Moon line (solved here by Newton's method); L4 and L5 make equilateral triangles with Earth and the Moon:"),
            new MathValues(
            [
                ("L1", $"x = {F(lp[0].X)}  ({Km(lp[0].X + mu)} from Earth, {Km(1 - mu - lp[0].X)} from the Moon)"),
                ("L2", $"x = {F(lp[1].X)}  ({Km(lp[1].X - 1 + mu)} beyond the Moon)"),
                ("L3", $"x = {F(lp[2].X)}  ({Km(-lp[2].X - mu)} from Earth)"),
                ("L4, L5", $"({F(lp[3].X)}, ±{F(lp[3].Y)})"),
                ("C at L1, L2, L3, L4", $"{F(CAt(0))}, {F(CAt(1))}, {F(CAt(2))}, {F(CAt(3))}"),
                ("C of this orbit", R(c)),
            ]),
            new MathText(
                "Since v² ≥ 0 the craft can only go where 2Ω ≥ C. This orbit's C is below the value at every Lagrange point, " +
                "so no region is closed to it: only its speed and the chaos decide where it goes."),

            new MathHeading("Arenstorf's orbit"),
            new MathText(
                "Richard Arenstorf (1963) found closed paths that loop round Earth and the Moon, the kind of free-return " +
                "trajectory studied for Apollo. The standard one, used to test integrators ever since (Hairer, Nørsett & " +
                "Wanner, Solving Ordinary Differential Equations I), starts on the Earth–Moon line moving straight across it:"),
            new MathValues(
            [
                ("Arenstorf's μ", R(Scenarios.ArenstorfMu)),
                ("x₀, ẏ₀", $"{R(Scenarios.ArenstorfX)}, {R(Scenarios.ArenstorfVy)}"),
                ("Period T", R(Scenarios.ArenstorfPeriod)),
            ]),
            new MathText(
                "His μ is 1 % off today's value, and then the orbit no longer closes. Keeping x₀, the app finds ẏ₀ and T " +
                "for today's μ with Newton's method, using the orbit's mirror symmetry (it crosses the Earth–Moon line at " +
                "right angles again at T/2) and stepping μ over in 200 steps. The same procedure gives back Arenstorf's own " +
                "numbers to 3·10⁻¹⁴, and the new orbit closes to 8·10⁻¹⁰ after a full turn:"),
            new MathValues(
            [
                ("x₀", $"{R(sys.State[0])}  ({Km(sys.State[0] - 1 + mu)} from the Moon's centre)"),
                ("ẏ₀", $"{R(sys.State[4])}  ({F(Math.Abs(sys.State[4]) * vUnit)} km/s in the turning frame)"),
                ("Period T", $"{R(Scenarios.SpacecraftPeriod)}  ({F(Scenarios.SpacecraftPeriod * tu)} days)"),
            ]),
            new MathText(
                "It starts " + $"{(sys.State[0] - 1 + mu) * a - RestrictedThreeBody.MoonRadiusKm:#,0}" + " km above the Moon's " +
                "surface (radius 1,737.4 km). That close pass is what makes the orbit unstable: an error is magnified at each " +
                "swing past the Moon."),

            new MathHeading("What is left out"),
            new MathText(
                "The Moon's real orbit is an ellipse (e = 0.055) tilted 5° to Earth's, and the Sun pulls on everything. Real " +
                "missions are planned with full ephemerides like DE441 and small engine burns to correct the drift that this " +
                "page shows is unavoidable."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980) with errors kept below 10⁻¹² per step; the steps shrink " +
                "automatically during the pass near the Moon. If a path hits Earth or the Moon, the craft stops there."),
        };
        b.AddRange(Chaos("the craft's starting position",
            "10 % of the orbit's size (0.12, or " + Km(0.12) + ")"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Hyperion(Scenario s, HyperionSpin sys)
    {
        double e = sys.E, w0sq = sys.Omega0Squared, w0 = Math.Sqrt(w0sq);
        double tu = Scenarios.HyperionPeriodDays / (2 * Math.PI);
        // Resonance half-widths in spin rate, ω₀ √|H(p, e)| (Wisdom, Peale & Mignard 1984).
        double hSync = 1 - 2.5 * e * e + 13.0 / 16 * Math.Pow(e, 4);
        double h32 = 3.5 * e - 123.0 / 16 * Math.Pow(e, 3);
        double h12 = -0.5 * e + Math.Pow(e, 3) / 16;
        double wSync = w0 * Math.Sqrt(Math.Abs(hSync)), w32 = w0 * Math.Sqrt(Math.Abs(h32)), w12 = w0 * Math.Sqrt(Math.Abs(h12));
        var b = new List<MathBlock>
        {
            new MathHeading("A tidal torque"),
            new MathText(
                "Hyperion is far from round, so Saturn pulls harder on its near end than on its far end. If its long axis " +
                "points at an angle θ − f away from Saturn (θ from the direction of periapsis, f the true anomaly), the " +
                "difference is a torque that tries to line the axis up with Saturn:"),
            new MathFormula("C θ̈ = −(3/2) (GM/r³) (B − A) sin 2(θ − f)"),
            new MathText(
                "A < B < C are the principal moments of inertia; the spin axis is taken perpendicular to the orbit. With the " +
                "semi-major axis as the unit of length and 1/n as the unit of time (GM = 1) this is the equation of Wisdom, " +
                "Peale & Mignard (1984):"),
            new MathFormula("θ̈ = −(ω₀² / 2r³) sin 2(θ − f),     ω₀² = 3(B − A)/C"),
            new MathText(
                "r and f change around the elliptical orbit; the app gets them by solving Kepler's equation at every step:"),
            new MathFormula("M = E − e sin E,   r = 1 − e cos E,   tan(f/2) = √((1 + e)/(1 − e)) tan(E/2)"),

            new MathHeading("Real numbers"),
            new MathText(
                "Orbit: JPL's mean elements. Moments of inertia: Harbison, Thomas & Nicholson (2011), from Cassini's shape " +
                "model assuming uniform density. Voyager's images gave Wisdom, Peale & Mignard ω₀ ≈ 0.89."),
            new MathValues(
            [
                ("Semi-major axis a", $"{Scenarios.HyperionSemiMajorAxisKm:#,0} km"),
                ("Eccentricity e", R(e)),
                ("Orbital period", $"{R(Scenarios.HyperionPeriodDays)} days  (1/n = {F(tu)} days)"),
                ("A, B, C", $"{R(Scenarios.HyperionA)}, {R(Scenarios.HyperionB)}, {R(Scenarios.HyperionC)}"),
                ("ω₀² = 3(B − A)/C", F(w0sq)),
                ("ω₀", F(w0)),
                ("Size", "361.8 × 258.0 × 204.0 km"),
            ]),

            new MathHeading("Why the spin cannot settle"),
            new MathText(
                "Tides slow most moons until they keep one face to their planet, like ours: a spin rate θ̇ = 1 (in units of " +
                "n). Around that state, and around the rates where the spin locks to the orbit in other ratios, the torque " +
                "creates zones of stable rocking, each ω₀√|H(p, e)| wide in θ̇ (Goldreich & Peale 1966):"),
            new MathFormula("H(1, e) = 1 − 5e²/2 + 13e⁴/16,   H(3/2, e) = 7e/2 − 123e³/16,   H(1/2, e) = −e/2 + e³/16"),
            new MathValues(
            [
                ("θ̇ = 1/2 zone", $"{F(0.5 - w12)} … {F(0.5 + w12)}"),
                ("θ̇ = 1 zone (synchronous)", $"{F(1 - wSync)} … {F(1 + wSync)}"),
                ("θ̇ = 3/2 zone", $"{F(1.5 - w32)} … {F(1.5 + w32)}"),
            ]),
            new MathText(
                "For our Moon these zones are narrow and far apart. For Hyperion, so elongated (large ω₀) and on such an " +
                "eccentric orbit, they overlap, and by Chirikov's criterion (1979) the motion between them is chaotic. " +
                "Starting like this run, with the long axis towards Saturn at periapsis, the app finds chaos for every " +
                "spin rate from about 0.7 to 2.5 turns per orbit, and regular motion outside. Tides slowing the spin " +
                "towards synchronous deliver Hyperion right into that zone, and this run starts there, turning once per orbit."),
            new MathValues(
            [
                ("θ₀", R(sys.Theta)),
                ("θ̇₀", $"{R(sys.Spin)}  (one turn per orbit, {F(360 / Scenarios.HyperionPeriodDays)}° per day)"),
                ("Mean anomaly M₀", $"{R(sys.MeanAnomaly)}  (at periapsis)"),
            ]),
            new MathText(
                "The app measures a Lyapunov time of about 30 days, under one and a half orbits. Wisdom, Peale & Mignard " +
                "also showed that in three dimensions even the synchronous spin is unstable, so the real Hyperion tumbles with a " +
                "wandering axis, as Voyager 2 (1981) and Cassini (2005) saw. Hyperion's light curves are chaotic too " +
                "(Klavetter 1989)."),

            new MathHeading("What is left out"),
            new MathText(
                "The spin is kept in the plane of the orbit (the real one tumbles in 3-D), the orbit is a fixed Kepler ellipse " +
                "(Titan, with which Hyperion is in a 4:3 resonance, slowly changes it) and Hyperion is drawn enormously " +
                "enlarged: at true scale it would be a hundred-thousandth of the screen."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step. There is no conserved energy " +
                "to check: Saturn's tide keeps changing the spin's energy, although the motion still keeps phase-space " +
                "volume (it is Hamiltonian)."),
        };
        b.AddRange(Chaos("the angle θ and the spin rate θ̇",
            "10 % of the largest possible difference between two orientations (90°, since the moon looks the same turned " +
            "half a turn), so 9°"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Pendulum(Scenario s, DoublePendulum sys)
    {
        double g = sys.G, l = sys.L1;
        double wSlow = Math.Sqrt(g / l * (2 - Math.Sqrt(2))), wFast = Math.Sqrt(g / l * (2 + Math.Sqrt(2)));
        double e0 = sys.Energy();
        double flipOuter = sys.M2 * g * 2 * sys.L2, flipInner = (sys.M1 + sys.M2) * g * 2 * sys.L1;
        var b = new List<MathBlock>
        {
            new MathHeading("Lagrange's equations"),
            new MathText(
                "Two bobs of mass m₁ and m₂ on light rigid rods of length l₁ and l₂, the first hanging from a fixed pivot and " +
                "the second from the first. Their angles θ₁, θ₂ from straight down describe everything. Kinetic and " +
                "potential energy (heights from where the bobs hang at rest):"),
            new MathFormula("T = ½(m₁ + m₂) l₁² θ̇₁² + ½ m₂ l₂² θ̇₂² + m₂ l₁ l₂ θ̇₁ θ̇₂ cos(θ₁ − θ₂)"),
            new MathFormula("V = (m₁ + m₂) g l₁ (1 − cos θ₁) + m₂ g l₂ (1 − cos θ₂)"),
            new MathText("Lagrange's equations for L = T − V give, with Δ = θ₁ − θ₂ and D = 2m₁ + m₂ − m₂ cos 2Δ:"),
            new MathFormula("θ̈₁ = [−g(2m₁ + m₂) sin θ₁ − m₂ g sin(θ₁ − 2θ₂) − 2 sin Δ m₂ (θ̇₂² l₂ + θ̇₁² l₁ cos Δ)] / (l₁ D)"),
            new MathFormula("θ̈₂ = [2 sin Δ (θ̇₁² l₁ (m₁ + m₂) + g (m₁ + m₂) cos θ₁ + θ̇₂² l₂ m₂ cos Δ)] / (l₂ D)"),

            new MathHeading("Real numbers"),
            new MathValues(
            [
                ("m₁, m₂", $"{R(sys.M1)} kg, {R(sys.M2)} kg"),
                ("l₁, l₂", $"{R(sys.L1)} m, {R(sys.L2)} m"),
                ("g (standard gravity, exact by definition)", $"{R(g)} m/s²"),
                ("θ₁₀, θ₂₀", "π/2, π/2 (both arms horizontal)"),
                ("θ̇₁₀, θ̇₂₀", "0, 0 (released from rest)"),
                ("Energy E", $"{R(e0)} J"),
            ]),

            new MathHeading("Gentle swings are regular"),
            new MathText(
                "For small swings sin θ ≈ θ and the equations become linear. With equal masses and rods they have two normal " +
                "modes, the arms swinging together or against each other:"),
            new MathFormula("ω² = (g/l)(2 ∓ √2)"),
            new MathValues(
            [
                ("Together", $"period {F(2 * Math.PI / wSlow)} s"),
                ("Against each other", $"period {F(2 * Math.PI / wFast)} s"),
            ]),
            new MathText(
                "Any small swing is a mix of the two, and since the periods are in no simple ratio it never quite repeats, " +
                "but it stays predictable."),

            new MathHeading("Hard swings are chaotic"),
            new MathText(
                "The state (θ₁, θ₂, θ̇₁, θ̇₂) has four numbers and only one conserved quantity, the energy, so nothing " +
                "forbids chaos, and from a large release it takes over. Energy decides what is possible:"),
            new MathValues(
            [
                ("To flip the outer arm over (2 m₂ g l₂)", $"{F(flipOuter)} J"),
                ("To flip the inner arm over (2 (m₁ + m₂) g l₁)", $"{F(flipInner)} J"),
                ("Available here", $"{F(e0)} J"),
            ]),
            new MathText(
                "So the outer arm can whirl over the top, and does so unpredictably, while the inner arm never can."),

            new MathHeading("What is left out"),
            new MathText(
                "Friction at the pivots and air drag, which make a real double pendulum slow down within a minute or so, " +
                "and the mass of the rods. Without friction the energy is conserved, and the app checks its drift."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step, in real time: one second on " +
                "screen is one second for the pendulum."),
        };
        b.AddRange(Chaos("the outer bob's angle and angular speed",
            "10 % of the pendulum's reach (the two rods, 2 m), so 20 cm"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Galaxy(HenonHeiles sys)
    {
        double e = sys.Energy();
        var b = new List<MathBlock>
        {
            new MathHeading("A star in a galaxy"),
            new MathText(
                "In a galaxy shaped like a flattened disc, a star's distance from the axis and its height above the disc " +
                "move like a particle in a two-dimensional potential. Stars were known to conserve two things, energy and " +
                "angular momentum, and observed star motions hinted at a third. Michel Hénon and Carl Heiles (1964) tested " +
                "this with the simplest potential that has the right features, in dimensionless units:"),
            new MathFormula("V(x, y) = ½(x² + y²) + x²y − y³/3"),
            new MathFormula("ẍ = −x − 2xy,   ÿ = −y − x² + y²"),
            new MathText(
                "Near the centre V ≈ ½(x² + y²), a simple bowl in which every orbit is regular; the cubic terms bend it " +
                "into a triangle."),

            new MathHeading("Energy and the escape triangle"),
            new MathFormula("E = ½(ẋ² + ẏ²) + V(x, y)"),
            new MathText(
                "E is conserved, and the star can only go where V ≤ E: the solid curve, which the app computes from E. " +
                "V has three saddles, at (0, 1) and (±√3/2, −½), all with V = 1/6; joining them gives the dashed triangle. " +
                "Below E = 1/6 the star is trapped inside forever."),

            new MathHeading("A third integral, and where it fails"),
            new MathText(
                "Hénon and Heiles recorded where orbits crossed the line x = 0 (a surface of section). If a third " +
                "conserved quantity existed, each orbit's crossings would lie on a smooth curve. At E = 1/12 they did, " +
                "for every orbit they tried; at E = 1/8 smooth curves and scattered, chaotic crossings coexisted; near " +
                "E = 1/6 almost everything was scattered. So the third integral holds only at low energy."),
            new MathText(
                "The app starts at E = 1/8 on their section, at y = −0.1 moving along x, in the chaotic region. Started " +
                "at y = 0.3 with the same energy, the orbit is regular (the app measures λ below 10⁻³ there)."),

            new MathHeading("Starting values used"),
            new MathValues(
            [
                ("E", $"{R(e)} (= 1/8)"),
                ("(x₀, y₀)", $"({R(sys.State[0])}, {R(sys.State[1])})"),
                ("(ẋ₀, ẏ₀)", $"({R(sys.State[3])}, {R(sys.State[4])})"),
                ("ẋ₀ from E", "√(2(E − V(x₀, y₀)))"),
            ]),

            new MathHeading("What is left out"),
            new MathText(
                "A real galaxy's potential is smoother and not exactly triangular, and the pull of nearby stars and gas " +
                "clouds slowly changes orbits. Time is in units where a small oscillation near the centre takes 2π."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step. The energy is conserved, so " +
                "its drift shows the accuracy."),
        };
        b.AddRange(Chaos("the star's position", "10 % of the triangle's reach (1), so 0.1"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Kirkwood(Scenario s, NBodySystem sys)
    {
        double mJ = KirkwoodGap.JupiterMass, aJ = KirkwoodGap.JupiterA;
        double aA = KirkwoodGap.AsteroidAOverJupiter * aJ;
        double periodJ = 2 * Math.PI * Math.Sqrt(aJ * aJ * aJ / (1 + mJ)) * SolarSystem.TimeUnitDays / 365.25;
        double eMars = 1 - KirkwoodGap.MarsAphelion / KirkwoodGap.ResonanceA;
        var b = new List<MathBlock>
        {
            new MathHeading("Gaps in the asteroid belt"),
            new MathText(
                "In 1866 Daniel Kirkwood noticed that almost no asteroids go round the Sun in a third, two fifths or half " +
                "of Jupiter's period. The emptiest of these Kirkwood gaps is at the 3:1 resonance: three asteroid orbits " +
                "for each of Jupiter's. By Kepler's third law (period² ∝ a³) it lies at"),
            new MathFormula("a = a_J (1/3)^{2/3} (1 + m_J)^{−1/3}"),
            new MathValues(
            [
                ("Jupiter's period", $"{F(periodJ)} years"),
                ("3:1 resonance", $"{F(KirkwoodGap.ResonanceA)} au"),
            ]),
            new MathText(
                "A resonance alone does not empty a gap: Jupiter's tugs repeat at the same places on the orbit, but they " +
                "could as well hold an asteroid in place. Jack Wisdom (1982, 1983) found the reason: inside the 3:1 " +
                "resonance most orbits are chaotic, and the chaos is of a peculiar kind."),

            new MathHeading("The model"),
            new MathText(
                "As in Wisdom's work, the Sun and Jupiter follow Jupiter's real, slightly elliptical orbit, and the " +
                "asteroid is too light to pull on either: the planar elliptic restricted three-body problem. The app " +
                "integrates Newton's equations for all three bodies, in astronomical units, solar masses and G = 1:"),
            new MathFormula("r̈ᵢ = Σⱼ≠ᵢ G mⱼ (rⱼ − rᵢ) / |rⱼ − rᵢ|³"),
            new MathText(
                "with m_J the mass of the Jupiter system from JPL's DE440 (GM = 126,712,764.1 km³/s²), and Jupiter's " +
                "elements for the year 2000 from JPL's tables of the planets' mean orbits. Mars's and Earth's orbits are " +
                "drawn from the same tables for reference; they do not pull on anything."),
            new MathValues(
            [
                ("m_J / m_Sun", R(mJ)),
                ("Jupiter a, e", $"{R(aJ)} au, {R(KirkwoodGap.JupiterE)}"),
            ]),

            new MathHeading("What chaos does here"),
            new MathText(
                "The asteroid's orbit keeps its size, a stays close to 2.50 au, but its eccentricity e wanders. Wisdom found " +
                "that a chaotic orbit can stay nearly round for long stretches and then, without warning, stretch out to " +
                "e ≈ 0.35 for some thousands of years. Its closest point to the Sun, the perihelion"),
            new MathFormula("q = a (1 − e)"),
            new MathText(
                "then comes inside the farthest point of Mars's orbit, and sooner or later Mars passes close enough to " +
                "throw the asteroid out of the resonance. That is how the gap was emptied. In three dimensions (Wisdom " +
                "1985) e can reach 0.6, which carries asteroids across Earth's orbit too: this is one route by which " +
                "meteorites reach Earth."),
            new MathValues(
            [
                ("Mars's aphelion", $"{F(KirkwoodGap.MarsAphelion)} au"),
                ("Crossing it at a = 2.5 au needs", $"e > {F(eMars)}"),
            ]),
            new MathText(
                "Watch the orbit's perihelion label: in this run the asteroid's perihelion first comes inside Mars's orbit " +
                "after about 12,400 years (the app measures 12,390 years with the tolerance used on screen). Mars's own " +
                "pull is not part of the model, so here the asteroid survives the crossing and its eccentricity keeps " +
                "wandering."),

            new MathHeading("Measuring chaos"),
            new MathText(
                "Shadows start with the asteroid moved ε = 10⁻⁸ au (1.5 km), and the twin of Benettin's method (1980) " +
                "measures λ. Here chaos is slow: the app measures λ ≈ 0.12 per 1,000 years over 500,000 years for this " +
                "orbit (about 0.15 after 200,000 years), so the twin's error grows by a factor e every 7,000 to 8,000 " +
                "years. For starting angles whose orbits are regular, the measured λ keeps falling instead. The shadows " +
                "part even more slowly and unevenly, mostly while the orbit is stretched: after 200,000 years they were " +
                "only about 0.001 au (150,000 km) apart, far from Δ, 10 % of Jupiter's distance (about 0.5 au), so on " +
                "screen the prediction is not lost. The eccentricity is the thing to watch."),
            new MathText(
                "Even so, 200,000 years is less than a twenty-thousandth of the age of the Solar System: chaos had ample " +
                "time to clear the gap."),

            new MathHeading("Starting values used"),
            new MathText(
                "The asteroid starts at a = 0.481 a_J with e = 0.05, the example orbit inside the resonance shown by " +
                "Lecar et al. (2001). Its perihelion points opposite Jupiter's, and it starts 150° past it. The app tried " +
                "48 such starts (perihelion every 90°, position every 30°) and picked this one because it is chaotic and " +
                "crosses Mars's orbit early."),
            new MathValues(
            [
                ("Asteroid a", $"{F(aA)} au"),
                ("Asteroid e", R(KirkwoodGap.AsteroidE)),
                ("Perihelion direction", $"Jupiter's + {R(KirkwoodGap.AsteroidVarpiFromJupiterDeg)}°"),
                ("Mean anomaly", $"{R(KirkwoodGap.AsteroidMeanAnomalyDeg)}°"),
                ("Jupiter's ϖ, L (2000)", $"{R(KirkwoodGap.JupiterVarpiDeg)}°, {R(KirkwoodGap.JupiterLDeg)}°"),
            ]),

            new MathHeading("What is left out"),
            new MathText(
                "Saturn and the other planets, the orbits' tilts (Jupiter's is 1.3°), Mars's pull, and the slow push of " +
                "sunlight on small asteroids (the Yarkovsky effect), which today feeds new asteroids into the resonance."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980). Tens of thousands of years have to pass on screen, so each " +
                "step is held to 10⁻⁹ instead of 10⁻¹²: the app checked that over 30,000 years the asteroid's eccentricity " +
                "follows the same path at 10⁻⁹, 10⁻¹⁰ and 10⁻¹² (it starts to differ at 10⁻⁸). The energy drift shown is the " +
                "check. The symplectic method is not used here: its fixed step would make the run thousands of times slower."),
        };
        return b;
    }

    private static IReadOnlyList<MathBlock> Weather(Scenario s, Lorenz96 sys)
    {
        double days = Scenarios.Lorenz96DayLength;
        const double Lambda1 = 1.69; // measured by the app (and in Karimi & Paul 2010)
        var b = new List<MathBlock>
        {
            new MathHeading("Lorenz's model atmosphere"),
            new MathText(
                "Thirty years after his three-equation model, Edward Lorenz (1996) wrote down the simplest system he could " +
                "find that behaves like the weather around a circle of latitude. K numbers X₁ … X_K stand for some " +
                "quantity, such as temperature or wind, at K places evenly spaced around the circle:"),
            new MathFormula("dX_k/dt = (X_{k+1} − X_{k−2}) X_{k−1} − X_k + F"),
            new MathText(
                "with the places joined into a ring (X₀ = X_K, X₋₁ = X_{K−1}, X_{K+1} = X₁). The product moves disturbances " +
                "around the circle, the way wind carries weather (advection); −X_k damps them, as friction and heat loss " +
                "do; and the constant F drives them, as the Sun does. Like Lorenz and Emanuel (1998) the app uses K = 40 " +
                "and F = 8, and one time unit stands for 5 days."),

            new MathHeading("What the ring shows"),
            new MathText(
                "Each of the 40 dots is one place, at its longitude, drawn farther out the larger its value; the dashed " +
                "circle is X = 0. The bulges are waves that travel round the circle, like the weather systems that cross " +
                "a continent."),

            new MathHeading("Calm that cannot last"),
            new MathText(
                "With X = F everywhere nothing changes: every right-hand side is 0. But this calm is unstable for F = 8. " +
                "The app starts there with place 1 raised by 0.01, and within about one time unit (5 days) the ring breaks " +
                "into waves."),

            new MathHeading("Energy in, energy out"),
            new MathText(
                "The advection term alone keeps the total ½ Σ X_k² fixed (summed round the ring its contributions cancel), " +
                "so the energy only changes through forcing and damping:"),
            new MathFormula("d/dt (½ Σ X_k²) = F Σ X_k − Σ X_k²"),
            new MathText(
                "Damping removes volume in the state space at the constant rate K: every small blob of 40-dimensional " +
                "states shrinks by a factor e every 1/40 of a time unit (3 hours), so all runs end on the same attractor."),
            new MathValues(
            [
                ("∇·f", R(sys.VolumeGrowthRate)),
            ]),

            new MathHeading("Measuring chaos"),
            new MathText(
                "Shadows start with one place's value changed by ε = 10⁻⁸, and the twin of Benettin's method (1980) " +
                "measures λ. Over 2,000 time units the app measures"),
            new MathValues(
            [
                ("λ", $"{F(Lambda1)} per unit = {F(Lambda1 / days)} per day"),
                ("Errors double every", $"ln 2 / λ = {F(Math.Log(2) / Lambda1)} units = {F(Math.Log(2) / Lambda1 * days)} days"),
            ]),
            new MathText(
                "Karimi and Paul (2010) measured the same λ for K = 40, F = 8. The forecast counts as lost when the shadows " +
                "differ by 10 % of the weather's natural spread: over 100,000 time units the values have standard " +
                "deviation " + F(Lorenz96.ClimateSpread) + " (mean 2.34), so Δ = " + F(0.1 * Lorenz96.ClimateSpread) +
                ", reached after"),
            new MathFormula("t ≈ (1/λ) ln(Δ / ε)"),
            new MathText(
                "With ε = 10⁻⁸, far smaller than any real measurement, that is about a month. Every tenfold improvement " +
                "in the starting data adds only ln 10 / λ ≈ 7 days. This is why weather forecasts reach about two weeks " +
                "and not further, and why weather services run ensembles of forecasts from slightly different starts, as " +
                "the app does with its shadows. Lorenz-96 is still used to test new forecasting methods."),

            new MathHeading("What is left out"),
            new MathText(
                "Almost everything about the real atmosphere: it is a caricature made to have the right kind of chaos, not " +
                "the right weather. The 5-day time unit is Lorenz's scaling, not a measurement."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step."),

            new MathHeading("Starting values used"),
            new MathValues(
            [
                ("K, F", $"{sys.Count}, {R(sys.F)}"),
                ("X₁", R(sys.State[0])),
                ("X₂ … X₄₀", R(sys.State[1])),
            ]),
        };
        return b;
    }

    private static IReadOnlyList<MathBlock> Stadium(StadiumBilliard sys)
    {
        const double LambdaStadium = 0.429, BouncesPerUnit = 0.460; // measured over 100,000 time units from the start used
        var b = new List<MathBlock>
        {
            new MathHeading("A ball on a stadium-shaped table"),
            new MathText(
                "A ball rolls without friction at constant speed and bounces off the wall like light off a mirror: the " +
                "angle out equals the angle in. If n is the wall's outward unit normal where it hits, the velocity " +
                "changes by"),
            new MathFormula("v′ = v − 2 (v·n) n"),
            new MathText(
                "The table is a stadium: two half-circles of radius R joined by straight walls of length 2A. The app uses " +
                "A = R = 1 and speed 1."),

            new MathHeading("Why a stadium and not a circle"),
            new MathText(
                "On a round table the ball's angular momentum about the centre never changes, so every path keeps the " +
                "same angle to the wall at each bounce: regular motion, which never fills the table. Yakov Sinai (1970) " +
                "had shown that tables with walls bulging inwards are chaotic, because they spread a bundle of paths apart. " +
                "Leonid Bunimovich (1979) proved that walls curving outwards can do it too: a half-circle first focuses a " +
                "bundle of parallel paths, but if the paths then travel far enough, past the focus, before the next curved " +
                "wall, they come out spread apart. The straight walls give them that room."),
            new MathText(
                "So the stadium is chaotic for any A > 0, however short: almost every path eventually fills the whole " +
                "table evenly (it is ergodic and mixing). Measured by the app:"),
            new MathValues(
            [
                ("Stadium, A = R = 1: λ", $"{F(LambdaStadium)} per unit time"),
                ("Bounces per unit time", F(BouncesPerUnit)),
                ("λ per bounce", F(LambdaStadium / BouncesPerUnit)),
                ("Circle, A = 0: λ", "0.0001 (zero within the measurement)"),
            ]),
            new MathText(
                "Benettin and Strelcyn (1978) made the first such measurements on tables like this. Stadiums are also " +
                "where quantum chaos was first studied (McDonald and Kaufman 1979): the standing waves of an electron or " +
                "a microwave in a stadium-shaped cavity show the chaos of the classical ball."),

            new MathHeading("Energy"),
            new MathFormula("E = ½ |v|²"),
            new MathText(
                "Bounces only turn the velocity, so E never changes; on screen it stays at 0.5 to about 13 digits."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Exactly, with no step size at all: between bounces the ball moves in a straight line, so the app solves " +
                "for where that line meets the wall (a linear equation for the straight walls, a quadratic one for the " +
                "half-circles), moves the ball there and reflects it."),
        };
        b.Add(new MathText(
            "From the centre at 30° the ball would follow a bow-tie path that repeats itself. Periodic paths on this " +
            "table are unstable, so a tiny error still grows, but for its first 40 time units that one looks regular; " +
            "the app starts the ball elsewhere."));
        b.AddRange(Chaos("the ball's position", "10 % of the table's half-length (2), so 0.2"));
        b.Add(new MathText(
            "In Benettin's method the twin is compared with the ball only when both have bounced equally often: just " +
            "before and after a bounce their velocities point opposite ways, which says nothing about chaos."));
        b.Add(new MathHeading("Starting values used"));
        b.Add(new MathValues(
        [
            ("A, R", $"{R(sys.A)}, {R(sys.R)}"),
            ("Start", $"({R(sys.State[0])}, {R(sys.State[1])})"),
            ("Direction", $"{R(Scenarios.StadiumAngleDeg)}° to the long axis"),
        ]));
        return b;
    }

    private static IReadOnlyList<MathBlock> Rossler(RosslerSystem sys)
    {
        double a = sys.A, bb = sys.B, c = sys.C;
        double root = Math.Sqrt(c * c - 4 * a * bb);
        double yIn = (-c + root) / (2 * a), yOut = (-c - root) / (2 * a);
        var b = new List<MathBlock>
        {
            new MathHeading("Rössler's equations"),
            new MathText(
                "Otto Rössler (1976) looked for the simplest set of equations with chaos. Lorenz's has two nonlinear " +
                "terms; his has one, zx:"),
            new MathFormula("ẋ = −y − z,   ẏ = x + a y,   ż = b + z (x − c)"),
            new MathText("with the values he used, a = b = 0.2 and c = 5.7. The view is from above, x across and y up."),

            new MathHeading("Where it would rest"),
            new MathText(
                "Setting the derivatives to zero gives x = −a y, z = −y and a y² + c y + b = 0, so two equilibria:"),
            new MathValues(
            [
                ("Inner (the spiral's centre)", $"({F(-a * yIn)}, {F(yIn)}, {F(-yIn)})"),
                ("Outer", $"({F(-a * yOut)}, {F(yOut)}, {F(-yOut)})"),
            ]),
            new MathText("Both are unstable, so the path never settles."),

            new MathHeading("Stretch and fold"),
            new MathText(
                "While z is small, x and y obey ẋ = −y, ẏ = x + a y: a spiral that grows by e^{a t/2}, which pulls " +
                "nearby paths apart (stretching). Once x passes c, ż ≈ z (x − c) makes z flare up, and ẋ = −y − z throws " +
                "the path back towards the middle, laying the outer turns on top of the inner ones (folding). " +
                "Repeating this forever makes a strange attractor."),

            new MathHeading("Volume shrinks"),
            new MathText("The flow's divergence, how fast a small blob of states grows in volume, is"),
            new MathFormula("∂ẋ/∂x + ∂ẏ/∂y + ∂ż/∂z = a + x − c"),
            new MathText(
                "It is positive only briefly, while x > c − a. The app measures the long-run average of x on the " +
                "attractor, so the average divergence, which equals the sum of the Lyapunov exponents, is:"),
            new MathValues(
            [
                ("⟨x⟩ (measured over 10⁵ time units)", F(RosslerSystem.MeanX)),
                ("a − c + ⟨x⟩", F(sys.VolumeGrowthRate)),
                ("Sprott (2003): λ₁ + λ₂ + λ₃", "0.0714 + 0 − 5.3943 = −5.3229"),
            ]),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step, starting at the origin " +
                "(0, 0, 0). There is no energy to check, so the app shows how fast volume shrinks instead."),
        };
        b.AddRange(Chaos("x and y", "10 % of the attractor's reach (11), so 1.1"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Duffing(DuffingOscillator sys)
    {
        var b = new List<MathBlock>
        {
            new MathHeading("A driven, stiffening spring"),
            new MathText(
                "A weight on a spring whose force grows as the cube of the stretch, slowed by a little friction k and " +
                "pushed back and forth by a force of amplitude B and period 2π. Ueda wrote it as:"),
            new MathFormula("ẍ + k ẋ + x³ = B cos t"),
            new MathText(
                "Yoshisuke Ueda simulated this on an analogue computer at Kyoto University. In 1961 he saw the swing " +
                "wander irregularly instead of settling into a rhythm; his 1979 paper analyses it. The view " +
                "is the phase plane: position x across, speed ẋ up."),

            new MathHeading("Real numbers"),
            new MathValues(
            [
                ("k (friction)", R(sys.K)),
                ("B (drive)", R(sys.B)),
                ("(x₀, ẋ₀)", $"({R(sys.State[0])}, {R(sys.State[1])}), at t = 0"),
            ]),
            new MathText(
                "k = 0.05 and B = 7.5 are the values usually used to show Ueda's attractor. The app checks for itself " +
                "that they are chaotic: it measures λ ≈ 0.10 per time unit, and the same attractor from every start it " +
                "tried. On it x stays within ±3.39 and ẋ within ±6.16."),

            new MathHeading("Three dimensions, and friction"),
            new MathText(
                "As first-order equations the state is (x, ẋ) plus the phase t of the drive, which the app carries " +
                "along: three variables, the minimum for chaos in a smooth flow. Friction makes areas in the (x, ẋ) " +
                "plane shrink at a fixed rate,"),
            new MathFormula("∂ẋ/∂x + ∂ẍ/∂ẋ = −k"),
            new MathText(
                "so the Lyapunov exponents add up to −k = −0.05, and every start is drawn onto the same attractor. " +
                "Sampled once per drive period, the attractor looks like a folded, layered sheet: Ueda's or the " +
                "\"Japanese\" attractor."),

            new MathHeading("What is left out"),
            new MathText(
                "A real spring also has a linear part (a force proportional to the stretch), and real friction is not " +
                "exactly proportional to speed. Ueda's form drops the linear part."),

            new MathHeading("How the app solves it"),
            new MathText("Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step."),
        };
        b.AddRange(Chaos("the position and speed", "10 % of the view's reach (6.5), so 0.65"));
        return b;
    }

    private static IReadOnlyList<MathBlock> Chua(ChuaCircuit sys)
    {
        double k = (sys.M1 - sys.M0) / sys.M1;
        var b = new List<MathBlock>
        {
            new MathHeading("The circuit"),
            new MathText(
                "Two capacitors, an inductor (coil), a resistor and one nonlinear resistor, Chua's diode, whose current " +
                "is a piecewise-linear function of its voltage with a negative slope in the middle. Takashi Matsumoto " +
                "found its chaotic attractor by computer in 1984. In the dimensionless form of Chua, Komuro & Matsumoto " +
                "(1986, eq. 1.1–1.2), with x and y the two capacitor voltages and z the coil's current, all scaled:"),
            new MathFormula("ẋ = α (y − h(x)),   ẏ = x − y + z,   ż = −β y"),
            new MathFormula("h(x) = m₁x + ½(m₀ − m₁)(|x + 1| − |x − 1|)"),
            new MathText(
                "h has slope m₀ for |x| < 1 and m₁ outside. α and β are set by the components (the ratios of the " +
                "capacitances, the inductance and the resistance)."),

            new MathHeading("Real numbers"),
            new MathText(
                "The paper puts the double scroll \"in a neighborhood of {9, 14 2/7, −1/7, 2/7}\" for {α, β, m₀, m₁}. " +
                "The app uses exactly those:"),
            new MathValues(
            [
                ("α", R(sys.Alpha)),
                ("β (= 100/7)", R(sys.Beta)),
                ("m₀ (= −1/7)", R(sys.M0)),
                ("m₁ (= 2/7)", R(sys.M1)),
                ("(x₀, y₀, z₀)", $"({R(sys.State[0])}, {R(sys.State[1])}, {R(sys.State[2])})"),
            ]),

            new MathHeading("Two scrolls"),
            new MathText(
                "Besides the origin there are two equilibria, where h(x) = 0 on the outer segments:"),
            new MathFormula("P± = (±k, 0, ∓k),   k = (m₁ − m₀)/m₁"),
            new MathValues([("k", F(k))]),
            new MathText(
                "Both are unstable spirals: the path winds outwards round one, is thrown across to the other, and the " +
                "number of turns before each switch is unpredictable. Chua, Komuro & Matsumoto proved it chaotic by " +
                "showing a Shilnikov homoclinic orbit exists."),

            new MathHeading("Volume"),
            new MathText("The divergence is −α h′(x) − 1, constant on each segment:"),
            new MathValues(
            [
                ("Inside |x| < 1: −α m₀ − 1", F(-sys.Alpha * sys.M0 - 1) + " (growing)"),
                ("Outside: −α m₁ − 1", F(-sys.Alpha * sys.M1 - 1) + " (shrinking)"),
                ("Average on the attractor (measured)", F(ChuaCircuit.MeanDivergence)),
            ]),

            new MathHeading("What is left out"),
            new MathText(
                "A real Chua's diode has five segments; like the paper the app keeps the middle three, because the " +
                "outer two play no role in the double scroll. Wire resistance and op-amp limits are left out."),

            new MathHeading("How the app solves it"),
            new MathText(
                "Adaptive Runge–Kutta (Dormand & Prince 1980), errors below 10⁻¹² per step. The app measures λ ≈ 0.33 " +
                "per time unit."),
        };
        b.AddRange(Chaos("x and y", "10 % of the view's reach (3.3), so 0.33"));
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
