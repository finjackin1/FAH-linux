// Mixer engine ("Mesa de som"): real devices (volume/mute/format, L/R peaks), programs making sound (streams),
// per-program volume/mute = the system's own stream volume (same numbers as the KDE mixer) and pin (= the program's streams kept on a device).
// Runs on its own thread ONLY while the Mixer screen is visible. Program shows after 0.3 s of sound, leaves after 8 s of silence.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace FAH.Audio;

public sealed record Fixo(string X, string N, string Lado, string Aparelho);   // program key, shown name, som|mic, device name

public sealed class Mesa
{
    const float Limiar = 0.001f;
    /// <summary>Linear level used instead of mute/0 while a copy of the program has its own volume (the copy carries the stream volume and
    /// multiplies back by 1/level). PisoV = the same level as a system volume (cubic).</summary>
    public const float Piso = 1e-5f;
    static readonly float PisoV = MathF.Round(MathF.Cbrt(Piso) * 65536) / 65536;
    static float Linear(float v) => v * v * v;
    const double Entra = 0.3, Sai = 8;

    /// <summary>Snapshot changed (devices, defaults, volumes, programs in the row) -> UI "mixer".</summary>
    public Action<object>? AoMudar;
    /// <summary>Levels every 100 ms -> UI "mixniv".</summary>
    public Action<object>? AoNivel;
    /// <summary>Name of the device FAH plays to while on (system default is the cable then); null = FAH off.</summary>
    public Func<string?>? SaidaFah;
    /// <summary>Real mic FAH records while its mic path is on (system default = the cable then): shown as the mic default.</summary>
    public Func<string?>? MicFah;
    /// <summary>Id of the play side of FAH's mic cable (voice + programs sent into the mic): the mic default's meter shows it.</summary>
    public Func<string?>? CaboMicFah;
    /// <summary>Pins changed (UI saves them).</summary>
    public Action<List<Fixo>>? AoFixar;
    public Action<string>? Log;
    public List<Fixo> Fixos = [];
    /// <summary>File that remembers the devices FAH turned off (card + profile to give back).</summary>
    public string ArqDesligados = "";
    readonly Dictionary<string, string> icos = [];          // key -> data URI ("" = none); kept for the run so pinned programs keep it after closing

    readonly ConcurrentQueue<Action> fila = new();
    readonly AutoResetEvent acorda = new(false);
    volatile bool visivel;
    Thread? fio;

    /// <summary>Device off: Placa = card name, Perfil = the card profile that had it.</summary>
    sealed record Fora(string Id, string Nome, string Lado, string Placa, string Perfil);
    /// <summary>Told to the UI when a turn-off / turn-on fails (plain sentence).</summary>
    public Action<string>? Aviso;
    sealed class Prog { public string N = ""; public double Ini, Ult = -99; public bool Visivel; public float Nivel; }

    volatile List<Disp> devs = [];
    volatile List<Sessao> sess = [];
    readonly Dictionary<string, Prog> progs = [];           // "lado:key"
    readonly HashSet<(bool, uint)> aplicados = [];          // streams that already got their pin
    readonly Stopwatch rel = Stopwatch.StartNew();
    string ultimo = "";

    static string LadoDe(bool som) => som ? "som" : "mic";

    public void Mostrar(bool on) { visivel = on; if (on) Fio(); ultimo = ""; acorda.Set(); }

    /// <summary>A copy with its own volume needs the floor held, and pins their new streams, even with the Mixer closed.</summary>
    public void Vigiar() { Pulso.Mudou += () => { if (fio != null || Fixos.Count > 0) { Fio(); Fazer(() => { Enumerar(); if (visivel) Instantaneo(); }); } }; if (HaCopias?.Invoke() == true) Fio(); }

    /// <summary>A copy started/stopped or changed its volume: hold or release the floor now.</summary>
    public void Acordar() { Fio(); acorda.Set(); }

