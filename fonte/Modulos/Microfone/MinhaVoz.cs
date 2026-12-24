// 04/12 "Só a minha voz": speaker gate. WeSpeaker CAM++ (VoxCeleb; Apache-2.0 toolkit, CC BY 4.0 weights; sherpa-onnx export,
// huggingface csukuangfj/speaker-embedding-models) turns ~1 s of speech into a 512-number voice print (bench: ResNet34 took 2x the
// time for the same separation). "Gravar minha voz" keeps the mean print of ~15 s of the user's speech (dados\mic\minha-voz.bin);
// live, a worker thread compares the speech heard with it. Below Limiar (cosine) = someone else talking: the voice gate is not
// refreshed (Supressor), so it closes after its hold. Speech of the user over another voice still passes (no separation, only a gate).
using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;

namespace FAH.Microfone;

public sealed class MinhaVoz : IDisposable
{
    public const int Taxa = 16000, Dim = 512;
    public volatile bool Ligado;
    public volatile float Limiar = 0.45f;
    public int JanelaMs = 1000, PassoMs = 250, GravarS = 15;
    /// <summary>True = the voice heard now is not the user's (audio thread reads it).</summary>
    public volatile bool Outro;
    public float Cos { get; private set; } = 1;
    public string? Erro { get; private set; }
    public bool Pronto => sessao != null;
    public bool TemPerfil => perfil != null;
    public long Rodadas; public double PiorMs, SomaMs;
    /// <summary>Enrollment progress / end (worker thread): (0..100, null) while recording, (100, null) ok, (-1, reason) failed.</summary>
    public Action<int, string?>? AoGravar;
    public string? Arquivo;                                 // dados\minha-voz.bin

    readonly Vad vad;
    InferenceSession? sessao;
    float[]? perfil;
    Thread? fio;
    volatile bool fim;
    volatile int gravar;                                    // 1 = enrollment requested
    readonly Fbank fb = new();

    public MinhaVoz(Vad v) => vad = v;

