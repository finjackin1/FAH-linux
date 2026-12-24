// Noise suppressor = DPDFNet-2 48 kHz HR (Ceva, Apache-2.0; github ceva-ip/DPDFNet, arXiv 2512.16420) streaming ONNX.
// 11/12 replaces DeepFilterNet3 (paper Table I: PESQ 2.76 -> 3.14, SIG 3.03 -> 3.16, OVL 2.72 -> 2.85, PRISM over-attenuation 0.82 -> 0.95).
// STFT/ISTFT outside the model exactly as real_time_demo.py (Stft960); state from the ONNX metadata; no attenuation cap (the
// streaming demo has none). Bench 11/12 (1 thread, this PC): 2.34 ms mean / 4.11 ms p99 per 10 ms frame; dpdfnet8 6.04 / 8.65 / max 10.9
// = over the 10 ms frame, so dpdfnet2. Measured lag 2400 samples (the official offline script drops the same 2*960 + 480).
// The model always runs while on (11/12: the old "nap when quiet" took word ends; the paper fine-tunes the model for always-on use).
// Mono (mic): left channel in, both channels out.
using System.Globalization;
using System.Reflection;
using FAH.Contrato;
using Microsoft.ML.OnnxRuntime;

namespace FAH.Microfone;

public sealed class Supressor : IEfeito, IDisposable
{
    public const int Quadro = 480, Atraso = 2400;
    public string Id => "ruido";
    public Lado Lado => Lado.Mic;
    public int Posicao => 30;
    /// <summary>Output lag now (frames): clean comes Atraso + Quadro - 1 late, plus the cough delay line; 0 when fully off.</summary>
    public int AtrasoQuadros => rodando ? Atraso + Quadro - 1 + extraAntes : 0;

    /// <summary>Wanted state (UI thread); the audio thread fades to it.</summary>
    public volatile bool Ligado;
    public string? Erro { get; private set; }
    /// <summary>Voice gate: open while the speech ear (Silero VAD) hears speech, with the VADIterator rule of silero-vad utils_vad.py:
    /// opens at prob >= threshold 0.5, closes only below neg_threshold = threshold - 0.15, then after min_silence_duration_ms 100
    /// + speech_pad_ms 30. Closed = ChaoDb. Decided on the input, the output is Atraso + Quadro later (start of speech not cut).</summary>
    public volatile bool Portao;
    public const float VozLimiar = 0.5f, VozSolta = VozLimiar - 0.15f;
    public const int SoltarMs = 100 + 30;
    public float ChaoDb = -50f;
    public bool Aberto { get; private set; } = true;
    public readonly Vad Vad = new();

    InferenceSession? sessao;
    RunOptions? opc;
    string[] entNomes = [], saiNomes = [];
    OrtValue[] entA = [], entB = [], saiA = [], saiB = [];
    readonly float[] spec = new float[2 * Stft960.Bins], specE = new float[2 * Stft960.Bins], limpo = new float[Quadro];
    float[] estA = [], estB = [], est0 = [];
    readonly Stft960 stft = new();
    bool par;
    // fifo in (waiting for a full frame) and out ring (clean samples, read one per input sample)
    readonly float[] fin = new float[Quadro], ro = new float[4096];
    int nin, rw, rr, rn;
    // dry voice on the same delay (switch on/off without a time jump)
    readonly float[] seco = new float[1 << 13];
    int sp;
    float mix;                            // 0 = dry, 1 = clean (fades ~20 ms)
    int resta;                            // voice gate: samples left open
    bool falando;                         // VADIterator "triggered"
    float gp = 1;                         // voice gate gain
    /// <summary>Dry share kept in the model output = 10^(-24/20) (atten_lim_db 24: pulse-app PR #593; applied after the model, aligned, as the Denoisa article).</summary>
    const float LimAtenuacao = 0.0631f;
    bool rodando;

