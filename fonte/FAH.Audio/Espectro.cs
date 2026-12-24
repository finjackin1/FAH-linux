// Spectrum tap around the equalizer (Início bars, 02/12): mono copy of the sound entering and leaving it. Mic Início tab (06/12): per-stage taps (Etapas, below).
// Som side, Auto: drawn at the same size whatever the player volume (user 03/12: player at 1 %, bars hardly showed): display-only
// automatic gain that brings the music's level to Alvo (about a full-volume song with Windows at 40 %); same shift on both bar sets.
// Audio thread only copies; the FFT runs on the caller of Ler (UI timer). A torn read only affects one drawn frame.
using NAudio.Dsp;

namespace FAH.Audio;

public sealed class Espectro
{
    public const int Bandas = 64;
    const int M = 12, N = 1 << M, Tam = N * 4;                 // 4096-point FFT (85 ms at 48 kHz)
    const double F1 = 22.2, F2 = 18000;                        // 64 log bands = 20 Hz..20 kHz axis minus one band at each end
    const double Inclinacao = 1.5;                             // dB/oct around 1 kHz on band sums = the usual 4.5 dB/oct analyzer tilt
    const double SenoCheio = 0.09375;                          // power of a full-scale sine (Hann window, FFT scaled by 1/N) -> 0 dB
    const int VelhoMs = 150;                                   // no block for this long = nothing is playing

    readonly float[] antes = new float[Tam], depois = new float[Tam];
    volatile int fim;
    long carimbo = long.MinValue / 2;
    double preDb;
    /// <summary>Automatic display gain on (Som side). Never touches the sound.</summary>
    public bool Auto;
    const double Alvo = -26, Silencio = -75;                // level the music is shown at / under this = silence: bars blank, the gain holds (18/12: hiss near -85 was boosted +60 dB into full bars)
    double nivel = double.NaN;                               // followed music level (dB): rises in ~0.3 s, falls in ~4 s

