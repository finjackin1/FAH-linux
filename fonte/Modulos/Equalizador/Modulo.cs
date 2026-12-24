// Equalizer module: Som side = UI state "eq2" (ui\modulos\equalizador.js) -> EQ + tone + limiter;
// Mic side = "eqmic" (ui\modulos\equalizador-mic.js) -> same EQ + tone on the voice (the mic chain has its own limiter).
using System.Text.Json;
using FAH.Contrato;

namespace FAH.Equalizador;

[ModuloFAH(Versao.Contrato)]
public sealed class Modulo : IModulo
{
    // graphic bands of the approved screen (10 bands)
    public static readonly double[] Hz = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    readonly Equalizador eq = new();
    readonly Limitador lim = new();
    readonly Equalizador eqMic = new();
    IHost? host;

    public string Id => "eq";
    public string Nome => "Equalizador";
    public IReadOnlyList<IEfeito> Efeitos { get; }

    public Modulo() => Efeitos = [new Efeito("eq", 40, eq.MudarTaxa, eq.Processar, pre: () => preSom), new Efeito("limit", 95, t => lim.Preparar(t), lim.Processar),
        new Efeito("eqmic", 40, eqMic.MudarTaxa, eqMic.Processar, Lado.Mic, () => preMic)];

    // overall preamp in use (same rule as Ganho in Filtros.cs), for the host's analyzer
    double preSom, preMic;
    static double Pre(Ajuste a) => (a.Ligado ? a.Preamp : 0) + Math.Min(a.CorrecaoPre, 0);

    public Equalizador Eq => eq;
    public Equalizador EqMic => eqMic;
    public Limitador Limitador => lim;

    public void Iniciar(IHost h) => host = h;

    // module switch: only the mic EQ has one (UI "ligado".eqmic). The Som EQ has none since 04/12 (0 / flat = off), so an old
    // saved "ligado".eq = false is ignored
    bool micOn = true;
    (Ajuste aj, bool limite, double teto) ultimo = (new Ajuste { Ligado = false, TomLigado = false }, false, -1);
    Ajuste? ultimoMic;

    public bool Receber(string chave, JsonElement v)
    {
        if (chave == "ligado")
        {
            micOn = !v.TryGetProperty("eqmic", out var xm) || xm.ValueKind == JsonValueKind.True || (xm.ValueKind == JsonValueKind.Number && xm.GetDouble() != 0);
            Aplicar();
            return false;                       // shared key
        }
        if (chave == "ab")
        {
            var (lado, off) = LerAB(v);
            if (lado == "mic") offMic = off; else if (lado == "som") offSom = off; else return false;
            Aplicar();
            return false;                       // shared key (Espacial / Microfone take their items too)
        }
        if (chave == "eqmic") { ultimoMic = Ler(v).Item1; Aplicar(); return false; }   // shared: the mic module takes LIMIT/teto for its limiter
        if (chave != "eq2") return false;
        ultimo = Ler(v);
        Aplicar();
        return true;
    }

    void Aplicar()
    {
        var som = Sem(ultimo.aj, offSom);
        eq.Definir(som); preSom = Pre(som);
        lim.TetoDb = ultimo.teto; lim.Ligado = ultimo.limite;
        var voz = micOn && ultimoMic != null ? Sem(ultimoMic, offMic) : new Ajuste { Ligado = false, TomLigado = false };
        eqMic.Definir(voz); preMic = Pre(voz);
    }

    // A/B hold (key "ab", never saved): items bypassed while the button is held; an item already off stays off
    IReadOnlySet<string> offSom = new HashSet<string>(), offMic = new HashSet<string>();

    static Ajuste Sem(Ajuste a, IReadOnlySet<string> off) => off.Count == 0 ? a : a with
    {
        Bandas = off.Contains("equ") ? [] : a.Bandas,   // B drops the EQ bands only: the preamp stays (user 15/12), so the loudness is the same on A and B
        TomLigado = a.TomLigado && !off.Contains("tone"),
        Correcao = off.Contains("autoeq") ? [] : a.Correcao,
        CorrecaoPre = off.Contains("autoeq") ? 0 : a.CorrecaoPre,
    };

