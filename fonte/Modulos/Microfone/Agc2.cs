// 11/12 voice leveler + limiter = port of WebRTC AGC2 (BSD-3-Clause, Copyright (c) The WebRTC project authors; modules/audio_processing/agc2:
// adaptive_digital_gain_applier.cc, adaptive_mode_level_estimator.cc, saturation_protector.cc, noise_level_estimator.cc (NoiseFloor),
// limiter.cc, fixed_digital_level_estimator.cc, interpolated_gain_curve.h, agc2_common.h; defaults from audio_processing.h GainController2).
// Every constant below is the WebRTC one. Works on 10 ms frames (480 samples at 48 kHz) in float-S16 units, as WebRTC does.
// Speech probability = Silero VAD (the suppressor's speech ear), in place of AGC2's own RNN VAD.
using FAH.Contrato;

namespace FAH.Microfone;

static class Agc2
{
    public const int Quadro = 480, Sub = 20, AmostrasSub = Quadro / Sub;   // kFrameDurationMs 10, kSubFramesInFrame 20
    public const float MaxS16 = 32767f, MinS16 = -32768f, MaxAbsS16 = 32768f;
    public const float MinLevelDbfs = -90.31f;
    public const float HeadroomDbfs = 1f, MaxGainDb = 30f, InitialGainDb = 8f, LimiterThresholdForAgcGainDbfs = -HeadroomDbfs;
    public const float VadConfidenceThreshold = 0.95f, TimeToConfidenceMs = 400f, LeakFactor = 1f - 1f / TimeToConfidenceMs;
    public const int AdjacentSpeechFrames = 12;
    public const float SatInitialHeadroomDb = 20f, SatExtraHeadroomDb = 5f;
    public const int SatBufferSize = 4;
    public const float InitialSpeechLevelDbfs = -SatExtraHeadroomDb - SatInitialHeadroomDb - InitialGainDb - HeadroomDbfs;   // -34
    public const float MaxGainChangeDbPerSecond = 3f, MaxOutputNoiseLevelDbfs = -50f;      // audio_processing.h defaults
    /// <summary>webrtc FloatS16ToDbfs.</summary>
    public static float S16ParaDbfs(float v) { const float k = -90.30899869919436f; return v <= 1 ? k : 20 * MathF.Log10(v) + k; }
    public static float DbParaRazao(float db) => MathF.Pow(10, db / 20);
}

/// <summary>Adaptive digital gain of AGC2: speech level (weighted by speech probability) + saturation headroom -> gain towards
/// -1 dBFS peaks, at most 30 dB, 3 dB/s, raised only after 12 confident speech frames, capped so the noise floor stays under -50 dBFS.
/// Runs after the cleaning, so the floor it measures is what is left after the model.</summary>
public sealed class Nivelador() : Ferramenta("nivel", 70)
{
    public volatile bool Ligado;
    /// <summary>Speech probability now (Silero), &lt; 0 = none (then the gain only goes down / holds).</summary>
    public Func<float>? Prob;
    /// <summary>The AGC2 limiter after it (its last envelope feeds LimitGainByLowConfidence).</summary>
    public LimitadorMic? Limitador;
    public float GanhoDb => rodando ? ultGanhoDb : 0;
    /// <summary>Last frame was confident speech (prob >= 0.95).</summary>
    public bool Fala { get; private set; }
    public override int AtrasoQuadros => rodando ? Agc2.Quadro - 1 : 0;

    readonly float[] fin = new float[Agc2.Quadro], ro = new float[2048];
    int nin, rw, rr, rn;
    bool rodando;

    // adaptive_mode_level_estimator
    struct Nivel { public float Ttc, Num, Den; }
    Nivel prelim, confi; float nivelDbfs; int adjNivel;
    // saturation_protector
    struct Sat { public float Headroom, MaxPicos; public int Desde; public float[] Buf; public int Prox, Tam; }
    Sat satP, satC; float headroomDb; int adjSat;
    // noise_level_estimator (NoiseFloor)
    float minEn, prelimEn, ruidoEn; bool prelimSet, primeiroPeriodo; int contador;
    // adaptive_digital_gain_applier + gain_applier
    int framesAteSubir; float ultGanhoDb, fatorAnt, fator;