    readonly Complex[] z = new Complex[N];
    readonly double[] pa = new double[N / 2], pd = new double[N / 2];
    static readonly float[] janela = [.. Enumerable.Range(0, N).Select(i => (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)))];
    static readonly (double lo, double hi, double incl)[] faixas = [.. Enumerable.Range(0, Bandas).Select(Faixa)];

    /// <summary>Band limits in FFT bins (never narrower than 1 bin: low bands) and its tilt.</summary>
    static (double, double, double) Faixa(int i)
    {
        double a = F1 * Math.Pow(F2 / F1, i / (double)Bandas), b = F1 * Math.Pow(F2 / F1, (i + 1) / (double)Bandas), c = Math.Sqrt(a * b);
        double bin = Fluxo.Taxa / (double)N, meio = Math.Max(1, (b - a) / bin) / 2;
        return (c / bin - meio, c / bin + meio, Inclinacao * Math.Log2(c / 1000));
    }

    public void Antes(ReadOnlySpan<float> lr, int quadros) => Copiar(antes, lr, quadros);

    /// <param name="pre">Preamp the equalizer applied (dB): a negative one is only headroom and is given back to the "after" bars.</param>
    public void Depois(ReadOnlySpan<float> lr, int quadros, double pre)
    {
        Copiar(depois, lr, quadros);
        preDb = pre;
        fim = (fim + quadros) & (Tam - 1);
        Volatile.Write(ref carimbo, Environment.TickCount64);
    }

    void Copiar(float[] para, ReadOnlySpan<float> lr, int quadros)
    {
        int w = fim;
        for (int i = 0; i < quadros; i++) para[(w + i) & (Tam - 1)] = 0.5f * (lr[2 * i] + lr[2 * i + 1]);
    }

    /// <summary>dB per band (0 = full-scale sine) before and after the equalizer; false = no sound passing.</summary>
    public bool Ler(int[] a, int[] d)
    {
        if (Environment.TickCount64 - Volatile.Read(ref carimbo) > VelhoMs) return false;
        int ini = fim - N;
        Par(antes, ini, depois, ini);
        double volta = -Math.Min(0, preDb), g = Auto ? Ganho() : 0;
        if (double.IsNaN(g)) { Array.Fill(a, -120); Array.Fill(d, -120); return true; }   // inaudible level: nothing to draw
        for (int b = 0; b < Bandas; b++)
        {
            double incl = faixas[b].incl;
            a[b] = Db(Banda(pa, b), incl + g); d[b] = Db(Banda(pd, b), incl + volta + g);
        }
        return true;
    }

    /// <summary>Power spectra of two signals (rings x from ix, y from iy, N samples) in one complex FFT -> pa, pd.</summary>
    void Par(float[] x, int ix, float[] y, int iy)
    {
        for (int i = 0; i < N; i++) { z[i].X = x[(ix + i) & (Tam - 1)] * janela[i]; z[i].Y = y[(iy + i) & (Tam - 1)] * janela[i]; }
        FastFourierTransform.FFT(true, M, z);
        for (int k = 1; k < N / 2; k++)
        {
            Complex p = z[k], q = z[N - k];
            double ar = p.X + q.X, ai = p.Y - q.Y, dr = p.Y + q.Y, di = p.X - q.X;
            pa[k] = (ar * ar + ai * ai) / 4; pd[k] = (dr * dr + di * di) / 4;
        }
    }

    /// <summary>Power of band b (bins weighted by overlap).</summary>
    static double Banda(double[] p, int b)
    {
        var (lo, hi, _) = faixas[b];
        double s = 0;
        for (int k = Math.Max(1, (int)Math.Round(lo)); k <= Math.Min(N / 2 - 1, (int)Math.Round(hi)); k++)
            s += Math.Max(0, Math.Min(hi, k + 0.5) - Math.Max(lo, k - 0.5)) * p[k];
        return s;
    }

    // ---- Mic side, Início bars (06/12, user: "mostrando onde o NC ... tá atuando com cores diferentes"): Etapas = true.
    // Each run of effects of the "ruido" stage (IEfeitoEtapa, next to each other in the chain) is copied before and after;
    // the "before" copy is read the run's own delay earlier (suppressor ~140 ms with the cough delay), so both FFTs see the same sound.
    // Per band: level leaving the chain and dB the noise stage took away (sum over its runs). 11/12: the "reforco" stage is gone.
    /// <summary>Per-stage taps instead of the equalizer tap (Cadeia reads it).</summary>
    public bool Etapas;
    const int Vagas = 4;
    readonly float[][] vAntes = [.. Enumerable.Range(0, Vagas).Select(_ => new float[Tam])], vDepois = [.. Enumerable.Range(0, Vagas).Select(_ => new float[Tam])];
    readonly string?[] vNome = new string?[Vagas];
    readonly int[] vAtraso = new int[Vagas];
    readonly float[] saida = new float[Tam];
    readonly double[] somaN = new double[Bandas];
    int vUsadas;

    /// <summary>Audio thread: a run of stage <paramref name="nome"/> starts on this block; its slot (-1 = no room).</summary>
    public int EtapaInicio(string nome, ReadOnlySpan<float> lr, int quadros)
    {
        if (vUsadas >= Vagas) return -1;
        int v = vUsadas++;
        vNome[v] = nome; Copiar(vAntes[v], lr, quadros);
        return v;
    }

    /// <summary>Audio thread: the run in slot v ended; <paramref name="atraso"/> = frames its output lags its input.</summary>
    public void EtapaFim(int v, ReadOnlySpan<float> lr, int quadros, int atraso)
    {
        if (v < 0) return;
        vAtraso[v] = atraso; Copiar(vDepois[v], lr, quadros);
    }

    /// <summary>Audio thread: end of the chain for this block (what leaves); closes the block.</summary>
    public void Saida(ReadOnlySpan<float> lr, int quadros)
    {
        Copiar(saida, lr, quadros);
        for (int v = vUsadas; v < Vagas; v++) vNome[v] = null;
        vUsadas = 0;
        fim = (fim + quadros) & (Tam - 1);
        Volatile.Write(ref carimbo, Environment.TickCount64);
    }

    /// <summary>f = dB per band leaving the chain; n = dB the noise stage took (>= 0). False = no voice path.</summary>
    public bool LerEtapas(int[] f, int[] n)
    {
        if (Environment.TickCount64 - Volatile.Read(ref carimbo) > VelhoMs) return false;
        int ini = fim - N;
        Par(saida, ini, saida, ini);
        for (int b = 0; b < Bandas; b++) f[b] = Db(Banda(pa, b), faixas[b].incl);
        Array.Clear(somaN);
        for (int v = 0; v < Vagas; v++)
        {
            var soma = vNome[v] == "ruido" ? somaN : null;
            if (soma == null) continue;
            int at = Math.Clamp(vAtraso[v], 0, Tam - N - 2 * Fluxo.Bloco);
            Par(vAntes[v], ini - at, vDepois[v], ini);
            for (int b = 0; b < Bandas; b++)
            {
                double de = 10 * Math.Log10(Banda(pa, b) / SenoCheio + 1e-20), para = 10 * Math.Log10(Banda(pd, b) / SenoCheio + 1e-20);
                if (Math.Max(de, para) > -100) soma[b] += para - de;   // both near digital silence: nothing to show
            }
        }
        for (int b = 0; b < Bandas; b++) n[b] = (int)Math.Round(Math.Clamp(-somaN[b], 0, 80));
        return true;
    }

    /// <summary>Display gain from the whole "before" power: follows the music level (fast up, slow down), held through silence.</summary>
    double Ganho()
    {
        double s = 0; for (int k = 1; k < N / 2; k++) s += pa[k];
        double l = 10 * Math.Log10(s / SenoCheio + 1e-20);
        if (l <= Silencio) return double.NaN;
        nivel = double.IsNaN(nivel) ? l : nivel + (l - nivel) * (l > nivel ? 0.1 : 0.0075);   // per read (30 ms)
        return double.IsNaN(nivel) ? 0 : Math.Clamp(Alvo - nivel, -20, 60);
    }

    static int Db(double potencia, double soma) => (int)Math.Round(Math.Max(-120, 10 * Math.Log10(potencia / SenoCheio + 1e-20) + soma));
}