    void Fio() { lock (fila) { if (fio != null) return; fio = new Thread(Laco) { IsBackground = true, Name = "mesa" }; fio.Start(); } }

    /// <summary>Commands from the UI run on the mixer thread.</summary>
    public void Fazer(Action a) { fila.Enqueue(a); acorda.Set(); }

    void Laco()
    {
        int volta = 0;
        while (true)
        {
            if (!visivel)
            {
                SoltarMedidores(); progs.Clear();
                while (!visivel)
                {
                    bool copias = HaCopias?.Invoke() == true;
                    acorda.WaitOne(copias ? 100 : presos ? 2000 : Timeout.Infinite); Comandos();
                    if (!visivel && (copias || presos)) try { Enumerar(); Pisos(); } catch (Exception e) { Log?.Invoke("mixer: " + e.Message); }
                }
                volta = 0;
            }
            Comandos();
            try
            {
                if (volta++ % 10 == 0) { Enumerar(); Instantaneo(); Medir(); }
                Niveis();
            }
            catch (Exception e) { Log?.Invoke("mixer: " + e.Message); volta = 0; }
            acorda.WaitOne(100);
        }
    }

    void Comandos() { while (fila.TryDequeue(out var a)) { try { a(); } catch (Exception e) { Log?.Invoke("mixer: " + e.Message); } } }

    // ---- meters: one peak-only stream per device / program, open only while the Mixer shows
    sealed class Medidor { public Corrente? C; public float L, R; public bool Morto; }
    readonly Dictionary<string, Medidor> meds = [];
    readonly Dictionary<string, double> recusou = [];       // key -> when it failed: retried after 10 s
    readonly HashSet<string> abrindo = [];

    void SoltarMedidores() { foreach (var m in meds.Values) m.C?.Dispose(); meds.Clear(); recusou.Clear(); }

    void Medir()
    {
        var quer = new Dictionary<string, (string? Fonte, uint? Sessao, int Canais)>();
        string? cabo = CaboMicFah?.Invoke();
        foreach (var d in devs.Where(d => !d.Virtual)) quer["d:" + d.Id] = (d.Saida ? d.Id + ".monitor" : d.Id, null, d.Canais == 1 ? 1 : 2);
        if (cabo != null) quer["c:"] = (cabo + ".monitor", null, 2);
        foreach (var s in sess.Where(s => s.Som)) quer["s:" + s.Indice] = (null, s.Indice, 1);
        foreach (var k in meds.Keys.Where(k => !quer.ContainsKey(k) || meds[k].Morto).ToList()) { meds[k].C?.Dispose(); meds.Remove(k); }
        foreach (var (k, q) in quer.Where(q => !meds.ContainsKey(q.Key) && !abrindo.Contains(q.Key) && !(recusou.TryGetValue(q.Key, out var t) && Agora - t < 10)))
        {
            // each opens on its own thread: a program's stream that never plays (screen reader's voice) only answers with an error after 30 s,
            // and the whole Mixer used to wait for it with no device on the screen
            var m = new Medidor(); int n = q.Canais; abrindo.Add(k);
            new Thread(() =>
            {
                string? erro = null;
                try
                {
                    m.C = Corrente.Gravar("medidor", q.Fonte, 25, n, p =>
                    {
                        for (int i = 0; i + n <= p.Length; i += n) { m.L = Math.Max(m.L, Math.Abs(p[i])); m.R = Math.Max(m.R, Math.Abs(p[i + n - 1])); }
                    }, () => m.Morto = true, q.Sessao, pico: true);
                }
                catch (Exception e) { erro = e.Message; }
                Fazer(() =>
                {
                    abrindo.Remove(k);
                    if (erro != null) { if (!recusou.ContainsKey(k)) Log?.Invoke("mixer: medidor: " + erro); recusou[k] = Agora; }
                    else if (visivel) { meds[k] = m; recusou.Remove(k); }
                    else m.C!.Dispose();
                });
            }) { IsBackground = true, Name = "medidor" }.Start();
        }
    }

