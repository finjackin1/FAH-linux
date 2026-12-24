// Microfone module (Mic side): noise (UI "ruido"), voice changer ("voz") and the voice tools of the mic EQ screen ("vm").
// The mic EQ itself lives in the Equalizador .dll (key "eqmic"; its LIMIT/teto drive the mic limiter here). Switches: "ligado" {ruido, voz, eqmic}.
using System.Text.Json;
using FAH.Contrato;

namespace FAH.Microfone;

[ModuloFAH(Versao.Contrato)]
public sealed class Modulo : IModulo
{
    public readonly Mudo Mudo = new();
    public readonly Mono Mono = new();
    public readonly Corte Corte = new();
    public readonly Supressor Supressor = new();
    public readonly Portao Portao = new();
    public readonly Voz Voz = new();
    public readonly DeEsser DeEsser = new();
    public readonly Nivelador Nivelador = new();
    public readonly LimitadorMic Limitador = new();
    public readonly Medidor Medidor = new();
    public readonly Automatico Auto = new();
    IHost? host;
    Timer? relogio;
    bool onRuido = true, onVoz = true, onEq = true;
    JsonElement? voz, vm;

    public string Id => "mic";
    public string Nome => "Microfone";
    public IReadOnlyList<IEfeito> Efeitos { get; }

    public Modulo()
    {
        Efeitos = [Mudo, Mono, Corte, Auto, new Carrega(this), Portao, Voz, DeEsser, Nivelador, Limitador, Medidor];
        Nivelador.Prob = () => Supressor.Vad.Pronto && Supressor.Ligado ? Supressor.Vad.Prob : -1;
        Nivelador.Limitador = Limitador;
        Auto.Prob = () => Supressor.Vad.Pronto && Supressor.Ligado ? Supressor.Vad.Prob : -1;
        Supressor.Locutor.AoGravar = (pct, erro) => host?.Enviar("minhavoz", new { pct, erro, tem = Supressor.Locutor.TemPerfil });
    }

    /// <summary>Loads an extra model (cough / speaker) in the background the first time it is switched on; a failure = one log line + one notice.</summary>
    void Extra(bool quer, Func<bool> pronto, Func<string?> erro, Action carregar, string nome, ref int pedido)
    {
        if (!quer || pronto() || Interlocked.Exchange(ref pedido, 1) == 1) return;
        Task.Run(() => { carregar(); if (erro() is { } e) { host?.Log($"{nome}: {e}"); host?.Enviar("micextra", new { nome, erro = e }); } else host?.Log($"{nome}: modelo pronto"); });
    }
    int pedTosse, pedVoz;

    /// <summary>Speech signal of the noise tools for the strong gain: AI voice gate, else level gate, else none (-1).</summary>
    int SinalFala() => Supressor.Portao && Supressor.Ligado && Supressor.Erro == null ? (Supressor.Aberto ? 1 : 0) : Portao.Ligado ? (Portao.Aberto ? 1 : 0) : -1;

    /// <summary>"Está falando" for other features (ducking): voice chain running in the last 200 ms, not muted, speech signal (or level) on.</summary>
    public bool Falando
    {
        get
        {
            if (Mudo.Ativo || Environment.TickCount64 - Medidor.Tique > 200) return false;
            int s = SinalFala();
            return s < 0 ? Medidor.RmsDb > -50 : s == 1 && (Nivelador.Fala || Medidor.RmsDb > -50);
        }
    }

    public void Iniciar(IHost h)
    {
        host = h;
        Supressor.Locutor.Arquivo = Path.Combine(h.PastaDados("mic"), "minha-voz.bin");
        // voice level for the mic screens, only while the mic path runs
        float ultPico = -1; int tique = 0; string ultEstado = "";
        relogio = new Timer(_ =>
        {
            // live check: one log line each time the noise switches change (voice running)
            Ajustar();
            if (++tique % 10 == 0 && Medidor.Pico > 0)
            {
                var e = $"ruído={Supressor.Ligado} portão={Portao.Ligado} portão-voz={Supressor.Portao} agc2={Nivelador.Ligado} tosse={Supressor.Tosse.Ligado}/{(Supressor.Tosse.Pronto ? "pronto" : "nao")}";
                if (e != ultEstado) { ultEstado = e; host?.Log($"mic: {e}; supressor {Supressor.Estado}"); }
                if (Supressor.Ligado) host?.Enviar("micauto", Situacao());
            }
            var pk = Medidor.Pico; Medidor.Pico = 0;
            if (pk == 0 && ultPico == 0) return;
            ultPico = pk;
            host?.Enviar("micvoz", new { rms = Math.Round(Medidor.RmsDb, 1), pico = Math.Round(pk, 3), ganho = Math.Round(Nivelador.GanhoDb + Nivelador.VolumeDb, 1), aberto = Supressor.Portao ? Supressor.Aberto : Portao.Aberto, fala = Falando,
                ia = Supressor.Erro == null ? null : "O cancelamento com IA não abriu: " + Supressor.Erro });
        }, null, 1000, 100);
    }

