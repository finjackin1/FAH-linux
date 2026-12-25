// One sound path: input (cable or mic) -> chain -> one or more outputs (port of sistema/fluxo.py).
// The capture callback only copies into a ring; an own thread processes and hands out, so a hiccup in
// processing never loses input samples (each output's ring absorbs the difference).
using FAH.Contrato;

namespace FAH.Audio;

/// <summary>Effects in fixed order. Desviar = "compare" button: everything bypassed while true.</summary>
public sealed class Cadeia
{
    volatile IEfeito[] efeitos = [];
    public bool Desviar;
    /// <summary>7.1 switch off while the cable stays 8 ch (28/10, no format change = no cut): fold to stereo, Som 7.1 runs its stereo path.</summary>
    public volatile bool Estereo;
    public int Taxa { get; private set; } = 48000;

    public void Definir(IEnumerable<IEfeito> lst)
    {
        var a = lst.OrderBy(e => e.Posicao).ToArray();
        foreach (var e in a) e.Preparar(Taxa);
        efeitos = a;
    }

    /// <summary>New order of the same (already prepared) effects; swapped in one go between blocks.</summary>
    public void Ordenar(IEnumerable<IEfeito> lst) => efeitos = [.. lst];

    public IReadOnlyList<IEfeito> Efeitos => efeitos;

    /// <summary>Analyzer tap around the equalizer ("eq" / "eqmic"); null = nobody looking.</summary>
    public volatile Espectro? Medidor;

    public void Processar(Span<float> lr, int quadros)
    {
        var t = Medidor;
        if (Desviar) { t?.Antes(lr, quadros); t?.Depois(lr, quadros, 0); return; }   // compare: after = before
        if (t is { Etapas: true }) { RodarEtapas(lr, quadros, t); return; }
        foreach (var e in efeitos) Rodar(e, lr, quadros, t);
    }

    /// <summary>Mic Início bars: taps around each run of same-stage effects (IEfeitoEtapa) and at the end of the chain.</summary>
    void RodarEtapas(Span<float> lr, int quadros, Espectro t)
    {
        string? atual = null; int vaga = -1, atraso = 0;
        foreach (var e in efeitos)
        {
            var s = e as IEfeitoEtapa; string? g = s?.Etapa;
            if (g != atual)
            {
                if (atual != null) t.EtapaFim(vaga, lr, quadros, atraso);
                atual = g; atraso = 0;
                if (g != null) vaga = t.EtapaInicio(g, lr, quadros);
            }
            e.Processar(lr, quadros);
            if (g != null) atraso += s!.AtrasoQuadros;
        }
        if (atual != null) t.EtapaFim(vaga, lr, quadros, atraso);
        t.Saida(lr, quadros);
    }

    static void Rodar(IEfeito e, Span<float> lr, int quadros, Espectro? t)
    {
        if (t == null || e.Id is not ("eq" or "eqmic")) { e.Processar(lr, quadros); return; }
        t.Antes(lr, quadros);
        e.Processar(lr, quadros);
        t.Depois(lr, quadros, e is IEfeitoGanho g ? g.PreDb : 0);
    }

    /// <summary>7.1 cable: an effect that wants the 8 channels (Som 7.1) gets them; otherwise downmix + normal chain.</summary>
    public void Processar8(ReadOnlySpan<float> src, Span<float> lr, int quadros)
    {
        var a = efeitos;
        IEfeitoMulticanal? m = null;
        if (!Desviar && !Estereo) foreach (var e in a) if (e is IEfeitoMulticanal mc && mc.QuerMulticanal) { m = mc; break; }
        if (m == null) { Fluxo.Descer(src, lr, quadros, 8); Processar(lr, quadros); return; }
        m.ProcessarMulticanal(src, lr, quadros);
        var t = Medidor;
        foreach (var e in a) if (e != m) Rodar(e, lr, quadros, t);
    }
}

public sealed class Fluxo : IDisposable
{
    public const int Taxa = 48000, Bloco = 1024;
    public readonly string Entrada;
    public string NomeReal = "";
    public readonly Cadeia Cadeia;
    volatile Destino[] destinos = [];
    /// <summary>Extra listeners of the processed sound (mic: "Ouvir minha voz" reader on the headphones, 5 s test recording).</summary>
    public volatile Action<ReadOnlySpan<float>>[] Escutas = [];
    /// <summary>Listeners of the raw input, before the chain (mic "Gravar e comparar": original side). Stereo blocks only.</summary>
    public volatile Action<ReadOnlySpan<float>>[] EscutasCru = [];
    Anel anel = new(Taxa);
    int largura = 2;                    // channels kept in the ring: 8 = 7.1 cable (raw, for Som 7.1), else stereo
    readonly AutoResetEvent evento = new(false);
    Corrente? cap;
    Thread? th;
    volatile bool vivo;
    int canaisDev, taxaDev;
    public int Canais => canaisDev;
    /// <summary>Real sample rate of the device (8000 / 16000 = Bluetooth call mode).</summary>
    public int TaxaAparelho => taxaDev;
    float[] conv = new float[8192];
    // measures
    public long Blocos, Erros;
    public volatile string? UltimoErro;
    public double TempoProc, AudioProc, PiorMs;
    public float Pico;
    public double MaiorVaoMs;           // longest gap between two capture deliveries (cable/Windows side)
    long ultimaChegada;
    public long Transbordos => anel.Transbordos;

