// Ideal speakers for Som 7.1, 3D and Estéreo+ (02/12/2026, simplified the same day on the user's order: "only the speakers playing the whole sound in their
// place, everything else gone"). The PC sound (8 channels; stereo = FL/FR) goes through the receiver decoder (Receptor.cs) into up to 15 speakers, each
// one a dry, full-range point source at its Dolby place, around the head, all at the same distance. What reaches each ear is the measured response of
// a real head and ear (HRIR of the chosen set, Brir.cs: head shadow, delay between the ears and every fold of the outer ear) for the exact direction
// of that speaker. No room, no echo (the room is so large it does not matter), no amp, no box, no cable, no warm-up, no adaptive level.
//   Estéreo+ = FL FR only (+ sub), the speakers a stereo track uses; 7.1 = FL FR C BL BR SL SR (+ sub); 3D = the 15 mains (7.1 + wides, 4 top, 2 top middle) (+ sub). A main that is OFF folds into the two nearest ON
//   speakers (constant power); sub on: sub = LFE + the mains' bass (below 80 Hz, LR4), the mains play above it; sub off: LFE goes into the mains.
// Modulo.Efeito calls ProcessarJogo (chain place 10).
using FAH.Contrato;

namespace FAH.Espacial;

public sealed class Caixas
{
    const int B = Convolucao.B, M = Receptor.Mains, Taxa = 48000, Anel = 8192;
    const double Corte = 80;                                  // bass management crossover (Hz)
    IHost? host;
    readonly Lock trava = new();
    volatile bool ativo;
    int nc = 15;
    bool sub;
    string mascara = "";
    volatile string pronta = "";                              // the speaker set whose filters are built and published
    volatile Pacote? pendente;
    int ocupado, sujo;
    volatile bool recebe71;

    /// <summary>One finished set (immutable but the filter memory): the 15 ear responses, who is on, the fold map and the bass management.</summary>
    sealed class Pacote
    {
        public required Convolucao Conv; public required bool[] On; public required bool Sub; public required double GSub;
        public int[] DA = [], DB = []; public double[] GA = [], GB = [];
        public Biquads?[] XO = []; public Biquads? LP;    }

    /// <summary>Asked for (7.1 / 3D / Estéreo+ on): the host may capture 8 channels for it.</summary>
    public bool Pedido => ativo;
    /// <summary>Playing now: on AND its filters are built, so the first sound is already the complete set at 100 % (until then the sound passes
    /// untouched; the filters are built in advance, even while off).</summary>
    public bool Ligado => ativo && pronta == mascara;

    public void Iniciar(IHost h) => host = h;

    /// <summary>ligado = PC sound through the speakers; tres = all 15 mains (3D, Estéreo+), else the 7 of the 7.1; temSub = the sub plays.
    /// The set is built in the background even while off, so switching on is instant; a change of the set while on keeps the old sound
    /// playing until the new one is ready.</summary>
    public void Ajustar(bool ligado, int caixas, bool temSub)
    {
        string m = caixas + (temSub ? "s" : "-");
        if (m != mascara) { mascara = m; lock (trava) { nc = caixas; sub = temSub; } Pedir(); }
        ativo = ligado;
    }

    // ---------------------------------------------------------------- worker
    public void Pedir()
    {
        Interlocked.Exchange(ref sujo, 1);
        if (Interlocked.Exchange(ref ocupado, 1) == 0) Task.Run(Trabalhar);
    }

    void Trabalhar()
    {
        while (true)
        {
            Interlocked.Exchange(ref sujo, 0);
            try { Construir(); } catch (Exception e) { host?.Log("caixas: " + e.Message); }
            Volatile.Write(ref ocupado, 0);
            if (Volatile.Read(ref sujo) == 0 || Interlocked.Exchange(ref ocupado, 1) == 1) return;
        }
    }

    string refOuvido = ""; double ganhoDireto = 1;

