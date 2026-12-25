// DSP pieces of Som 7.1: FFT, partitioned convolution (OLS, block 512), RBJ biquads.
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace FAH.Espacial;

/// <summary>In-place complex radix-2 FFT (numpy sign: forward e^-i; inverse scaled 1/N).</summary>
public sealed class Fft
{
    public readonly int N;
    readonly int[] troca;                       // pairs (i, j) of the bit reversal, only the ones that swap
    readonly double[] tc, ts, tc3, ts3;             // tc3 / ts3 = product of the twiddles of two stages (radix 4)

    public Fft(int n)
    {
        N = n; int lg = 0; while ((1 << lg) < n) lg++;
        var rev = new int[n]; var tr = new List<int>();
        for (int i = 0; i < n; i++) { int r = 0; for (int b = 0; b < lg; b++) if ((i & (1 << b)) != 0) r |= 1 << (lg - 1 - b); rev[i] = r; if (r > i) { tr.Add(i); tr.Add(r); } }
        troca = [.. tr];
        zr = new double[n]; zi = new double[n];
        tc = new double[n]; ts = new double[n];
        tc3 = new double[n]; ts3 = new double[n];
        for (int h = 1; h < n; h <<= 1) for (int k = 0; k < h; k++) { double a = Math.PI * k / h * 1.5; tc3[h + k] = Math.Cos(a); ts3[h + k] = -Math.Sin(a); }
        for (int h = 1; h < n; h <<= 1) for (int k = 0; k < h; k++) { tc[h + k] = Math.Cos(Math.PI * k / h); ts[h + k] = -Math.Sin(Math.PI * k / h); }
    }

    public void Executar(double[] re, double[] im, bool inversa = false)
    {
        // inverse = the forward kernel with re / im swapped (IFFT(x) = swap(FFT(swap(x)))), then 1/N
        if (inversa) { Nucleo(im, re); double s = 1.0 / N; for (int i = 0; i < N; i++) { re[i] *= s; im[i] *= s; } }
        else Nucleo(re, im);
    }

    static readonly int V = Vector<double>.Count;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static Vector<double> Ler(ref double r, int i) => Unsafe.ReadUnaligned<Vector<double>>(ref Unsafe.As<double, byte>(ref Unsafe.Add(ref r, i)));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void Por(ref double r, int i, Vector<double> v) => Unsafe.WriteUnaligned(ref Unsafe.As<double, byte>(ref Unsafe.Add(ref r, i)), v);

