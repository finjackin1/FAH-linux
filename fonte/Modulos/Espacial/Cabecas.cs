// 15/11 "your ear picks the head" (Bancada only; the 7.1 / Estéreo+ keep their own head, Brir.Usar).
// Each measured head gets two numbers taken from its own HRIRs, no table of anthropometry needed:
//   K    = frequency scale of its pinna cues vs the group (octaves, + = cues higher = smaller ear). Middlebrooks 1999 (JASA 106:1480):
//          individual DTF differences shrink when one subject's spectrum is shifted on a log frequency axis; the optimal shift tracks
//          pinna cavity height and head width. Here: DTFs (dB minus the head's direction-average) on 3..16 kHz, every pair's best shift
//          (variance of the difference across frequency, mean over directions), least squares -> one K per head, mean 0.
//   Raio = head radius from its ITD at 90° (cross-correlation, Woodworth ITD = a/c (π/2 + 1)).
// The listener: pinna height H and width W (mm) -> K = log2(Pm / sqrt(H W)), Pm = CIPIC mean sqrt(64.1 x 29.2) (the group of heads
// stands for an average adult); head width X1 (mm) -> Algazi 2001 radius a = 0.51 X1/2 + 0.019 X2/2 + 0.18 X3/2 + 3.2 cm (X2, X3 = CIPIC
// mean height 21.5 cm / depth 19.5 cm), compared as a ratio to the 145 mm mean against each head's radius / group mean (TamCabeca).
// Distance: (ΔK / 0.086 oct)² + (Δln a / 0.05)² (0.086 oct = Middlebrooks' median scale factor 1.061).
namespace FAH.Espacial;

public static partial class Brir
{
    sealed record Conj(string Id, double[] El, double[] Az, double[][][] H);
    static volatile Conj? banc;

    /// <summary>Raw set (as measured; KEMAR's eardrum canal taken out) the Bancada renders with; "" = follow the global head.</summary>
    public static string OuvidoBanc => banc?.Id ?? "";
    /// <summary>Key of the raw set in use (changes when either head changes).</summary>
    public static string ChaveCru => banc is { } b ? "b:" + b.Id : Ouvido;

    /// <summary>id or "id|dk": dk = the listener's K minus the head's (octaves); the head's pinna cues are moved by dk (Escalar).</summary>
    public static void UsarBanc(string pedido)
    {
        if (pedido == "") { banc = null; return; }
        var p = pedido.Split('|'); string id = p[0];
        double dk = p.Length > 1 && double.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? Math.Clamp(d, -MaxDk, MaxDk) : 0;
        if (!Ouvidos.Contains(id)) id = "kemar";
        string chave = Math.Abs(dk) < 0.005 ? id : id + "|" + dk.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        if (banc?.Id == chave) return;
        var (el, a, h) = Carregar(id);
        if (id == "kemar") TirarCanal(h);
        if (chave != id) Escalar(h, dk);
        banc = new Conj(chave, el, a, h);
    }

    /// <summary>Largest move of the pinna cues: Middlebrooks 1999 saw scale factors up to 1.38 between listeners (log2 = 0.46 oct).</summary>
    public const double MaxDk = 0.46;

    // 15/11 the chosen head's pinna, resized to the listener's: Middlebrooks 1999 (JASA 106:1480, 1493) - a listener's DTFs match
    // another's once the frequency axis is scaled by the ratio of their pinna sizes. Above ~3 kHz (pinna range; the head shadow
    // and the ITD below stay the head's) each HRIR's magnitude is read at f / 2^dk (dk > 0: smaller ear, cues higher) and the
    // difference is applied as a minimum-phase FIR, so the timing (ITD, onset) is kept.
    static void Escalar(double[][][] hs, double dk)
    {
        var f = new Fft(NF); double[] re = new double[NF], im = new double[NF], m = new double[KF], g = new double[KF];
        double s = Math.Pow(2, -dk);
        foreach (var h in hs)
            for (int e = 0; e < 2; e++)
            {
                f.Real(h[e], re, im);
                for (int k = 0; k < KF; k++) m[k] = 10 * Math.Log10(re[k] * re[k] + im[k] * im[k] + 1e-20);
                for (int k = 0; k < KF; k++)
                {
                    double fk = Fk(k), w = Math.Clamp((fk - 2500) / 1500, 0, 1); w = w * w * (3 - 2 * w);
                    if (w == 0) { g[k] = 0; continue; }
                    double x = Math.Min(fk * s / Taxa * NF, KF - 1.001); int i = (int)x; double u = x - i;
                    g[k] = Math.Clamp(w * (m[i] * (1 - u) + m[i + 1] * u - m[k]), -18, 18);
                }
                h[e] = Convolve(h[e], FirFaseMinima(g));
            }
    }