    void ZerarNivel()
    {   // speech level estimator + saturation protector Reset()
        static Nivel N() => new() { Ttc = Agc2.TimeToConfidenceMs, Num = Agc2.InitialSpeechLevelDbfs, Den = 1 };
        prelim = confi = N(); nivelDbfs = Math.Clamp(Agc2.InitialSpeechLevelDbfs, -90, 30); adjNivel = 0;
        static Sat S() => new() { Headroom = Agc2.SatInitialHeadroomDb, MaxPicos = Agc2.MinLevelDbfs, Desde = 0, Buf = new float[Agc2.SatBufferSize] };
        satP = S(); satC = S(); headroomDb = Agc2.SatInitialHeadroomDb + Agc2.SatExtraHeadroomDb; adjSat = 0;
    }

    void Zerar()
    {
        ZerarNivel();
        vol = VolMax; qVol = qFala = 0; primeiroVol = true; volMudou = false; fVolAnt = 1;
        primeiroPeriodo = true; prelimSet = false; minEn = 48000 * 2f * 2f / 100; prelimEn = ruidoEn = minEn; contador = 500;
        framesAteSubir = Agc2.AdjacentSpeechFrames; ultGanhoDb = Agc2.InitialGainDb;
        fatorAnt = fator = Agc2.DbParaRazao(Agc2.InitialGainDb);
        nin = rw = rr = rn = 0;
    }

    public override void Processar(Span<float> lr, int q)
    {
        if (!Ligado) { rodando = false; return; }
        if (!rodando) { Zerar(); rodando = true; }
        for (int i = 0; i < q; i++)
        {
            fin[nin++] = lr[2 * i];
            if (nin == Agc2.Quadro) { Quadro(); nin = 0; }
            float y = 0;
            if (rn > 0) { y = ro[rr]; rr = (rr + 1) & (ro.Length - 1); rn--; }
            lr[2 * i] = lr[2 * i + 1] = y;
        }
    }

    // ---- input volume (input_volume_controller.cc, gain_map_internal.h): WebRTC turns the OS mic volume down when speech is above
    // target_range_max_dbfs -12 (or up when under -50). Here the "mic volume" is a digital pre-gain on the same 0..255 scale and gain map,
    // starting at 255 = the level as it arrives (it never boosts beyond that; the adaptive gain does the raising).
    static readonly int[] Mapa = [-56, -54, -52, -50, -48, -47, -45, -43, -42, -40, -38, -37, -35, -34, -33, -31, -30, -29, -27, -26, -25, -24, -23, -22, -20, -19, -18, -17, -16, -15,
        -14, -14, -13, -12, -11, -10, -9, -8, -8, -7, -6, -5, -5, -4, -3, -2, -2, -1, 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13,
        13, 14, 14, 15, 15, 15, 16, 16, 17, 17, 17, 18, 18, 18, 19, 19, 19, 20, 20, 21, 21, 21, 22, 22, 22, 23, 23, 23, 24, 24, 24, 24, 25, 25, 25, 26, 26, 26, 27, 27, 27, 28, 28, 28, 28,
        29, 29, 29, 30, 30, 30, 30, 31, 31, 31, 32, 32, 32, 32, 33, 33, 33, 33, 34, 34, 34, 35, 35, 35, 35, 36, 36, 36, 36, 37, 37, 37, 38, 38, 38, 38, 39, 39, 39, 39, 40, 40, 40, 40, 41,
        41, 41, 41, 42, 42, 42, 42, 43, 43, 43, 44, 44, 44, 44, 45, 45, 45, 45, 46, 46, 46, 46, 47, 47, 47, 47, 48, 48, 48, 48, 49, 49, 49, 49, 50, 50, 50, 50, 51, 51, 51, 51, 52, 52, 52,
        52, 53, 53, 53, 53, 54, 54, 54, 54, 55, 55, 55, 55, 56, 56, 56, 56, 57, 57, 57, 57, 58, 58, 58, 58, 59, 59, 59, 59, 60, 60, 60, 60, 61, 61, 61, 61, 62, 62, 62, 62, 63, 63, 63, 63, 64];
    const int VolMax = 255, VolMin = 20, AlvoMaxDbfs = -12, AlvoMinDbfs = -50, EsperaQuadros = 100, MaxErroDb = 15;   // Config defaults
    const float ProbFala = 0.7f, RazaoFala = 0.6f;
    int vol = VolMax, qVol, qFala; bool primeiroVol = true, volMudou; float fVolAnt = 1;
    /// <summary>Current digital "mic volume" (dB, &lt;= 0).</summary>
    public float VolumeDb => rodando ? Mapa[vol] - Mapa[VolMax] : 0;

