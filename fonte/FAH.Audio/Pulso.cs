// PipeWire through its PulseAudio server (libpulse): the Linux side of everything WASAPI did on Windows.
// Pulso = control connection (devices, programs, volumes, defaults, cables) with a snapshot kept fresh by server events;
// Corrente = one audio stream (record or play, float 32) on a second connection, so a slow listing never delays the audio.
// Struct offsets: printed by a C program with offsetof (libpulse 17, x86-64).
using System.Runtime.InteropServices;
using System.Text;

namespace FAH.Audio;

/// <summary>Sink or source. Vol = 0..1 as the system mixer shows it (cubic); linear gain = Vol^3.</summary>
public sealed class Disp
{
    public uint Indice, Placa = uint.MaxValue;
    public string Id = "", Nome = "";
    public bool Saida, Monitor, Mudo;
    public int Taxa, Canais, Bits;
    public float Vol = 1;
    public bool Virtual => Id.StartsWith("fah_");
}

/// <summary>One program stream (playing = Som, recording = mic).</summary>
public sealed class Sessao
{
    public uint Indice, Disp, Pid;
    public bool Som, Mudo, Parada;                    // Parada = corked (paused)
    public string Binario = "", App = "", Icone = "", Midia = "";
    public int Canais = 2;
    public float Vol = 1;
    public string X = "";                             // program key (Programas.Chave)
}

public sealed record Perfil(string Nome, int Saidas, int Entradas, bool Pode);
public sealed record Placa(uint Indice, string Nome, string Ativo, List<Perfil> Perfis);
public sealed record Retrato(List<Disp> Disps, List<Sessao> Sessoes, List<Placa> Placas, string PadraoSaida, string PadraoEntrada);

public static unsafe class Pulso
{
    const string L = "libpulse.so.0";
    public static Action<string>? Log;
    /// <summary>Something changed on the server (worker thread, bursts joined).</summary>
    public static event Action? Mudou;
    static readonly object trava = new();
    static IntPtr laco, ctx;
    static volatile Retrato retrato = new([], [], [], "", "");
    static readonly AutoResetEvent sujo = new(false);
    static Thread? fio;

    public static Retrato Agora { get { Garantir(); return retrato; } }

    static bool Pronto => ctx != IntPtr.Zero && pa_context_get_state(ctx) == 4;

    /// <summary>Connected (again, if the sound server restarted); false = server down.</summary>
    public static bool Garantir()
    {
        lock (trava)
        {
            if (laco != IntPtr.Zero) { pa_threaded_mainloop_lock(laco); bool ok = Pronto; pa_threaded_mainloop_unlock(laco); if (ok) return true; Fechar(); }
            if (!Conectar("FAH", out laco, out ctx)) { Fechar(); return false; }
            pa_threaded_mainloop_lock(laco);
            pa_context_set_subscribe_callback(ctx, &Evento, IntPtr.Zero);
            Solta(pa_context_subscribe(ctx, 0x1 | 0x2 | 0x4 | 0x8 | 0x80 | 0x200, null, IntPtr.Zero));   // sink, source, sink input, source output, server, card
            pa_threaded_mainloop_unlock(laco);
            Ler();
            if (fio == null) { fio = new Thread(Vigia) { IsBackground = true, Name = "pulso" }; fio.Start(); }
            return true;
        }
    }

    internal static bool Conectar(string nome, out IntPtr laco, out IntPtr ctx)
    {
        laco = pa_threaded_mainloop_new();
        var pl = pa_proplist_new();
        pa_proplist_sets(pl, "application.name", nome); pa_proplist_sets(pl, "application.icon_name", "fah"); pa_proplist_sets(pl, "application.id", "io.github.finjackin1.FAH");
        ctx = pa_context_new_with_proplist(pa_threaded_mainloop_get_api(laco), nome, pl);
        pa_proplist_free(pl);
        pa_context_set_state_callback(ctx, &Estado, laco);
        if (pa_context_connect(ctx, null, 1, IntPtr.Zero) < 0) return false;      // 1 = no autospawn
        if (pa_threaded_mainloop_start(laco) < 0) return false;
        pa_threaded_mainloop_lock(laco);
        int e; while ((e = pa_context_get_state(ctx)) is > 0 and < 4) pa_threaded_mainloop_wait(laco);
        pa_threaded_mainloop_unlock(laco);
        return e == 4;
    }

