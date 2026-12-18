namespace ThreeBody.Core;

/// <summary>A published source, with a link (a DOI where there is one).</summary>
public sealed record Source(string Citation, string Url);

/// <summary>
/// The sources behind each system's math page. Every DOI was checked against Crossref's records (title, journal and
/// year) when it was added.
/// </summary>
public static class ScenarioSources
{
    private static Source Doi(string citation, string doi) => new(citation, "https://doi.org/" + doi);

    // How the app integrates and measures chaos (every page).
    private static readonly Source DormandPrince = Doi(
        "J. R. Dormand & P. J. Prince, A family of embedded Runge–Kutta formulae. J. Comput. Appl. Math. 6, 19 (1980)",
        "10.1016/0771-050X(80)90013-3");
    private static readonly Source Benettin = Doi(
        "G. Benettin, L. Galgani, A. Giorgilli & J.-M. Strelcyn, Lyapunov characteristic exponents for smooth dynamical systems and for Hamiltonian systems. Meccanica 15, 9 (1980)",
        "10.1007/BF02128236");
    private static readonly Source Yoshida = Doi(
        "H. Yoshida, Construction of higher order symplectic integrators. Phys. Lett. A 150, 262 (1990)",
        "10.1016/0375-9601(90)90092-3");
    private static readonly Source Hairer = Doi(
        "E. Hairer, S. P. Nørsett & G. Wanner, Solving Ordinary Differential Equations I, 2nd ed. Springer (1993)",
        "10.1007/978-3-540-78862-1");

    private static readonly Source Valtonen = Doi(
        "M. Valtonen & H. Karttunen, The Three-Body Problem. Cambridge University Press (2006)",
        "10.1017/CBO9780511616006");
    private static readonly Source Park = Doi(
        "R. S. Park, W. M. Folkner, J. G. Williams & D. H. Boggs, The JPL planetary and lunar ephemerides DE440 and DE441. Astron. J. 161, 105 (2021)",
        "10.3847/1538-3881/abd414");
    private static readonly Source Suvakov = Doi(
        "M. Šuvakov & V. Dmitrašinović, Three classes of Newtonian three-body planar periodic orbits. Phys. Rev. Lett. 110, 114301 (2013)",
        "10.1103/PhysRevLett.110.114301");
    private static readonly Source Sprott = Doi(
        "J. C. Sprott, Chaos and Time-Series Analysis. Oxford University Press (2003)",
        "10.1093/oso/9780198508397.001.0001");