    /// <summary>Worker-thread extras on the speech ear's 16 kHz ring: cough/throat/sneeze/sniff cut, laugh/sigh kept.</summary>
    public readonly TosseEspirro Tosse;
    public readonly MinhaVoz Locutor;
    const int AtrasoI16 = (Atraso + Quadro - 1) / Vad.Fator;   // output lag on the 16 kHz timeline
    float gt = 1;                         // cut gain (5 ms fades)
    float gr;                             // dry share during a laugh/sigh (10 ms fades)
    /// <summary>Dry share mixed back while a laugh or sigh is heard (0 = model only).</summary>
    public float RisoSeco = 0.5f;
    /// <summary>Extra output delay while the cut is on (ms, 0..200): gives the detector time to catch a cough's start.</summary>
    public volatile int TosseAtrasoMs;
    readonly float[] linha = new float[1 << 14];
    int lw, extraAntes;

    public Supressor() { Tosse = new TosseEspirro(Vad, () => Aberto || Vad.Prob > 0.2f); Locutor = new MinhaVoz(Vad); }
    public void Preparar(int taxa) { }

    long quadros;
    /// <summary>One line for the log (live check).</summary>
    public string Estado => $"ligado={Ligado} modelo={(sessao != null ? "dpdfnet2" : Erro ?? "nao")} rodando={rodando} mix={mix:0.00} quadros={quadros} vad={(Vad.Pronto ? "sim" : Vad.Erro ?? "nao")}";