    void Quadro()
    {
        const int n = Agc2.Quadro;
        {   // pre-gain = the volume chosen at the last update, ramped over this frame
            float fv = Agc2.DbParaRazao(Mapa[vol] - Mapa[VolMax]), gv = fVolAnt, iv = (fv - fVolAnt) / n;
            if (fv != 1 || fVolAnt != 1) for (int i = 0; i < n; i++) { fin[i] *= gv; gv += iv; }
            fVolAnt = fv;
        }
        if (volMudou) { ZerarNivel(); volMudou = false; }   // GainController2::Process: input volume changed -> level + saturation reset
        double e = 0; float pk = 0;
        for (int i = 0; i < n; i++) { float s = fin[i] * Agc2.MaxAbsS16; e += s * s; pk = Math.Max(pk, Math.Abs(s)); }
        float rmsDbfs = Agc2.S16ParaDbfs((float)Math.Sqrt(e / n)), picoDbfs = Agc2.S16ParaDbfs(pk);
        float p = Prob?.Invoke() ?? -1; if (p < 0) p = 0;
        Fala = p >= Agc2.VadConfidenceThreshold;

        // ---- speech level (AdaptiveModeLevelEstimator::Update)
        if (p < Agc2.VadConfidenceThreshold)
        {
            if (adjNivel >= Agc2.AdjacentSpeechFrames) confi = prelim; else if (adjNivel > 0) prelim = confi;
            adjNivel = 0;
        }
        else
        {
            adjNivel++;
            bool cheio = prelim.Ttc == 0;
            if (!cheio) prelim.Ttc -= 10;
            float leak = cheio ? Agc2.LeakFactor : 1f;
            prelim.Num = prelim.Num * leak + rmsDbfs * p;
            prelim.Den = prelim.Den * leak + p;
            if (adjNivel >= Agc2.AdjacentSpeechFrames) nivelDbfs = Math.Clamp(prelim.Num / prelim.Den, -90, 30);
        }
        bool confiante = confi.Ttc == 0 || (adjNivel >= Agc2.AdjacentSpeechFrames && prelim.Ttc == 0);

        // ---- input volume (MonoInputVolumeController::Process; rms error only from a confident speech level, gain_controller2.cc)
        if (p >= ProbFala) qFala++;
        if (++qVol >= EsperaQuadros)
        {
            float razao = (float)qFala / EsperaQuadros; qVol = qFala = 0;
            if (!primeiroVol && razao >= RazaoFala && confiante)
            {
                float lv = Math.Clamp(nivelDbfs, -90f, 30f);
                int erro = lv > AlvoMaxDbfs ? (int)MathF.Round(AlvoMaxDbfs - lv) : lv < AlvoMinDbfs ? (int)MathF.Round(AlvoMinDbfs - lv) : 0;
                erro = Math.Clamp(erro, -MaxErroDb, MaxErroDb);
                if (erro != 0)
                {   // ComputeVolumeUpdate
                    int nv = vol;
                    if (erro > 0) while (Mapa[nv] - Mapa[vol] < erro && nv < VolMax) nv++;
                    else while (Mapa[nv] - Mapa[vol] > erro && nv > VolMin) nv--;
                    if (nv != vol) { vol = nv; volMudou = true; }
                }
            }
        }
        primeiroVol = false;

        // ---- saturation protector (Analyze)
        if (p < Agc2.VadConfidenceThreshold)
        {
            if (adjSat >= Agc2.AdjacentSpeechFrames) satC = Copia(satP); else if (adjSat > 0) satP = Copia(satC);
            adjSat = 0;
        }
        else
        {
            adjSat++;
            AtualizaSat(ref satP, picoDbfs, nivelDbfs);
            if (adjSat >= Agc2.AdjacentSpeechFrames) headroomDb = satP.Headroom + Agc2.SatExtraHeadroomDb;
        }

        // ---- noise floor (NoiseFloorEstimator::Analyze), energy in S16^2
        float ruidoDbfs;
        float en = (float)e;
        if (en <= minEn) ruidoDbfs = Agc2.S16ParaDbfs(MathF.Sqrt(ruidoEn / n));
        else
        {
            if (prelimSet) prelimEn = Math.Min(prelimEn, en); else { prelimEn = en; prelimSet = true; }
            if (contador == 0)
            {
                primeiroPeriodo = false;
                ruidoEn = ruidoEn < prelimEn ? 0.5f * prelimEn + 0.5f * ruidoEn : prelimEn;   // SmoothNoiseFloorEstimate, kAttack 0.5
                contador = 500; prelimSet = false;
            }
            else if (primeiroPeriodo) { ruidoEn = prelimEn; contador--; }
            else { ruidoEn = Math.Min(ruidoEn, prelimEn); contador--; }
            ruidoDbfs = Agc2.S16ParaDbfs(MathF.Sqrt(ruidoEn / n));
        }

        // ---- gain (AdaptiveDigitalGainApplier::Process)
        float limEnv = Limitador?.UltimoNivel ?? 0, limDbfs = limEnv > 0 ? Agc2.S16ParaDbfs(limEnv) : -90f;
        float entrada = nivelDbfs + headroomDb;
        float alvo = entrada < -(Agc2.HeadroomDbfs + Agc2.MaxGainDb) ? Agc2.MaxGainDb : entrada < -Agc2.HeadroomDbfs ? -Agc2.HeadroomDbfs - entrada : 0;
        alvo = Math.Min(alvo, Math.Max(Agc2.MaxOutputNoiseLevelDbfs - ruidoDbfs, 0));                    // LimitGainByNoise
        if (!(confiante || limDbfs <= Agc2.LimiterThresholdForAgcGainDbfs))                               // LimitGainByLowConfidence
            alvo = Math.Min(Math.Max(Agc2.LimiterThresholdForAgcGainDbfs - (limDbfs - ultGanhoDb), 0), alvo);
        bool primeiroConf = false;
        if (p < Agc2.VadConfidenceThreshold) framesAteSubir = Agc2.AdjacentSpeechFrames;
        else if (framesAteSubir > 0) { framesAteSubir--; primeiroConf = framesAteSubir == 0; }
        bool podeSubir = framesAteSubir == 0;
        float passo = Agc2.MaxGainChangeDbPerSecond * 10 / 1000f, sobeMax = primeiroConf ? passo * Agc2.AdjacentSpeechFrames : passo;
        float dif = alvo - ultGanhoDb; if (!podeSubir) dif = Math.Min(dif, 0);
        float mud = Math.Clamp(dif, -passo, sobeMax);
        if (mud != 0) fator = Agc2.DbParaRazao(ultGanhoDb + mud);
        // GainApplier::ApplyGain: linear ramp from the last factor over the frame (no hard clip)
        float g = fatorAnt, inc = (fator - fatorAnt) / n;
        for (int i = 0; i < n && rn < ro.Length; i++) { ro[rw] = fin[i] * g; g += inc; rw = (rw + 1) & (ro.Length - 1); rn++; }
        fatorAnt = fator;
        ultGanhoDb += mud;
    }

