// 25/12 FAH's own streams straight on PipeWire (libpipewire), without the PulseAudio layer: no copy through pipewire-pulse, one wake less per
// packet on each side and ~10 ms less delay. Used by Corrente for devices and cables; meters and program copies stay on libpulse (they need its
// peak mode / per-stream monitor). If it cannot open, Corrente falls back to libpulse by itself. FAH_SOM_PULSE=1 forces the old way.
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FAH.Audio;

/// <summary>One stream, float 32 interleaved at 48 kHz. Handlers run on the shared PipeWire loop thread (not real time: a queue of FilaMs absorbs hiccups).</summary>
sealed unsafe class Nativo : IDisposable
{
    const string L = "libpipewire-0.3.so.0";
    const int Desligado = 0, Pausado = 2, Correndo = 3;         // pw_stream_state (-1 = error, 1 = connecting)
    const int Quadros = 256;                                    // asked graph period (5.3 ms), the same the old 10 / 20 ms streams got
    const int FilaMs = 13;                                      // sound kept ready ahead of the graph (play)

    static readonly object trava = new();
    static IntPtr laco, nucleo;
    static volatile bool velho;                                 // the server went away: next stream starts a new connection
    static Eventos* eventos;

    [StructLayout(LayoutKind.Sequential)]
    struct Eventos { public uint Versao; public IntPtr Destruir; public delegate* unmanaged[Cdecl]<IntPtr, int, int, IntPtr, void> Estado; public IntPtr Controle, Io, Param, MaisBuffer, MenosBuffer; public delegate* unmanaged[Cdecl]<IntPtr, void> Processo; public IntPtr Escoou, Comando, Disparo; }
    [StructLayout(LayoutKind.Sequential)] struct PwBuffer { public SpaBuffer* B; public IntPtr U; public ulong Tam, Pedido, Tempo; }
    [StructLayout(LayoutKind.Sequential)] struct SpaBuffer { public uint NMetas, NDados; public IntPtr Metas; public SpaDado* Dados; }
    [StructLayout(LayoutKind.Sequential)] struct SpaDado { public uint Tipo, Marcas; public long Fd; public uint Inicio, Max; public byte* P; public Pedaco* C; }
    [StructLayout(LayoutKind.Sequential)] struct Pedaco { public uint Inicio, Tam; public int Passo, Marcas; }
    [StructLayout(LayoutKind.Sequential)] struct Tempo { public long Agora; public uint Num, Den; public ulong Tiques; public long Atraso; public ulong Fila, Guardado; public uint BufFila, BufLivres; public ulong Tam; }

    IntPtr st, gancho; GCHandle eu; readonly IntPtr meuLaco; readonly int canais; readonly bool grava;
    volatile int estado = 1; volatile bool aberta;
    Action<ReadOnlySpan<float>>? chegou; Action<Span<float>>? preencher; Action? perdeu; Action<bool>? pausou;

    static void Conexao()
    {
        lock (trava)
        {
            if (laco != IntPtr.Zero && !velho) return;          // an old loop is left behind: old streams still point at it
            // any Linux: only where the sound server really is PipeWire (a PC may run PulseAudio for sound and PipeWire just for screen sharing)
            // and the library has everything used here (1st missing name = the old way)
            if (!Pulso.EhPipeWire) throw new InvalidOperationException("o servidor de som não é o PipeWire");
            var lib = NativeLibrary.Load(L);
            foreach (var x in new[] { "pw_stream_get_time_n", "pw_thread_loop_timed_wait", "pw_context_connect", "pw_properties_new_string" }) NativeLibrary.GetExport(lib, x);
            pw_init(IntPtr.Zero, IntPtr.Zero);
            if (eventos == null)
            {
                eventos = (Eventos*)NativeMemory.AllocZeroed((nuint)sizeof(Eventos));
                eventos->Versao = 2; eventos->Estado = &NoEstado; eventos->Processo = &NoProcesso;
            }
            IntPtr l = pw_thread_loop_new("fah-som", IntPtr.Zero); if (l == IntPtr.Zero) throw new InvalidOperationException("pw_thread_loop_new");
            IntPtr c = pw_context_new(pw_thread_loop_get_loop(l), IntPtr.Zero, 0);
            if (c == IntPtr.Zero || pw_thread_loop_start(l) < 0) throw new InvalidOperationException("pw_context_new");
            pw_thread_loop_lock(l);
            IntPtr n = pw_context_connect(c, IntPtr.Zero, 0);
            pw_thread_loop_unlock(l);
            if (n == IntPtr.Zero) { pw_thread_loop_stop(l); pw_context_destroy(c); pw_thread_loop_destroy(l); throw new InvalidOperationException("o PipeWire não respondeu"); }
            laco = l; nucleo = n; velho = false;
        }
    }

