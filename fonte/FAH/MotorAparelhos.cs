// Real device lost / back (user 17/12): nothing for the user to press.
// Real output or mic unplugged -> FAH moves to the one used before it (most recent first, like Windows' own "level" order:
// learn.microsoft.com/windows-hardware/drivers/audio/default-audio-endpoint-selection, "Level property"), else any real one.
// No real device at all -> the path pauses (no red banner, a short toast) and comes back by itself when one shows up
// (device events + the 30 s timer of the cable watcher call RecuperarAparelhos). The system changing the default by itself is
// already followed (MotorPadrao). A lost device that is still listed (driver blink) is retried once, never in a loop.
// 22/12 user: the output he picked by hand is kept apart from the one in use (Bluetooth speaker connects after FAH opens). A stand-in
// never overwrites it, and the sound goes back to it when it shows up. Same rule as WirePlumber's node.restore-default-targets:
// store only manual changes, restore when the available nodes change (pipewire.pages.freedesktop.org/wireplumber/daemon/configuration/settings.html).
using System.Text.Json;
using FAH.Audio;

namespace FAH;

sealed partial class Motor
{
    volatile bool somSemAparelho, micSemAparelho;          // path paused only for lack of a real device (never set by the user's own off)
    DateTime perdaSom = DateTime.MinValue, perdaMic = DateTime.MinValue;
    const int HistoricoMax = 8;
    const string ChaveEscolhida = "saidaEscolhida";
    volatile string? escolhidaFalhou;                      // picked output that did not open: not tried again until it leaves the list

    /// <summary>Output the user picked by hand (null = never picked).</summary>
    string? Escolhida { get { lock (tEstado) return estado.TryGetValue(ChaveEscolhida, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null; } }

    /// <summary>Playing on a stand-in and the picked output is listed again: the sound goes back to it (caller holds trava).</summary>
    void VoltarEscolhida()
    {
        if (fluxo == null || destinos.Count == 0 || Escolhida is not { } nome || Reais(true) is not { } reais) return;
        var a = reais.FirstOrDefault(x => x.Nome == nome);
        if (a == null) { escolhidaFalhou = null; return; }
        if (destinos[0].NomeReal == nome || escolhidaFalhou == nome) return;
        Log("a saída escolhida conectou: o som volta para " + nome);
        guarda.NovoOriginal(a.Id);
        Fechar();
        if (Ligar(true)) { Aviso($"{nome} conectou. O som voltou para ela."); return; }
        escolhidaFalhou = nome;
        Ligar(true);
    }

    /// <summary>Remember a real device as the one in use: state key ("saida"/"mic") + most-recent-first list (key + "Hist"). Caller holds tEstado and saves.</summary>
    void Lembrar(string chave, string nome)
    {
        var l = Historico(chave);
        l.Remove(nome); l.Insert(0, nome);
        if (l.Count > HistoricoMax) l.RemoveRange(HistoricoMax, l.Count - HistoricoMax);
        estado[chave] = JsonSerializer.SerializeToElement(nome);
        estado[chave + "Hist"] = JsonSerializer.SerializeToElement(l);
    }

    List<string> Historico(string chave)
    {
        lock (tEstado)
            return estado.TryGetValue(chave + "Hist", out var h) && h.ValueKind == JsonValueKind.Array
                ? [.. h.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)] : [];
    }

    /// <summary>Real devices that are listed now (null = could not list: caller must not conclude anything).</summary>
    static List<Aparelho>? Reais(bool saida)
    {
        try { return Aparelhos.Listar(saida).Where(a => !a.Virtual).ToList(); } catch { return null; }
    }

    /// <summary>Who takes over: the most recent device of the history that is still there, else the first real one.</summary>
    Aparelho? Substituto(bool saida, string perdido)
    {
        var reais = Reais(saida)?.Where(a => a.Nome != perdido).ToList();
        if (reais == null) return null;
        foreach (var n in Historico(saida ? "saida" : "mic"))
            if (reais.FirstOrDefault(a => a.Nome == n) is { } h) return h;
        return reais.FirstOrDefault();
    }