    public static IReadOnlyList<Source> For(Scenario s)
    {
        var list = new List<Source>(s.Id switch
        {
            "figure8" =>
            [
                Doi("C. Moore, Braids in classical dynamics. Phys. Rev. Lett. 70, 3675 (1993)", "10.1103/PhysRevLett.70.3675"),
                Doi("A. Chenciner & R. Montgomery, A remarkable periodic solution of the three-body problem in the case of equal masses. Ann. Math. 152, 881 (2000)", "10.2307/2661357"),
            ],
            "lagrange" =>
            [
                Doi("E. J. Routh, On Laplace's three particles, with a supplement on the stability of steady motion. Proc. London Math. Soc. 6, 86 (1874–75)", "10.1112/plms/s1-6.1.86"),
                Doi("G. E. Roberts, Linear stability of the elliptic Lagrangian triangle solutions in the three-body problem. J. Differ. Equ. 182, 191 (2002)", "10.1006/jdeq.2001.4089"),
                Valtonen,
            ],
            "pythagorean" =>
            [
                Doi("C. Burrau, Numerische Berechnung eines Spezialfalles des Dreikörperproblems. Astron. Nachr. 195, 113 (1913)", "10.1002/asna.19131950602"),
                Doi("V. Szebehely & C. F. Peters, Complete solution of a general problem of three bodies. Astron. J. 72, 876 (1967)", "10.1086/110355"),
            ],
            "butterfly" or "moth" or "yinyang" or "dragonfly" or "goggles" => [Suvakov],
            "sunearthmoon" => [Park],
            "random" => [Valtonen],
            "spacecraft" =>
            [
                Doi("R. F. Arenstorf, Periodic solutions of the restricted three body problem representing analytic continuations of Keplerian elliptic motions. Am. J. Math. 85, 27 (1963)", "10.2307/2373181"),
                Hairer,
                Park,
            ],
            "hyperion" =>
            [
                Doi("J. Wisdom, S. J. Peale & F. Mignard, The chaotic rotation of Hyperion. Icarus 58, 137 (1984)", "10.1016/0019-1035(84)90032-0"),
                Doi("R. A. Harbison, P. C. Thomas & P. D. Nicholson, Rotational modeling of Hyperion. Celest. Mech. Dyn. Astron. 110, 1 (2011)", "10.1007/s10569-011-9337-3"),
                Doi("P. Goldreich & S. Peale, Spin-orbit coupling in the solar system. Astron. J. 71, 425 (1966)", "10.1086/109947"),
                Doi("J. J. Klavetter, Rotation of Hyperion. I. Observations. Astron. J. 97, 570 (1989)", "10.1086/115006"),
                Doi("P. C. Thomas et al., Hyperion's sponge-like appearance. Nature 448, 50 (2007)", "10.1038/nature05779"),
                new("JPL Solar System Dynamics, planetary satellite mean elements", "https://ssd.jpl.nasa.gov/sats/elem/"),
            ],
            "galaxy" =>
            [
                Doi("M. Hénon & C. Heiles, The applicability of the third integral of motion: some numerical experiments. Astron. J. 69, 73 (1964)", "10.1086/109234"),
                Doi("B. V. Chirikov, A universal instability of many-dimensional oscillator systems. Phys. Rep. 52, 263 (1979)", "10.1016/0370-1573(79)90023-1"),
            ],
            "pendulum" =>
            [
                Doi("T. Shinbrot, C. Grebogi, J. Wisdom & J. A. Yorke, Chaos in a double pendulum. Am. J. Phys. 60, 491 (1992)", "10.1119/1.16860"),
            ],
            "duffing" =>
            [
                Doi("Y. Ueda, Randomly transitional phenomena in the system governed by Duffing's equation. J. Stat. Phys. 20, 181 (1979)", "10.1007/BF01011512"),
                Doi("Y. Ueda, Survey of regular and chaotic phenomena in the forced Duffing oscillator. Chaos Solitons Fractals 1, 199 (1991)", "10.1016/0960-0779(91)90032-5"),
            ],
            "chua" =>
            [
                Doi("T. Matsumoto, A chaotic attractor from Chua's circuit. IEEE Trans. Circuits Syst. 31, 1055 (1984)", "10.1109/TCS.1984.1085459"),
                Doi("L. O. Chua, M. Komuro & T. Matsumoto, The double scroll family. IEEE Trans. Circuits Syst. 33, 1072 (1986)", "10.1109/TCS.1986.1085869"),
                Doi("M. P. Kennedy, Robust op amp realization of Chua's circuit. Frequenz 46, 66 (1992)", "10.1515/freq.1992.46.3-4.66"),
            ],
            "rossler" =>
            [
                Doi("O. E. Rössler, An equation for continuous chaos. Phys. Lett. A 57, 397 (1976)", "10.1016/0375-9601(76)90101-8"),
                Sprott,
            ],
            "kirkwood" =>
            [
                Doi("J. Wisdom, Chaotic behavior and the origin of the 3/1 Kirkwood gap. Astron. J. 87, 577 (1982)", "10.1086/113132"),
                Doi("J. Wisdom, Chaotic behavior in the Solar System: the 3/1 Kirkwood gap. Icarus 56, 51 (1983)", "10.1016/0019-1035(83)90127-6"),
                Doi("J. Wisdom, Meteorites may follow a chaotic route to Earth. Nature 315, 731 (1985)", "10.1038/315731a0"),
                Doi("M. Lecar, F. A. Franklin, M. J. Holman & N. W. Murray, Chaos in the Solar System. Annu. Rev. Astron. Astrophys. 39, 581 (2001)", "10.1146/annurev.astro.39.1.581"),
                new("JPL Solar System Dynamics, approximate positions of the planets (E. M. Standish)", "https://ssd.jpl.nasa.gov/planets/approx_pos.html"),
                new("JPL Solar System Dynamics, astrodynamic parameters (DE440 masses)", "https://ssd.jpl.nasa.gov/astro_par.html"),
                Park,
            ],
            "lorenz96" =>
            [
                Doi("E. N. Lorenz, Predictability – a problem partly solved. In Predictability of Weather and Climate, Cambridge University Press, 40 (2006); first given at ECMWF in 1995", "10.1017/CBO9780511617652.004"),
                Doi("E. N. Lorenz & K. A. Emanuel, Optimal sites for supplementary weather observations: simulation with a small model. J. Atmos. Sci. 55, 399 (1998)", "10.1175/1520-0469(1998)055<0399:OSFSWO>2.0.CO;2"),
                Doi("A. Karimi & M. R. Paul, Extensive chaos in the Lorenz-96 model. Chaos 20, 043105 (2010)", "10.1063/1.3496397"),
            ],
            "stadium" =>
            [
                Doi("L. A. Bunimovich, On the ergodic properties of nowhere dispersing billiards. Commun. Math. Phys. 65, 295 (1979)", "10.1007/BF01197884"),
                Doi("G. Benettin & J.-M. Strelcyn, Numerical experiments on the free motion of a point mass moving in a plane convex region: stochastic transition and entropy. Phys. Rev. A 17, 773 (1978)", "10.1103/PhysRevA.17.773"),
                Doi("S. W. McDonald & A. N. Kaufman, Spectrum and eigenfunctions for a Hamiltonian with stochastic trajectories. Phys. Rev. Lett. 42, 1189 (1979)", "10.1103/PhysRevLett.42.1189"),
            ],
            "lorenz" =>
            [
                Doi("E. N. Lorenz, Deterministic nonperiodic flow. J. Atmos. Sci. 20, 130 (1963)", "10.1175/1520-0469(1963)020<0130:DNF>2.0.CO;2"),
                Doi("B. Saltzman, Finite amplitude free convection as an initial value problem—I. J. Atmos. Sci. 19, 329 (1962)", "10.1175/1520-0469(1962)019<0329:FAFCAA>2.0.CO;2"),
                Doi("W. Tucker, A rigorous ODE solver and Smale's 14th problem. Found. Comput. Math. 2, 53 (2002)", "10.1007/s002080010018"),
                Sprott,
            ],
            _ => [],
        });
        if (s.Id != "stadium") list.Add(DormandPrince); // the billiard is solved exactly
        if (s.IsBodies && s.AllowSymplectic) list.Add(Yoshida);
        list.Add(Benettin);
        return list;
    }
}