    Nativo(int canais, bool grava) { Conexao(); lock (trava) meuLaco = laco; this.canais = canais; this.grava = grava; }

    /// <summary>disp = sink / source name ("x.monitor" = what plays into the sink x). passivo = this stream alone does not keep the device running.</summary>
    public static Nativo Gravar(string rotulo, string disp, int canais, Action<ReadOnlySpan<float>> chegou, Action? perdeu, Action<bool>? pausou, bool passivo)
    {
        var s = new Nativo(canais, true) { chegou = chegou, perdeu = perdeu, pausou = pausou };
        s.Abrir(rotulo, disp, passivo); return s;
    }

    public static Nativo Tocar(string rotulo, string disp, int canais, Action<Span<float>> preencher, Action? perdeu)
    {
        var s = new Nativo(canais, false) { preencher = preencher, perdeu = perdeu };
        s.Abrir(rotulo, disp, false); return s;
    }

    void Abrir(string rotulo, string disp, bool passivo)
    {
        bool monitor = grava && disp.EndsWith(".monitor"); string alvo = monitor ? disp[..^8] : disp;
        eu = GCHandle.Alloc(this); gancho = (IntPtr)NativeMemory.AllocZeroed(48);
        pw_thread_loop_lock(meuLaco);
        try
        {
            IntPtr p = pw_properties_new_string("");
            void Por(string k, string v) => pw_properties_set(p, k, v);
            Por("media.type", "Audio"); Por("media.category", grava ? "Capture" : "Playback"); Por("media.name", rotulo);
            Por("application.name", "FAH"); Por("application.id", "io.github.finjackin1.FAH"); Por("application.icon-name", "fah"); Por("node.name", "FAH"); Por("node.description", "FAH");
            Por("application.process.id", Environment.ProcessId.ToString()); Por("application.process.binary", "FAH");
            Por("target.object", alvo); Por("node.dont-reconnect", "true"); Por("node.dont-move", "true"); Por("node.dont-fallback", "true");
            Por("node.latency", $"{Quadros}/48000");
            if (monitor) Por("stream.capture.sink", "true");
            if (passivo) Por("node.passive", "true");
            // same rules as the old streams: no volume / device remembered for "FAH", and nobody turns them down
            Por("state.restore-props", "false"); Por("state.restore-target", "false"); Por("channelmix.lock-volumes", "true");
            st = pw_stream_new(nucleo, rotulo, p);
            if (st != IntPtr.Zero)
            {
                pw_stream_add_listener(st, gancho, eventos, GCHandle.ToIntPtr(eu));
                uint* f = stackalloc uint[64]; int k = Formato(f, canais); IntPtr pf = (IntPtr)f;
                if (pw_stream_connect(st, grava ? 0 : 1, uint.MaxValue, 1 | 4 | 128, &pf, 1) >= 0)      // autoconnect, mapped buffers, don't reconnect
                    for (int i = 0; estado == 1 && i < 4; i++) pw_thread_loop_timed_wait(meuLaco, 1);
            }
            aberta = st != IntPtr.Zero && estado >= Pausado;
        }
        finally { pw_thread_loop_unlock(meuLaco); }
        if (!aberta) { Dispose(); throw new InvalidOperationException($"{rotulo}: o aparelho não abriu ({disp})"); }
    }

