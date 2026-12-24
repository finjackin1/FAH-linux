// Call programs skip FAH (user 31/10: Discord voice centered and dry, no 7.1 room). While FAH plays, the streams of each call program
// are kept on FAH's real output, so their sound never enters the cable. FAH off/exit = back to following the system default.
// A Mixer pin of the user wins. Crash: the guardian gives them back. Checked every 2 s and as soon as a new stream shows up.
using System.Text.Json;
using FAH.Audio;

namespace FAH;

sealed partial class Motor
{
    static readonly HashSet<string> Chamadas = new(StringComparer.OrdinalIgnoreCase) { "discord", "discordptb", "discordcanary", "vesktop", "vesktop.bin", "webcord", "legcord", "equibop",
        "teamspeak", "teamspeak3", "ts3client_linux_amd64", "ts3client_win64", "slack", "teams", "ms-teams", "teams-for-linux", "zoom", "skype", "skypeforlinux", "whatsapp", "whatsapp.root",
        "zapzap", "telegram", "telegram-desktop", "signal", "signal-desktop", "mumble" };
    static string ArqChamadas => Path.Combine(Base.Dados, "chamadas-presas.json");

    readonly Dictionary<uint, string> presas = [];               // stream -> device it was put on
    readonly Lock tChamadas = new();
    System.Threading.Timer? vigiaChamadas;
    int desligada;                                                // passes with FAH off (an output switch closes it for a moment)

    void VigiarChamadas() => vigiaChamadas = new(_ => Chamar(), null, 1000, 2000);

    /// <summary>"Limpar som das chamadas" needs a third cable line; not made on Linux (as on Windows without a third cable).</summary>
    public void StatusChamadasLimpas() => Enviar("chamadaslimpas", new { pode = false, linha = (string?)null });

    void Chamar()
    {
        if (PadraoSistema.Simulando || !tChamadas.TryEnter()) return;
        try
        {
            var nome = fluxo != null ? destinos.FirstOrDefault()?.NomeReal : null;
            if (nome == null) { if (++desligada >= 2) Soltar(); return; }
            desligada = 0;
            if (Aparelhos.Listar(true).FirstOrDefault(a => a.Nome == nome) is { } a2) Prender(a2);
        }
        catch (Exception e) { Log("chamadas: " + e.Message); }
        finally { tChamadas.Exit(); }
    }

    /// <summary>Ligar, right BEFORE the system default moves to the cable, so a call never goes through it.</summary>
    void PrenderChamadas(Aparelho saida)
    {
        if (PadraoSistema.Simulando) return;
        lock (tChamadas) try { desligada = 0; Prender(saida); } catch (Exception e) { Log("chamadas: " + e.Message); }
    }

    static IEnumerable<Sessao> DeChamada(HashSet<string> fixos) => Pulso.Agora.Sessoes.Where(s => s.Som && Chamadas.Contains(s.X) && !fixos.Contains(s.X));

    void Prender(Aparelho a)
    {
        var novos = new SortedSet<string>(); int antes = presas.Count; var vivos = new HashSet<uint>();
        foreach (var s in DeChamada(FixosSom()).ToList())
        {
            vivos.Add(s.Indice);
            if (presas.GetValueOrDefault(s.Indice) == a.Id) continue;
            if (Pulso.Mover(s, a.Id)) { presas[s.Indice] = a.Id; novos.Add(s.X); }
        }
        foreach (var k in presas.Keys.Where(k => !vivos.Contains(k)).ToList()) presas.Remove(k);       // closed, or pinned in the Mixer meanwhile
        if (novos.Count > 0) Log($"chamadas direto em {a.Nome} (fora do FAH): {string.Join(", ", novos)}");
        if (novos.Count > 0 || presas.Count != antes) Gravar();
    }

    HashSet<string> FixosSom()
    {
        lock (tEstado)
            try { return estado.TryGetValue("mixfixos", out var v) ? [.. (v.Deserialize<List<Fixo>>() ?? []).Where(f => f.Lado == "som").Select(f => f.X)] : []; }
            catch { return []; }
    }

    /// <summary>Back to following the system default (moving a stream to the default makes it follow again).</summary>
    void Soltar()
    {
        if (presas.Count == 0) return;
        if (PadraoSistema.Atual() is { } pad) foreach (var s in DeChamada(FixosSom()).ToList()) Pulso.Mover(s, pad);
        Log($"chamadas voltam ao padrão ({presas.Count})");
        presas.Clear(); Gravar();
    }

    void Gravar() { try { if (presas.Count == 0) File.Delete(ArqChamadas); else File.WriteAllText(ArqChamadas, JsonSerializer.Serialize(presas.Keys)); } catch { } }

    void PararChamadas()
    {
        vigiaChamadas?.Dispose();
        lock (tChamadas) Soltar();
    }

    static void SoltarChamadasOrfas()
    {
        if (!File.Exists(ArqChamadas)) return;
        var est = Base.LerEstado();
        HashSet<string> fixos = []; try { if (est.TryGetValue("mixfixos", out var v)) fixos = [.. (v.Deserialize<List<Fixo>>() ?? []).Where(f => f.Lado == "som").Select(f => f.X)]; } catch { }
        if (PadraoSistema.Atual() is { } pad) foreach (var s in DeChamada(fixos).ToList()) Pulso.Mover(s, pad);
        File.Delete(ArqChamadas);
        Base.Log("guardião soltou as chamadas");
    }
}