    void Construir()
    {
        if (!Brir.Pronto) return;
        int cx; bool ts; lock (trava) { cx = nc; ts = sub; }
        string feita = cx + (ts ? "s" : "-");
        var pos = Receptor.Lugar;
        Brir.UsarBanc("");                                  // the global head (s71.ouvido)
        if (refOuvido != Brir.ChaveCru)
        {   // level reference: the center speaker of the plain [-30, 30, 0] trio @ 1 m, matched in the 250-2000 Hz band (the raw HRIR has the ear's
            // 2-5 kHz resonance; broadband matching would leave it 2-3 dB down)
            var (r, _) = Cena.Respostas([-30, 30, 0], null, fixarCentro: false);
            ganhoDireto = Math.Sqrt(EBanda(r[2], 250, 2000) / Math.Max(EBanda(Brir.RespostaSuave(0, 0, true), 250, 2000), 1e-30));
            refOuvido = Brir.ChaveCru;
        }
        var on = new bool[M]; for (int i = 0; i < M; i++) on[i] = i < cx;
        var resp = new double[M][][];
        int n = Brir.RespostaSuave(0, 0, true)[0].Length;
        for (int i = 0; i < M; i++)
        {
            if (!on[i]) { resp[i] = [new double[n], new double[n]]; continue; }   // an all-zero response costs nothing in the convolution
            var h = Brir.RespostaSuave(pos[i].Az, pos[i].El, true);
            double gx = ganhoDireto;
            resp[i] = [.. h.Select(e => e.Select(v => v * gx).ToArray())];
        }
        var pk = new Pacote { Conv = new Convolucao(resp), On = on, Sub = ts, GSub = GrauGrave(ganhoDireto) };
        Dobrar(pk, pos);
        pk.XO = new Biquads?[M];
        if (ts)
        {
            for (int i = 0; i < M; i++) if (on[i]) pk.XO[i] = new Biquads([Biquads.PassaAlta(Corte), Biquads.PassaAlta(Corte)], 1);
            pk.LP = new Biquads([Biquads.PassaBaixa(Corte), Biquads.PassaBaixa(Corte)], 1);
        }
        pendente = pk;                                      // published only when complete
        pronta = feita;
    }

    /// <summary>The sub has no direction: it plays the same in both ears, as loud as the front center's response is at 100 Hz.</summary>
    static double GrauGrave(double g)
    {
        var h = Brir.RespostaSuave(0, 0, true); double w = 2 * Math.PI * 100 / Taxa, s = 0;
        foreach (var x in h) { double cr = 0, ci = 0; for (int i = 0; i < x.Length; i++) { cr += x[i] * Math.Cos(w * i); ci -= x[i] * Math.Sin(w * i); } s += cr * cr + ci * ci; }
        return g * Math.Sqrt(s / h.Length);
    }

    /// <summary>Fold map: an OFF main -> the two ON mains closest in direction (from the head), constant-power split by angle.</summary>
    static void Dobrar(Pacote pk, (double Az, double El)[] pos)
    {
        pk.DA = new int[M]; pk.DB = new int[M]; pk.GA = new double[M]; pk.GB = new double[M];
        static (double X, double Y, double Z) Dir((double Az, double El) l) { double a = l.Az * Math.PI / 180, e = l.El * Math.PI / 180; return (Math.Sin(a) * Math.Cos(e), Math.Sin(e), Math.Cos(a) * Math.Cos(e)); }
        var mains = Enumerable.Range(0, M).Where(i => pk.On[i]).ToArray();
        for (int s = 0; s < M; s++)
        {
            pk.DA[s] = pk.DB[s] = -1;
            if (pk.On[s] || mains.Length == 0) continue;
            var v = Dir(pos[s]);
            var ord = mains.Select(i => { var u = Dir(pos[i]); return (i, ang: Math.Acos(Math.Clamp(v.X * u.X + v.Y * u.Y + v.Z * u.Z, -1, 1))); }).OrderBy(t => t.ang).ToArray();
            pk.DA[s] = ord[0].i;
            if (ord.Length == 1 || ord[0].ang < 1e-3) { pk.GA[s] = 1; continue; }
            double t = Math.PI / 2 * ord[0].ang / (ord[0].ang + ord[1].ang);
            pk.GA[s] = Math.Cos(t); pk.DB[s] = ord[1].i; pk.GB[s] = Math.Sin(t);
        }
    }