    static void TirarCanal(double[][][] hs)
    {
        var fir = FirFaseMinima([.. GanhoCanalDb().Select(v => -v)]);
        foreach (var h in hs) for (int e = 0; e < 2; e++) h[e] = Convolve(h[e], fir);
    }

    public sealed record Perfil(string Id, double K, double Raio);
    static Perfil[]? perfis;
    static readonly Lock travaP = new();

    /// <summary>K and head radius of every head (computed once, ~1 s).</summary>
    public static Perfil[] Perfis()
    {
        lock (travaP) return perfis ??= CalcPerfis();
    }

    const double PassoOit = 1.0 / 48, F0 = 3000, Oits = 2.4;   // analysis band 3..15.8 kHz in 1/48 octave steps
    const int Desl = 18;                                         // shifts tried: +-18/48 oct (scale 0.77..1.30, Middlebrooks max 1.38)

    static Perfil[] CalcPerfis()
    {
        int nG = (int)Math.Round(Oits / PassoOit) + 1, nE = nG + 2 * Desl;
        var dirs = new List<(double az, double el)>();
        foreach (var e in new[] { -30.0, 0, 30, 60 }) for (double a = -150; a <= 180; a += 30) dirs.Add((a, e));
        var dtf = new double[Ouvidos.Length][][]; var raio = new double[Ouvidos.Length];
        var f = new Fft(NF); double[] re = new double[NF], im = new double[NF], p = new double[KF];
        for (int s = 0; s < Ouvidos.Length; s++)
        {
            var (el, az, h) = Carregar(Ouvidos[s]);
            var lin = new List<double[]>();
            foreach (var (da, de) in dirs)
            {
                var par = Perto(el, az, h, da, de);
                foreach (var x in par)
                {
                    f.Real(x, re, im); for (int k = 0; k < KF; k++) p[k] = re[k] * re[k] + im[k] * im[k];
                    var v = new double[nE];
                    for (int j = 0; j < nE; j++)
                    {   // power averaged over +-1/24 octave around the grid point, in dB
                        double fc = F0 * Math.Pow(2, (j - Desl) * PassoOit), a0 = fc * Math.Pow(2, -1.0 / 24), a1 = fc * Math.Pow(2, 1.0 / 24), soma = 0; int n = 0;
                        for (int k = (int)(a0 * NF / Taxa); k <= (int)Math.Ceiling(a1 * NF / Taxa) && k < KF; k++) if (Fk(k) >= a0 && Fk(k) <= a1) { soma += p[k]; n++; }
                        if (n == 0) { int k = Math.Min(KF - 1, (int)Math.Round(fc * NF / Taxa)); soma = p[k]; n = 1; }
                        v[j] = 10 * Math.Log10(soma / n + 1e-20);
                    }
                    lin.Add(v);
                }
            }
            var med = new double[nE];   // direction average (the part every direction shares: canal, mic, coupler) is removed
            foreach (var v in lin) for (int j = 0; j < nE; j++) med[j] += v[j] / lin.Count;
            foreach (var v in lin) for (int j = 0; j < nE; j++) v[j] -= med[j];
            dtf[s] = [.. lin];
            raio[s] = RaioItd(el, az, h);
        }
        int nC = Ouvidos.Length; var sh = new double[nC, nC];
        for (int a = 0; a < nC; a++)
            for (int b = a + 1; b < nC; b++) { sh[a, b] = MelhorDesl(dtf[a], dtf[b], nG); sh[b, a] = -sh[a, b]; }
        // sh[a,b] = how far B's cues sit above A's (octaves) = K_b - K_a -> K_a = -mean_b sh[a,b] (mean K = 0)
        return [.. Enumerable.Range(0, nC).Select(a => new Perfil(Ouvidos[a], -Enumerable.Range(0, nC).Average(b => sh[a, b]), raio[a]))];
    }

    // (ear L, ear R) of the nearest measured direction; sets measured on one side only are mirrored like Resposta
    static double[][] Perto(double[] el, double[] az, double[][][] h, double azG, double elG)
    {
        double ta = azG * Math.PI / 180, te = elG * Math.PI / 180, melhor = double.MinValue; int im = 0; bool esp = false;
        for (int i = 0; i < az.Length && i < h.Length; i++)
            for (int m = 0; m < 2; m++)
            {
                double ra = (m == 0 ? az[i] : -az[i]) * Math.PI / 180, r2 = el[i] * Math.PI / 180;
                double cd = Math.Sin(r2) * Math.Sin(te) + Math.Cos(r2) * Math.Cos(te) * Math.Cos(ra - ta);
                if (cd > melhor + 1e-9) { melhor = cd; im = i; esp = m == 1; }
            }
        return esp ? [h[im][1], h[im][0]] : [h[im][0], h[im][1]];
    }