    /// <summary>"ab" {lado, off: [ids]} -> side + set of ids.</summary>
    public static (string? lado, IReadOnlySet<string> off) LerAB(JsonElement v)
    {
        var s = new HashSet<string>();
        string? lado = v.ValueKind == JsonValueKind.Object && v.TryGetProperty("lado", out var l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;
        if (v.ValueKind == JsonValueKind.Object && v.TryGetProperty("off", out var o) && o.ValueKind == JsonValueKind.Array)
            foreach (var x in o.EnumerateArray()) if (x.ValueKind == JsonValueKind.String) s.Add(x.GetString()!);
        return (lado, s);
    }

    /// <summary>UI state -> engine settings. Fields: modo, equ, tone, limit, pre, g[], bass, treble, teto, bandas[{t,f,g,q,on}].</summary>
    public static (Ajuste, bool limite, double teto) Ler(JsonElement v)
    {
        bool B(string k, bool pad) => v.TryGetProperty(k, out var x) ? x.ValueKind == JsonValueKind.True || (x.ValueKind == JsonValueKind.Number && x.GetDouble() != 0) : pad;
        double N(JsonElement o, string k, double pad = 0) => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(k, out var x) ? Fin(x, pad) : pad;
        // 08/11 stress test: a value far outside the screen ranges (bad estado.json) blew the filters up -> wide clamps, valid values untouched
        static double Fin(JsonElement x, double pad) => x.ValueKind == JsonValueKind.Number && double.IsFinite(x.GetDouble()) ? x.GetDouble() : pad;
        static double Db(double g) => Math.Clamp(g, -30, 30);
        static double Hzc(double f) => Math.Clamp(f, 10, 22000);
        static double Qc(double q) => Math.Clamp(q, 0.05, 20);
        static string? Txt(JsonElement o, string k) => o.ValueKind == JsonValueKind.Object && o.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
        var bandas = new List<Banda>();
        bool grafico = Txt(v, "modo") != "param";
        if (grafico && v.TryGetProperty("g", out var g) && g.ValueKind == JsonValueKind.Array)
        {
            double q = Ajuste.QGrafico(Hz.Length); int i = 0;
            foreach (var x in g.EnumerateArray()) { if (i < Hz.Length) bandas.Add(new(Tipo.PassaFaixa, Hz[i], q, Db(Fin(x, 0)))); i++; }
        }
        else if (!grafico && v.TryGetProperty("bandas", out var bs) && bs.ValueKind == JsonValueKind.Array)
            foreach (var b in bs.EnumerateArray())
            {
                var t = Txt(b, "t") ?? "pico";
                var tipo = t switch { "grave" => Tipo.PratGrave, "agudo" => Tipo.PratAguda, "pb" => Tipo.PassaBaixa, "pa" => Tipo.PassaAlta, _ => Tipo.Pico };
                bool on = b.ValueKind != JsonValueKind.Object || !b.TryGetProperty("on", out var o) || o.ValueKind == JsonValueKind.True || (o.ValueKind == JsonValueKind.Number && o.GetDouble() != 0);
                bandas.Add(new(tipo, Hzc(N(b, "f", 1000)), Qc(N(b, "q", 1)), Db(N(b, "g")), Canais.Ambos, on));
            }
        // autoeq: {nome, fonte, on, pre, b:[[type, Hz, Q, dB]]} = headphone correction, own preamp
        var corr = new List<Banda>(); double corrPre = 0;
        if (v.TryGetProperty("autoeq", out var aq) && aq.ValueKind == JsonValueKind.Object && aq.TryGetProperty("on", out var aon) && aon.ValueKind == JsonValueKind.True
            && aq.TryGetProperty("b", out var ab) && ab.ValueKind == JsonValueKind.Array)
        {
            corrPre = Db(N(aq, "pre"));
            foreach (var b in ab.EnumerateArray())
            {
                if (b.ValueKind != JsonValueKind.Array || b.GetArrayLength() < 4) continue;
                var tipo = (b[0].ValueKind == JsonValueKind.String ? b[0].GetString() : null) switch { "grave" => Tipo.PratGrave, "agudo" => Tipo.PratAguda, "pico" => Tipo.Pico, _ => (Tipo?)null };
                if (tipo is { } t) corr.Add(new(t, Hzc(Fin(b[1], 1000)), Qc(Fin(b[2], 1)), Db(Fin(b[3], 0))));
            }
        }
        var aj = new Ajuste { Ligado = B("equ", true), Preamp = Math.Clamp(N(v, "pre"), -24, 24), TomLigado = B("tone", true), Graves = Math.Clamp(N(v, "bass"), -15, 15), Agudos = Math.Clamp(N(v, "treble"), -15, 15), Bandas = bandas, Correcao = corr, CorrecaoPre = corrPre };
        double teto = Math.Clamp(N(v, "teto", -1), -30, 0);
        return (aj, B("limit", true) && teto < 0, teto);   // no switch any more: ceiling at 0 dB = off ("limit" only in old states)
    }

    sealed class Efeito(string id, int pos, Action<int> preparar, SpanAcao proc, Lado lado = Lado.Som, Func<double>? pre = null) : IEfeitoGanho
    {
        public double PreDb => pre?.Invoke() ?? 0;
        public string Id => id;
        public Lado Lado => lado;
        public int Posicao => pos;
        public void Preparar(int taxa) => preparar(taxa);
        public void Processar(Span<float> lr, int quadros) => proc(lr, quadros);
    }

    delegate void SpanAcao(Span<float> lr, int quadros);
}