    /// <summary>Loads the model. Call off the audio thread.</summary>
    public void Carregar()
    {
        if (sessao != null || Erro != null) return;
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("dpdfnet2_48khz_hr.onnx") ?? throw new FileNotFoundException("dpdfnet2_48khz_hr.onnx");
            var bytes = new byte[s.Length]; s.ReadExactly(bytes);
            Vad.Carregar();
            // real_time_demo.py: intra/inter 1 thread, CPU. allow_spinning 0 keeps any ORT pool asleep (02/12 measured idle spin).
            var so = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL, GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
            so.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
            var se = new InferenceSession(bytes, so);
            // load_initial_state_from_metadata: zeros + erb_norm_init + spec_norm_init
            var md = se.ModelMetadata.CustomMetadataMap;
            int nEst = int.Parse(md["state_size"], CultureInfo.InvariantCulture), nErb = int.Parse(md["erb_norm_state_size"], CultureInfo.InvariantCulture);
            static float[] Lista(string v) => [.. v.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture))];
            est0 = new float[nEst];
            Lista(md["erb_norm_init"]).CopyTo(est0, 0);
            Lista(md["spec_norm_init"]).CopyTo(est0, nErb);
            estA = (float[])est0.Clone(); estB = new float[nEst];
            entNomes = [.. se.InputNames]; saiNomes = [.. se.OutputNames];
            OrtValue V(float[] a, params long[] sh) => OrtValue.CreateTensorValueFromMemory(a, sh);
            var vs = V(spec, 1, 1, Stft960.Bins, 2); var ve = V(specE, 1, 1, Stft960.Bins, 2);
            // A reads estA -> writes estB, B the other way
            entA = [vs, V(estA, nEst)]; entB = [vs, V(estB, nEst)];
            saiA = [ve, V(estB, nEst)]; saiB = [ve, V(estA, nEst)];
            opc = new RunOptions();
            sessao = se;
        }
        catch (Exception e) { Erro = e.Message; }
    }

    public void Processar(Span<float> lr, int q)
    {
        bool quer = Ligado && sessao != null;
        if (!quer && !rodando) return;                       // fully off: zero latency, no CPU
        if (quer && !rodando) Reiniciar();
        float alvo = quer ? 1 : 0, passo = 1f / 960, chao = MathF.Pow(10, ChaoDb / 20), abre = 1f / 144, fecha = (1 - chao) / 4800;
        bool porta = Portao && quer, ouve = porta && Vad.Pronto;
        bool tos = quer && Tosse.Ligado && Tosse.Pronto, ouvido16 = ouve || (quer && Vad.Pronto && (Tosse.Ligado || Locutor.Ligado));
        float gCorte = 0.01f, pT = 1f / 240;
        int extra = tos ? Math.Clamp(TosseAtrasoMs, 0, 200) * 48 : 0, atraso16 = AtrasoI16 + extra / Vad.Fator;
        if (extra != extraAntes) { Array.Clear(linha); extraAntes = extra; }   // delay switched: start from silence, never stale sound
        var (cDe, cAte) = tos ? Tosse.Faixa : (long.MaxValue, long.MinValue);  // read once per block (the worker moves it every 20 ms)
        var (rDe, rAte) = tos ? Tosse.FaixaRiso : (long.MaxValue, long.MinValue);
        float sr = RisoSeco, pR = 1f / 480;
        int hold = (Atraso + Quadro) + SoltarMs * 48;
        for (int i = 0; i < q; i++)
        {
            float x = lr[2 * i];
            fin[nin++] = x;
            seco[sp] = x;
            if (nin == Quadro) { Rodar(); nin = 0; }
            if (ouvido16 && Vad.Empurrar(x) && ouve)
            {
                float p = Vad.Prob;
                if (p >= VozLimiar) falando = true; else if (p < VozSolta) falando = false;
                if (falando && !Locutor.Outro) resta = hold;     // speaker gate: someone else's speech does not refresh it
            }
            long i16 = Vad.Escritos - atraso16;
            bool riso = i16 >= rDe && i16 < rAte;
            float gta = !riso && i16 >= cDe && i16 < cAte ? gCorte : 1;
            gr += Math.Clamp((riso ? sr : 0) - gr, -pR, pR);              // laugh/sigh: part of the dry sound back (the model thins them)
            gt = gta < gt ? Math.Max(gta, gt - pT) : Math.Min(gta, gt + pT);
            // clean comes out Quadro-1 + Atraso samples late; dry read on the same delay
            float y = 0;
            if (rn > 0) { y = ro[rr]; rr = (rr + 1) & (ro.Length - 1); rn--; }
            float d = seco[(sp - (Atraso + Quadro - 1) + seco.Length) & (seco.Length - 1)];
            sp = (sp + 1) & (seco.Length - 1);
            mix += Math.Clamp(alvo - mix, -passo, passo);
            if (resta > 0) resta--;
            float ga = !ouve || resta > 0 || riso ? 1 : chao;            // no speech ear on this PC: gate stays open
            gp = ga > gp ? Math.Min(ga, gp + abre) : Math.Max(ga, gp - fecha);
            y += (d - y) * LimAtenuacao;                                 // attenuation cap 24 dB (sample-aligned dry blend): the model cannot carve the voice (robotic) when little noise is left
            float v = (d + (y - d) * mix * (1 - gr)) * gp;
            if (extra > 0) { linha[lw] = v; v = linha[(lw - extra) & (linha.Length - 1)]; lw = (lw + 1) & (linha.Length - 1); }
            lr[2 * i] = lr[2 * i + 1] = v * gt;
        }
        Aberto = gp > 0.5f;
        if (!quer && mix <= 0) rodando = false;
    }

    void Reiniciar()
    {
        Array.Copy(est0, estA, est0.Length); Array.Clear(estB); par = false; stft.Zerar();
        nin = 0; rw = rr = rn = 0; rodando = true; mix = 0; resta = 0; falando = false; gp = 1;
        Vad.Zerar(); gt = 1; gr = 0;
    }

    void Rodar()
    {
        quadros++;
        stft.Analisar(fin, spec);
        try
        {
            sessao!.Run(opc, entNomes, par ? entB : entA, saiNomes, par ? saiB : saiA);
            par = !par;
            stft.Sintetizar(specE, limpo);
        }
        catch { for (int k = 0; k < Quadro; k++) limpo[k] = seco[(sp + k - (Atraso + Quadro - 1) + seco.Length) & (seco.Length - 1)]; }   // model error: dry voice, same timeline
        for (int k = 0; k < Quadro && rn < ro.Length; k++) { ro[rw] = limpo[k]; rw = (rw + 1) & (ro.Length - 1); rn++; }
    }

    public void Dispose() { Tosse.Dispose(); Locutor.Dispose(); sessao?.Dispose(); opc?.Dispose(); Vad.Dispose(); }
}
