// 04/12 programs with a Som EQ preset (eq-presets.js "Trocar sozinho com programas"): which of them are open, oldest first.
// Peace activates a configuration "when a program starts" (sourceforge.net/p/peace-equalizer-apo-extension/wiki) and G HUB keeps a
// game's profile "when the Game/Application is running" and goes back after; the page uses the newest open one and goes back to the
// sound before when it closes. Process names only (no window/focus hooks), every 2 s and only while there is at least one rule.
using System.Diagnostics;

namespace FAH;

sealed class VigiaProgramas : IDisposable
{
    readonly System.Threading.Timer relogio;
    readonly object trava = new();
    HashSet<string> regras = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> abertos = [];
    int olhando;
    public Action<string[]>? AoMudar;

    public VigiaProgramas() => relogio = new(_ => Olhar());

    public string[] Abertos { get { lock (trava) return [.. abertos]; } }

    /// <summary>Process names (no ".exe", any case) that have a preset. Empty = stop looking.</summary>
    public void Regras(IEnumerable<string> r)
    {
        var novo = new HashSet<string>(r, StringComparer.OrdinalIgnoreCase);
        lock (trava) { if (novo.SetEquals(regras)) return; regras = novo; }
        relogio.Change(0, novo.Count > 0 ? 2000 : Timeout.Infinite);   // no rules: one last look empties the list
    }

    void Olhar()
    {
        if (Interlocked.Exchange(ref olhando, 1) == 1) return;
        try
        {
            HashSet<string> r; lock (trava) r = regras;
            var vivos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (r.Count > 0)
                foreach (var p in Audio.Programas.Processos())
                    if (Audio.Programas.DoProcesso(p) is { Length: > 0 } x && r.Contains(x)) vivos.Add(x.ToLowerInvariant());
            string[]? mudou = null;
            lock (trava)
            {
                int n = abertos.RemoveAll(x => !vivos.Contains(x));
                foreach (var v in vivos) if (!abertos.Contains(v)) { abertos.Add(v); n++; }
                if (n > 0) mudou = [.. abertos];
            }
            if (mudou != null) AoMudar?.Invoke(mudou);
        }
        catch (Exception e) { Base.Log("programas: " + e.Message); }
        finally { Volatile.Write(ref olhando, 0); }
    }

    public void Dispose() => relogio.Dispose();
}
