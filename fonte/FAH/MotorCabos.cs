// FAH's own cables and everything that follows the sound server: state for the cable screen, a lost path coming back by itself,
// volume keys (they move the system default = the cable) kept equal to the real output, devices plugged / unplugged.
using FAH.Audio;

namespace FAH;

sealed partial class Motor
{
    /// <summary>Som cable while the path is on.</summary>
    public Cabo? Cabo { get; private set; }
    System.Threading.Timer? vigiaCabos, relMudou;
    volatile bool caboCaiu, micCaiu;                       // path closed because its cable vanished: opened again as soon as the server is back
    string aparelhosAntes = "", sessoesAntes = "";

    /// <summary>Start: what a session that died left behind (defaults on the cable, the cables themselves).</summary>
    void LimparRestos()
    {
        try
        {
            if (guarda.Devolver()) Log("saída padrão devolvida (a última sessão caiu)");
            if (guardaMic.Devolver()) Log("microfone padrão devolvido (a última sessão caiu)");
            Cabos.TirarSom(); Cabos.TirarMic();
        }
        catch (Exception e) { Log("limpar restos: " + e.Message); }
    }

    void VigiarCabos()
    {
        relMudou = new(_ => { try { Conferir(); } catch (Exception e) { Log("aparelhos: " + e.Message); } }, null, Timeout.Infinite, Timeout.Infinite);
        vigiaCabos = new(_ => relMudou?.Change(0, Timeout.Infinite), null, 30000, 30000);
        Pulso.Mudou += ServidorMudou;
    }

    /// <summary>Server event (Pulso thread, bursts joined): cheap checks here, the work goes to the timers.</summary>
    void ServidorMudou()
    {
        if (encerrando) return;
        var r = Pulso.Agora;
        VerPadrao(r);
        IgualarVolume(r);
        VolumesBypass(r);
        var d = string.Join("|", r.Disps.Where(x => !x.Monitor).Select(x => x.Id)); var s = string.Join("|", r.Sessoes.Where(x => x.Som).Select(x => x.Indice));
        try
        {
            if (d != aparelhosAntes) { aparelhosAntes = d; relMudou?.Change(700, Timeout.Infinite); }
            // a program opened a new stream (next track, new tab): copies and call programs follow now, not on the next tick
            if (s != sessoesAntes) { sessoesAntes = s; relInj?.Change(0, 1500); relClone?.Change(0, 1500); vigiaChamadas?.Change(0, 2000); }
        }
        catch (ObjectDisposedException) { }
    }

    void Conferir()
    {
        if (encerrando) return;
        if (caboCaiu || micCaiu)
        {
            if (Pulso.Garantir() && Reais(true) is { Count: > 0 })
            {
                if (caboCaiu && Ligar(true)) Log("cabo do som voltou");
                if (micCaiu && LigarMic(true)) Log("cabo do microfone voltou");
            }
            if ((caboCaiu || micCaiu) && !encerrando) relMudou?.Change(2000, Timeout.Infinite);
        }
        RecuperarAparelhos();
        CaboStatus();
    }

    // ---- volume keys / KDE volume: they act on the default output, which is the cable while FAH is on. The cable's sound is recorded before
    // its volume, so its number is copied to the real output (and back: Mixer, headphone wheel).
    // 24/12 (user: "o volume diminui 1 ou 2 sozinho"): a Bluetooth speaker keeps the volume in 127 steps and reports it back rounded
    // (70 % -> 88/127 = 69.29 %); copied to the cable, that lowered the user's number. A small change that sits on that scale = the
    // speaker's rounding: the user's number stays. Its own buttons (bigger steps) and whole numbers (Mixer, KDE) still count.
    (float V, bool M) volCabo, volReal; string volDe = "";
    readonly Dictionary<string, (float V, bool M)> volPedido = [];      // Bluetooth output -> the user's number (it also reports on reconnecting)
    readonly Lock tVol = new();
    const float EcoMax = .025f;

