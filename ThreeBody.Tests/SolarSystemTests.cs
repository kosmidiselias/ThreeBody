using ThreeBody.Core;
using Xunit;
using Xunit.Abstractions;

namespace ThreeBody.Tests;

/// <summary>
/// The Sun–Earth–Moon scenario against reality: positions from NASA JPL Horizons (DE441, heliocentric, ecliptic
/// J2000, au), queried 2026-12-17. The real Earth and Moon are also pulled by the other planets, which this
/// three-body model leaves out: they move Earth's position by thousands of km a year, but barely change the
/// Earth–Moon distance.
/// </summary>
public class SolarSystemTests(ITestOutputHelper output)
{
    private static readonly (double Days, double[] Earth, double[] Moon)[] Jpl =
    [
        (1, [-1.943147735501426E-01, 9.639320076486902E-01, -3.912948617693489E-06],
            [-1.958502045797138E-01, 9.617165379992092E-01, 2.263668083811785E-04]),
        (27, [-6.045607207133210E-01, 7.773970200935072E-01, -3.377972016617758E-06],
            [-6.065988811690449E-01, 7.757014975511594E-01, 2.410650745726700E-04]),
        (366, [-1.899584623601615E-01, 9.647847582539085E-01, 4.251867926700440E-07],
            [-1.873131709109131E-01, 9.645420401532944E-01, -2.300951971468415E-04]),
        (3652, [-1.674117266503887E-01, 9.689544582662691E-01, -2.229294535582328E-05],
            [-1.676463207090760E-01, 9.713513745823242E-01, 3.665970476807377E-05]),
    ];

    private static double DistKm(double[] a, double[] b) =>
        Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2])) * SolarSystem.AuKm;

    [Fact]
    public void Units_make_a_year_about_two_pi()
    {
        // τ = 1/√(GM_sun) days; Earth's sidereal year (365.256 d) is a little over 2π τ because Earth's own mass adds to GM.
        Assert.InRange(SolarSystem.TimeUnitDays, 58.1324, 58.1325);
    }

    [Fact]
    public void Matches_the_JPL_ephemeris()
    {
        var sys = SolarSystem.SunEarthMoon();
        double e0 = sys.Energy();
        var dp = new DormandPrince45();
        foreach (var (days, earth, moon) in Jpl)
        {
            Assert.True(dp.AdvanceTo(sys, days / SolarSystem.TimeUnitDays, int.MaxValue));
            var (sx, sy, sz) = sys.Position3(0);
            var (ex, ey, ez) = sys.Position3(1);
            var (mx, my, mz) = sys.Position3(2);
            double[] e = [ex - sx, ey - sy, ez - sz], m = [mx - sx, my - sy, mz - sz];
            double earthErr = DistKm(e, earth), moonErr = DistKm(m, moon);
            double emErr = Math.Abs(DistKm(m, e) - DistKm(moon, earth));
            output.WriteLine($"+{days} d: Earth {earthErr:F1} km, Moon {moonErr:F1} km, Earth–Moon distance {emErr:F2} km off");

            Assert.True(emErr < 5, $"Earth–Moon distance off by {emErr} km after {days} days");
            if (days <= 1) Assert.True(earthErr < 2 && moonErr < 2, "one day");
            if (days <= 30) Assert.True(earthErr < 500, "one month");
            if (days <= 400) Assert.True(earthErr < 20_000, "one year");
        }
        Assert.True(Math.Abs((sys.Energy() - e0) / e0) < 1e-11);
    }

    [Fact]
    public void Earth_and_Moon_orbits_are_real_ellipses()
    {
        var sys = SolarSystem.SunEarthMoon();
        var dp = new DormandPrince45();
        double tYear = 365.25 / SolarSystem.TimeUnitDays;
        double rMin = double.MaxValue, rMax = 0, mMin = double.MaxValue, mMax = 0, zMax = 0;
        for (double t = 0.01; t <= tYear; t += 0.01)
        {
            dp.AdvanceTo(sys, t, int.MaxValue);
            var (sx, sy, sz) = sys.Position3(0);
            var (ex, ey, ez) = sys.Position3(1);
            var (mx, my, mz) = sys.Position3(2);
            double r = Math.Sqrt((ex - sx) * (ex - sx) + (ey - sy) * (ey - sy) + (ez - sz) * (ez - sz));
            double rm = Math.Sqrt((mx - ex) * (mx - ex) + (my - ey) * (my - ey) + (mz - ez) * (mz - ez)) * SolarSystem.AuKm;
            rMin = Math.Min(rMin, r); rMax = Math.Max(rMax, r);
            mMin = Math.Min(mMin, rm); mMax = Math.Max(mMax, rm);
            zMax = Math.Max(zMax, Math.Abs(mz - ez) * SolarSystem.AuKm);
        }
        output.WriteLine($"Earth {rMin:F5}–{rMax:F5} au, Moon {mMin:F0}–{mMax:F0} km, Moon up to {zMax:F0} km off the ecliptic");
        // Perihelion 0.9833 au, aphelion 1.0167 au; the Moon 356,000–407,000 km and up to ~37,000 km out of the plane.
        Assert.InRange(rMin, 0.982, 0.985);
        Assert.InRange(rMax, 1.015, 1.018);
        Assert.InRange(mMin, 355_000, 362_000);
        Assert.InRange(mMax, 404_000, 407_500);
        Assert.InRange(zMax, 30_000, 40_000);
    }
}
