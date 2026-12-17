using SkiaSharp;
using ThreeBody.Core;

namespace ThreeBody.Rendering;

/// <summary>
/// Follows the action automatically (centre and zoom ease towards the bodies), on top of which the user can
/// pan, zoom and pick one body to follow. Screen units are canvas pixels.
/// </summary>
public sealed class Camera
{
    private bool _initialized;

    public double CenterX { get; private set; }
    public double CenterY { get; private set; }
    /// <summary>World half-size that fits the shorter side of the view (before user zoom).</summary>
    public double Extent { get; private set; } = 1;

    public double UserZoom { get; private set; } = 1;
    public float PanX { get; private set; }
    public float PanY { get; private set; }

    /// <summary>Body to keep centred, or -1 to frame the whole system.</summary>
    public int FollowBody { get; set; } = -1;

    public bool IsUserAdjusted => UserZoom != 1 || PanX != 0 || PanY != 0 || FollowBody >= 0;

    public void Reset()
    {
        _initialized = false;
        ResetView();
    }

    public void ResetView()
    {
        UserZoom = 1;
        PanX = PanY = 0;
        FollowBody = -1;
    }

    /// <summary>Eases the automatic framing towards the current state.</summary>
    public void Update(ChaosExperiment exp, double seconds)
    {
        var sys = exp.Primary.System;
        double r0 = exp.InitialExtent;
        var (tx, ty, te) = Target(sys, r0);
        if (FollowBody >= 0 && FollowBody < sys.Count)
        {
            (tx, ty) = sys.Position(FollowBody);
        }

        if (!_initialized)
        {
            CenterX = tx; CenterY = ty; Extent = te;
            _initialized = true;
            return;
        }

        // Follow a picked body tightly; otherwise glide.
        double kCenter = FollowBody >= 0 ? 1 : 1 - Math.Exp(-seconds * 2.5);
        double kZoom = 1 - Math.Exp(-seconds * 1.2);
        CenterX += (tx - CenterX) * kCenter;
        CenterY += (ty - CenterY) * kCenter;
        Extent += (te - Extent) * kZoom;
    }

    /// <summary>
    /// Frame the whole system, but once a star has been flung far away, stay with the pair left behind
    /// (the runaway gets an arrow at the screen edge instead).
    /// </summary>
    private static (double X, double Y, double Extent) Target(DynamicalSystem system, double r0)
    {
        // Anything that isn't bodies (the Lorenz attractor) stays put: a fixed frame around where it lives.
        if (system is not NBodySystem sys)
        {
            var (vx, vy) = system.ViewCenter();
            return (vx, vy, r0 * 1.15);
        }
        var (cx, cy, _) = sys.CenterOfMass();
        double extent = sys.Extent();
        if (sys.Count == 3 && extent > 2.5 * r0)
        {
            int bi = 0, bj = 1;
            double best = double.MaxValue;
            for (int i = 0; i < 3; i++)
            for (int j = i + 1; j < 3; j++)
            {
                double d = Dist(sys.Position(i), sys.Position(j));
                if (d < best) { best = d; bi = i; bj = j; }
            }
            int k = 3 - bi - bj;
            double mi = sys.Masses[bi], mj = sys.Masses[bj];
            var (xi, yi) = sys.Position(bi);
            var (xj, yj) = sys.Position(bj);
            double px = (mi * xi + mj * xj) / (mi + mj), py = (mi * yi + mj * yj) / (mi + mj);
            if (Dist(sys.Position(k), (px, py)) > 2.5 * r0)
                return (px, py, Math.Max(r0 * 0.8, best * 1.2));
        }
        return (cx, cy, Math.Clamp(extent * 1.15, r0 * 0.6, r0 * 3));
    }

    private static double Dist((double X, double Y) a, (double X, double Y) b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    public float Scale(int width, int height) => (float)(Math.Min(width, height) * 0.42 / Extent * UserZoom);

    public SKPoint ToScreen(double x, double y, int width, int height, float scale) =>
        new(width / 2f + (float)((x - CenterX) * scale) + PanX,
            height / 2f - (float)((y - CenterY) * scale) + PanY);

    public void Pan(float dx, float dy)
    {
        PanX += dx;
        PanY += dy;
    }

    /// <summary>Zooms by <paramref name="factor"/> keeping the screen point (<paramref name="px"/>, <paramref name="py"/>) fixed.</summary>
    public void ZoomAt(double factor, float px, float py, int width, int height)
    {
        double newZoom = Math.Clamp(UserZoom * factor, 0.05, 400);
        factor = newZoom / UserZoom;
        UserZoom = newZoom;
        float ox = px - width / 2f, oy = py - height / 2f;
        PanX = ox - (float)((ox - PanX) * factor);
        PanY = oy - (float)((oy - PanY) * factor);
    }
}