    static Sat Copia(Sat s) { var c = s; c.Buf = (float[])s.Buf.Clone(); return c; }

    static void AtualizaSat(ref Sat s, float picoDbfs, float nivelDbfs)
    {
        const float attack = 0.9988493699365052f, decay = 0.9997697679981565f;
        s.MaxPicos = Math.Max(s.MaxPicos, picoDbfs);
        s.Desde += 10;
        if (s.Desde > 400)                                    // kPeakEnveloperSuperFrameLengthMs
        {
            s.Buf[s.Prox++] = s.MaxPicos; if (s.Prox == s.Buf.Length) s.Prox = 0; if (s.Tam < s.Buf.Length) s.Tam++;
            s.MaxPicos = Agc2.MinLevelDbfs; s.Desde = 0;
        }
        float atrasado = s.Tam == 0 ? s.MaxPicos : s.Buf[s.Tam == s.Buf.Length ? s.Prox : 0];
        float d = atrasado - nivelDbfs;
        s.Headroom = d > s.Headroom ? s.Headroom * attack + d * (1 - attack) : s.Headroom * decay + d * (1 - decay);
        s.Headroom = Math.Clamp(s.Headroom, 12f, 25f);        // kMinMarginDb, kMaxMarginDb
    }
}

/// <summary>AGC2 limiter (limiter.cc): per 0.5 ms sub-frame peak envelope (instant attack, 500 ms decay), gain from the interpolated
/// knee curve (max input 1 dBFS, knee 1 dB, ratio 5), linear per-sample interpolation, clamp. Full scale here = the mic EQ "Teto"
/// (LIMIT on; off = -1 dBFS), so no sample leaves above it. Always on (safety), 10 ms framing.</summary>
public sealed class LimitadorMic() : Ferramenta("limitmic", 95)
{
    public volatile float TetoDb = -1;
    public override int AtrasoQuadros => Agc2.Quadro - 1;
    /// <summary>Last envelope (float-S16 of the teto scale), for the adaptive gain.</summary>
    public float UltimoNivel { get; private set; }