    /// <summary>loopback = record what plays into the output named <paramref name="entrada"/> (Voicemeeter Input).</summary>
    public readonly bool Loopback;
    public Fluxo(string entrada, Cadeia cadeia, bool loopback = false) { Entrada = entrada; Cadeia = cadeia; Loopback = loopback; }

    public IReadOnlyList<Destino> Destinos => destinos;
    public void DefinirDestinos(IEnumerable<Destino> d) => destinos = [.. d];
    public double UsoPct => AudioProc > 0 ? 100 * TempoProc / AudioProc : 0;

    /// <summary>ap = already found (cable switch: lookup done before the silence).</summary>
    public void Abrir(Aparelho? ap = null)
    {
        ap ??= Aparelhos.Achar(Loopback, Entrada) ?? throw new InvalidOperationException($"entrada não encontrada: {Entrada}");
        var dv = Aparelhos.Por(ap.Id);
        canaisDev = Loopback ? dv?.Canais == 8 ? 8 : 2 : dv?.Canais == 1 ? 1 : 2; taxaDev = dv?.Taxa ?? Taxa;   // the stream itself always comes at 48 kHz: PipeWire converts
        largura = canaisDev == 8 ? 8 : 2;
        anel = new(Taxa, largura);
        NomeReal = ap.Nome;
        vivo = true;
        th = new Thread(Laco) { IsBackground = true, Name = "fluxo", Priority = ThreadPriority.AboveNormal };
        th.Start();
        // Perdeu only fires for a stop FAH did not ask for (device gone); Fechar's own stop never does
        cap = Corrente.Gravar(Loopback ? "som do sistema" : "microfone", Loopback ? ap.Id + ".monitor" : ap.Id, Taxa, canaisDev, Chegou, () => AoPerder?.Invoke(null),
            pausou: Loopback ? Pausou : null, passivo: Loopback);
    }

    // 25/12: the cable stops when no program plays into it (nobody wakes up for silence). What is still inside the chain comes out at once, right
    // behind the last sound, so the end of a sound is never cut; the first new sound starts everything again.
    volatile bool pausar;
    void Pausou(bool sim) { ultimaChegada = 0; pausar = sim; if (sim) evento.Set(); else foreach (var d in destinos) d.Principal.Pausa = false; }

    void Esvaziar(float[] bruto, float[] buf, System.Diagnostics.Stopwatch sw)
    {
        pausar = false;
        foreach (var d in destinos) d.Principal.Pausa = true;
        for (int i = 0; i < 3 && vivo; i++)
        {
            Array.Clear(bruto); Array.Clear(buf);
            if (quietos > (long)SilencioMs * Taxa / 1000) Silencio(buf, Bloco); else if (anel.Canais == 8) ProcessarBloco8(bruto, buf, Bloco, sw); else ProcessarBloco(buf, Bloco, sw);
        }
    }

    /// <summary>Raised when the input stops by itself (device unplugged / invalidated). Handler must be cheap: capture thread.</summary>
    public Action<Exception?>? AoPerder;

    public void Fechar()
    {
        vivo = false; evento.Set();
        var c = cap; cap = null;
        try { c?.Dispose(); } catch { }
        th?.Join(2000);
    }

    public void Dispose() => Fechar();

    void Chegou(ReadOnlySpan<float> src)
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        if (ultimaChegada != 0) MaiorVaoMs = Math.Max(MaiorVaoMs, (agora - ultimaChegada) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        ultimaChegada = agora;
        int q = src.Length / canaisDev, L = largura;
        if (conv.Length < q * L) conv = new float[q * L];
        if (L == 8) src[..(q * 8)].CopyTo(conv); else Descer(src, conv, q, canaisDev);
        anel.Escrever(conv.AsSpan(0, q * L)); evento.Set();
    }