    public void Carregar()
    {
        if (sessao != null || Erro != null) return;
        try
        {
            sessao = Modelos.Abrir("wespeaker.onnx");
            if (Arquivo != null && File.Exists(Arquivo)) perfil = Ler(Arquivo);
            fio = new Thread(Laco) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "FAH minha voz" };
            fio.Start();
        }
        catch (Exception e) { Erro = e.Message; }
    }

    public void Gravar() => gravar = 1;

    /// <summary>Voice print of 16 kHz samples (-1..1). Worker thread.</summary>
    public float[] Impressao(float[] x, int n)
    {
        int t = fb.Calcular(x, n);
        var ent = OrtValue.CreateTensorValueFromMemory(OrtMemoryInfo.DefaultInstance, new Memory<float>(fb.Saida, 0, t * Fbank.M), [1, t, Fbank.M]);
        using (ent)
        using (var sai = sessao!.Run(Modelos.Opcoes, ["feats"], [ent], ["embs"]))
        {
            var e = sai[0].GetTensorDataAsSpan<float>().ToArray();
            Normalizar(e); return e;
        }
    }

    static void Normalizar(float[] e) { double s = 0; foreach (var v in e) s += v * v; float k = (float)(1 / Math.Sqrt(s + 1e-12)); for (int i = 0; i < e.Length; i++) e[i] *= k; }
    static float Cosseno(float[] a, float[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i] * b[i]; return (float)s; }

    /// <summary>Speech of one turn needed before deciding, the pause that starts a new turn, the pause after which the decision
    /// goes back to "mine" (ms).</summary>
    public int MinFalaMs = 400, PausaMs = 300, EsquecerMs = 1500;

    /// <summary>Turn-based: 100 ms pieces where the speech ear hears speech go into the turn's buffer; a pause of PausaMs starts a new
    /// turn (fresh buffer, so a new voice is judged alone). With MinFalaMs of speech the newest JanelaMs of the turn's speech is compared
    /// with the saved print: every 100 ms until the buffer is full (fast first decision), then every PassoMs. The decision carries over
    /// short pauses (a talk show keeps being cut); after EsquecerMs of silence it goes back to "mine".</summary>
    void Laco()
    {
        int nj = JanelaMs * Taxa / 1000, passo = PassoMs * Taxa / 1000, pedaco = Taxa / 10, min = MinFalaMs * Taxa / 1000;
        var turno = new float[nj]; var p = new float[pedaco]; var janela = new float[nj];
        int nt = 0, calado = 0; long ult = 0, novos = passo;
        var sw = new Stopwatch();
        while (!fim)
        {
            Thread.Sleep(10);
            if (Interlocked.Exchange(ref gravar, 0) == 1) { Matricular(); ult = vad.Escritos; nt = 0; continue; }
            long w = vad.Escritos;
            if (!Ligado || perfil == null) { Outro = false; nt = 0; ult = w; continue; }
            if (w - ult < pedaco) continue;
            ult = w;
            if (vad.Prob <= 0.5f || !vad.Copiar(p, pedaco, w))
            {
                calado += 100;
                if (calado >= PausaMs) { nt = 0; novos = passo; }
                if (calado >= EsquecerMs) Outro = false;
                continue;
            }
            calado = 0;
            if (nt == nj) Array.Copy(turno, pedaco, turno, 0, nj - pedaco); else nt = Math.Min(nj, nt + pedaco);
            Array.Copy(p, 0, turno, nt - pedaco, pedaco);
            novos += pedaco;
            if (nt < min || (nt == nj && novos < passo)) continue;
            novos = 0;
            Array.Copy(turno, janela, nt);
            sw.Restart();
            float c;
            try { c = Cosseno(Impressao(janela, nt), perfil); }
            catch (Exception e) { Erro ??= e.Message; Outro = false; return; }
            double ms = sw.Elapsed.TotalMilliseconds; Rodadas++; SomaMs += ms; PiorMs = Math.Max(PiorMs, ms);
            Cos = c;
            Outro = c < Limiar;
        }
    }

    /// <summary>Collects GravarS seconds of speech (speech ear above 0.5, 100 ms pieces) within 60 s, then saves the mean print.</summary>
    void Matricular()
    {
        int alvo = GravarS * Taxa, pedaco = Taxa / 10, n = 0;
        var fala = new float[alvo]; var p = new float[pedaco];
        long ini = vad.Escritos, ult = ini; var t0 = Environment.TickCount64;
        AoGravar?.Invoke(0, null);
        while (!fim && n < alvo)
        {
            Thread.Sleep(20);
            if (Environment.TickCount64 - t0 > 60000) { AoGravar?.Invoke(-1, vad.Escritos == ini ? "O microfone não está passando som. Ligue o microfone e a limpeza com IA." : "Não ouvi fala suficiente. Leia o texto em voz normal, perto do microfone."); return; }
            long w = vad.Escritos;
            if (w - ult < pedaco) continue;
            ult = w;
            if (vad.Prob <= 0.5f || !vad.Copiar(p, pedaco, w)) continue;
            int k = Math.Min(pedaco, alvo - n); Array.Copy(p, 0, fala, n, k); n += k;
            AoGravar?.Invoke(n * 100 / alvo, null);
        }
        if (fim) return;
        try
        {
            int nj = JanelaMs * Taxa / 1000; var soma = new float[Dim]; int c = 0; var j = new float[nj];
            for (int i = 0; i + nj <= n; i += nj / 2) { Array.Copy(fala, i, j, 0, nj); var e = Impressao(j, nj); for (int d = 0; d < Dim; d++) soma[d] += e[d]; c++; }
            Normalizar(soma);
            if (Arquivo != null) { Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!); var b = new byte[Dim * 4]; Buffer.BlockCopy(soma, 0, b, 0, b.Length); File.WriteAllBytes(Arquivo, b); }
            perfil = soma;
            AoGravar?.Invoke(100, null);
        }
        catch (Exception e) { AoGravar?.Invoke(-1, "Não deu para salvar a sua voz: " + e.Message); }
    }

    /// <summary>Bench: uses a ready print (no file).</summary>
    public void PorPerfil(float[] e) => perfil = e;

    static float[]? Ler(string arq)
    {
        var b = File.ReadAllBytes(arq);
        if (b.Length != Dim * 4) return null;
        var e = new float[Dim]; Buffer.BlockCopy(b, 0, e, 0, b.Length); return e;
    }

    public void Dispose() { fim = true; fio?.Join(500); sessao?.Dispose(); }
}

