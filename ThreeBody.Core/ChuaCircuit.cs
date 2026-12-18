namespace ThreeBody.Core;

/// <summary>
/// Chua's circuit, a real electronic circuit (two capacitors, an inductor, a resistor and one nonlinear resistor) whose
/// voltages and current are chaotic, in the dimensionless form of Chua, Komuro &amp; Matsumoto ("The double scroll
/// family", IEEE Trans. Circuits Syst. 33, 1072–1118, 1986, eqs. 1.1–1.2):
///   ẋ = α (y − h(x)),   ẏ = x − y + z,   ż = −β y,   h(x) = m₁x + ½(m₀ − m₁)(|x + 1| − |x − 1|)
/// with the values they give for the double scroll attractor: α = 9, β = 14 2/7, m₀ = −1/7, m₁ = 2/7.
/// x and y are the two capacitor voltages, z the inductor current. Drawn x across, z up.
/// </summary>
public sealed class ChuaCircuit(double x, double y, double z, double alpha = 9, double beta = 100.0 / 7,
    double m0 = -1.0 / 7, double m1 = 2.0 / 7) : DynamicalSystem([x, y, z])
{
    /// <summary>
    /// The long-run average of the divergence −α h′(x) − 1 on the attractor, measured by the app (checked in the
    /// tests). Inside |x| &lt; 1 volumes grow (−α m₀ − 1 = 2/7), outside they shrink (−α m₁ − 1 = −25/7).
    /// </summary>
    public const double MeanDivergence = -2.191;

    public double Alpha { get; } = alpha;
    public double Beta { get; } = beta;
    public double M0 { get; } = m0;
    public double M1 { get; } = m1;

    public override int Count => 1;

    public override ChuaCircuit Clone() => new(State[0], State[1], State[2], Alpha, Beta, M0, M1) { Time = Time };

    public double H(double x) => M1 * x + 0.5 * (M0 - M1) * (Math.Abs(x + 1) - Math.Abs(x - 1));

    public override void Derivative(ReadOnlySpan<double> s, Span<double> ds)
    {
        double x = s[0], y = s[1], z = s[2];
        ds[0] = Alpha * (y - H(x));
        ds[1] = x - y + z;
        ds[2] = -Beta * y;
    }

    public override (double X, double Y) Position(int i) => (State[0], State[2]);

    public override double VolumeGrowthRate => MeanDivergence;

    /// <summary>The double scroll spans x within ±2.24 and z within ±3.18 (measured).</summary>
    public override double Extent() => 3.3;
    public override (double X, double Y) ViewCenter() => (0, 0);

    /// <summary>The two scrolls wind around these equilibria, P± = (±k, 0, ∓k) with k = (m₁ − m₀)/m₁.</summary>
    public override IReadOnlyList<Landmark> Landmarks
    {
        get
        {
            double k = (M1 - M0) / M1;
            return [new("P+", k, -k, 0, 0x9AA6C8), new("P−", -k, k, 0, 0x9AA6C8)];
        }
    }
}
