namespace ThreeBody.Core;

/// <summary>
/// The osculating Kepler orbit: the ellipse one body (or group) would follow around another if all other forces
/// stopped now. Computed from positions and velocities with the standard two-body formulas:
/// μ = G(M + m), a = 1 / (2/r − v²/μ), e⃗ = (v⃗ × h⃗)/μ − r⃗/r with h⃗ = r⃗ × v⃗, period T = 2π √(a³/μ).
/// </summary>
public readonly record struct KeplerOrbit(
    double Mu, double A, double E, double Period,
    (double X, double Y, double Z) Periapsis, (double X, double Y, double Z) Apoapsis)
{
    public double PeriapsisDistance => A * (1 - E);
    public double ApoapsisDistance => A * (1 + E);
    public bool IsBound => A > 0 && E < 1;
}

/// <summary>Names a two-body orbit inside a scenario, e.g. Earth and Moon around the Sun.</summary>
/// <param name="Central">Bodies at the focus (their centre of mass).</param>
/// <param name="Orbiter">Bodies going round (their centre of mass).</param>
public sealed record OrbitGuide(string Name, int[] Central, int[] Orbiter, string NearName, string FarName);

public static class Kepler
{
    /// <summary>
    /// Position on a Kepler ellipse (semi-major axis 1) at mean anomaly <paramref name="meanAnomaly"/>: solves Kepler's
    /// equation M = E − e sin E by Newton's method to machine precision, then r = 1 − e cos E and the true anomaly
    /// f = 2 atan(√((1 + e)/(1 − e)) tan(E/2)).
    /// </summary>
    public static (double R, double TrueAnomaly) Solve(double meanAnomaly, double e)
    {
        double m = Math.IEEERemainder(meanAnomaly, 2 * Math.PI);
        double ecc = m + e * Math.Sin(m);
        for (int k = 0; k < 20; k++)
        {
            double step = (ecc - e * Math.Sin(ecc) - m) / (1 - e * Math.Cos(ecc));
            ecc -= step;
            if (Math.Abs(step) < 1e-15) break;
        }
        double f = 2 * Math.Atan2(Math.Sqrt(1 + e) * Math.Sin(ecc / 2), Math.Sqrt(1 - e) * Math.Cos(ecc / 2));
        // Keep f on the same turn as M, so θ − f stays continuous.
        f += meanAnomaly - m;
        return (1 - e * Math.Cos(ecc), f);
    }

    public static KeplerOrbit Osculating(NBodySystem sys, int[] central, int[] orbiter)
    {
        var (mc, rc, vc) = Barycentre(sys, central);
        var (mo, ro, vo) = Barycentre(sys, orbiter);
        double mu = mc + mo; // G = 1
        double rx = ro.X - rc.X, ry = ro.Y - rc.Y, rz = ro.Z - rc.Z;
        double vx = vo.X - vc.X, vy = vo.Y - vc.Y, vz = vo.Z - vc.Z;
        double r = Math.Sqrt(rx * rx + ry * ry + rz * rz), v2 = vx * vx + vy * vy + vz * vz;
        double hx = ry * vz - rz * vy, hy = rz * vx - rx * vz, hz = rx * vy - ry * vx;
        double ex = (vy * hz - vz * hy) / mu - rx / r;
        double ey = (vz * hx - vx * hz) / mu - ry / r;
        double ez = (vx * hy - vy * hx) / mu - rz / r;
        double e = Math.Sqrt(ex * ex + ey * ey + ez * ez);
        double a = 1 / (2 / r - v2 / mu);
        double period = a > 0 ? 2 * Math.PI * Math.Sqrt(a * a * a / mu) : double.PositiveInfinity;
        // Unit vector from the focus towards the closest point (any direction for a circle).
        double ux = e > 1e-15 ? ex / e : rx / r, uy = e > 1e-15 ? ey / e : ry / r, uz = e > 1e-15 ? ez / e : rz / r;
        double q = a * (1 - e), Q = a * (1 + e);
        return new KeplerOrbit(mu, a, e, period,
            (rc.X + q * ux, rc.Y + q * uy, rc.Z + q * uz),
            (rc.X - Q * ux, rc.Y - Q * uy, rc.Z - Q * uz));
    }

    private static (double M, (double X, double Y, double Z) R, (double X, double Y, double Z) V) Barycentre(NBodySystem sys, int[] bodies)
    {
        double m = 0, x = 0, y = 0, z = 0, vx = 0, vy = 0, vz = 0;
        foreach (int i in bodies)
        {
            double mi = sys.Masses[i];
            var (px, py, pz) = sys.Position3(i);
            var (ux, uy, uz) = sys.Velocity3(i);
            m += mi; x += mi * px; y += mi * py; z += mi * pz; vx += mi * ux; vy += mi * uy; vz += mi * uz;
        }
        if (m > 0) return (m, (x / m, y / m, z / m), (vx / m, vy / m, vz / m));
        // Massless bodies (the Kirkwood asteroid): their plain average.
        int n = bodies.Length;
        x = y = z = vx = vy = vz = 0;
        foreach (int i in bodies)
        {
            var (px, py, pz) = sys.Position3(i);
            var (ux, uy, uz) = sys.Velocity3(i);
            x += px; y += py; z += pz; vx += ux; vy += uy; vz += uz;
        }
        return (0, (x / n, y / n, z / n), (vx / n, vy / n, vz / n));
    }
}