    /// <summary>SPA pod: EnumFormat {audio, raw, F32LE, 48000, channels, positions}, as spa_format_audio_raw_build writes it.</summary>
    static int Formato(uint* u, int c)
    {
        ReadOnlySpan<uint> pos = c switch { 1 => [2], 8 => [3, 4, 5, 6, 12, 13, 7, 8], _ => [3, 4] };
        ReadOnlySpan<uint> ini = [0, 15, 262147, 3, 1, 0, 4, 3, 1, 0, 2, 0, 4, 3, 1, 0, 65537, 0, 4, 3, 283, 0, 65539, 0, 4, 4, 48000, 0, 65540, 0, 4, 4, (uint)c, 0, 65541, 0, (uint)(8 + 4 * c), 13, 4, 3];
        int n = 0; foreach (var x in ini) u[n++] = x;
        foreach (var x in pos) u[n++] = x;
        if (n % 2 == 1) u[n++] = 0;
        u[0] = (uint)(n * 4 - 8); return n;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void NoEstado(IntPtr u, int antes, int agora, IntPtr erro)
    {
        var c = (Nativo)GCHandle.FromIntPtr(u).Target!;
        c.estado = agora;
        if (agora == Desligado && Marshal.PtrToStringUTF8(erro) == "connection error") velho = true;
        if (c.aberta)
        {
            if (agora <= Desligado) { c.aberta = false; try { c.perdeu?.Invoke(); } catch { } }
            else if (agora is Pausado or Correndo) try { c.pausou?.Invoke(agora == Pausado); } catch { }
        }
        pw_thread_loop_signal(c.meuLaco, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void NoProcesso(IntPtr u)
    {
        var c = (Nativo)GCHandle.FromIntPtr(u).Target!;
        if (c.grava) c.Ler(); else c.Escrever();
    }

    void Ler()
    {
        for (PwBuffer* b; (b = pw_stream_dequeue_buffer(st)) != null; pw_stream_queue_buffer(st, b))
        {
            ref var d = ref b->B->Dados[0];
            if (d.P == null || d.C->Tam == 0) continue;
            uint ini = Math.Min(d.C->Inicio, d.Max), tam = Math.Min(d.C->Tam, d.Max - ini);
            try { chegou!(new ReadOnlySpan<float>(d.P + ini, (int)(tam / 4))); } catch { }
        }
    }

    void Escrever()
    {
        int passo = 4 * canais;
        while (true)
        {
            Tempo t; if (pw_stream_get_time_n(st, &t, (nuint)sizeof(Tempo)) < 0) t.BufFila = 0;
            if (t.BufFila > 0 && t.BufFila * (long)periodo * 1000 >= FilaMs * 48000L) return;
            var b = pw_stream_dequeue_buffer(st); if (b == null) return;
            ref var d = ref b->B->Dados[0];
            int q = d.P == null ? 0 : (int)(d.Max / passo); if (b->Pedido > 0) q = (int)Math.Min((ulong)q, b->Pedido); else q = Math.Min(q, Quadros);
            if (q > 0)
            {
                var s = new Span<float>(d.P, q * canais); periodo = q;
                try { preencher!(s); } catch { s.Clear(); }
            }
            d.C->Inicio = 0; d.C->Passo = passo; d.C->Tam = (uint)(q * passo);
            pw_stream_queue_buffer(st, b);
            if (q == 0) return;
        }
    }
    int periodo = Quadros;

    public void Dispose()
    {
        if (!eu.IsAllocated) return;
        pw_thread_loop_lock(meuLaco);
        aberta = false;
        if (st != IntPtr.Zero) { pw_stream_destroy(st); st = IntPtr.Zero; }      // also takes the listener out
        pw_thread_loop_unlock(meuLaco);
        NativeMemory.Free((void*)gancho); eu.Free();
    }

    [DllImport(L)] static extern void pw_init(IntPtr c, IntPtr v);
    [DllImport(L)] static extern IntPtr pw_thread_loop_new(string nome, IntPtr p);
    [DllImport(L)] static extern IntPtr pw_thread_loop_get_loop(IntPtr l);
    [DllImport(L)] static extern int pw_thread_loop_start(IntPtr l);
    [DllImport(L)] static extern void pw_thread_loop_stop(IntPtr l);
    [DllImport(L)] static extern void pw_thread_loop_destroy(IntPtr l);
    [DllImport(L)] static extern void pw_thread_loop_lock(IntPtr l);
    [DllImport(L)] static extern void pw_thread_loop_unlock(IntPtr l);
    [DllImport(L)] static extern int pw_thread_loop_timed_wait(IntPtr l, int s);
    [DllImport(L)] static extern void pw_thread_loop_signal(IntPtr l, byte espera);
    [DllImport(L)] static extern IntPtr pw_context_new(IntPtr l, IntPtr p, nuint u);
    [DllImport(L)] static extern void pw_context_destroy(IntPtr c);
    [DllImport(L)] static extern IntPtr pw_context_connect(IntPtr c, IntPtr p, nuint u);
    [DllImport(L)] static extern IntPtr pw_properties_new_string(string s);
    [DllImport(L)] static extern int pw_properties_set(IntPtr p, string k, [MarshalAs(UnmanagedType.LPUTF8Str)] string v);
    [DllImport(L)] static extern IntPtr pw_stream_new(IntPtr n, [MarshalAs(UnmanagedType.LPUTF8Str)] string nome, IntPtr p);
    [DllImport(L)] static extern void pw_stream_add_listener(IntPtr s, IntPtr g, Eventos* e, IntPtr u);
    [DllImport(L)] static extern int pw_stream_connect(IntPtr s, int dir, uint alvo, int marcas, IntPtr* pars, uint n);
    [DllImport(L)] static extern PwBuffer* pw_stream_dequeue_buffer(IntPtr s);
    [DllImport(L)] static extern int pw_stream_queue_buffer(IntPtr s, PwBuffer* b);
    [DllImport(L)] static extern int pw_stream_get_time_n(IntPtr s, Tempo* t, nuint tam);
    [DllImport(L)] static extern void pw_stream_destroy(IntPtr s);
}