    static bool Eco(Disp real, (float V, bool M) pedido)
    {
        float k = real.Vol * 127;
        return real.Id.StartsWith("bluez_output.") && real.Mudo == pedido.M && k is > .5f and < 126.5f && Math.Abs(k - MathF.Round(k)) < .005f && Math.Abs(real.Vol - pedido.V) <= EcoMax;
    }

    void IgualarVolume(Retrato r) { lock (tVol) Igualar(r); }

    void Igualar(Retrato r)
    {
        var real = fluxo != null && destinos.FirstOrDefault() is { } ds ? r.Disps.FirstOrDefault(d => d.Saida && d.Nome == ds.NomeReal) : null;
        var cabo = r.Disps.FirstOrDefault(d => d.Id == Cabos.Som);
        if (real == null || cabo == null) { volDe = ""; return; }
        static bool Dif((float V, bool M) a, (float V, bool M) b) => a.M != b.M || Math.Abs(a.V - b.V) > .002f;
        (float V, bool M) c = (cabo.Vol, cabo.Mudo), q = (real.Vol, real.Mudo);
        if (volDe != real.Id)    // just opened: the real output rules
        {
            volDe = real.Id; volReal = q; volCabo = volPedido.TryGetValue(real.Id, out var p) && Eco(real, p) ? p : q;
            volPedido[real.Id] = volCabo; Copiar(volCabo, cabo); return;
        }
        if (Dif(q, volReal) && Eco(real, volCabo)) volReal = q;
        if (Dif(q, volReal)) { volReal = volCabo = q; if (Dif(q, c)) Copiar(q, cabo); }
        else if (Dif(c, volCabo)) { volReal = volCabo = c; if (Dif(q, c)) Copiar(c, real); }
        volPedido[real.Id] = volCabo;
        static void Copiar((float V, bool M) v, Disp d) { if (Math.Abs(d.Vol - v.V) > .002f) Pulso.Volume(d, v.V); if (d.Mudo != v.M) Pulso.Mudo(d, v.M); }
    }

    // ---- cable screen
    string ultimoCabo = "";
    public void CaboStatus()
    {
        bool ok = Pulso.Garantir(); var estado = ok ? "achou" : "servico";
        if (estado != ultimoCabo) { ultimoCabo = estado; if (!ok) Log("o servidor de som não respondeu"); }
        Enviar("cabo", new { estado, marca = "Cabo do FAH", nome = "FAH Som", desativados = Array.Empty<string>(), vac = true });
    }

    /// <summary>"Verificar de novo": a path that fell comes back; one the user turned off stays off.</summary>
    public void RefazerCabo()
    {
        Pulso.Ler(); CaboStatus();
        if (caboCaiu || Erro != null) Ligar();
        if (micCaiu || ErroMic != null) LigarMic();
        Cabo71Status(); StatusMic();
    }

    /// <summary>"Jogos e filmes mandam 7.1": the cable is always 8 channels; off = FAH folds them to stereo.</summary>
    public void Cabo71(bool on)
    {
        lock (tEstado) { estado["cabo71liga"] = System.Text.Json.JsonSerializer.SerializeToElement(on); Base.GravarEstado(estado); }
        Som.Estereo = !on;
        Cabo71Status();
    }

    public void Cabo71Status() => Enviar("cabo71", new { on = true, canais = 8 });

    /// <summary>Guardian (FAH died): defaults back, cables gone, call programs following the default again.</summary>
    static void LimparOrfaos()
    {
        if (new PadraoSistema(Path.Combine(Base.Dados, "padrao-original.json")).Devolver()) Base.Log("guardião devolveu a saída padrão");
        if (new PadraoSistema(Path.Combine(Base.Dados, "padrao-mic-original.json"), false).Devolver()) Base.Log("guardião devolveu o microfone padrão");
        Cabos.TirarSom(); Cabos.TirarMic();
        SoltarChamadasOrfas();
    }
}