    /// <summary>The Som path's real output is gone (path already closed, caller holds trava).</summary>
    void SaidaPerdida(string perdido)
    {
        var reais = Reais(true);
        if (reais != null && reais.Any(a => a.Nome == perdido))
        {
            // still listed (driver blink, device reset): one retry on it, then the old behaviour (banner, click to retry)
            if ((DateTime.UtcNow - perdaSom).TotalSeconds > 15) { perdaSom = DateTime.UtcNow; Log("saída ainda existe, ligando de novo nela: " + perdido); Ligar(true); return; }
            guarda.Devolver();
            Falha("A saída de som parou de funcionar. Clique para tentar de novo.");
            return;
        }
        var sub = Substituto(true, perdido);
        if (sub == null)
        {
            guarda.Devolver();
            somSemAparelho = true; Erro = null; Status();
            Log("sem nenhuma saída de som real: o som espera um aparelho aparecer");
            Aviso("Sem saída de som. O FAH volta sozinho quando você conectar uma.");
            return;
        }
        Log($"saída {perdido} saiu: o FAH passa para {sub.Nome}");
        lock (tEstado) { Lembrar("saida", sub.Nome); Base.GravarEstado(estado); }
        guarda.NovoOriginal(sub.Id);
        if (Ligar(true)) Aviso($"{perdido} saiu. O som passou para {sub.Nome}.");
    }

    /// <summary>The Mic path's real mic is gone (caller holds trava, path still open: closed here).</summary>
    void MicPerdido(string perdido)
    {
        bool ouvia = leitorOuvir != null, ouviaSai = fluxoSai != null;
        FecharMic();
        var reais = Reais(false);
        if (reais != null && reais.Any(a => a.Nome == perdido))
        {
            if ((DateTime.UtcNow - perdaMic).TotalSeconds > 15)
            {
                perdaMic = DateTime.UtcNow; Log("microfone ainda existe, ligando de novo nele: " + perdido);
                LigarMic(true);
                if (ouvia) Ouvir(true);
                if (ouviaSai) OuvirSaida(true);
                return;
            }
            guardaMic.Devolver();
            FalhaMic("O microfone parou de funcionar. Clique para tentar de novo.");
            return;
        }
        var sub = Substituto(false, perdido);
        if (sub == null)
        {
            guardaMic.Devolver();
            micSemAparelho = true; ErroMic = null; StatusMic();
            Log("sem nenhum microfone real: o microfone espera um aparelho aparecer");
            Aviso("Sem microfone. O FAH volta sozinho quando você conectar um.");
            return;
        }
        Log($"microfone {perdido} saiu: o FAH passa para {sub.Nome}");
        lock (tEstado) { Lembrar("mic", sub.Nome); Base.GravarEstado(estado); }
        guardaMic.NovoOriginal(sub.Id);
        if (LigarMic(true))
        {
            if (ouvia) Ouvir(true);
            if (ouviaSai) OuvirSaida(true);
            Aviso($"{perdido} saiu. O microfone passou para {sub.Nome}.");
        }
    }

    /// <summary>Device event / 30 s timer (cable watcher thread): a path whose real device vanished without the audio callback
    /// firing yet, and a path paused for lack of a device that has one again. Steady PC = nothing listed unless a path is open.</summary>
    void RecuperarAparelhos()
    {
        if (encerrando) return;
        string? so = fluxo != null && destinos.Count > 0 ? destinos[0].NomeReal : null, mi = fluxoMic?.NomeReal;
        bool espSom = somSemAparelho && fluxo == null, espMic = micSemAparelho && fluxoMic == null;
        if (string.IsNullOrEmpty(so) && string.IsNullOrEmpty(mi) && !espSom && !espMic) return;
        // listed names right now; a missing one is confirmed once more (endpoints blink during driver updates)
        bool Sumiu(bool saida, string? nome)
        {
            if (string.IsNullOrEmpty(nome)) return false;
            if (Reais(saida) is not { } l || l.Any(a => a.Nome == nome)) return false;
            Thread.Sleep(1500);
            return Reais(saida) is { } l2 && !l2.Any(a => a.Nome == nome);
        }
        bool somSumiu = Sumiu(true, so), micSumiu = Sumiu(false, mi);
        if (encerrando) return;
        lock (trava)
        {
            if (encerrando) return;
            if (somSumiu && fluxo != null && destinos.Count > 0 && destinos[0].NomeReal == so) { Fechar(); SaidaPerdida(so!); }
            else if (espSom && fluxo == null && somSemAparelho && Reais(true) is { Count: > 0 }) { Log("voltou uma saída de som: ligando o som"); Ligar(); }
            if (micSumiu && fluxoMic != null && fluxoMic.NomeReal == mi) MicPerdido(mi!);
            else if (espMic && fluxoMic == null && micSemAparelho && Reais(false) is { Count: > 0 }) { Log("voltou um microfone: ligando o microfone"); LigarMic(); }
            VoltarEscolhida();
        }
    }
}