    /// <summary>Energy of [L, R] between f1 and f2 Hz (FFT, both ears).</summary>
    static double EBanda(double[][] h, double f1, double f2)
    {
        int len = h.Max(x => x.Length), n = 4096; while (n < len) n <<= 1;
        var fft = new Fft(n); double s = 0;
        foreach (var x in h)
        {
            double[] re = new double[n], im = new double[n]; Array.Copy(x, re, x.Length);
            fft.Executar(re, im);
            for (int k = (int)Math.Ceiling(f1 * n / Taxa); k <= (int)(f2 * n / Taxa); k++) s += re[k] * re[k] + im[k] * im[k];
        }
        return s;
    }

    // ---------------------------------------------------------------- audio renderer (chain place 10)
    readonly double[][] x15 = [.. Enumerable.Range(0, M).Select(_ => new double[B])];
    readonly double[] l = new double[B], r = new double[B], l2 = new double[B], r2 = new double[B], subB = new double[B], subAnt = new double[B];
    Convolucao? conv; Pacote? pac;
    readonly Receptor receptor = new();
    readonly float[] entJ = new float[Anel * 8], saiJ = new float[Anel * 2];
    int weJ, neJ, rdJ, nsJ; long ultimoJ, multiAte;

    /// <summary>x15 filled for this block -> l, r.</summary>
    void Bloco()
    {
        var p = pendente;
        if (p != null && Interlocked.CompareExchange(ref pendente, null, p) != p) p = null;
        Convolucao? nova = p?.Conv;
        var velho = pac;
        if (p != null)
        {
            pac = p;
            if (velho != null) { for (int c = 0; c < M; c++) if (p.XO[c] is { } x && velho.XO[c] is { } xv) x.CopiarEstado(xv); if (p.LP is { } a && velho.LP is { } av) a.CopiarEstado(av); }
        }
        if (conv == null && nova != null) { conv = nova; nova = null; }
        if (nova != null) nova.CopiarEstado(conv!);
        if (conv != null) conv.Bloco(x15, l, r); else { Array.Clear(l); Array.Clear(r); }
        if (nova != null)
        {   // a new set (other head / speaker set) fades in over one block
            nova.Bloco(x15, l2, r2);
            for (int i = 0; i < B; i++) { double t = (i + 0.5) / B; l[i] += (l2[i] - l[i]) * t; r[i] += (r2[i] - r[i]) * t; }
            conv = nova;
        }
        if (pac is { Sub: true } ps)
            for (int i = 0; i < B; i++) { double s = subB[i] * ps.GSub; l[i] += s; r[i] += s; }
    }