    /// <summary>Any channel count -> stereo. 7.1/5.1: L/R + 0.707·C + 0.5·LFE + 0.5·surrounds (Som 7.1 off; on, it gets the 8 channels).</summary>
    public static void Descer(ReadOnlySpan<float> src, Span<float> lr, int q, int ch)
    {
        if (ch == 2) { src[..(q * 2)].CopyTo(lr); return; }
        for (int i = 0; i < q; i++)
        {
            int b = i * ch;
            if (ch == 1) { lr[2 * i] = lr[2 * i + 1] = src[b]; continue; }
            float l = src[b], r = src[b + 1];
            if (ch >= 6)
            {
                float c = 0.707f * src[b + 2] + 0.5f * src[b + 3];
                l += c; r += c;
                for (int k = 4; k + 1 < ch; k += 2) { l += 0.5f * src[b + k]; r += 0.5f * src[b + k + 1]; }
            }
            lr[2 * i] = l; lr[2 * i + 1] = r;
        }
    }

    void Laco()
    {
        var buf = new float[Bloco * 2];
        var bruto = new float[Bloco * 8];
        var sw = new System.Diagnostics.Stopwatch();
        while (vivo)
        {
            evento.WaitOne(100);
            int q;
            var a = anel;
            if (a.Canais == 8) while (vivo && (q = a.Ler(bruto)) > 0) { if (Parado(bruto, q * 8)) Silencio(buf, q); else ProcessarBloco8(bruto, buf, q, sw); }
            else while (vivo && (q = a.Ler(buf)) > 0) { if (Parado(buf, q * 2)) Silencio(buf, q); else ProcessarBloco(buf, q, sw); }
            if (pausar) Esvaziar(bruto, buf, sw);
        }
    }

    /// <summary>Digital silence for this long (longer than any effect tail: reverb, convolution, limiter release) = the chain is skipped
    /// and zeros go out; the first sound brings it back in the same block. 0 = never skip. 02/12: idle CPU.</summary>
    public int SilencioMs = 6000;
    const float PisoSilencio = 1e-4f;   // -80 dBFS: inaudible even after an EQ boost, above nothing a cable adds on its own; held for SilencioMs before anything is skipped
    long quietos;                        // consecutive silent frames

    /// <summary>True when the input has been silent past the tail time: nothing to compute.</summary>
    bool Parado(ReadOnlySpan<float> x, int n)
    {
        if (SilencioMs <= 0) return false;
        for (int i = 0; i < n; i++) if (MathF.Abs(x[i]) > PisoSilencio) { quietos = 0; return false; }
        quietos += n / Math.Max(1, anel.Canais);
        return quietos > (long)SilencioMs * Taxa / 1000;
    }

    public long Pulados;                 // blocks skipped (silence), for the log / bench
    void Silencio(float[] buf, int q)
    {
        Pulados++;
        Array.Clear(buf, 0, q * 2);
        foreach (var e in EscutasCru) e(buf.AsSpan(0, q * 2));
        foreach (var d in destinos) d.Empurrar(buf.AsSpan(0, q * 2));
        foreach (var e in Escutas) e(buf.AsSpan(0, q * 2));
    }

    /// <summary>7.1 block (8 channels in <paramref name="bruto"/>) -> stereo in <paramref name="buf"/> -> hand out.</summary>
    public void ProcessarBloco8(float[] bruto, float[] buf, int q, System.Diagnostics.Stopwatch? sw = null)
    {
        sw ??= new(); sw.Restart();
        try { Cadeia.Processar8(bruto.AsSpan(0, q * 8), buf.AsSpan(0, q * 2), q); }
        catch { Erros++; }
        Contar(buf, q, sw);
    }

    /// <summary>Chain + hand out (also used by the offline tests).</summary>
    public void ProcessarBloco(float[] buf, int q, System.Diagnostics.Stopwatch? sw = null)
    {
        sw ??= new(); sw.Restart();
        foreach (var e in EscutasCru) e(buf.AsSpan(0, q * 2));
        try { Cadeia.Processar(buf.AsSpan(0, q * 2), q); }
        catch (Exception e) { Erros++; UltimoErro = e.ToString(); }
        Contar(buf, q, sw);
    }

    void Contar(float[] buf, int q, System.Diagnostics.Stopwatch sw)
    {
        double ms = sw.Elapsed.TotalMilliseconds;
        Blocos++; TempoProc += ms / 1000; AudioProc += q / (double)Taxa; PiorMs = Math.Max(PiorMs, ms);
        float pk = Pico;
        for (int i = 0; i < q * 2; i++) { float a = Math.Abs(buf[i]); if (a > pk) pk = a; }
        Pico = pk;
        foreach (var d in destinos) d.Empurrar(buf.AsSpan(0, q * 2));
        foreach (var e in Escutas) e(buf.AsSpan(0, q * 2));
    }
}
