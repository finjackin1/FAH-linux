// Windows default watch (31/10, user): while FAH runs, the Windows defaults stay on its cables (sound = Line 1, mic = Line 2).
// The user picks another default in Windows -> that device becomes FAH's real output / real mic and Windows goes back to the cable.
// Another virtual device picked -> Windows goes back to the cable, FAH's device unchanged. FAH path off = left alone.
using FAH.Audio;

namespace FAH;

sealed partial class Motor
{
    System.Threading.Timer? relSom, relMicP;
    volatile string? novoSom, novoMic;
    volatile bool encerrando;                      // set first on exit: nothing may switch a default back to the cable after that

    /// <summary>Start watching (after the paths are up; events before that are ignored anyway).</summary>
    void VigiarPadrao()
    {
        relSom = new(_ => Tratar(true), null, Timeout.Infinite, Timeout.Infinite);
        relMicP = new(_ => Tratar(false), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Server event: a default that is not FAH's cable while its path is on. The switch runs 400 ms later.</summary>
    void VerPadrao(Retrato r)
    {
        if (PadraoSistema.Simulando) return;
        try
        {
            if (fluxo != null && r.PadraoSaida != "" && r.PadraoSaida != Cabos.Som && r.PadraoSaida != novoSom) { novoSom = r.PadraoSaida; relSom?.Change(400, Timeout.Infinite); }
            else if (r.PadraoSaida == Cabos.Som) novoSom = null;
            if (fluxoMic != null && r.PadraoEntrada != "" && r.PadraoEntrada != Cabos.MicCapta && r.PadraoEntrada != novoMic) { novoMic = r.PadraoEntrada; relMicP?.Change(400, Timeout.Infinite); }
            else if (r.PadraoEntrada == Cabos.MicCapta) novoMic = null;
        }
        catch (ObjectDisposedException) { }                    // exit disposed the timers between the check and the call
    }

    void PararVigiaPadrao()
    {
        encerrando = true;
        Pulso.Mudou -= ServidorMudou;
        relSom?.Dispose(); relMicP?.Dispose(); vigiaCabos?.Dispose(); relMudou?.Dispose();
    }

    void Tratar(bool som)
    {
        try
        {
            var id = som ? novoSom : novoMic;
            if (encerrando) return;
            string? cabo = som ? (fluxo != null ? Cabo?.Tocar.Id : null) : caboMic?.Captar.Id;
            if (cabo == null) return;                                     // path off
            // its cable vanished (server restart, device list blinking) = the lost-path code handles it, nobody chose a new default
            if (!Aparelhos.Listar(som).Any(x => x.Id == cabo)) return;
            if (id == null || id == cabo || PadraoSistema.Atual(som) != id || Aparelhos.Listar(som).FirstOrDefault(x => x.Id == id) is not { } a) return;
            if (a.Virtual)
            {
                lock (trava)
                {
                    // re-check under the lock: Desligar/exit may have given the default back meanwhile
                    string? ainda = som ? (fluxo != null ? Cabo?.Tocar.Id : null) : caboMic?.Captar.Id;
                    if (encerrando || ainda != cabo) return;
                    PadraoSistema.Definir(cabo, som);
                }
                Log($"padrão do sistema ({(som ? "som" : "microfone")}) foi para {a.Nome}: voltou para o cabo do FAH");
                return;
            }
            Log($"padrão do sistema ({(som ? "som" : "microfone")}) trocado para {a.Nome}: vira o aparelho do FAH, o sistema volta para o cabo");
            TrocarPadrao(!som, a.Id);
            if (som) Status(); else StatusMic();
        }
        catch (Exception e) { Log("padrão mudou: " + e.Message); }
    }
}
