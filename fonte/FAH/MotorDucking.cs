// "Abaixar o resto ao falar" (ducking): while you speak, the other programs' sound goes down by X dB, back up after you stop.
// Own thread (50 ms tick), apart from the Mixer thread. Never touches FAH, call programs (editable list) or muted streams.
// Safety: the volume each stream had is kept in memory AND in usuario/dados/ducking.json while anything is lowered; it is put back on
// release, on switch-off, on exit, and on the next start if FAH died with streams still down. A user change during the dip wins:
// that stream is let go and never written again in this dip. System volumes are cubic: factor g (linear) = cbrt(g) on them.
using System.Text.Json;
using FAH.Audio;

namespace FAH;

sealed class Ducking : IDisposable
{
    public static readonly string[] ForaPadrao = ["Discord", "Vesktop", "Teams", "Zoom", "Telegram", "WhatsApp"];
    const int TiqueMs = 50, FalaMinMs = 150, SilencioMs = 800;
    readonly string arquivo;
    readonly Func<bool> falando;
    readonly Action<string> log;
    readonly Thread th;
    volatile bool vivo = true;
    readonly AutoResetEvent acorda = new(false);   // switched off = the thread sleeps until switched on (no 50 ms tick)
    // settings (any thread)
    volatile bool ligado;
    volatile float alvoDb = -12;
    volatile string[] fora = ForaPadrao;
    /// <summary>Extra test filter: when set, only streams of these programs are touched (tests never touch the user's programs).</summary>
    public static readonly string? So = Environment.GetEnvironmentVariable("FAH_SO_PROGRAMA");
    // thread state
    sealed class Alvo { public uint Id, Pid; public string Exe = ""; public float Base, Escrito; }
    readonly Dictionary<uint, Alvo> alvos = [];
    readonly HashSet<uint> soltos = [];            // streams the user moved during this dip
    float g = 1;                                   // current factor
    bool abaixado;
    int falaMs, silMs, desdeLista;

    public Ducking(string arquivo, Func<bool> falando, Action<string> log)
    {
        this.arquivo = arquivo; this.falando = falando; this.log = log;
        th = new Thread(Laco) { IsBackground = true, Name = "ducking" };
        th.Start();
    }

    public void Configurar(bool on, float db, string[]? foraLista)
    {
        alvoDb = Math.Clamp(db, -40, -1);
        if (foraLista != null) fora = foraLista;
        ligado = on; acorda.Set();
    }

    static IEnumerable<Sessao> Sessoes() => Pulso.Agora.Sessoes.Where(s => s.Som && (So == null || s.X == So));

    void Laco()
    {
        try { RestaurarArquivo(); } catch (Exception e) { log("ducking: início: " + e.Message); }
        while (vivo)
        {
            if (ligado || abaixado || alvos.Count > 0) Thread.Sleep(TiqueMs); else { acorda.WaitOne(); falaMs = silMs = 0; }
            try { Passo(); } catch (Exception e) { log("ducking: " + e.Message); }
        }
        try { Soltar(); } catch (Exception e) { log("ducking: saída: " + e.Message); }
    }

    void Passo()
    {
        bool fala = ligado && falando();
        if (fala) { falaMs += TiqueMs; silMs = 0; } else { silMs += TiqueMs; falaMs = 0; }
        if (!ligado) { if (abaixado || alvos.Count > 0) Soltar(); return; }
        if (!abaixado && falaMs >= FalaMinMs) { abaixado = true; soltos.Clear(); desdeLista = 1000; }   // 1000 = list on this very tick
        else if (abaixado && silMs >= SilencioMs) abaixado = false;
        float alvo = abaixado ? MathF.Pow(10, alvoDb / 20) : 1;
        if (alvo == g && !abaixado) { if (alvos.Count > 0) Limpar(); return; }
        // ramp: down in ~150 ms, up in ~500 ms (in dB, so it sounds even)
        float gDb = 20 * MathF.Log10(g), aDb = 20 * MathF.Log10(alvo), passoDb = alvo < g ? 40f * TiqueMs / 150 : 40f * TiqueMs / 500;
        gDb = gDb > aDb ? Math.Max(aDb, gDb - passoDb) : Math.Min(aDb, gDb + passoDb);
        g = Math.Abs(gDb - aDb) < 0.01f ? alvo : MathF.Pow(10, gDb / 20);
        if (abaixado && (desdeLista += TiqueMs) >= 1000) { Listar(); desdeLista = 0; }   // programs that started sound mid-dip
        Aplicar();
        if (!abaixado && g >= 1) Limpar();
    }

