// 05/12 cough cut + laughs kept (inside "Cancelar ruído", always on): FAH's own small CNN (tosse.onnx, two models in one graph, ~73k parameters each) with two
// outputs over speech or silence: "a cough / sneeze / throat clearing / sniff is in the newest 100 ms" and "a laugh is in the newest 100 ms".
// Training data: COUGHVID (CC BY 4.0), VocalSound (CC BY-SA 4.0; laughter = laugh output), LibriSpeech (CC BY 4.0), FSD50K CC0/CC-BY clips.
// tosse.onnx (11/12) = model c7, with its cough output forced on when model c8 (also trained on sniffs) says cough > 0.98 and laugh < 0.05.
// Thresholds tuned on speakers never trained on (scikit-learn.org/stable/modules/classification_threshold.html), c7 -> this: sniffs cut
// 38 -> 228 of 296 VocalSound, sneezes 243 -> 249, sighs 46 -> 57; coughs, throat clearing, laughs and false cuts on speech (0.08/min) unchanged.
// Input: 80-band Kaldi log fbank (Fbank, no mean removal) of the last 0.5 s of the 16 kHz ring of the speech ear (Vad). Own worker thread.
// Every Passo samples while anything is heard; Confirma hops in a row with cough > Limiar and laugh < VetoRiso = a cough: the output dips to
// -40 dB with a 5 ms fade from where it can have started until the score falls or the burst fades. Laugh > LimRiso = the voice gate opens
// for it (Silero gives a laugh ~0) and a pending cough cut is pulled back. (YAMNet before 05/12: ~26/80 coughs over speech cut.)
using System.Diagnostics;
using System.Reflection;
using Microsoft.ML.OnnxRuntime;

namespace FAH.Microfone;

public sealed class TosseEspirro : IDisposable
{
    public const int Taxa = 16000;
    /// <summary>Wanted state (UI). The model loads in the background the first time.</summary>
    public volatile bool Ligado;
    // bench 06/12 (model c7, +100 ms delay, 80 ESC-50 coughs/sneezes over speech 2.5 s apart, never in training): 36/80 lowered >= 20 dB
    // (c5 without the laugh veto: 52/80); 60 held-out VocalSound laughs: median loss 2.0 dB alone / 2.9 dB over speech (50 / 14.5 before).
    public volatile float Limiar = 0.8f;
    public int Confirma = 2, SoltarMs = 150, MaxMs = 1500, Passo = 320, SerieMs = 2000;
    public float SerieFator = 0.6f;
    long ultCorte = long.MinValue / 2, inicioRajada;
    public string? Erro { get; private set; }
    public bool Pronto => sessao != null;
    /// <summary>Last score (bench / log), cuts made, model runs, worst run ms.</summary>
    public float Prob { get; private set; }
    public long Cortes, Rodadas;
    public double PiorMs, SomaMs;

    readonly Vad vad;
    readonly Func<bool> vozAberta;
    InferenceSession? sessao;
    const int L = 48, NS = Fbank.Q + (L - 1) * Fbank.H, Ult = 10;   // 0.5 s window, label = newest 10 frames
    readonly float[] tmp = new float[NS], ent = new float[L * Fbank.M];
    readonly Fbank fb = new() { Media = false };
    // cut range on the 16 kHz input timeline [de, ate); written by the worker, read by the audio thread (64-bit reads are atomic on x64)
    long cortaDe = long.MaxValue, cortaAte = long.MinValue;
    Thread? fio;
    volatile bool fim;

    public TosseEspirro(Vad v, Func<bool> aberta) { vad = v; vozAberta = aberta; }