    // 02/12 radix-2 forward FFT, first two stages fused (no multiplications), twiddles contiguous per stage (tc/ts[h + k] for half-size h), no bounds checks
    void Nucleo(double[] re, double[] im)
    {
        int n = N;
        ref double r0 = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(re);
        ref double i0 = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(im);
        for (int t = 0; t < troca.Length; t += 2) { int i = troca[t], j = troca[t + 1]; (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        for (int i = 0; i < n; i += 4)
        {
            double ar = Unsafe.Add(ref r0, i), ai = Unsafe.Add(ref i0, i), br = Unsafe.Add(ref r0, i + 1), bi = Unsafe.Add(ref i0, i + 1);
            double cr = Unsafe.Add(ref r0, i + 2), ci = Unsafe.Add(ref i0, i + 2), dr = Unsafe.Add(ref r0, i + 3), di = Unsafe.Add(ref i0, i + 3);
            double t0r = ar + br, t0i = ai + bi, t1r = ar - br, t1i = ai - bi, t2r = cr + dr, t2i = ci + di, t3r = cr - dr, t3i = ci - di;
            Unsafe.Add(ref r0, i) = t0r + t2r; Unsafe.Add(ref i0, i) = t0i + t2i; Unsafe.Add(ref r0, i + 2) = t0r - t2r; Unsafe.Add(ref i0, i + 2) = t0i - t2i;
            Unsafe.Add(ref r0, i + 1) = t1r + t3i; Unsafe.Add(ref i0, i + 1) = t1i - t3r; Unsafe.Add(ref r0, i + 3) = t1r - t3i; Unsafe.Add(ref i0, i + 3) = t1i + t3r;   // x = t3 * (-i)
        }
        ref double wc = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(tc);
        ref double ws = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(ts);
        int m = 4;
        // 25/12 two stages per pass (radix 4: 3 complex products instead of 4, half the trips through memory); same result to the 15th digit
        for (; m * 4 <= n && m >= V; m <<= 2)
        {
            int h = m, len = 4 * h;
            ref double w3c = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(tc3);
            ref double w3s = ref System.Runtime.InteropServices.MemoryMarshal.GetArrayDataReference(ts3);
            for (int i = 0; i < n; i += len)
            {
                ref double r00 = ref Unsafe.Add(ref r0, i); ref double i00 = ref Unsafe.Add(ref i0, i);
                for (int k = 0; k < h; k += V)
                {
                    var c1 = Ler(ref wc, h + k); var s1 = Ler(ref ws, h + k); var c2 = Ler(ref wc, 2 * h + k); var s2 = Ler(ref ws, 2 * h + k); var c3 = Ler(ref w3c, h + k); var s3 = Ler(ref w3s, h + k);
                    var ar = Ler(ref r00, k); var ai = Ler(ref i00, k);
                    var br = Ler(ref r00, h + k); var bi = Ler(ref i00, h + k); var cr = Ler(ref r00, 2 * h + k); var ci = Ler(ref i00, 2 * h + k); var dr = Ler(ref r00, 3 * h + k); var di = Ler(ref i00, 3 * h + k);
                    var x1r = br * c1 - bi * s1; var x1i = br * s1 + bi * c1; var x2r = cr * c2 - ci * s2; var x2i = cr * s2 + ci * c2; var x3r = dr * c3 - di * s3; var x3i = dr * s3 + di * c3;
                    var pr = ar + x1r; var pi = ai + x1i; var qr = ar - x1r; var qi = ai - x1i; var sr = x2r + x3r; var si = x2i + x3i; var tr = x2r - x3r; var ti = x2i - x3i;
                    Por(ref r00, k, pr + sr); Por(ref i00, k, pi + si); Por(ref r00, 2 * h + k, pr - sr); Por(ref i00, 2 * h + k, pi - si);
                    Por(ref r00, h + k, qr + ti); Por(ref i00, h + k, qi - tr); Por(ref r00, 3 * h + k, qr - ti); Por(ref i00, 3 * h + k, qi + tr);
                }
            }
        }
        for (int h = m; h < n; h <<= 1)
        {
            int len = h << 1;
            if (h >= V)
            {   // 23/12 several butterflies at once: same operations in the same order, so the result is bit for bit the scalar one
                for (int i = 0; i < n; i += len)
                {
                    ref double ra = ref Unsafe.Add(ref r0, i); ref double ia = ref Unsafe.Add(ref i0, i); ref double rb = ref Unsafe.Add(ref r0, i + h); ref double ib = ref Unsafe.Add(ref i0, i + h);
                    for (int k = 0; k < h; k += V)
                    {
                        var wr = Ler(ref wc, h + k); var wi = Ler(ref ws, h + k); var br = Ler(ref rb, k); var bi = Ler(ref ib, k); var ar = Ler(ref ra, k); var ai = Ler(ref ia, k);
                        var xr = br * wr - bi * wi; var xi = br * wi + bi * wr;
                        Por(ref rb, k, ar - xr); Por(ref ib, k, ai - xi); Por(ref ra, k, ar + xr); Por(ref ia, k, ai + xi);
                    }
                }
                continue;
            }
            for (int i = 0; i < n; i += len)
                for (int k = 0; k < h; k++)
                {
                    double wr = Unsafe.Add(ref wc, h + k), wi = Unsafe.Add(ref ws, h + k);
                    int a = i + k, b = a + h;
                    double br = Unsafe.Add(ref r0, b), bi = Unsafe.Add(ref i0, b);
                    double xr = br * wr - bi * wi, xi = br * wi + bi * wr, ar = Unsafe.Add(ref r0, a), ai = Unsafe.Add(ref i0, a);
                    Unsafe.Add(ref r0, b) = ar - xr; Unsafe.Add(ref i0, b) = ai - xi; Unsafe.Add(ref r0, a) = ar + xr; Unsafe.Add(ref i0, a) = ai + xi;
                }
        }
    }

    /// <summary>All exact zeros.</summary>
    public static bool Nulo(ReadOnlySpan<double> x) => !x.ContainsAnyExcept(0.0);

    /// <summary>rfft of x (zero-padded/truncated to N): bins 0..N/2 into re/im (length N used as work).</summary>
    public void Real(ReadOnlySpan<double> x, double[] re, double[] im)
    {
        int m = Math.Min(x.Length, N);
        x[..m].CopyTo(re); Array.Clear(re, m, N - m); Array.Clear(im);
        Executar(re, im);
    }


    readonly double[] zr, zi;

    /// <summary>02/12 two real signals with ONE complex FFT (z = a + i·b, then split by symmetry): bins 0..N/2 of each. Inputs zero-padded/truncated to N.</summary>
    public void Par(ReadOnlySpan<double> a, ReadOnlySpan<double> b, double[] ar, double[] ai, double[] br, double[] bi)
    {
        int m = Math.Min(a.Length, N); a[..m].CopyTo(zr); Array.Clear(zr, m, N - m);
        m = Math.Min(b.Length, N); b[..m].CopyTo(zi); Array.Clear(zi, m, N - m);
        Executar(zr, zi);
        int h = N / 2, k0 = 1; Separar(0);
        var meio = Vector256.Create(.5);
        for (; k0 + 4 <= h; k0 += 4)
        {   // bins k..k+3 with their mirrors N-k..N-k-3
            var r1 = Vector256.LoadUnsafe(ref zr[k0]); var i1 = Vector256.LoadUnsafe(ref zi[k0]);
            var r2 = Vector256.Shuffle(Vector256.LoadUnsafe(ref zr[N - k0 - 3]), Vector256.Create(3L, 2, 1, 0)); var i2 = Vector256.Shuffle(Vector256.LoadUnsafe(ref zi[N - k0 - 3]), Vector256.Create(3L, 2, 1, 0));
            (meio * (r1 + r2)).StoreUnsafe(ref ar[k0]); (meio * (i1 - i2)).StoreUnsafe(ref ai[k0]); (meio * (i1 + i2)).StoreUnsafe(ref br[k0]); (meio * (r2 - r1)).StoreUnsafe(ref bi[k0]);
        }
        for (int k = k0; k <= h; k++) Separar(k);
        void Separar(int k)
        {
            int n = (N - k) & (N - 1); double r1 = zr[k], i1 = zi[k], r2 = zr[n], i2 = zi[n];
            ar[k] = .5 * (r1 + r2); ai[k] = .5 * (i1 - i2); br[k] = .5 * (i1 + i2); bi[k] = -.5 * (r1 - r2);
        }
    }

    /// <summary>Inverse of <see cref="Par"/>: half spectra of two real signals -> both signals (length N) with ONE inverse FFT. DC / Nyquist imaginary parts are zeroed (like numpy irfft).</summary>
    public void ParInversa(double[] ar, double[] ai, double[] br, double[] bi, double[] a, double[] b)
    {
        int h = N / 2; ai[0] = 0; ai[h] = 0; bi[0] = 0; bi[h] = 0;
        int k0 = 1;
        for (; k0 + 4 <= h; k0 += 4)
        {
            var vr = Vector256.LoadUnsafe(ref ar[k0]); var vi = Vector256.LoadUnsafe(ref ai[k0]); var ur = Vector256.LoadUnsafe(ref br[k0]); var ui = Vector256.LoadUnsafe(ref bi[k0]);
            (vr - ui).StoreUnsafe(ref zr[k0]); (vi + ur).StoreUnsafe(ref zi[k0]);
            Vector256.Shuffle(vr + ui, Vector256.Create(3L, 2, 1, 0)).StoreUnsafe(ref zr[N - k0 - 3]); Vector256.Shuffle(ur - vi, Vector256.Create(3L, 2, 1, 0)).StoreUnsafe(ref zi[N - k0 - 3]);
        }
        for (int k = k0; k < h; k++) { zr[k] = ar[k] - bi[k]; zi[k] = ai[k] + br[k]; zr[N - k] = ar[k] + bi[k]; zi[N - k] = br[k] - ai[k]; }
        zr[0] = ar[0] - bi[0]; zi[0] = ai[0] + br[0]; zr[h] = ar[h] - bi[h]; zi[h] = ai[h] + br[h];
        Executar(zr, zi, true);
        Array.Copy(zr, a, N); Array.Copy(zi, b, N);
    }

    /// <summary>irfft: bins 0..N/2 in re/im -> real signal in re (imag of DC/Nyquist ignored, like numpy).</summary>
    public void RealInversa(double[] re, double[] im)
    {
        int h = N / 2; im[0] = 0; im[h] = 0;
        for (int k = 1; k < h; k++) { re[N - k] = re[k]; im[N - k] = -im[k]; }
        Executar(re, im, true);
    }
}

/// <summary>Uniform partitioned convolution (overlap-save, block B, FFT 2B): C inputs -> 2 outputs (ears).
/// Respostas[c][e] = response of input c to ear e. Clone() = same filters, fresh state.</summary>
public sealed class Convolucao
{
    public const int B = 512, N = 2 * B, K = B + 1, KP = 520;    // KP = K padded to a multiple of any SIMD width (8 doubles): the spectra live in KP-long arrays
    public readonly int C, P;
    readonly double[]?[] hr, hi;                // [(p*C+c)*2+e][K], null = all-zero partition
    double[][] xr, xi;                          // [slot*C+c][K] spectra of the last P input frames
    double[][] ant;                             // previous block of each input
    int pos;
    readonly Fft fft = new(N);
    readonly double[] wr = new double[N], wi = new double[N], yl = new double[KP], yli = new double[KP], yr = new double[KP], yri = new double[KP];
    readonly int[] idx; readonly double[] lixo1 = new double[KP], lixo2 = new double[KP];
    readonly bool[] mudo;                       // [slot*C+c] 23/12 that input frame was all zero (speaker playing nothing now): no FFT, no multiplications; its xr / xi are stale
    readonly bool[] usado;                      // 02/12: an input with only all-zero responses (OFF speaker) needs no FFT

    public Convolucao(double[][][] respostas)
    {
        C = respostas.Length;
        int n = 1; foreach (var r in respostas) foreach (var e in r) n = Math.Max(n, e.Length);
        P = (n + B - 1) / B;
        hr = new double[P * C * 2][]; hi = new double[P * C * 2][];
        for (int p = 0; p < P; p++)
            for (int c = 0; c < C; c++)
                for (int e = 0; e < 2; e++)
                {
                    var src = respostas[c][e]; int ini = p * B, m = Math.Max(0, Math.Min(B, src.Length - ini));
                    bool zero = true; for (int j = 0; j < m && zero; j++) zero = src[ini + j] == 0;
                    int i = (p * C + c) * 2 + e;
                    if (zero) continue;                  // 11/12 all-zero partition (off speaker, end of a short one): skipped in Bloco
                    fft.Real(src.AsSpan(ini, m), wr, wi);
                    hr[i] = new double[KP]; hi[i] = new double[KP]; Array.Copy(wr, hr[i], K); Array.Copy(wi, hi[i], K);
                }
        for (int i = 0; i < hr.Length; i += 2)              // a (p, c) pair is skipped only if both ears are zero
            if (hr[i] != null || hr[i + 1] != null) { hr[i] ??= new double[KP]; hi[i] ??= new double[KP]; hr[i + 1] ??= new double[KP]; hi[i + 1] ??= new double[KP]; }
        (xr, xi, ant) = Estado(P, C);
        usado = Usados(); idx = new int[C]; mudo = new bool[P * C]; Array.Fill(mudo, true);
    }

    Convolucao(Convolucao b) { C = b.C; P = b.P; hr = b.hr; hi = b.hi; (xr, xi, ant) = Estado(P, C); usado = b.usado; idx = new int[C]; mudo = new bool[P * C]; Array.Fill(mudo, true); }

    bool[] Usados() { var u = new bool[C]; for (int p = 0; p < P; p++) for (int c = 0; c < C; c++) if (hr[(p * C + c) * 2] != null) u[c] = true; return u; }

    static (double[][], double[][], double[][]) Estado(int p, int c)
    {
        var a = new double[p * c][]; var b = new double[p * c][]; var d = new double[c][];
        for (int i = 0; i < a.Length; i++) { a[i] = new double[KP]; b[i] = new double[KP]; }
        for (int i = 0; i < c; i++) d[i] = new double[B];
        return (a, b, d);
    }

    public Convolucao Clone() => new(this);

    /// <summary>Copies the input history of <paramref name="o"/> (same C, any P: the newest min(P) frames): a new filter set starts already "warm".</summary>
    public void CopiarEstado(Convolucao o)
    {
        if (o.C != C) return;
        int np = Math.Min(P, o.P);
        for (int p = 0; p < np; p++)
        {
            int de = (o.pos - p + o.P) % o.P, para = (P - p) % P;
            for (int c = 0; c < C; c++) { mudo[para * C + c] = o.mudo[de * C + c]; if (mudo[para * C + c] || (!usado[c] && !o.usado[c])) continue; o.xr[de * C + c].CopyTo(xr[para * C + c], 0); o.xi[de * C + c].CopyTo(xi[para * C + c], 0); }
        }
        for (int i = 0; i < C; i++) o.ant[i].CopyTo(ant[i], 0);
        pos = 0;
    }

    /// <summary>x[c] = B samples of input c -> B samples per ear into l/r.</summary>
    public void Bloco(double[][] x, Span<double> l, Span<double> r)
    {
        pos = (pos + 1) % P;
        int nu = 0; for (int c = 0; c < C; c++) if (!(mudo[pos * C + c] = !usado[c] || (Fft.Nulo(x[c]) && Fft.Nulo(ant[c])))) idx[nu++] = c;
        for (int j = 0; j < nu; j += 2)
        {   // two inputs per FFT (an input with only all-zero responses is skipped altogether)
            int c1 = idx[j], c2 = j + 1 < nu ? idx[j + 1] : -1;
            Array.Copy(ant[c1], 0, wr, 0, B); Array.Copy(x[c1], 0, wr, B, B); Array.Copy(x[c1], ant[c1], B);
            if (c2 >= 0) { Array.Copy(ant[c2], 0, wi, 0, B); Array.Copy(x[c2], 0, wi, B, B); Array.Copy(x[c2], ant[c2], B); } else Array.Clear(wi);
            if (c2 >= 0) fft.Par(wr, wi, xr[pos * C + c1], xi[pos * C + c1], xr[pos * C + c2], xi[pos * C + c2]);
            else fft.Par(wr, wi, xr[pos * C + c1], xi[pos * C + c1], lixo1, lixo2);
        }
        Array.Clear(yl); Array.Clear(yli); Array.Clear(yr); Array.Clear(yri);
        int w = Vector<double>.Count;
        for (int p = 0; p < P; p++)
        {
            int slot = (pos - p + P) % P;
            for (int c = 0; c < C; c++)
            {
                double[] ar = xr[slot * C + c], ai = xi[slot * C + c];
                int h = (p * C + c) * 2;
                if (mudo[slot * C + c] || hr[h] is not { } lr) continue;
                double[] li = hi[h]!, rr = hr[h + 1]!, ri = hi[h + 1]!;
                for (int k = 0; k < KP; k += w)
                {
                    var a = new Vector<double>(ar, k); var b = new Vector<double>(ai, k);
                    var vlr = new Vector<double>(lr, k); var vli = new Vector<double>(li, k); var vrr = new Vector<double>(rr, k); var vri = new Vector<double>(ri, k);
                    (new Vector<double>(yl, k) + (a * vlr - b * vli)).CopyTo(yl, k); (new Vector<double>(yli, k) + (a * vli + b * vlr)).CopyTo(yli, k);
                    (new Vector<double>(yr, k) + (a * vrr - b * vri)).CopyTo(yr, k); (new Vector<double>(yri, k) + (a * vri + b * vrr)).CopyTo(yri, k);
                }
            }
        }
        fft.ParInversa(yl, yli, yr, yri, wr, wi);          // both ears with one inverse FFT
        wr.AsSpan(B, B).CopyTo(l);
        wi.AsSpan(B, B).CopyTo(r);
    }
}

/// <summary>RBJ biquad cascade, own state per channel (double, direct form I).</summary>
public sealed class Biquads
{
    readonly double[][] k;                       // b0 b1 b2 a1 a2
    readonly double[,] z;                        // [section*canais + ch, 4]
    readonly int canais;

    public Biquads(IEnumerable<double[]> secoes, int canais) { k = [.. secoes]; this.canais = canais; z = new double[Math.Max(1, k.Length * canais), 4]; }

    public bool Vazio => k.Length == 0;

    public static double[] Pico(double f, double q, double db, double taxa = 48000)
    {
        double w = 2 * Math.PI * Math.Min(f, taxa / 2 - 1) / taxa, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), A = Math.Pow(10, db / 40), a0 = 1 + al / A;
        return [(1 + al * A) / a0, -2 * c / a0, (1 - al * A) / a0, -2 * c / a0, (1 - al / A) / a0];
    }

    /// <summary>13/11 RBJ shelf, slope S = 1: low shelf (alta = false) or high shelf at <paramref name="f"/>.</summary>
    public static double[] Prateleira(double f, double db, bool alta, double taxa = 48000)
    {
        double w = 2 * Math.PI * Math.Min(f, taxa / 2 - 1) / taxa, c = Math.Cos(w), A = Math.Pow(10, db / 40), al = Math.Sin(w) / 2 * Math.Sqrt(2),
            r = 2 * Math.Sqrt(A) * al, s = alta ? -1 : 1;
        double a0 = (A + 1) + s * (A - 1) * c + r;
        return [A * ((A + 1) - s * (A - 1) * c + r) / a0, s * 2 * A * ((A - 1) - s * (A + 1) * c) / a0, A * ((A + 1) - s * (A - 1) * c - r) / a0,
            -s * 2 * ((A - 1) + s * (A + 1) * c) / a0, ((A + 1) + s * (A - 1) * c - r) / a0];
    }

    public static double[] PassaBaixa(double f, double q = 0.707, double taxa = 48000)
    {
        double w = 2 * Math.PI * f / taxa, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), a0 = 1 + al;
        return [(1 - c) / 2 / a0, (1 - c) / a0, (1 - c) / 2 / a0, -2 * c / a0, (1 - al) / a0];
    }