    /// <summary>Game / PC (Modulo.Efeito, place 10): the 8 (or 2) channels -> Receptor (receiver decoder) -> the speakers -> both ears.</summary>
    public void ProcessarJogo(ReadOnlySpan<float> src, int ch, Span<float> lr, int q)
    {
        long ag = Environment.TickCount64;
        if (ag - ultimoJ > 300) { receptor.Limpar(); neJ = 0; weJ = 0; rdJ = 0; nsJ = B; Array.Clear(saiJ); Array.Clear(subAnt); multiAte = 0; }
        ultimoJ = ag;
        if (ch == 8)
            for (int i = 0, m; i < q && neJ < Anel; i += m)
            {   // whole runs up to the end of the ring
                int w = (weJ + neJ) % Anel; m = Math.Min(Math.Min(q - i, Anel - neJ), Anel - w);
                src.Slice(i * 8, m * 8).CopyTo(entJ.AsSpan(w * 8)); neJ += m;
            }
        else for (int i = 0; i < q && neJ < Anel; i++)
        {
            int w = (weJ + neJ) % Anel * 8;
            if (ch >= 8) for (int c = 0; c < 8; c++) entJ[w + c] = src[i * ch + c];
            else { entJ[w] = src[i * ch]; entJ[w + 1] = src[i * ch + 1]; for (int c = 2; c < 8; c++) entJ[w + c] = 0; }
            neJ++;
        }
        while (neJ >= B && nsJ + B <= Anel)
        {
            bool vivo = ch >= 8;   // Linux: the 7.1 cable always counts as 7.1. On Windows its 16-bit dither did that; here empty channels are exact zeros and stereo fell into the 2-channel-cable mode
            if (ch >= 8)
                for (int i = 0; i < B && !vivo; i++) { int b = (weJ + i) % Anel * 8; for (int c = 2; c < 8; c++) if (c != 3 && Math.Abs(entJ[b + c]) > 1e-5f) { vivo = true; break; } }
            if (vivo) multiAte = ag + 10000;   // a quiet moment in a 7.1 game must not flip the decoder (+6 dB jump) and back
            recebe71 = ag < multiAte;
            for (int c = 7; c < M; c++) Array.Clear(x15[c]);
            Array.Copy(subAnt, subB, B);
            var bloco = entJ.AsSpan(weJ * 8, B * 8);           // Anel is a multiple of B: a block never wraps
            for (int c = 0; c < 7; c++) { var x = x15[c].AsSpan(0, B); for (int i = 0, b = Brir.Canal71[c]; i < x.Length && (uint)b < (uint)bloco.Length; i++, b += 8) x[i] = bloco[b]; }
            for (int i = 0; i < B; i++)
            {
                subAnt[i] = bloco[8 * i + 3] * 3.1623;   // LFE is mixed 10 dB down: played +10 dB (sub, or the mains); the decoder is one block late, so is the LFE
            }
            var pk0 = pac ?? pendente; bool dois = pk0 != null && pk0.On[2] == false;
            receptor.Bloco(x15, recebe71, recebe71 ? Receptor.Modo.Jogo : dois ? Receptor.Modo.Direto : Receptor.Modo.Todas);   // 2 speakers (Estéreo+): FL / FR straight   // discrete 7.1 stays where the game put it; stereo = All Channel Stereo
            var pk = pac ?? pendente;
            if (pk != null && pk.DA.Length == M)
            {
                for (int c = 0; c < M; c++)
                {
                    int a = pk.DA[c]; if (a < 0) continue;
                    double ga = pk.GA[c], gb = pk.GB[c]; var x = x15[c]; var xa = x15[a];
                    for (int i = 0; i < B; i++) xa[i] += ga * x[i];
                    if (pk.DB[c] >= 0) { var xb = x15[pk.DB[c]]; for (int i = 0; i < B; i++) xb[i] += gb * x[i]; }
                }
                int na = 0; for (int c = 0; c < M; c++) if (pk.On[c]) na++;
                if (pk.Sub)
                {   // bass management: the sub gets LFE + every ON main (low-passed at 80 Hz), the mains play above it
                    double wm = recebe71 ? 1.0 : na <= 2 ? 0.5 : 1.0 / na;   /* stereo is copied into every main: their bass adds up, so average it */ for (int c = 0; c < M; c++) if (pk.On[c]) { var x = x15[c]; for (int i = 0; i < B; i++) subB[i] += wm * x[i]; }
                    pk.LP?.Processar(subB, 0, B);
                    Biquads.ProcessarVarios(pk.XO, x15, B);   // XO exists only for the ON ones
                }
                else
                {
                    if (na > 0)
                    {   // no sub: the LFE (already one block late like the decoder output) plays in the mains
                        double w = 1 / Math.Sqrt(na);
                        for (int c = 0; c < M; c++) if (pk.On[c]) { var x = x15[c]; for (int i = 0; i < B; i++) x[i] += w * subB[i]; }
                    }
                    Array.Clear(subB);
                }
            }
            else Array.Clear(subB);
            weJ = (weJ + B) % Anel; neJ -= B;
            Bloco();
            for (int i = 0; i < B; i++)
            {   // full level from the first sample (no fade in)
                int w = (rdJ + nsJ) % Anel;
                saiJ[2 * w] = (float)l[i]; saiJ[2 * w + 1] = (float)r[i]; nsJ++;
            }
        }
        int o = 0;
        while (o < q && nsJ > 0)
        {
            int m = Math.Min(Math.Min(q - o, nsJ), Anel - rdJ);
            saiJ.AsSpan(2 * rdJ, 2 * m).CopyTo(lr[(2 * o)..]); rdJ = (rdJ + m) % Anel; nsJ -= m; o += m;
        }
        lr[(2 * o)..(2 * q)].Clear();
    }
}