    /// <summary>Loads the model and starts the worker (off the audio thread).</summary>
    public void Carregar()
    {
        if (sessao != null || Erro != null) return;
        try
        {
            sessao = Modelos.Abrir("tosse.onnx");
            fio = new Thread(Laco) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "FAH tosse" };
            fio.Start();
        }
        catch (Exception e) { Erro = e.Message; }
    }

    /// <summary>Audio thread: is the output sample whose input index (16 kHz timeline) is i16 inside a cut?</summary>
    public bool Cortar(long i16) => i16 >= Volatile.Read(ref cortaDe) && i16 < Volatile.Read(ref cortaAte);
    /// <summary>Audio thread, once per block: the current cut range [De, Ate) on the 16 kHz input timeline.</summary>
    public (long De, long Ate) Faixa => (Volatile.Read(ref cortaDe), Volatile.Read(ref cortaAte));

    /// <summary>Score of one 0.5 s window (NS samples, 16 kHz). Worker thread / bench.</summary>
    public float Nota(float[] x) => Notas(x).Tosse;

    /// <summary>Both scores of one 0.5 s window: cough and laugh (0 if the model has one output). Worker thread / bench.</summary>
    public (float Tosse, float Riso) Notas(float[] x)
    {
        int t = fb.Calcular(x, NS);
        Array.Copy(fb.Saida, ent, t * Fbank.M);
        using var e = OrtValue.CreateTensorValueFromMemory(ent, [1, L, Fbank.M]);
        using var s = sessao!.Run(Modelos.Opcoes, ["fbank"], [e], ["logit"]);
        var z = s[0].GetTensorDataAsSpan<float>();
        static float Sig(float v) => 1f / (1f + MathF.Exp(-v));
        return (Sig(z[0]), z.Length > 1 ? Sig(z[1]) : 0f);
    }

    // ---- laughs (05/12, user: "não pode cortar risadas"; Silero gives ~0 to a laugh, so the voice gate shut every laugh, 40/40 in the bench).
    // The model's 2nd output marks laughs: the gate opens for them and they never count as a cough.
    // LimRiso opens the gate (0.8: knocks / claps / steps alone open it in 0-12 of 40 ESC-50 clips); a cough hop only counts while the laugh
    // score is under VetoRiso (06/12 rule search, model c7: laughs cut as cough 37 -> 23 of 120 VocalSound, coughs cut 73 -> 64 of 80)
    public volatile float LimRiso = 0.8f, VetoRiso = 0.1f;
    long risoDe = long.MaxValue, risoAte = long.MinValue;
    /// <summary>Audio thread, once per block: the current laugh range [De, Ate) on the 16 kHz input timeline (gate open, no cough cut).</summary>
    public (long De, long Ate) FaixaRiso => (Volatile.Read(ref risoDe), Volatile.Read(ref risoAte));
    /// <summary>Last laugh score (bench / log) and laughs seen.</summary>
    public float ProbRiso { get; private set; }
    public long Risos;
    /// <summary>Noise floor of the 16 kHz input (dB, per hop, slow rise / fast fall): below floor + 6 dB nothing is scored.</summary>
    public float PisoDb { get; private set; } = -60;

    void Laco()
    {
        long ult = 0; int seguidos = 0; float picoDb = -200; bool cortando = false;
        var sw = new Stopwatch();
        while (!fim)
        {
            if (Ligado) vad.Novo.WaitOne(100); else Thread.Sleep(100);      // woken as soon as a hop (20 ms) is in; hops missed are caught up below
            long agora = vad.Escritos;
            if (!Ligado) { seguidos = 0; cortando = false; ult = agora / Passo * Passo; continue; }
            if (agora - ult > Taxa / 2) ult = (agora / Passo - 1) * Passo;   // on the hop grid of Vad.Novo; fell far behind (machine busy): skip to now
            while (agora - ult >= Passo && !fim)
            {
                ult += Passo; Passo1(ult, ref seguidos, ref picoDb, ref cortando, sw);
            }
        }
    }

    /// <summary>One hop: scores the window ending at input sample w (16 kHz) and moves the cut range.</summary>
    void Passo1(long w, ref int seguidos, ref float picoDb, ref bool cortando, Stopwatch sw)
    {
        {
            if (!vad.Copiar(tmp, NS, w)) return;
            // energy of the newest hop (dB): ends a cut when the burst is over; tracks the noise floor (falls fast, rises 1 dB/s)
            double e2 = 0; for (int i = NS - Passo; i < NS; i++) e2 += tmp[i] * tmp[i];
            float hopDb = (float)(10 * Math.Log10(e2 / Passo + 1e-12));
            PisoDb = hopDb < PisoDb ? PisoDb + (hopDb - PisoDb) * 0.3f : PisoDb + Passo / (float)Taxa;
            // scored while the gate is open (speech), a cut is running, a laugh is going on, or anything louder than the floor is heard
            // (a laugh after silence: Silero stays at 0, only its energy says something is there)
            bool ab = vozAberta();
            if (!ab && !cortando && w >= Volatile.Read(ref risoAte) && hopDb < PisoDb + 6) { seguidos = 0; Prob = ProbRiso = 0; return; }
            sw.Restart();
            float p, pr;
            try { (p, pr) = Notas(tmp); }
            catch (Exception e) { Erro ??= e.Message; fim = true; return; }   // broken model: the worker stops
            double ms = sw.Elapsed.TotalMilliseconds; Rodadas++; SomaMs += ms; PiorMs = Math.Max(PiorMs, ms);
            Prob = p; ProbRiso = pr;
            long rotulo = w - (Ult * Fbank.H + Fbank.Q) - 800;               // where the labelled span (newest Ult frames) starts, - 50 ms
            if (pr > LimRiso)
            {   // a laugh: open from where it can have started; a cough cut still pending is pulled back to there
                if (Volatile.Read(ref risoAte) < rotulo) { Volatile.Write(ref risoDe, rotulo); Risos++; }
                Volatile.Write(ref risoAte, w + 4000);                        // + 250 ms, then the gate's own fade
                if (cortando || Volatile.Read(ref cortaAte) > rotulo)
                {
                    cortando = false; seguidos = 0;
                    Volatile.Write(ref cortaAte, Math.Max(Volatile.Read(ref cortaDe), Math.Min(Volatile.Read(ref cortaAte), rotulo)));
                }
                return;
            }
            // coughs come in series: for SerieMs after a cut, a lower bar (SerieFator x Limiar)
            float lim = w - ultCorte < SerieMs * Taxa / 1000 ? Limiar * SerieFator : Limiar;
            if (p > lim && pr < VetoRiso)
            {
                if (++seguidos >= Confirma)
                {
                    // from where the cough can have started: the labelled span (newest Ult frames) of the first hop above, + 50 ms.
                    // A cut still pending (not played yet, extra delay) is extended, never moved: its start stays.
                    if (!cortando)
                    {
                        cortando = true; Cortes++; picoDb = hopDb;
                        long de = w - (Ult * Fbank.H + Fbank.Q) - (long)(Confirma - 1) * Passo - 800;
                        if (Volatile.Read(ref cortaAte) < de) Volatile.Write(ref cortaDe, de);
                        inicioRajada = de;
                    }
                    ultCorte = w;
                    picoDb = Math.Max(picoDb, hopDb);
                    bool acabou = hopDb < picoDb - 15;                 // the burst has faded: let the voice back
                    long fimCorte = acabou ? w : w + SoltarMs * Taxa / 1000;
                    fimCorte = Math.Min(fimCorte, inicioRajada + MaxMs * Taxa / 1000);   // one burst never mutes more than MaxMs
                    Volatile.Write(ref cortaAte, Math.Max(Volatile.Read(ref cortaAte), fimCorte));
                    if (acabou) cortando = false;
                }
            }
            else { seguidos = 0; if (cortando) { cortando = false; Volatile.Write(ref cortaAte, Math.Max(Volatile.Read(ref cortaAte), w)); } }
        }
    }

    public void Dispose() { fim = true; fio?.Join(500); sessao?.Dispose(); }
}

/// <summary>Embedded ONNX models on one thread, no spinning (same options as the suppressor).</summary>
static class Modelos
{
    /// <summary>Shared run options (read-only use; ORT needs a non-null instance).</summary>
    public static readonly RunOptions Opcoes = new();
    public static InferenceSession Abrir(string recurso)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso) ?? throw new FileNotFoundException(recurso);
        var bytes = new byte[s.Length]; s.ReadExactly(bytes);
        var so = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1, ExecutionMode = ExecutionMode.ORT_SEQUENTIAL };
        so.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        return new InferenceSession(bytes, so);
    }
}
