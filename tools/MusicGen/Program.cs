// "Music of the spheres": the real Solar System from 1 January 2000, sonified the way Kepler proposed in
// Harmonices Mundi (1619): each planet sings a pitch proportional to its angular speed around the Sun, so it
// rises towards perihelion and falls towards aphelion, and planets are moved by whole octaves into hearing range.
//
// Orbits: JPL "Keplerian Elements for Approximate Positions of the Major Planets" (E. M. Standish, Table 1,
// valid 1800–2050), J2000 values: semi-major axis a (au), eccentricity e, mean longitude L and longitude of
// perihelion ϖ (degrees). Periods follow from Kepler's third law, T = a^1.5 years. Angular speed comes from
// Kepler's equation solved at every moment: ω/n = (1 + e cos ν)² / (1 − e²)^1.5.
// A soft bell sounds each time a planet passes perihelion. One Earth year lasts 60 seconds.

using System.Text;

const int Rate = 44100;
const double SecondsPerYear = 60;
const double Length = 360;          // six years
const double Crossfade = 12;        // the end is blended into the start so the file loops seamlessly
const double EarthHz = 196;         // Earth's mean angular speed sounds as G3

var planets = new Planet[]
{
    //        name       a (au)       e            L (°)          ϖ (°)          octaves  level
    new("Mercury", 0.38709927, 0.20563593, 252.25032350, 77.45779628, -1, 0.06),
    new("Venus",   0.72333566, 0.00677672, 181.97909950, 131.60246718, 0, 0.16),
    new("Earth",   1.00000261, 0.01671123, 100.46457166, 102.93768193, 0, 0.20),
    new("Mars",    1.52371034, 0.09339410, -4.55343205, -23.94362959, 0, 0.17),
    new("Jupiter", 5.20288700, 0.04838624, 34.39644051, 14.72847983, 2, 0.22),
    new("Saturn",  9.53667594, 0.05386179, 49.95424423, 92.59887831, 3, 0.20),
};

int total = (int)((Length + Crossfade) * Rate);
var left = new float[total];
var right = new float[total];

foreach (var p in planets)
{
    double periodSec = Math.Pow(p.A, 1.5) * SecondsPerYear;     // T = a^1.5 years
    double meanHz = EarthHz * Math.Pow(p.A, -1.5) * Math.Pow(2, p.Octaves);
    double m0 = (p.L - p.Peri) * Math.PI / 180;                 // mean anomaly at J2000
    double phaseL = 0, phaseR = 0;
    double lastM = m0;
    // Stereo place: inner planets left of centre, outer right, like a slow sweep across the sky.
    double pan = Math.Clamp(-0.5 + Math.Log(p.A / 0.38) / Math.Log(9.6 / 0.38), 0, 1);
    for (int i = 0; i < total; i++)
    {
        double t = i / (double)Rate;
        double M = m0 + 2 * Math.PI * t / periodSec;
        double nu = TrueAnomaly(M, p.E);
        double speed = Math.Pow(1 + p.E * Math.Cos(nu), 2) / Math.Pow(1 - p.E * p.E, 1.5);
        double f = meanHz * speed;
        phaseL += 2 * Math.PI * f * 0.999 / Rate;   // a slight detune between the ears gives a slow chorus
        phaseR += 2 * Math.PI * f * 1.001 / Rate;
        double breathe = 0.75 + 0.25 * Math.Sin(2 * Math.PI * t / (periodSec * 0.5 + 23) + p.A);
        double g = p.Level * breathe;
        left[i] += (float)(g * Math.Sqrt(1 - pan) * Voice(phaseL));
        right[i] += (float)(g * Math.Sqrt(pan) * Voice(phaseR));

        // Perihelion passage: M crosses a multiple of 2π.
        if (Math.Floor(M / (2 * Math.PI)) > Math.Floor(lastM / (2 * Math.PI)))
            Bell(left, right, i, meanHz * Math.Pow((1 + p.E) / (1 - p.E), 2) * 2, 0.16, pan);
        lastM = M;
    }
}

// A low drone on Earth's mean pitch, two octaves down, as a floor for the voices.
for (int i = 0; i < total; i++)
{
    double t = i / (double)Rate;
    double s = 0.10 * (Math.Sin(2 * Math.PI * EarthHz / 4 * t) + 0.4 * Math.Sin(2 * Math.PI * EarthHz / 2 * t + 1));
    double swell = 0.7 + 0.3 * Math.Sin(2 * Math.PI * t / 37);
    left[i] += (float)(s * swell);
    right[i] += (float)(s * swell);
}

Reverb(left, 0); Reverb(right, 23);