    public bool Receber(string chave, JsonElement v)
    {
        switch (chave)
        {
            case "ligado":
                onRuido = Flag(v, "ruido", true); onVoz = Flag(v, "voz", true); onEq = Flag(v, "eqmic", true);
                Aplicar(); return false;                 // shared key
            case "micmudo": Mudo.Ligado = v.ValueKind == JsonValueKind.True; return true;
            case "micsegura": Mudo.Segurado = v.ValueKind == JsonValueKind.True; return true;   // held key, never saved
            case "minhavoz":   // {acao:"gravar"} enroll; {acao:"?"} status
                if (v.ValueKind == JsonValueKind.Object && v.TryGetProperty("acao", out var ac) && ac.GetString() == "gravar")
                {
                    Supressor.Locutor.Carregar();
                    if (Supressor.Locutor.Erro is { } er) host?.Enviar("minhavoz", new { pct = -1, erro = "O reconhecimento de voz não abriu neste PC.", tem = false });
                    else Supressor.Locutor.Gravar();
                }
                else host?.Enviar("minhavoz", new { pct = Supressor.Locutor.TemPerfil ? 100 : 0, erro = (string?)null, tem = Supressor.Locutor.TemPerfil || File.Exists(Supressor.Locutor.Arquivo ?? "") });
                return true;
            case "voz": voz = v.Clone(); Aplicar(); return true;
            case "vm": vm = v.Clone(); Aplicar(); return true;
            case "eqmic":
                Limitador.TetoDb = Bool(v, "limit", true) && Num(v, "teto", -1) < 0 ? (float)Math.Max(-30, Num(v, "teto", -1)) : -1;
                return true;
        }
        return false;
    }

    static bool Flag(JsonElement v, string k, bool pad) =>
        v.ValueKind != JsonValueKind.Object || !v.TryGetProperty(k, out var x) ? pad : x.ValueKind == JsonValueKind.True || (x.ValueKind == JsonValueKind.Number && x.GetDouble() != 0);
    static double Num(JsonElement? v, string k, double pad) =>
        v is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Number && double.IsFinite(x.GetDouble()) ? x.GetDouble() : pad;
    /// <summary>0..100 slider -> 0..1 (08/11 stress test: an out-of-range estado.json value stuck NaN in voz/nivel).</summary>
    static float Pct(JsonElement? v, string k, double pad) => (float)Math.Clamp(Num(v, k, pad) / 100, 0, 1);
    static bool Bool(JsonElement? v, string k, bool pad) => v is { ValueKind: JsonValueKind.Object } o ? Flag(o, k, pad) : pad;