    (float L, float R) Nivel(string k) { if (!meds.TryGetValue(k, out var m)) return (0, 0); var r = (m.L, m.R); m.L = m.R = 0; return r; }

    void Enumerar()
    {
        var r = Pulso.Agora;
        devs = [.. r.Disps.Where(d => !d.Monitor && d.Id != "auto_null")]; sess = r.Sessoes;
        foreach (var s in sess)
        {
            var k = LadoDe(s.Som) + ":" + s.X;
            if (!icos.ContainsKey(s.X)) icos[s.X] = Programas.Icone(s.X, s.Icone) ?? "";
            if (!progs.TryGetValue(k, out var p)) progs[k] = p = new Prog { N = Programas.Nome(s.X, s.App) };
        }
        foreach (var k in logico.Keys.Where(k => !sess.Any(s => s.Som && s.Indice == k)).ToList()) logico.Remove(k);
        aplicados.RemoveWhere(a => !sess.Any(s => (s.Som, s.Indice) == a));
        foreach (var s in sess) Reaplicar(s);
        foreach (var k in progs.Keys.ToList()) if (!sess.Any(s => LadoDe(s.Som) + ":" + s.X == k)) progs.Remove(k);
    }

    string Ico(string x) => icos.TryGetValue(x, out var i) ? i : icos[x] = Programas.Icone(x) ?? "";

    /// <summary>A new stream of a pinned program goes to its device, once.</summary>
    void Reaplicar(Sessao s)
    {
        var f = Fixos.FirstOrDefault(f => f.X == s.X && f.Lado == LadoDe(s.Som));
        if (f == null) return;
        var d = devs.FirstOrDefault(d => d.Saida == s.Som && d.Nome == f.Aparelho);
        if (d == null || !aplicados.Add((s.Som, s.Indice))) return;
        if (s.Disp != d.Indice && !Pulso.Mover(s, d.Id)) Log?.Invoke($"fixar {s.X}: o sistema não moveu o som dele");
    }

    // ---- floor: a copy with its own volume must keep hearing its program while the original is muted/at 0.
    // Logical volume (what the user set, what the Mixer shows) is kept per stream; the physical one is the floor form of it while
    // Independente(x): muted/0 -> Piso unmuted, the copy multiplies back by 1/physical (Sessao). Anything else = changed outside FAH.
    /// <summary>key -> a live copy of its sound has its own volume (not following, not muted, above 0).</summary>
    public Func<string, bool>? Independente;
    /// <summary>Any copy (device or mic) running with its own volume: the hidden loop keeps a fast pass.</summary>
    public Func<bool>? HaCopias;
    /// <summary>key -> (physical volume, physical mute, logical volume, logical mute) of its playing stream, linear; any thread.</summary>
    public readonly ConcurrentDictionary<string, (float Qf, bool Mf, float Ql, bool Ml)> Sessao = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<uint, (float Q, bool M)> logico = [];

    bool Indep(Sessao s) => s.Som && Independente?.Invoke(s.X) == true;
    static (float Q, bool M) Forma((float Q, bool M) l, bool indep) => indep ? (l.M ? PisoV : Math.Max(l.Q, PisoV), false) : l;
    static bool Igual((float Q, bool M) a, (float Q, bool M) b) => a.M == b.M && Math.Abs(a.Q - b.Q) <= .002f;

    (float Q, bool M) Ler(Sessao s)
    {
        (float Q, bool M) f = (s.Vol, s.Mudo);
        if (!s.Som) return f;
        if (logico.TryGetValue(s.Indice, out var l) && (Igual(f, Forma(l, true)) || Igual(f, Forma(l, false)))) return l;
        return logico[s.Indice] = f;
    }