/// <summary>Kaldi-compatible 80-bin log-mel filterbank (WeSpeaker front end: 25 ms Povey window, 10 ms hop, pre-emphasis 0.97,
/// DC removed per frame, 512 FFT power, mel 20 Hz..8 kHz, int16 scale, dither 0) + per-utterance mean removal (CMN).</summary>
public sealed class Fbank
{
    public const int M = 80, Q = 400, H = 160, NFFT = 512;
    public float[] Saida = new float[300 * M];
    /// <summary>Subtract each band's mean over the frames (speaker model); off = absolute log energies (cough detector).</summary>
    public bool Media = true;
    readonly float[] jan = new float[Q], re = new float[NFFT], im = new float[NFFT];
    readonly int[] ini = new int[M]; readonly float[][] pesos = new float[M][];
    readonly Fft fft = new(NFFT);

    public Fbank()
    {
        for (int i = 0; i < Q; i++) jan[i] = (float)Math.Pow(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (Q - 1)), 0.85);
        static double Mel(double f) => 1127 * Math.Log(1 + f / 700);
        double lo = Mel(20), hi = Mel(8000), d = (hi - lo) / (M + 1);
        for (int m = 0; m < M; m++)
        {
            double l = lo + m * d, c = l + d, r = c + d; var w = new List<float>(); int s = -1;
            for (int k = 0; k < NFFT / 2; k++)
            {
                double mel = Mel(k * 16000.0 / NFFT);
                float v = mel > l && mel < r ? (float)(mel <= c ? (mel - l) / (c - l) : (r - mel) / (r - c)) : 0;
                if (v > 0) { if (s < 0) s = k; while (w.Count < k - s) w.Add(0); w.Add(v); }
            }
            ini[m] = Math.Max(0, s); pesos[m] = [.. w];
        }
    }

    /// <summary>Frames of x[0..n) into Saida (t x 80); returns t.</summary>
    public int Calcular(float[] x, int n)
    {
        int t = n < Q ? 0 : 1 + (n - Q) / H;
        if (Saida.Length < t * M) Saida = new float[t * M];
        for (int f = 0; f < t; f++)
        {
            int o = f * H; double med = 0;
            for (int i = 0; i < Q; i++) { re[i] = x[o + i] * 32768f; med += re[i]; }
            float mf = (float)(med / Q);
            for (int i = 0; i < Q; i++) re[i] -= mf;
            for (int i = Q - 1; i > 0; i--) re[i] -= 0.97f * re[i - 1];
            re[0] -= 0.97f * re[0];
            for (int i = 0; i < Q; i++) re[i] *= jan[i];
            Array.Clear(re, Q, NFFT - Q); Array.Clear(im);
            fft.Fazer(re, im);
            for (int m = 0; m < M; m++)
            {
                double e = 0; var w = pesos[m]; int s = ini[m];
                for (int k = 0; k < w.Length; k++) e += w[k] * (re[s + k] * re[s + k] + im[s + k] * im[s + k]);
                Saida[f * M + m] = (float)Math.Log(Math.Max(e, 1.1920929e-07));
            }
        }
        if (!Media) return t;
        for (int m = 0; m < M; m++)
        {
            double s = 0; for (int f = 0; f < t; f++) s += Saida[f * M + m];
            float mm = (float)(s / Math.Max(1, t)); for (int f = 0; f < t; f++) Saida[f * M + m] -= mm;
        }
        return t;
    }
}