    static void Fechar()
    {
        if (laco == IntPtr.Zero) return;
        pa_threaded_mainloop_stop(laco);
        if (ctx != IntPtr.Zero) { pa_context_set_state_callback(ctx, null, IntPtr.Zero); pa_context_set_subscribe_callback(ctx, null, IntPtr.Zero); pa_context_disconnect(ctx); pa_context_unref(ctx); }
        pa_threaded_mainloop_free(laco); laco = ctx = IntPtr.Zero;
    }

    static void Vigia()
    {
        while (true)
        {
            bool de = lerDeNovo, ev = sujo.WaitOne(de ? 300 : 3000);
            if (ev) Thread.Sleep(25);                                             // join the burst
            bool antes = retrato.Disps.Count > 0;
            try { if (!Garantir()) { if (antes) { retrato = new([], [], [], "", ""); Avisar(); } continue; } if (!ev && !de && antes) continue; Ler(); }
            catch (Exception e) { Log?.Invoke("pulso: " + e.Message); continue; }
            Avisar();
        }
    }

    static void Avisar() { foreach (Action a in Mudou?.GetInvocationList() ?? []) try { a(); } catch (Exception e) { Log?.Invoke("pulso: " + e.Message); } }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void Estado(IntPtr c, IntPtr laco) => pa_threaded_mainloop_signal(laco, 0);

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void Evento(IntPtr c, uint t, uint i, IntPtr u) => sujo.Set();

    // ---- one request at a time, waited for (never call from an audio callback)
    sealed class Pedido { public Action<IntPtr>? Item; public bool Fim; public int Ok; public uint Num; }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void NaLista(IntPtr c, IntPtr info, int eol, IntPtr u)
    {
        var p = (Pedido)GCHandle.FromIntPtr(u).Target!;
        if (eol != 0 || info == IntPtr.Zero) { p.Fim = true; pa_threaded_mainloop_signal(laco, 0); return; }
        try { p.Item!(info); } catch { }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void NoServidor(IntPtr c, IntPtr info, IntPtr u)
    {
        var p = (Pedido)GCHandle.FromIntPtr(u).Target!;
        try { if (info != IntPtr.Zero) p.Item!(info); } catch { }
        p.Fim = true; pa_threaded_mainloop_signal(laco, 0);
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void Feito(IntPtr c, int ok, IntPtr u) { var p = (Pedido)GCHandle.FromIntPtr(u).Target!; p.Ok = ok; p.Fim = true; pa_threaded_mainloop_signal(laco, 0); }
    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void Numero(IntPtr c, uint n, IntPtr u) { var p = (Pedido)GCHandle.FromIntPtr(u).Target!; p.Num = n; p.Fim = true; pa_threaded_mainloop_signal(laco, 0); }

    static Pedido Fazer(Func<IntPtr, IntPtr> chamar, Action<IntPtr>? item = null)
    {
        var p = new Pedido { Item = item, Num = uint.MaxValue };
        lock (trava)
        {
            if (laco == IntPtr.Zero) return p;
            var h = GCHandle.Alloc(p);
            pa_threaded_mainloop_lock(laco);
            try
            {
                if (!Pronto) return p;
                var op = chamar(GCHandle.ToIntPtr(h));
                if (op == IntPtr.Zero) return p;
                while (!p.Fim && Pronto) pa_threaded_mainloop_wait(laco);
                if (!p.Fim) pa_operation_cancel(op);
                pa_operation_unref(op);
            }
            finally { pa_threaded_mainloop_unlock(laco); h.Free(); }
        }
        return p;
    }

    static void Solta(IntPtr op) { if (op != IntPtr.Zero) pa_operation_unref(op); }

    static string S(IntPtr b, int o) => Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(b, o)) ?? "";
    static string P(IntPtr b, int o, string k) => Marshal.PtrToStringUTF8(pa_proplist_gets(Marshal.ReadIntPtr(b, o), k)) ?? "";
    static uint U(IntPtr b, int o) => (uint)Marshal.ReadInt32(b, o);
    /// <summary>Loudest channel, 0..1 (cubic, 65536 = 100 %).</summary>
    static float V(IntPtr b, int o) { int n = Marshal.ReadByte(b, o); uint m = 0; for (int i = 0; i < n && i < 32; i++) m = Math.Max(m, U(b, o + 4 + 4 * i)); return m / 65536f; }
    static int Bits(int f) => f switch { 0 or 1 or 2 => 8, 3 or 4 => 16, 9 or 10 or 11 or 12 => 24, _ => 32 };