    static readonly float[] X = [30057.296875f, 30148.986328125f, 30240.67578125f, 30424.052734375f, 30607.4296875f, 30790.806640625f, 30974.18359375f, 31157.560546875f, 31340.939453125f, 31524.31640625f, 31707.693359375f, 31891.0703125f, 32074.447265625f, 32257.82421875f, 32441.201171875f, 32624.580078125f, 32807.95703125f, 32991.33203125f, 33174.7109375f, 33358.08984375f, 33541.46484375f, 33724.84375f, 33819.53515625f, 34009.5390625f, 34200.05859375f, 34389.81640625f, 34674.48828125f, 35054.375f, 35434.86328125f, 35814.81640625f, 36195.16796875f, 36575.03125f];
    static readonly float[] M = [-3.515235675877192989e-07f, -1.050251626111275982e-06f, -2.085213736791047268e-06f, -3.443004743530764244e-06f, -4.773849468620028347e-06f, -6.077375928725814447e-06f, -7.353257842623861507e-06f, -8.601219633419532329e-06f, -9.821013009059242904e-06f, -1.101243378798244521e-05f, -1.217532644659513608e-05f, -1.330956911260727793e-05f, -1.441507538402220234e-05f, -1.549179251014720649e-05f, -1.653970684856176376e-05f, -1.755882840370759368e-05f, -1.854918446042574942e-05f, -1.951086778717581183e-05f, -2.044398024736437947e-05f, -2.1348627342376858e-05f, -2.222496914328075945e-05f, -2.265374678245279938e-05f, -2.242570917587727308e-05f, -2.220122041762806475e-05f, -2.19802095671184361e-05f, -2.176260204578284174e-05f, -2.133731686626560986e-05f, -2.092481918225530535e-05f, -2.052459603874012828e-05f, -2.013615448959171772e-05f, -1.975903069251216948e-05f, -1.939277899509761482e-05f];
    static readonly float[] Qc = [1.010565876960754395f, 1.031631827354431152f, 1.062929749488830566f, 1.104239225387573242f, 1.144973039627075195f, 1.185109615325927734f, 1.224629044532775879f, 1.263512492179870605f, 1.301741957664489746f, 1.339300632476806641f, 1.376173257827758789f, 1.412345528602600098f, 1.447803974151611328f, 1.482536554336547852f, 1.516532182693481445f, 1.549780607223510742f, 1.582272171974182129f, 1.613999366760253906f, 1.644955039024353027f, 1.675132393836975098f, 1.704526185989379883f, 1.718986630439758301f, 1.711274504661560059f, 1.703639745712280273f, 1.696081161499023438f, 1.688597679138183594f, 1.673851132392883301f, 1.659391283988952637f, 1.645209431648254395f, 1.631297469139099121f, 1.617647409439086914f, 1.604251742362976074f];
    const float MaxInputLevelLinear = 36766.300710566735f;
    const float Decay = 0.9998848773724686f;                  // kDecayFilterConstant (kDecayMs 500, 0.5 ms sub-frame)
    const float AttackPower = 8f;                             // kAttackFirstSubframeInterpolationPower