    static double MelhorDesl(double[][] A, double[][] Bv, int nG)
    {
        double melhor = double.MaxValue; int best = 0; var cus = new double[2 * Desl + 1];
        for (int d = -Desl; d <= Desl; d++)
        {
            double tot = 0;
            for (int i = 0; i < A.Length && i < Bv.Length; i++)
            {
                double s = 0, s2 = 0;
                for (int j = 0; j < nG; j++) { double x = A[i][j + Desl] - Bv[i][j + Desl + d]; s += x; s2 += x * x; }
                tot += s2 / nG - (s / nG) * (s / nG);
            }
            cus[d + Desl] = tot;
            if (tot < melhor) { melhor = tot; best = d; }
        }
        double fr = 0;   // parabolic refinement between the steps
        if (best > -Desl && best < Desl) { double a = cus[best + Desl - 1], b = cus[best + Desl], c = cus[best + Desl + 1], den = a - 2 * b + c; if (den > 0) fr = Math.Clamp(0.5 * (a - c) / den, -0.5, 0.5); }
        return (best + fr) * PassoOit;
    }

    static double RaioItd(double[] el, double[] az, double[][][] h)
    {
        double itd = 0;
        foreach (var lado in new[] { 90.0, -90.0 })
        {
            var par = Perto(el, az, h, lado, 0);
            double[] l = PassaBaixa(par[0]), r = PassaBaixa(par[1]);
            int n = Math.Min(l.Length, r.Length), mx = 48; double melhor = double.MinValue; int bi = 0; var c = new double[2 * mx + 1];
            for (int d = -mx; d <= mx; d++)
            {
                double s = 0; for (int i = 0; i < n; i++) { int j = i + d; if (j >= 0 && j < n) s += l[i] * r[j]; }
                c[d + mx] = s; if (s > melhor) { melhor = s; bi = d; }
            }
            double fr = 0;
            if (bi > -mx && bi < mx) { double a = c[bi + mx - 1], b = c[bi + mx], cc = c[bi + mx + 1], den = a - 2 * b + cc; if (den < 0) fr = Math.Clamp(0.5 * (a - cc) / den, -0.5, 0.5); }
            itd += Math.Abs(bi + fr) / Taxa / 2;
        }
        return itd * CSom / (Math.PI / 2 + 1);
    }

    // ITD from the low band (< ~1.5 kHz, where the interaural delay is a clean time shift): 2nd order low-pass both ways
    static double[] PassaBaixa(double[] x)
    {
        double w = Math.Tan(Math.PI * 1500 / Taxa), q = Math.Sqrt(0.5), k = 1 + w / q + w * w;
        double b0 = w * w / k, b1 = 2 * b0, a1 = 2 * (w * w - 1) / k, a2 = (1 - w / q + w * w) / k;
        double[] Uma(double[] s) { var y = new double[s.Length]; double x1 = 0, x2 = 0, y1 = 0, y2 = 0; for (int i = 0; i < s.Length; i++) { double v = b0 * s[i] + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = s[i]; y2 = y1; y1 = v; y[i] = v; } return y; }
        var f1 = Uma([.. x, .. new double[64]]); Array.Reverse(f1); var f2 = Uma(f1); Array.Reverse(f2); return f2;
    }

    public const double OrelhaAltMedia = 64.1, OrelhaLargMedia = 29.2, CabecaLargMedia = 145;   // mm, CIPIC means (d5, d6, x1)
    public static double KDe(double alt, double larg) => Math.Log2(Math.Sqrt(OrelhaAltMedia * OrelhaLargMedia) / Math.Sqrt(alt * larg));
    public static double RaioDe(double largCabeca) => (0.51 * largCabeca / 2 + 0.019 * 215 / 2 + 0.18 * 195 / 2 + 32) / 1000;
    /// <summary>Head size of a head vs the group, ln (+ = bigger). The ITD radius runs ~10 % over Algazi's (SADIE heads 9.2..10.5 cm, KEMAR 9.3 vs
    /// 9.0 from its 152 mm width), so like K the group stands for the average adult and only the ratio is compared.</summary>
    public static double TamCabeca(Perfil p) => Math.Log(p.Raio / Math.Exp(Perfis().Average(q => Math.Log(q.Raio))));

    /// <summary>Heads sorted by distance to the listener's measures (best first); Nota 0..100.</summary>
    public static (Perfil P, double Nota)[] Escolher(double alt, double larg, double largCabeca)
    {
        double k = KDe(alt, larg), a = Math.Log(RaioDe(largCabeca) / RaioDe(CabecaLargMedia));
        return [.. Perfis().Select(p =>
        {
            double dk = (k - p.K) / 0.086, da = (a - TamCabeca(p)) / 0.05, d2 = dk * dk + da * da;
            return (p, d2);
        }).OrderBy(x => x.d2).Select(x => (x.p, Math.Round(100 * Math.Exp(-x.d2 / 8))))];
    }
}