    /// <summary>The sound server is PipeWire (it answers as "PulseAudio (on PipeWire x.y)"), not the original PulseAudio.</summary>
    public static bool EhPipeWire { get { string n = ""; if (Garantir()) Fazer(u => pa_context_get_server_info(ctx, &NoServidor, u), i => n = S(i, 24)); return n.Contains("PipeWire", StringComparison.OrdinalIgnoreCase); } }

    /// <summary>Reads everything again now (after a change FAH made; events do the rest).</summary>
    public static void Ler()
    {
        lock (tEscritas) lerDeNovo = false;
        var d = new List<Disp>(); var s = new List<Sessao>(); var pl = new List<Placa>(); string ps = "", pe = "";
        Fazer(u => pa_context_get_server_info(ctx, &NoServidor, u), i => { ps = S(i, 48); pe = S(i, 56); });
        Fazer(u => pa_context_get_sink_info_list(ctx, &NaLista, u), i => d.Add(Dispositivo(i, true)));
        Fazer(u => pa_context_get_source_info_list(ctx, &NaLista, u), i => d.Add(Dispositivo(i, false)));
        Fazer(u => pa_context_get_sink_input_info_list(ctx, &NaLista, u), i => s.Add(new Sessao
        {
            Indice = U(i, 0), Som = true, Disp = U(i, 24), Canais = Marshal.ReadByte(i, 172), Vol = V(i, 172), Mudo = U(i, 336) != 0, Parada = U(i, 352) != 0, Midia = S(i, 8),
            Pid = Pid(i, 344), Binario = P(i, 344, "application.process.binary"), App = P(i, 344, "application.name"), Icone = P(i, 344, "application.icon_name"),
        }));
        Fazer(u => pa_context_get_source_output_info_list(ctx, &NaLista, u), i => s.Add(new Sessao
        {
            Indice = U(i, 0), Disp = U(i, 24), Canais = Marshal.ReadByte(i, 220), Vol = V(i, 220), Mudo = U(i, 352) != 0, Parada = U(i, 216) != 0, Midia = S(i, 8),
            Pid = Pid(i, 208), Binario = P(i, 208, "application.process.binary"), App = P(i, 208, "application.name"), Icone = P(i, 208, "application.icon_name"),
        }));
        Fazer(u => pa_context_get_card_info_list(ctx, &NaLista, u), i =>
        {
            var l = new List<Perfil>(); var v = Marshal.ReadIntPtr(i, 80);
            for (int k = 0; v != IntPtr.Zero && Marshal.ReadIntPtr(v, 8 * k) is var q && q != IntPtr.Zero; k++) l.Add(new(S(q, 0), (int)U(q, 16), (int)U(q, 20), U(q, 28) != 0));
            var a = Marshal.ReadIntPtr(i, 88);
            pl.Add(new(U(i, 0), S(i, 8), a == IntPtr.Zero ? "" : S(a, 0), l));
        });
        // same description twice (two equal devices): the second one gets a number, names are the keys of the saved settings
        foreach (var g in d.GroupBy(x => (x.Saida, x.Nome)).Where(g => g.Count() > 1)) { int n = 1; foreach (var x in g.OrderBy(x => x.Id, StringComparer.Ordinal)) if (n++ > 1) x.Nome += $" ({n - 1})"; }
        int eu = Environment.ProcessId;
        s.RemoveAll(x => x.Pid == eu || x.App == "FAH" || x.Pid == 0 && x.Binario == "" && x.App == "");
        foreach (var x in s) x.X = Programas.Chave(x);
        s.RemoveAll(x => x.X == "");
        lock (tEscritas)
        {
            // the server answers with the old value for a moment after a change: what FAH just wrote wins, and it is read once more later
            long t = Environment.TickCount64;
            foreach (var k in escritas.Where(e => t - e.Value.T > 250).Select(e => e.Key).ToList()) escritas.Remove(k);
            foreach (var x in d) if (escritas.TryGetValue("d" + x.Id, out var e)) { x.Vol = e.V ?? x.Vol; x.Mudo = e.M ?? x.Mudo; lerDeNovo = true; }
            foreach (var x in s) if (escritas.TryGetValue((x.Som ? "s" : "g") + x.Indice, out var e)) { x.Vol = e.V ?? x.Vol; x.Mudo = e.M ?? x.Mudo; lerDeNovo = true; }
            retrato = new(d, s, pl, ps, pe);
        }
    }