    readonly float[] fin = new float[Agc2.Quadro], ro = new float[2048], env = new float[Agc2.Sub], esc = new float[Agc2.Sub + 1], fat = new float[Agc2.Quadro];
    int nin, rw, rr, rn;
    float estado, ultimo = 1;

    static float Ganho(float x)
    {   // InterpolatedGainCurve::LookUpGainToApply
        if (x <= X[0]) return 1f;
        if (x >= MaxInputLevelLinear) return 32768f / x;
        int k = Array.BinarySearch(X, x); if (k < 0) k = ~k;   // lower_bound
        int idx = k - 1;
        return M[idx] * x + Qc[idx];
    }

    public override void Processar(Span<float> lr, int q)
    {
        for (int i = 0; i < q; i++)
        {
            fin[nin++] = lr[2 * i];
            if (nin == Agc2.Quadro) { Quadro(); nin = 0; }
            float y = 0;
            if (rn > 0) { y = ro[rr]; rr = (rr + 1) & (ro.Length - 1); rn--; }
            lr[2 * i] = lr[2 * i + 1] = y;
        }
    }

    void Quadro()
    {
        float s = Agc2.MaxAbsS16 / Agc2.DbParaRazao(Math.Clamp(TetoDb, -30, 0));   // teto -> full scale
        // FixedDigitalLevelEstimator::ComputeLevel
        for (int k = 0; k < Agc2.Sub; k++)
        {
            float m = 0;
            for (int j = 0; j < Agc2.AmostrasSub; j++) m = Math.Max(m, Math.Abs(fin[k * Agc2.AmostrasSub + j] * s));
            env[k] = m;
        }
        for (int k = 0; k < Agc2.Sub - 1; k++) if (env[k] < env[k + 1]) env[k] = env[k + 1];
        for (int k = 0; k < Agc2.Sub; k++)
        {
            float v = env[k];
            env[k] = v > estado ? v : v * (1 - Decay) + estado * Decay;   // attack constant 0
            estado = env[k];
        }
        UltimoNivel = estado;
        // Limiter::Process
        esc[0] = ultimo;
        for (int k = 0; k < Agc2.Sub; k++) esc[k + 1] = Ganho(env[k]);
        const int n = Agc2.AmostrasSub;
        bool ataque = esc[0] > esc[1];
        if (ataque)
            for (int i = 0; i < n; i++) fat[i] = MathF.Pow(1f - i / n, AttackPower) * (esc[0] - esc[1]) + esc[1];   // integer i / n as in limiter.cc
        for (int k = ataque ? 1 : 0; k < Agc2.Sub; k++)
        {
            float a = esc[k], d = (esc[k + 1] - a) / n;
            for (int j = 0; j < n; j++) fat[k * n + j] = a + d * j;
        }
        for (int i = 0; i < Agc2.Quadro && rn < ro.Length; i++)
        {
            ro[rw] = Math.Clamp(fin[i] * s * fat[i], Agc2.MinS16, Agc2.MaxS16) / s;
            rw = (rw + 1) & (ro.Length - 1); rn++;
        }
        ultimo = esc[Agc2.Sub];
    }
}