    /// <summary>UI state -> effects. Defaults = the screens' defaults.</summary>
    public void Aplicar()
    {
        bool ru = onRuido, eqv = onEq;
        // 11/12 one switch "Cancelar ruído" (user 10/12: only on/off): DPDFNet cleaning + room echo + voice gate + cough/throat/sneeze/sniff
        // cut with laughs and sighs kept + AGC2 leveler, always together. Off = straight through (only the safety limiter).
        // Old saved keys (ruido {forca, lim, soltar, eco, tosse, sovoz}, reforco, vm comp/ganho/alvo) are ignored.
        Supressor.Ligado = ru;
        Nivelador.Ligado = ru;
        Supressor.Portao = ru && Supressor.Erro == null;
        Portao.Ligado = ru && Supressor.Erro != null;          // the model failed on this PC: the level gate is the fallback
        Auto.Ligado = ru;
        Supressor.Tosse.Ligado = ru;
        Supressor.TosseAtrasoMs = AtrasoMs;
        Supressor.Locutor.Ligado = false;                      // "Só a minha voz" left the screen 05/12
        Ajustar();
        Extra(Supressor.Tosse.Ligado, () => Supressor.Tosse.Pronto, () => Supressor.Tosse.Erro, Supressor.Tosse.Carregar, "tosse", ref pedTosse);
        Extra(Supressor.Locutor.Ligado, () => Supressor.Locutor.Pronto, () => Supressor.Locutor.Erro, Supressor.Locutor.Carregar, "minha voz", ref pedVoz);

        Voz.Tom = (float)Math.Clamp(Num(voz, "tom", 0), -12, 12);
        Voz.Timbre = (float)Math.Clamp(Num(voz, "tim", 0), -100, 100);
        Voz.Robo = Pct(voz, "rob", 0); Voz.Eco = Pct(voz, "eco", 0); Voz.Radio = Pct(voz, "rad", 0);
        Voz.Mix = Pct(voz, "mix", 100);
        Voz.Ligado = onVoz;

        Corte.Ligado = eqv && Bool(vm, "corte", true);
        DeEsser.Forca = eqv ? Pct(vm, "sss", 40) : 0;
    }

    public void Parar() { relogio?.Dispose(); Supressor.Dispose(); }

    /// <summary>Extra output delay so a cough is cut from its start and a laugh is let through from its start (ms).</summary>
    public static int AtrasoMs = 100;

    /// <summary>Measured room -> settings (timer, every 100 ms; bench calls it itself). The model has no strength cap and the voice
    /// gate uses Silero's own defaults (Supressor); what still follows the room: the fallback level gate (model failed on this PC),
    /// the dry share of laughs/sighs (SNR). 11/12: no separate room-echo stage any more: DPDFNet takes the reverb tail itself and the
    /// old TiraEco on top of it cut word ends in a 0.7 s room (bench fimpalavra: last 50 ms -15.6 dB with it, -10.6 without; DFN3 had -11.6).</summary>
    public void Ajustar()
    {
        if (!onRuido) return;
        float snr = float.IsNaN(Auto.VozDb) ? 22 : Auto.VozDb - Auto.PisoDb;
        float a = Math.Clamp((snr - 10) / 20, 0, 1);
        Portao.SoltarMs = (int)(200 + 100 * a);
        Portao.Limite = 0.5f - 0.25f * a;
        // during a laugh the model's cut is mostly undone (it thins laughs: ESC-50 laughs -16 dB with the model only, -3 dB fully dry):
        // all dry in a quiet room, 60 % dry in a noisy one (the room's noise comes back with the laugh)
        Supressor.RisoSeco = 0.6f + 0.4f * a;
    }

    /// <summary>What the automatic part is doing now (UI line, log).</summary>
    public object Situacao() => new
    {
        piso = Math.Round(Auto.PisoDb, 1), voz = float.IsNaN(Auto.VozDb) ? (double?)null : Math.Round(Auto.VozDb, 1),
        ganho = Math.Round(Nivelador.GanhoDb + Nivelador.VolumeDb, 1), t60 = float.IsNaN(Auto.T60) ? (double?)null : Math.Round(Auto.T60, 2),
        tosses = Supressor.Tosse.Cortes, risos = Supressor.Tosse.Risos
    };

    /// <summary>Suppressor slot: the model loads in the background the first time it is needed (voice passes dry meanwhile).</summary>
    sealed class Carrega(Modulo m) : IEfeitoEtapa
    {
        int pedido;
        public string Id => m.Supressor.Id;
        public Lado Lado => Lado.Mic;
        public int Posicao => m.Supressor.Posicao;
        public string? Etapa => "ruido";
        public int AtrasoQuadros => m.Supressor.AtrasoQuadros;
        public void Preparar(int taxa) => m.Supressor.Preparar(taxa);
        public void Processar(Span<float> lr, int q)
        {
            if (m.Supressor.Ligado && Interlocked.Exchange(ref pedido, 1) == 0)
                Task.Run(() => { m.Supressor.Carregar(); if (m.Supressor.Erro != null) { m.host?.Log("supressor: " + m.Supressor.Erro); m.Aplicar(); } });
            m.Supressor.Processar(lr, q);
        }
    }
}