    static readonly object tEscritas = new();
    static readonly Dictionary<string, (long T, float? V, bool? M)> escritas = [];
    static volatile bool lerDeNovo;
    static void Escrita(string k, float? v, bool? m)
    {
        lock (tEscritas)
        {
            var a = escritas.GetValueOrDefault(k); escritas[k] = (Environment.TickCount64, v ?? a.V, m ?? a.M);
            // the snapshot may have been replaced between the caller reading it and this write
            foreach (var x in retrato.Disps) if ("d" + x.Id == k) { x.Vol = v ?? x.Vol; x.Mudo = m ?? x.Mudo; }
            foreach (var x in retrato.Sessoes) if ((x.Som ? "s" : "g") + x.Indice == k) { x.Vol = v ?? x.Vol; x.Mudo = m ?? x.Mudo; }
        }
    }

    static uint Pid(IntPtr b, int o) => uint.TryParse(P(b, o, "application.process.id"), out var p) ? p : 0;

    /// <summary>"Kind (model)", as the screens expect: "Estéreo analógico (VK S1)", "Estéreo digital (ARZOPA)" (the monitor's own name).</summary>
    static string NomeDisp(IntPtr i)
    {
        string modelo = P(i, 344, "node.nick"), tipo = P(i, 344, "device.profile.description").Replace(" (HDMI)", "").Trim();
        return modelo != "" && tipo != "" ? $"{tipo} ({modelo})" : S(i, 16).Trim();
    }

    static Disp Dispositivo(IntPtr i, bool saida) => new()
    {
        Id = S(i, 0), Indice = U(i, 8), Nome = NomeDisp(i), Saida = saida, Taxa = (int)U(i, 28), Canais = Marshal.ReadByte(i, 32), Bits = Bits(Marshal.ReadInt32(i, 24)),
        Vol = V(i, 172), Mudo = U(i, 304) != 0, Placa = U(i, 372), Monitor = !saida && U(i, 308) != uint.MaxValue,
    };