// Seamless loop: blend the last Crossfade seconds into the first ones, then cut.
int n = (int)(Length * Rate), x = (int)(Crossfade * Rate);
for (int i = 0; i < x; i++)
{
    double w = i / (double)x;
    double a = Math.Sin(w * Math.PI / 2), b = Math.Cos(w * Math.PI / 2);
    left[i] = (float)(left[i] * a + left[n + i] * b);
    right[i] = (float)(right[i] * a + right[n + i] * b);
}

float peak = 0;
for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
float scale = 0.7f / peak;

string outPath = Path.GetFullPath(args.Length > 0 ? args[0] : "music.wav");
using (var w = new BinaryWriter(File.Create(outPath)))
{
    w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 4); w.Write(Encoding.ASCII.GetBytes("WAVE"));
    w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)2);
    w.Write(Rate); w.Write(Rate * 4); w.Write((short)4); w.Write((short)16);
    w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 4);
    for (int i = 0; i < n; i++)
    {
        w.Write((short)Math.Clamp(left[i] * scale * 32767, -32767, 32767));
        w.Write((short)Math.Clamp(right[i] * scale * 32767, -32767, 32767));
    }
}
Console.WriteLine($"wrote {outPath} ({Length} s)");
foreach (var p in planets)
{
    double meanHz = EarthHz * Math.Pow(p.A, -1.5) * Math.Pow(2, p.Octaves);
    double lo = meanHz * Math.Pow(1 - p.E, 2) / Math.Pow(1 - p.E * p.E, 1.5), hi = meanHz * Math.Pow(1 + p.E, 2) / Math.Pow(1 - p.E * p.E, 1.5);
    Console.WriteLine($"{p.Name,-8} {lo,7:F1} – {hi,7:F1} Hz  (aphelion–perihelion ratio {hi / lo:F3})");
}

// Soft, round tone: fundamental with a little 2nd and 3rd harmonic.
static double Voice(double ph) => Math.Sin(ph) + 0.22 * Math.Sin(2 * ph) + 0.07 * Math.Sin(3 * ph);

static double TrueAnomaly(double M, double e)
{
    M = Math.IEEERemainder(M, 2 * Math.PI);
    double E = M + e * Math.Sin(M);
    for (int k = 0; k < 8; k++) E -= (E - e * Math.Sin(E) - M) / (1 - e * Math.Cos(E));
    return 2 * Math.Atan2(Math.Sqrt(1 + e) * Math.Sin(E / 2), Math.Sqrt(1 - e) * Math.Cos(E / 2));
}

static void Bell(float[] l, float[] r, int start, double hz, double level, double pan)
{
    // Struck bell: inharmonic partials (1, 2.76, 5.40), fast attack, long exponential decay.
    double[] ratios = [1, 2.76, 5.40], amps = [1, 0.45, 0.2], decays = [4.5, 2.2, 1.1];
    int len = Math.Min(l.Length - start, 6 * Rate);
    for (int i = 0; i < len; i++)
    {
        double t = i / (double)Rate;
        double attack = Math.Min(1, t / 0.008);
        double s = 0;
        for (int k = 0; k < 3; k++) s += amps[k] * Math.Exp(-t / decays[k]) * Math.Sin(2 * Math.PI * hz * ratios[k] * t);
        s *= level * attack;
        l[start + i] += (float)(s * Math.Sqrt(1 - pan));
        r[start + i] += (float)(s * Math.Sqrt(pan));
    }
}

static void Reverb(float[] x, int spread)
{
    // Schroeder reverb: four damped feedback combs in parallel, then two all-passes (Freeverb tunings).
    int[] combs = [1557 + spread, 1617 + spread, 1491 + spread, 1422 + spread];
    int[] alls = [556 + spread, 441 + spread];
    var wet = new float[x.Length];
    foreach (int d in combs)
    {
        var buf = new float[d * 2]; int idx = 0; float store = 0;
        int size = d * 2; // longer rooms: double the Freeverb delays
        for (int i = 0; i < x.Length; i++)
        {
            float o = buf[idx];
            store = o * 0.7f + store * 0.3f;           // damping
            buf[idx] = x[i] * 0.015f + store * 0.86f;  // feedback
            idx = (idx + 1) % size;
            wet[i] += o;
        }
    }
    foreach (int d in alls)
    {
        var buf = new float[d]; int idx = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float b = buf[idx];
            float o = -wet[i] + b;
            buf[idx] = wet[i] + b * 0.5f;
            idx = (idx + 1) % d;
            wet[i] = o;
        }
    }
    for (int i = 0; i < x.Length; i++) x[i] = x[i] * 0.72f + wet[i] * 0.9f;
}

record Planet(string Name, double A, double E, double L, double Peri, int Octaves, double Level);
