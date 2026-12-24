// 05/12 "Cancelar ruído" with one switch (user: "apenas on/off, o resto ele tem que adaptar"). This tool listens to the mic input (after the
// low cut, before the suppressor) and measures, all the time:
//  - background level (frames the speech ear calls silence; falls fast, rises 1 dB/s = minimum statistics, Martin 2001),
//  - voice level (power average of frames the speech ear is sure about, ~4 s memory),
//  - room reverb time from free decays (energy falling steadily after a sound; Ratnam et al. 2003 / Löllmann et al. 2010: the fastest
//    decays of running speech approach the room's own decay, so a low percentile of the decay times is taken).
// Modulo turns these into the suppressor strength, the voice-gate threshold and hold, and the room-echo level (Ajustar). Sound passes untouched.
namespace FAH.Microfone;

public sealed class Automatico() : Ferramenta("auto", 11)
{
    public volatile bool Ligado;
    /// <summary>Speech ear's chance for the current block (-1 = no ear).</summary>
    public Func<float> Prob = () => -1;
    public float PisoDb { get; private set; } = -60;
    public float VozDb { get; private set; } = float.NaN;
    /// <summary>Reverb time (s) once enough decays were seen, else NaN.</summary>
    public float T60 { get; private set; } = float.NaN;
    public int Decaimentos => nT;

    const int F = 480;                       // 10 ms frames at 48 kHz
    int nf; double ef;
    double vozPot; bool temVoz;
    // decay tracker: frame levels of the current falling run
    readonly float[] corrida = new float[100], crua = new float[100];
    int nc;
    readonly float[] t60s = new float[64], ord = new float[64];
    int it, nT;

    public override void Processar(Span<float> lr, int q)
    {
        if (!Ligado) return;
        for (int i = 0; i < q; i++)
        {
            float x = lr[2 * i]; ef += x * x;
            if (++nf < F) continue;
            Quadro((float)(10 * Math.Log10(ef / F + 1e-12)));
            nf = 0; ef = 0;
        }
    }

    // background = minimum statistics (Martin 2001): minimum of the smoothed level over Sub sub-windows of Qs frames (~8 s), + bias.
    // No speech ear needed (speech always has short gaps); follows a louder room within ~8 s, a quieter one at once.
    const int Sub = 8, Qs = 100;
    readonly float[] minSub = new float[Sub];
    int iSub, nSub, cheios; float minAtual = 200, liso = -200;

    void Quadro(float db)
    {
        float p = Prob();
        const float dt = F / 48000f;
        liso = liso < -150 ? db : 10 * MathF.Log10(0.6f * MathF.Pow(10, liso / 10) + 0.4f * MathF.Pow(10, db / 10));   // ~20 ms power smoothing
        minAtual = Math.Min(minAtual, liso);
        if (++nSub >= Qs) { minSub[iSub] = minAtual; iSub = (iSub + 1) % Sub; nSub = 0; minAtual = 200; if (cheios < Sub) cheios++; }
        float m = minAtual; for (int k = 0; k < cheios; k++) m = Math.Min(m, minSub[k]);
        PisoDb = m + 1.5f;
        // voice: sure speech frames well above the background, power average with a ~4 s memory
        if (p > 0.8f && db > PisoDb + 6)
        {
            double pw = Math.Pow(10, db / 10);
            vozPot = temVoz ? vozPot + (pw - vozPot) * (dt / 4) : pw; temVoz = true;
            VozDb = (float)(10 * Math.Log10(vozPot));
        }
        // free decay: the smoothed level keeps falling (1 dB slack: a reverb tail is noise-like) from >= 25 dB over the background
        // down to the background + 5
        // (the run is found on the smoothed level; its slope is fitted on the raw levels, so the smoothing adds no lag)
        if (nc > 0 && liso <= corrida[nc - 1] + 1f && liso > PisoDb + 5 && nc < corrida.Length) { corrida[nc] = liso; crua[nc++] = db; }
        else
        {
            Fechar();
            nc = 0;
            if (liso > PisoDb + 20) { corrida[0] = liso; crua[0] = db; nc = 1; }
        }
    }

    void Fechar()
    {   // fitted from 5 dB under the run's start (the speech's own fast offset is skipped, like T20/T30 room measures, ISO 3382)
        // down to its end: >= 60 ms and >= 10 dB there -> least-squares slope (dB/s) -> T60 = -60 / slope
        int k0 = 0; while (k0 < nc && corrida[k0] > corrida[0] - 5) k0++;
        int n = nc - k0;
        if (n < 6 || corrida[k0] - corrida[nc - 1] < 10) return;
        double sx = 0, sy = 0, sxx = 0, sxy = 0; const double dt = F / 48000.0;
        for (int k = k0; k < nc; k++) { double t = k * dt; sx += t; sy += crua[k]; sxx += t * t; sxy += t * crua[k]; }
        double inc = (n * sxy - sx * sy) / (n * sxx - sx * sx);
        if (inc >= -10) return;
        float t60 = (float)(-60 / inc);
        if (t60 < 0.05f || t60 > 3) return;
        t60s[it] = t60; it = (it + 1) % t60s.Length; if (nT < t60s.Length) nT++;
        if (nT >= 8)
        {
            Array.Copy(t60s, ord, nT); Array.Sort(ord, 0, nT);
            // 20th percentile (decays are never faster than the room's) minus the speech's own decay: bench 05/12, synthetic rooms
            // 0.15 / 0.3 / 0.5 / 0.7 / 1.0 s read 0.30 / 0.43 / 0.56 / 0.88 / 1.02 s before this 0.12 s correction
            T60 = ord[nT / 5];
        }
    }

    public void Zerar() { PisoDb = -60; VozDb = float.NaN; temVoz = false; T60 = float.NaN; nT = it = nc = 0; nf = 0; ef = 0; cheios = iSub = nSub = 0; minAtual = 200; liso = -200; }
}