    public static double[] PassaAlta(double f, double q = 0.707, double taxa = 48000)
    {
        double w = 2 * Math.PI * f / taxa, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), a0 = 1 + al;
        return [(1 + c) / 2 / a0, -(1 + c) / a0, (1 + c) / 2 / a0, -2 * c / a0, (1 - al) / a0];
    }

    /// <summary>In place on channel <paramref name="ch"/> of an interleaved buffer (stride = canais).</summary>
    public void Processar(Span<double> x, int ch, int n)
    {
        for (int s = 0; s < k.Length; s++)
        {
            var q = k[s]; int zi = s * canais + ch;
            double x1 = z[zi, 0], x2 = z[zi, 1], y1 = z[zi, 2], y2 = z[zi, 3];
            for (int i = 0; i < n; i++)
            {
                int j = i * canais + ch; double v = x[j];
                double y = q[0] * v + q[1] * x1 + q[2] * x2 - q[3] * y1 - q[4] * y2;
                x2 = x1; x1 = v; y2 = y1; y1 = y; x[j] = y;
            }
            z[zi, 0] = x1; z[zi, 1] = x2; z[zi, 2] = y1; z[zi, 3] = y2;
        }
    }

    /// <summary>23/12 the same cascade (same coefficients, 1 channel each) over many signals: 4 at a time, bit for bit what Processar gives.
    /// A signal of exact zeros whose filter has already rung out is skipped.</summary>
    public static void ProcessarVarios(ReadOnlySpan<Biquads?> bs, double[][] x, int n)
    {
        Span<int> vivos = stackalloc int[bs.Length]; int nv = 0;
        for (int c = 0; c < bs.Length; c++)
        {
            if (bs[c] is not { } b) continue;
            if (Fft.Nulo(x[c].AsSpan(0, n)))
            {
                bool resto = false; foreach (var v in b.z) if (Math.Abs(v) > 1e-30) { resto = true; break; }
                if (!resto) { Array.Clear(b.z); continue; }
            }
            vivos[nv++] = c;
        }
        int j = 0;
        for (; j + 4 <= nv; j += 4)
        {
            Biquads a = bs[vivos[j]]!, b = bs[vivos[j + 1]]!, c = bs[vivos[j + 2]]!, d = bs[vivos[j + 3]]!;
            var xa = x[vivos[j]].AsSpan(0, n); var xb = x[vivos[j + 1]].AsSpan(0, n); var xc = x[vivos[j + 2]].AsSpan(0, n); var xd = x[vivos[j + 3]].AsSpan(0, n);
            for (int s = 0; s < a.k.Length; s++)
            {
                var q = a.k[s]; Vector256<double> q0 = Vector256.Create(q[0]), q1 = Vector256.Create(q[1]), q2 = Vector256.Create(q[2]), q3 = Vector256.Create(q[3]), q4 = Vector256.Create(q[4]);
                Vector256<double> Z(int i) => Vector256.Create(a.z[s, i], b.z[s, i], c.z[s, i], d.z[s, i]);
                Vector256<double> x1 = Z(0), x2 = Z(1), y1 = Z(2), y2 = Z(3);
                for (int i = 0; i < n; i++)
                {
                    var v = Vector256.Create(xa[i], xb[i], xc[i], xd[i]);
                    var y = q0 * v + q1 * x1 + q2 * x2 - q3 * y1 - q4 * y2;
                    x2 = x1; x1 = v; y2 = y1; y1 = y;
                    xa[i] = y[0]; xb[i] = y[1]; xc[i] = y[2]; xd[i] = y[3];
                }
                void G(int i, Vector256<double> v) { a.z[s, i] = v[0]; b.z[s, i] = v[1]; c.z[s, i] = v[2]; d.z[s, i] = v[3]; }
                G(0, x1); G(1, x2); G(2, y1); G(3, y2);
            }
        }
        for (; j < nv; j++) bs[vivos[j]]!.Processar(x[vivos[j]], 0, n);
    }

    /// <summary>Carry the filter memory over from an older cascade of the same shape (no click when the design is rebuilt).</summary>
    public void CopiarEstado(Biquads o) { if (o.z.GetLength(0) == z.GetLength(0)) Array.Copy(o.z, z, z.Length); }

    /// <summary>Offline: whole mono array (fresh state).</summary>
    public static void Filtrar(IEnumerable<double[]> secoes, double[] x)
    {
        var b = new Biquads(secoes, 1); b.Processar(x, 0, x.Length);
    }
}
