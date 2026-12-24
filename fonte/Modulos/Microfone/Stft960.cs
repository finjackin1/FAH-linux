// Streaming STFT/ISTFT of DPDFNet's real_time_demo.py (github ceva-ip/DPDFNet, Apache-2.0): vorbis window 960, hop 480;
// analysis = rfft(last 960 samples x window), no scaling; synthesis = irfft(n=960) x window, overlap-add, first 480 out.
// 960-point FFT = Cooley-Tukey 15 x 64 (radix-2 inner FFT, direct 15-point DFTs). No allocation per call.
namespace FAH.Microfone;

public sealed class Stft960
{
    public const int N = 960, Hop = 480, Bins = 481;
    const int N1 = 15, N2 = 64;
    public readonly float[] Janela = new float[N];
    readonly float[] buf = new float[N], ola = new float[N];
    readonly Fft f64 = new(N2);
    readonly float[] tr = new float[N], ti = new float[N];      // twiddles W_960^k
    readonly float[] c15 = new float[N1], s15 = new float[N1];
    readonly float[] re = new float[N], im = new float[N], ar = new float[N2], ai = new float[N2];

    public Stft960()
    {
        for (int i = 0; i < N; i++)
        {
            double s = Math.Sin(0.5 * Math.PI * (i + 0.5) / (N / 2.0));
            Janela[i] = (float)Math.Sin(0.5 * Math.PI * s * s);
            tr[i] = (float)Math.Cos(2 * Math.PI * i / N); ti[i] = (float)Math.Sin(2 * Math.PI * i / N);
        }
        for (int i = 0; i < N1; i++) { c15[i] = (float)Math.Cos(2 * Math.PI * i / N1); s15[i] = (float)Math.Sin(2 * Math.PI * i / N1); }
    }

    public void Zerar() { Array.Clear(buf); Array.Clear(ola); }

    /// <summary>Complex FFT of re/im (length 960) in place; inverso = e^{+j} without scaling.</summary>
    void Fazer(bool inverso)
    {
        float sg = inverso ? 1 : -1;
        // n = 15*n2 + n1, k = k1 + 64*k2: 15 FFTs of 64, twiddle W^{n1 k1}, 64 DFTs of 15
        for (int n1 = 0; n1 < N1; n1++)
        {
            for (int n2 = 0; n2 < N2; n2++) { ar[n2] = re[N1 * n2 + n1]; ai[n2] = im[N1 * n2 + n1]; }
            if (inverso) for (int k = 0; k < N2; k++) ai[k] = -ai[k];   // inverse via conj(FFT(conj x))
            f64.Fazer(ar, ai);
            if (inverso) for (int k = 0; k < N2; k++) ai[k] = -ai[k];
            for (int k1 = 0; k1 < N2; k1++)
            {
                int t = n1 * k1 % N; float wr = tr[t], wi = sg * ti[t];
                float a = ar[k1], b = ai[k1];
                tmpR[n1 * N2 + k1] = a * wr - b * wi; tmpI[n1 * N2 + k1] = a * wi + b * wr;
            }
        }
        for (int k1 = 0; k1 < N2; k1++)
            for (int k2 = 0; k2 < N1; k2++)
            {
                float sr = 0, si = 0;
                for (int n1 = 0; n1 < N1; n1++)
                {
                    int t = n1 * k2 % N1; float wr = c15[t], wi = sg * s15[t];
                    float a = tmpR[n1 * N2 + k1], b = tmpI[n1 * N2 + k1];
                    sr += a * wr - b * wi; si += a * wi + b * wr;
                }
                re[k1 + N2 * k2] = sr; im[k1 + N2 * k2] = si;
            }
    }
    readonly float[] tmpR = new float[N], tmpI = new float[N];

    /// <summary>480 new samples in; spec [481*2] (re, im interleaved) out.</summary>
    public void Analisar(ReadOnlySpan<float> x, float[] spec)
    {
        Array.Copy(buf, Hop, buf, 0, N - Hop);
        x[..Hop].CopyTo(buf.AsSpan(N - Hop));
        for (int i = 0; i < N; i++) { re[i] = buf[i] * Janela[i]; im[i] = 0; }
        Fazer(false);
        for (int k = 0; k < Bins; k++) { spec[2 * k] = re[k]; spec[2 * k + 1] = im[k]; }
    }

    /// <summary>spec [481*2] in; 480 samples out (overlap-added).</summary>
    public void Sintetizar(float[] spec, Span<float> y)
    {
        for (int k = 0; k < Bins; k++) { re[k] = spec[2 * k]; im[k] = spec[2 * k + 1]; }
        im[0] = 0; im[N / 2] = 0;                              // numpy irfft ignores the imaginary part of DC and Nyquist
        for (int k = 1; k < N / 2; k++) { re[N - k] = re[k]; im[N - k] = -im[k]; }
        Fazer(true);
        Array.Copy(ola, Hop, ola, 0, N - Hop); Array.Clear(ola, N - Hop, Hop);
        const float esc = 1f / N;
        for (int i = 0; i < N; i++) ola[i] += re[i] * esc * Janela[i];
        ola.AsSpan(0, Hop).CopyTo(y);
    }
}