    // ---- changes (sent at once; the snapshot moves with them so the next read already sees the new value)
    static void Mandar(Func<IntPtr> f)
    {
        if (!Garantir()) return;
        lock (trava)
        {
            if (laco == IntPtr.Zero) return;
            pa_threaded_mainloop_lock(laco);
            try { if (Pronto) Solta(f()); } finally { pa_threaded_mainloop_unlock(laco); }
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct CVol { public byte N; public fixed uint V[32]; }
    static CVol Vol(int canais, float v) { var c = new CVol { N = (byte)Math.Clamp(canais, 1, 32) }; uint x = (uint)Math.Round(Math.Clamp(v, 0, 1.5f) * 65536); for (int i = 0; i < c.N; i++) c.V[i] = x; return c; }

    public static void Volume(Disp d, float v) { d.Vol = v; Escrita("d" + d.Id, v, null); Mandar(() => { var c = Vol(d.Canais, v); return d.Saida ? pa_context_set_sink_volume_by_name(ctx, d.Id, &c, null, IntPtr.Zero) : pa_context_set_source_volume_by_name(ctx, d.Id, &c, null, IntPtr.Zero); }); }
    public static void Mudo(Disp d, bool m) { d.Mudo = m; Escrita("d" + d.Id, null, m); Mandar(() => d.Saida ? pa_context_set_sink_mute_by_name(ctx, d.Id, m ? 1 : 0, null, IntPtr.Zero) : pa_context_set_source_mute_by_name(ctx, d.Id, m ? 1 : 0, null, IntPtr.Zero)); }
    public static void Volume(Sessao s, float v) { s.Vol = v; Escrita((s.Som ? "s" : "g") + s.Indice, v, null); Mandar(() => { var c = Vol(s.Canais, v); return s.Som ? pa_context_set_sink_input_volume(ctx, s.Indice, &c, null, IntPtr.Zero) : pa_context_set_source_output_volume(ctx, s.Indice, &c, null, IntPtr.Zero); }); }
    public static void Mudo(Sessao s, bool m) { s.Mudo = m; Escrita((s.Som ? "s" : "g") + s.Indice, null, m); Mandar(() => s.Som ? pa_context_set_sink_input_mute(ctx, s.Indice, m ? 1 : 0, null, IntPtr.Zero) : pa_context_set_source_output_mute(ctx, s.Indice, m ? 1 : 0, null, IntPtr.Zero)); }

    /// <summary>Program stream to a device now. True = the server accepted.</summary>
    public static bool Mover(Sessao s, string disp) => Garantir() && Fazer(u => s.Som ? pa_context_move_sink_input_by_name(ctx, s.Indice, disp, &Feito, u) : pa_context_move_source_output_by_name(ctx, s.Indice, disp, &Feito, u)).Ok != 0;

    public static bool Padrao(string id, bool saida)
    {
        if (!Garantir()) return false;
        bool ok = Fazer(u => saida ? pa_context_set_default_sink(ctx, id, &Feito, u) : pa_context_set_default_source(ctx, id, &Feito, u)).Ok != 0;
        // the session manager applies it a moment later: wait until the server says the new name
        for (int i = 0; ok && i < 20; i++) { Ler(); if ((saida ? retrato.PadraoSaida : retrato.PadraoEntrada) == id) break; Thread.Sleep(25); }
        return ok;
    }

    public static uint Modulo(string nome, string args) => Garantir() ? Fazer(u => pa_context_load_module(ctx, nome, args, &Numero, u)).Num : uint.MaxValue;
    public static bool TirarModulo(uint n) => Garantir() && Fazer(u => pa_context_unload_module(ctx, n, &Feito, u)).Ok != 0;
    public static bool PorPerfil(uint placa, string perfil) { bool ok = Garantir() && Fazer(u => pa_context_set_card_profile_by_index(ctx, placa, perfil, &Feito, u)).Ok != 0; Ler(); return ok; }

    /// <summary>Loaded modules (index, arguments).</summary>
    public static List<(uint N, string Args)> Modulos()
    {
        var l = new List<(uint, string)>();
        if (Garantir()) Fazer(u => pa_context_get_module_info_list(ctx, &NaLista, u), i => l.Add((U(i, 0), S(i, 16))));
        return l;
    }

    // ---- libpulse
    [DllImport(L)] internal static extern IntPtr pa_threaded_mainloop_new();
    [DllImport(L)] internal static extern int pa_threaded_mainloop_start(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_stop(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_free(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_lock(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_unlock(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_wait(IntPtr m);
    [DllImport(L)] internal static extern void pa_threaded_mainloop_signal(IntPtr m, int espera);
    [DllImport(L)] internal static extern IntPtr pa_threaded_mainloop_get_api(IntPtr m);
    [DllImport(L)] static extern IntPtr pa_proplist_new();
    [DllImport(L)] static extern void pa_proplist_free(IntPtr p);
    [DllImport(L)] static extern int pa_proplist_sets(IntPtr p, [MarshalAs(UnmanagedType.LPUTF8Str)] string k, [MarshalAs(UnmanagedType.LPUTF8Str)] string v);
    [DllImport(L)] static extern IntPtr pa_proplist_gets(IntPtr p, [MarshalAs(UnmanagedType.LPUTF8Str)] string k);
    [DllImport(L)] static extern IntPtr pa_context_new_with_proplist(IntPtr api, [MarshalAs(UnmanagedType.LPUTF8Str)] string n, IntPtr p);
    [DllImport(L)] static extern void pa_context_set_state_callback(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern void pa_context_set_subscribe_callback(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, uint, uint, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_subscribe(IntPtr c, int m, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern int pa_context_connect(IntPtr c, string? s, int flags, IntPtr api);
    [DllImport(L)] internal static extern void pa_context_disconnect(IntPtr c);
    [DllImport(L)] internal static extern void pa_context_unref(IntPtr c);
    [DllImport(L)] internal static extern int pa_context_get_state(IntPtr c);
    [DllImport(L)] static extern void pa_operation_unref(IntPtr o);
    [DllImport(L)] static extern void pa_operation_cancel(IntPtr o);
    [DllImport(L)] static extern IntPtr pa_context_get_server_info(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_sink_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_source_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_sink_input_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_source_output_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_card_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_get_module_info_list(IntPtr c, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_sink_volume_by_name(IntPtr c, string n, CVol* v, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_source_volume_by_name(IntPtr c, string n, CVol* v, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_sink_mute_by_name(IntPtr c, string n, int m, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_source_mute_by_name(IntPtr c, string n, int m, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_sink_input_volume(IntPtr c, uint i, CVol* v, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_source_output_volume(IntPtr c, uint i, CVol* v, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_sink_input_mute(IntPtr c, uint i, int m, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_source_output_mute(IntPtr c, uint i, int m, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_move_sink_input_by_name(IntPtr c, uint i, string n, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_move_source_output_by_name(IntPtr c, uint i, string n, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_default_sink(IntPtr c, string n, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_default_source(IntPtr c, string n, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_load_module(IntPtr c, string n, [MarshalAs(UnmanagedType.LPUTF8Str)] string a, delegate* unmanaged[Cdecl]<IntPtr, uint, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_unload_module(IntPtr c, uint i, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern IntPtr pa_context_set_card_profile_by_index(IntPtr c, uint i, string n, delegate* unmanaged[Cdecl]<IntPtr, int, IntPtr, void> f, IntPtr u);
}

/// <summary>One audio stream, float 32. Record: Chegou gets each packet. Play: Preencher fills what the server asks for.
/// Handlers run on the audio connection's thread. Perdeu = the server ended it (device gone), never for our own Dispose.</summary>
public sealed unsafe class Corrente : IDisposable
{
    const string L = "libpulse.so.0";
    static readonly object trava = new();
    static IntPtr laco, ctx;
    IntPtr st; GCHandle eu; readonly IntPtr meuLaco;
    public readonly int Canais;
    public Action<ReadOnlySpan<float>>? Chegou;
    public Action<Span<float>>? Preencher;
    public Action? Perdeu;
    bool aberta;
    Nativo? nativo;                    // 25/12: this stream runs straight on PipeWire (Nativo.cs); everything below is then unused
    static readonly bool soPulse = Environment.GetEnvironmentVariable("FAH_SOM_PULSE") == "1";
    public static Action<string>? Log;
    static bool avisou;

    /// <summary>Straight on PipeWire, or null = could not: the caller opens it through libpulse as before.</summary>
    static Corrente? Direto(Func<Nativo> abrir, int canais)
    {
        if (soPulse) return null;
        try { return new Corrente(abrir(), canais); }
        catch (Exception e) { if (!avisou) { avisou = true; Log?.Invoke("som direto no PipeWire não abriu, usando o PulseAudio: " + e.Message); } return null; }
    }
    Corrente(Nativo n, int canais) { nativo = n; Canais = canais; }

    [StructLayout(LayoutKind.Sequential)] struct Spec { public int Formato; public uint Taxa; public byte Canais; }
    [StructLayout(LayoutKind.Sequential)] struct Attr { public uint Max, Alvo, Pre, Min, Frag; }

    const int NaoMover = 0x200, Pico = 0x800, Latencia = 0x2000;

    static void Conexao()
    {
        lock (trava)
        {
            if (laco != IntPtr.Zero)
            {
                Pulso.pa_threaded_mainloop_lock(laco); bool ok = Pulso.pa_context_get_state(ctx) == 4; Pulso.pa_threaded_mainloop_unlock(laco);
                if (ok) return;
                laco = ctx = IntPtr.Zero;              // server restarted: old streams still point at the old loop, so it is left behind
            }
            if (!Pulso.Conectar("FAH", out laco, out ctx)) { laco = ctx = IntPtr.Zero; throw new InvalidOperationException("o servidor de som não respondeu"); }
        }
    }

    Corrente(int canais) { Conexao(); meuLaco = laco; Canais = canais; }

    /// <summary>disp = source name, or "sink.monitor". sessao = record only this program stream (copy of what it plays).
    /// pico = peak values only (meters), one per 1/taxa s.</summary>
    public static Corrente Gravar(string rotulo, string? disp, int taxa, int canais, Action<ReadOnlySpan<float>> chegou, Action? perdeu = null, uint? sessao = null, bool pico = false, int fragMs = 10, Action<bool>? pausou = null, bool passivo = false)
    {
        if (disp != null && sessao == null && !pico && taxa == 48000 && Direto(() => Nativo.Gravar(rotulo, disp, canais, chegou, perdeu, pausou, passivo), canais) is { } n) return n;
        var c = new Corrente(canais) { Chegou = chegou, Perdeu = perdeu };
        c.Abrir(rotulo, disp, taxa, sessao, true, (pico ? Pico : Latencia) | NaoMover, pico ? 1 : fragMs);
        return c;
    }

    public static Corrente Tocar(string rotulo, string disp, int taxa, int canais, Action<Span<float>> preencher, Action? perdeu = null, int alvoMs = 20)
    {
        if (taxa == 48000 && Direto(() => Nativo.Tocar(rotulo, disp, canais, preencher, perdeu), canais) is { } n) return n;
        var c = new Corrente(canais) { Preencher = preencher, Perdeu = perdeu };
        c.Abrir(rotulo, disp, taxa, null, false, Latencia | NaoMover, alvoMs);
        return c;
    }

    void Abrir(string rotulo, string? disp, int taxa, uint? sessao, bool gravar, int flags, int ms)
    {
        var sp = new Spec { Formato = 5, Taxa = (uint)taxa, Canais = (byte)Canais };
        byte* mapa = stackalloc byte[132]; IntPtr pm = IntPtr.Zero;
        if (Canais == 8) pm = pa_channel_map_parse((IntPtr)mapa, "front-left,front-right,front-center,lfe,rear-left,rear-right,side-left,side-right");   // same order as on Windows
        uint quadro = (uint)(4 * Canais), alvo = Math.Max(quadro, (uint)((long)taxa * ms / 1000) * quadro);
        var at = new Attr { Max = uint.MaxValue, Alvo = alvo, Pre = uint.MaxValue, Min = uint.MaxValue, Frag = alvo };
        eu = GCHandle.Alloc(this);
        Pulso.pa_threaded_mainloop_lock(meuLaco);
        int e = 3;
        try
        {
            // the session manager must not give our streams a volume / device it remembers for "FAH" (they all share that name)
            var pl = pa_proplist_new(); pa_proplist_sets(pl, "state.restore-props", "false"); pa_proplist_sets(pl, "state.restore-target", "false");
            pa_proplist_sets(pl, "channelmix.lock-volumes", "true");   // FAH only carries sound: its own streams stay at 100 %, the system mixer cannot turn them down or mute them
            st = pa_stream_new_with_proplist(ctx, rotulo, &sp, pm, pl); pa_proplist_free(pl);
            if (st != IntPtr.Zero)
            {
                var u = GCHandle.ToIntPtr(eu);
                pa_stream_set_state_callback(st, &NoEstado, u);
                int r;
                if (gravar)
                {
                    pa_stream_set_read_callback(st, &NoLer, u);
                    if (sessao is { } i) pa_stream_set_monitor_stream(st, i);
                    r = pa_stream_connect_record(st, disp, &at, flags);
                }
                else { pa_stream_set_write_callback(st, &NoEscrever, u); r = pa_stream_connect_playback(st, disp, &at, flags, IntPtr.Zero, IntPtr.Zero); }
                if (r >= 0) while ((e = pa_stream_get_state(st)) is 0 or 1) Pulso.pa_threaded_mainloop_wait(meuLaco);
            }
            aberta = e == 2;
        }
        finally { Pulso.pa_threaded_mainloop_unlock(meuLaco); }
        if (e != 2) { Dispose(); throw new InvalidOperationException($"{rotulo}: o aparelho não abriu ({disp})"); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void NoEstado(IntPtr s, IntPtr u)
    {
        var c = (Corrente)GCHandle.FromIntPtr(u).Target!;
        if (c.aberta && pa_stream_get_state(s) is 3 or 4) { c.aberta = false; try { c.Perdeu?.Invoke(); } catch { } }
        Pulso.pa_threaded_mainloop_signal(c.meuLaco, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void NoLer(IntPtr s, nuint n, IntPtr u)
    {
        var c = (Corrente)GCHandle.FromIntPtr(u).Target!;
        while ((nint)pa_stream_readable_size(s) > 0)
        {
            if (pa_stream_peek(s, out IntPtr p, out nuint q) < 0 || q == 0) break;
            if (p != IntPtr.Zero) try { c.Chegou?.Invoke(new ReadOnlySpan<float>((void*)p, (int)(q / 4))); } catch { }
            pa_stream_drop(s);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    static void NoEscrever(IntPtr s, nuint n, IntPtr u)
    {
        var c = (Corrente)GCHandle.FromIntPtr(u).Target!;
        nuint quadro = (nuint)(4 * c.Canais);
        while (n >= quadro)
        {
            nuint q = n;
            if (pa_stream_begin_write(s, out IntPtr p, ref q) < 0 || p == IntPtr.Zero) return;
            q = Math.Min(q, n) / quadro * quadro; if (q == 0) { pa_stream_cancel_write(s); return; }
            var b = new Span<float>((void*)p, (int)(q / 4));
            try { c.Preencher!(b); } catch { b.Clear(); }
            pa_stream_write(s, p, q, IntPtr.Zero, 0, 0);
            n -= q;
        }
    }

    public void Dispose()
    {
        if (nativo is { } n) { nativo = null; n.Dispose(); return; }
        if (!eu.IsAllocated) return;
        Pulso.pa_threaded_mainloop_lock(meuLaco);
        aberta = false;
        if (st != IntPtr.Zero)
        {
            pa_stream_set_state_callback(st, null, IntPtr.Zero); pa_stream_set_read_callback(st, null, IntPtr.Zero); pa_stream_set_write_callback(st, null, IntPtr.Zero);
            pa_stream_disconnect(st); pa_stream_unref(st); st = IntPtr.Zero;
        }
        Pulso.pa_threaded_mainloop_unlock(meuLaco);
        eu.Free();
    }

    [DllImport(L)] static extern IntPtr pa_channel_map_parse(IntPtr m, string s);
    [DllImport(L)] static extern IntPtr pa_proplist_new();
    [DllImport(L)] static extern void pa_proplist_free(IntPtr p);
    [DllImport(L)] static extern int pa_proplist_sets(IntPtr p, string k, string v);
    [DllImport(L)] static extern IntPtr pa_stream_new_with_proplist(IntPtr c, [MarshalAs(UnmanagedType.LPUTF8Str)] string n, Spec* s, IntPtr mapa, IntPtr pl);
    [DllImport(L)] static extern void pa_stream_unref(IntPtr s);
    [DllImport(L)] static extern int pa_stream_get_state(IntPtr s);
    [DllImport(L)] static extern int pa_stream_disconnect(IntPtr s);
    [DllImport(L)] static extern int pa_stream_connect_record(IntPtr s, string? d, Attr* a, int f);
    [DllImport(L)] static extern int pa_stream_connect_playback(IntPtr s, string? d, Attr* a, int f, IntPtr v, IntPtr sync);
    [DllImport(L)] static extern int pa_stream_set_monitor_stream(IntPtr s, uint i);
    [DllImport(L)] static extern nuint pa_stream_readable_size(IntPtr s);
    [DllImport(L)] static extern int pa_stream_peek(IntPtr s, out IntPtr p, out nuint n);
    [DllImport(L)] static extern int pa_stream_drop(IntPtr s);
    [DllImport(L)] static extern int pa_stream_begin_write(IntPtr s, out IntPtr p, ref nuint n);
    [DllImport(L)] static extern int pa_stream_cancel_write(IntPtr s);
    [DllImport(L)] static extern int pa_stream_write(IntPtr s, IntPtr p, nuint n, IntPtr livre, long pos, int modo);
    [DllImport(L)] static extern void pa_stream_set_state_callback(IntPtr s, delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern void pa_stream_set_read_callback(IntPtr s, delegate* unmanaged[Cdecl]<IntPtr, nuint, IntPtr, void> f, IntPtr u);
    [DllImport(L)] static extern void pa_stream_set_write_callback(IntPtr s, delegate* unmanaged[Cdecl]<IntPtr, nuint, IntPtr, void> f, IntPtr u);
}