    void Escrever(Sessao s, float? q, bool? m)
    {
        var l = Ler(s); l = (q ?? l.Q, m ?? l.M);
        if (s.Som) logico[s.Indice] = l;
        var f = Forma(l, Indep(s));
        if (Math.Abs(s.Vol - f.Q) > 1e-5f) Pulso.Volume(s, f.Q);
        if (s.Mudo != f.M) Pulso.Mudo(s, f.M);
    }

    bool presos;                                            // some stream is at its floor form now (a pass must release it)
    void Pisos()
    {
        bool pr = false;
        foreach (var s in sess) if (s.Som)
        {
            var l = Ler(s); var f = Forma(l, Indep(s)); pr |= f != l;
            if (s.Mudo != f.M || Math.Abs(s.Vol - f.Q) > (f.Q < .05f ? 1e-5f : .002f)) Escrever(s, null, null);
        }
        presos = pr;
        Publicar();
    }

    void Publicar()
    {
        var feitos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in sess.Where(s => s.Som).OrderBy(s => s.Parada))
            if (feitos.Add(s.X)) { var l = Ler(s); Sessao[s.X] = (Linear(s.Vol), s.Mudo, Linear(l.Q), l.M); }
        foreach (var k in Sessao.Keys) if (!feitos.Contains(k)) Sessao.TryRemove(k, out _);
    }

    /// <summary>FAH closing: streams held at the floor get their real volume/mute back (the system remembers it per program).</summary>
    public void SoltarPisos(int ms = 1500)
    {
        Independente = null;
        if (fio == null) return;
        var t = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Fazer(() => { foreach (var s in sess) if (s.Som) Escrever(s, null, null); t.TrySetResult(); });
        t.Task.Wait(ms);
    }

    double Agora => rel.Elapsed.TotalSeconds;

    void Niveis()
    {
        double t = Agora;
        var dn = devs.Where(d => !d.Virtual).ToDictionary(d => d.Id, d => Nivel("d:" + d.Id)); var cab = Nivel("c:");
        foreach (var p in progs.Values) p.Nivel = 0;
        foreach (var s in sess)
            if (progs.TryGetValue(LadoDe(s.Som) + ":" + s.X, out var p))
                // a program recording a mic hears what that mic hears
                p.Nivel = Math.Max(p.Nivel, s.Som ? Nivel("s:" + s.Indice).L : s.Parada ? 0 : devs.FirstOrDefault(d => d.Indice == s.Disp && !d.Saida) is { } m ? (m.Id == Cabos.MicCapta ? cab.L : dn.GetValueOrDefault(m.Id).L) : 0);
        bool mudou = false;
        // a muted program with an open stream stays in the row: it can always be unmuted here
        var calados = sess.Where(s => !s.Parada && Ler(s).M).Select(s => LadoDe(s.Som) + ":" + s.X).ToHashSet();
        foreach (var (k, p) in progs)
        {
            if (p.Nivel > Limiar) { if (t - p.Ult > 1) p.Ini = t; p.Ult = t; if (!p.Visivel && t - p.Ini >= Entra) { p.Visivel = true; mudou = true; } }
            else if (calados.Contains(k)) { p.Ult = t; if (!p.Visivel) { p.Visivel = true; mudou = true; } }
            else if (p.Visivel && t - p.Ult > Sai) { p.Visivel = false; mudou = true; }
        }
        // the mic FAH records: show what the call hears (processed voice + programs sent into the mic) = its cable's play side
        string? fahM = MicFah?.Invoke();
        if (fahM != null) foreach (var m in devs.Where(x => !x.Saida && !x.Virtual && x.Nome == fahM)) dn[m.Id] = (Math.Max(cab.L, cab.R), Math.Max(cab.L, cab.R));
        AoNivel?.Invoke(new { d = dn.ToDictionary(k => k.Key, k => new[] { MathF.Round(k.Value.L, 3), MathF.Round(k.Value.R, 3) }), a = progs.ToDictionary(k => k.Key, k => MathF.Round(k.Value.Nivel, 3)) });
        Pisos();
        if (mudou) Instantaneo();
    }

    /// <summary>The program's volume exactly as the system mixer holds it: the stream playing now, else any. aberto = false: no stream.</summary>
    (int v, bool m, bool aberto) VolProg(string lado, string x)
    {
        foreach (var s in sess.Where(s => LadoDe(s.Som) == lado && s.X == x).OrderBy(s => s.Parada)) { var (q, mq) = Ler(s); return (Pct(q), mq, true); }
        return (100, false, false);
    }
    static int Pct(float v) => (int)Math.Round(Math.Clamp(v, 0, 1) * 100);

    void Instantaneo()
    {
        string? fah = SaidaFah?.Invoke(), fahM = MicFah?.Invoke();
        object Lado(string lado) => devs.Where(d => LadoDe(d.Saida) == lado && !d.Virtual).Select(d => new
        {
            id = d.Id, n = d.Nome, t = d.Saida ? "Saída" : "Microfone", ic = d.Saida ? "fone" : "mic", p = EmUso(d, fah, fahM) ? 1 : 0,
            f = $"{d.Bits} bits · {d.Taxa / 1000.0:0.###} kHz".Replace('.', ','), c = d.Canais switch { 1 => "Mono", 2 => "Estéreo", 6 => "5.1", 8 => "7.1", var n => n + " canais" },
            vol = Pct(d.Vol), m = d.Mudo ? 1 : 0,
            fixos = Fixos.Where(x => x.Lado == lado && x.Aparelho == d.Nome).Select(x => { var (v, mm, ab) = VolProg(lado, x.X); return new { x = x.X, n = x.N, lado, v, m = mm ? 1 : 0, fechado = ab ? 0 : 1, ic = Ico(x.X) }; }).ToList(),
        }).ToList();
        var soltos = progs.Where(k => k.Value.Visivel).Select(k => (lado: k.Key[..3], x: k.Key[4..], k.Value.N))
            .Where(p => !Fixos.Any(f => f.X == p.x && f.Lado == p.lado))
            .Select(p => { var (v, m, _) = VolProg(p.lado, p.x); return new { p.x, n = p.N, p.lado, v, m = m ? 1 : 0, ic = Ico(p.x) }; }).ToList();
        var off = Desligados().Where(o => !devs.Any(d => d.Id == o.Id)).Select(o => new { id = o.Id, n = o.Nome, lado = o.Lado }).ToList();
        var snap = new { som = Lado("som"), mic = Lado("mic"), soltos, fah = fah != null, fahMic = fahM != null, off };
        var j = JsonSerializer.Serialize(snap);
        if (j == ultimo) return;
        ultimo = j; AoMudar?.Invoke(snap);
    }

    /// <summary>The device FAH plays/records on (or the system default while FAH is off): the one shown as the default.</summary>
    static bool EmUso(Disp d, string? fah, string? fahM) => d.Saida ? (fah != null ? d.Nome == fah : d.Id == PadraoSistema.Atual(true)) : fahM != null ? d.Nome == fahM : d.Id == PadraoSistema.Atual(false);

    List<Fora> Desligados() { try { return JsonSerializer.Deserialize<List<Fora>>(File.ReadAllText(ArqDesligados)) ?? []; } catch { return []; } }

    /// <summary>Turns a device off / on through its card's profile (the KDE sound settings do the same): same profile without that side,
    /// and back to the one it had. The device in use is never turned off: the sound or the mic would vanish under it.</summary>
    public void Desativar(string id, bool desativar) => Fazer(() =>
    {
        var l = Desligados(); bool ok = false;
        if (desativar)
        {
            var d = devs.FirstOrDefault(d => d.Id == id); if (d == null) return;
            if (EmUso(d, SaidaFah?.Invoke(), MicFah?.Invoke()) || d.Virtual) { Aviso?.Invoke("Este aparelho está em uso: escolha outro como padrão antes de desativar."); return; }
            if (Pulso.Agora.Placas.FirstOrDefault(p => p.Indice == d.Placa) is { } pl)
            {
                var resto = string.Join("+", pl.Ativo.Split('+').Where(x => !x.StartsWith(d.Saida ? "output:" : "input:"))); if (resto == "") resto = "off";
                if (pl.Perfis.Any(p => p.Nome == resto) && Pulso.PorPerfil(pl.Indice, resto))
                {
                    ok = true; l.RemoveAll(o => o.Id == id); l.Add(new(id, d.Nome, LadoDe(d.Saida), pl.Nome, pl.Ativo));
                }
            }
        }
        else if (l.FirstOrDefault(o => o.Id == id) is { } o && Pulso.Agora.Placas.FirstOrDefault(p => p.Nome == o.Placa) is { } pl)
        {
            // the other side of the same card may still be off: only this side comes back
            string meu = o.Lado == "som" ? "output:" : "input:", outro = o.Lado == "som" ? "input:" : "output:";
            var partes = o.Perfil.Split('+').Where(x => x.StartsWith(meu)).Concat(pl.Ativo.Split('+').Where(x => x.StartsWith(outro))).OrderByDescending(x => x.StartsWith("output:"));
            var alvo = string.Join("+", partes); if (!pl.Perfis.Any(p => p.Nome == alvo)) alvo = o.Perfil;
            if (ok = Pulso.PorPerfil(pl.Indice, alvo)) l.Remove(o);
        }
        if (!ok) { Log?.Invoke($"mixer: {(desativar ? "desativar" : "ativar")} {id}: a placa não tem esse modo"); Aviso?.Invoke(desativar ? "Não deu para desativar só este aparelho." : "Não deu para ativar este aparelho."); return; }
        File.WriteAllText(ArqDesligados, JsonSerializer.Serialize(l));
        ultimo = ""; Enumerar(); Instantaneo();
        Task.Delay(700).ContinueWith(_ => Fazer(() => { Enumerar(); Instantaneo(); }));
    });

    // ---- commands (called through Fazer)
    Disp? Achar(string id) => devs.FirstOrDefault(d => d.Id == id);

    public void Volume(string id, int vol) => Fazer(() => { if (Achar(id) is { } d) Pulso.Volume(d, Math.Clamp(vol, 0, 100) / 100f); });
    public void Mudo(string id, bool m) => Fazer(() => { if (Achar(id) is { } d) Pulso.Mudo(d, m); Instantaneo(); });

    /// <summary>Volume / mute of a program, written to every stream it has.</summary>
    public void VolumePrograma(string lado, string x, int? vol, bool? m) => Fazer(() =>
    {
        if (!visivel) Enumerar();
        float? q = vol is { } v ? Math.Clamp(v, 0, 100) / 100f : null;
        foreach (var s in sess.Where(s => LadoDe(s.Som) == lado && s.X == x)) Escrever(s, q, m);
        Publicar();
        if (m != null) Instantaneo();
    });

    /// <summary>Pin a program to a device (id) or give it back to the default (id null). Its streams switch now.</summary>
    public void Fixar(string lado, string x, string n, string? id) => Fazer(() =>
    {
        var d = id == null ? null : Achar(id);
        Fixos.RemoveAll(f => f.X == x && f.Lado == lado);
        if (d != null) Fixos.Add(new Fixo(x, n, lado, d.Nome));
        var alvo = d?.Id ?? PadraoSistema.Atual(lado == "som");                  // moving to the default = follows it again
        if (alvo != null)
            foreach (var s in sess.Where(s => LadoDe(s.Som) == lado && s.X == x)) { aplicados.Add((s.Som, s.Indice)); if (!Pulso.Mover(s, alvo)) Log?.Invoke($"fixar {x}: o sistema não moveu o som dele"); }
        if (progs.TryGetValue(lado + ":" + x, out var p) && d == null) { p.Visivel = true; p.Ult = Agora; }   // back in the row at once
        AoFixar?.Invoke(Fixos);
        Instantaneo();
    });
}