    /// <summary>Takes in the streams playing now that may be lowered; saves the file if the set grew.</summary>
    void Listar()
    {
        bool novo = false; var foraAgora = fora;
        foreach (var s in Sessoes())
        {
            if (alvos.ContainsKey(s.Indice) || soltos.Contains(s.Indice) || s.Mudo) continue;
            if (foraAgora.Any(f => s.X.Contains(f, StringComparison.OrdinalIgnoreCase) || s.App.Contains(f, StringComparison.OrdinalIgnoreCase))) continue;
            alvos[s.Indice] = new Alvo { Id = s.Indice, Pid = s.Pid, Exe = s.X, Base = s.Vol, Escrito = s.Vol }; novo = true;
        }
        if (novo) Gravar();
    }

    void Aplicar()
    {
        if (alvos.Count == 0) return;
        bool saiu = false; float k = MathF.Cbrt(g); var agora = Sessoes().ToDictionary(s => s.Indice);
        foreach (var a in alvos.Values.ToList())
        {
            if (!agora.TryGetValue(a.Id, out var s)) { alvos.Remove(a.Id); saiu = true; continue; }           // stream gone
            if (Math.Abs(s.Vol - a.Escrito) > 0.01f || s.Mudo) { alvos.Remove(a.Id); soltos.Add(a.Id); saiu = true; continue; }   // moved by the user: that value stays
            float v = Math.Clamp(a.Base * k, 0, 1.5f);
            if (Math.Abs(v - s.Vol) > 1e-4f) Pulso.Volume(s, v);
            a.Escrito = v;
        }
        if (saiu) Gravar();
    }

    /// <summary>Everything back to its own volume now (switch-off / exit).</summary>
    void Soltar()
    {
        abaixado = false; g = 1;
        if (alvos.Count > 0) foreach (var s in Sessoes()) if (alvos.TryGetValue(s.Indice, out var a) && Math.Abs(s.Vol - a.Escrito) <= 0.01f) Pulso.Volume(s, a.Base);
        Limpar();
    }

    void Limpar()
    {
        alvos.Clear(); soltos.Clear(); g = 1;
        try { if (File.Exists(arquivo)) File.Delete(arquivo); } catch { }
    }

    sealed record Linha(uint Id, uint Pid, string Exe, float Base, float Fator);

    void Gravar()
    {
        try
        {
            if (alvos.Count == 0) { if (File.Exists(arquivo)) File.Delete(arquivo); return; }
            float f = MathF.Pow(10, alvoDb / 60);           // cubic
            var tmp = arquivo + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(alvos.Values.Select(a => new Linha(a.Id, a.Pid, a.Exe, a.Base, f)).ToList()));
            File.Move(tmp, arquivo, true);
        }
        catch (Exception e) { log("ducking: arquivo: " + e.Message); }
    }

    /// <summary>Start: a file left by a crash = streams may still be down. Each one still alive and still inside the dip goes back.</summary>
    void RestaurarArquivo()
    {
        if (!File.Exists(arquivo)) return;
        List<Linha>? lst = null;
        try { lst = JsonSerializer.Deserialize<List<Linha>>(File.ReadAllText(arquivo)); } catch { }
        int feitos = 0;
        foreach (var s in Sessoes())
            if (lst?.FirstOrDefault(l => l.Id == s.Indice && l.Exe == s.X) is { } l && s.Vol < l.Base - 0.005f && s.Vol >= l.Base * l.Fator - 0.02f) { Pulso.Volume(s, l.Base); feitos++; }
        try { File.Delete(arquivo); } catch { }
        log($"ducking: volumes devolvidos após queda ({feitos} de {lst?.Count ?? 0})");
    }

    public void Dispose()
    {
        vivo = false; acorda.Set();
        th.Join(2000);
    }
}
