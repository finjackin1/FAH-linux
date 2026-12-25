// Host side of the engine: modules + Som chain, cable capture -> chain -> real output, system default guard.
// Path: system default = FAH's cable (Cabos.cs) -> its monitor -> chain -> real output(s).
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using FAH.Audio;
using FAH.Contrato;

namespace FAH;

sealed partial class Motor : IHost, IDisposable
{
    public readonly List<IModulo> Modulos;
    public readonly Cadeia Som = new();
    readonly PadraoSistema guarda = new(Path.Combine(Base.Dados, "padrao-original.json"));
    readonly Dictionary<string, JsonElement> estado = Base.LerEstado();
    readonly Lock trava = new(), tEstado = new();   // tEstado: estado is written from the UI thread and from Ligar
    Fluxo? fluxo;
    readonly List<Destino> destinos = [];
    public Action<string, object>? AoEnviar;          // -> UI
    public bool Ligado => fluxo != null;
    public string? Erro { get; private set; }
    public int Taxa => Fluxo.Taxa;
    readonly System.Threading.Timer saude;
    long[] antes = new long[8];
    long errosMic;

    public Motor()
    {
        PadraoSistema.Log = Log; Pulso.Log = Log; Corrente.Log = Log;
        estado.Remove("micmudo");                   // the mic mute never survives a restart (FAH opens with the voice on)
        LimparRestos();
        var erros = new List<string>();
        Modulos = Carregador.Carregar(Base.Modulos, erros);
        foreach (var e in erros) Log("módulo recusado: " + e);
        foreach (var m in Modulos) { try { m.Iniciar(this); } catch (Exception e) { Log($"{m.Id}: {e.Message}"); } ObservarPreparo(m); }
        Som.Definir(Modulos.SelectMany(m => m.Efeitos).Where(e => e.Lado == Lado.Som));
        Ordenar();
        IniciarMic();
        IniciarDucking();
        foreach (var (k, v) in estado) Entregar(k, v);
        Som.Estereo = estado.TryGetValue("cabo71liga", out var c71) && c71.ValueKind == JsonValueKind.False;
        ConfigurarDucking();
        SincronizarClones();
        Task.Run(SincronizarBypass);                  // MTA: its device objects are used later from timer threads
        saude = new(_ => Saude(), null, 15000, 15000);
        VigiarPadrao();
        VigiarCabos();
        VigiarChamadas();
    }

    /// <summary>Every 15 s: one log line only if something went wrong (dropout, overflow, long gap, slow block).</summary>
    void Saude()
    {
        try
        {
            if (fluxoMic is { } fm && fm.Erros > errosMic)
            {
                Log($"mic: cadeia falhou em {fm.Erros - errosMic} blocos (voz passa crua): {fm.UltimoErro}");
                errosMic = fm.Erros;
            }
            var f = fluxo; var ds = destinos.ToArray();
            if (f == null || ds.Length == 0) return;
            var d = ds[0]; var lt = d.Principal;
            long[] agora = [lt.Subcargas, lt.Descartes, lt.Anel.Transbordos, f.Transbordos, f.Erros, GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
            long D(int i) => Math.Max(0, agora[i] - antes[i]);
            bool ruim = D(0) + D(1) + D(2) + D(3) + D(4) > 0 || f.MaiorVaoMs > 25 || d.MaiorVaoMs > 25 || f.PiorMs > 8;
            if (ruim)
                Log($"saúde: faltas +{D(0)} (alvo {lt.AlvoMs:0} ms, fila {lt.FilaMs:0} ms), descartes +{D(1)}, transb saída +{D(2)} entrada +{D(3)}, erros +{D(4)}, " +
                    $"vão entrada {f.MaiorVaoMs:0} ms, vão saída {d.MaiorVaoMs:0} ms, bloco pior {f.PiorMs:0.0} ms, uso {f.UsoPct:0}%, gc +{D(5)}/+{D(6)}/+{D(7)}");
            antes = agora; f.MaiorVaoMs = 0; d.MaiorVaoMs = 0; f.PiorMs = 0;
        }
        catch { }
    }

    public IReadOnlyDictionary<string, JsonElement> Estado => estado;

    // ---- IHost
    public void Enviar(string tipo, object dados) => AoEnviar?.Invoke(tipo, dados);
    public string PastaDados(string id) => Base.Pasta(Path.Combine("dados", id));
    public void Log(string t) => Base.Log(t);

    /// <summary>UI changed a state key: modules get it, saved for next run.</summary>
    public void Receber(string chave, JsonElement valor)
    {
        lock (tEstado) estado[chave] = valor.Clone();
        if (chave == "ordem") Ordenar(); else Entregar(chave, valor);
        if (chave is "ducking" or "ligado") ConfigurarDucking();
        lock (tEstado) Base.GravarEstado(estado);
    }

    // ---- "Abaixar o resto ao falar" (MotorDucking.cs). Speech signal = the mic module's "Falando" (read by reflection: no contract change).
    Ducking? ducking;

    void IniciarDucking()
    {
        Func<bool> fala = () => false;
        var m = Modulos.FirstOrDefault(x => x.Id == "mic");
        if (m?.GetType().GetProperty("Falando")?.GetMethod is { } g) fala = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), m, g);
        else Log("ducking: o módulo do microfone não tem o sinal de fala");
        ducking = new Ducking(Path.Combine(Base.Dados, "ducking.json"), () => MicLigado && fala(), Log);
    }

    /// <summary>UI key "ducking" {db: -6|-12|-20, fora: [program names]} + switch ligado.ducking.</summary>
    void ConfigurarDucking()
    {
        if (ducking == null) return;
        JsonElement l, d;
        bool on; float db = -12; string[]? fora = null;
        lock (tEstado)
        {
            on = estado.TryGetValue("ligado", out l) && l.ValueKind == JsonValueKind.Object && l.TryGetProperty("ducking", out var x) && x.ValueKind == JsonValueKind.True;
            if (estado.TryGetValue("ducking", out d) && d.ValueKind == JsonValueKind.Object)
            {
                if (d.TryGetProperty("db", out var b) && b.ValueKind == JsonValueKind.Number) db = (float)b.GetDouble();
                if (d.TryGetProperty("fora", out var f) && f.ValueKind == JsonValueKind.Array) fora = [.. f.EnumerateArray().Where(y => y.ValueKind == JsonValueKind.String).Select(y => y.GetString()!).Where(y => y != "")];
            }
        }
        ducking.Configurar(on, db, fora);
    }

    /// <summary>EQ screen A/B hold (UI {lado: "som"|"mic", off: [ids]}; empty = released): modules bypass those items while it is held. Never saved.</summary>
    public void AB(JsonElement v)
    {
        if (v.TryGetProperty("off", out var o) && o.ValueKind == JsonValueKind.Array && o.GetArrayLength() > 0) abVivo = true;
        Entregar("ab", v);
    }

    volatile bool abVivo;
    /// <summary>Releases both sides (window hidden while holding).</summary>
    public void SoltarAB()
    {
        if (!abVivo) return;
        abVivo = false;
        foreach (var l in new[] { "som", "mic" }) Entregar("ab", JsonDocument.Parse($"{{\"lado\":\"{l}\",\"off\":[]}}").RootElement);
    }

    /// <summary>Delivers to the modules without saving (momentary input like the held mute key).</summary>
    public void Momentaneo(string chave, JsonElement v) => Entregar(chave, v);

    void Entregar(string chave, JsonElement v)
    {
        if (chave == "dev" && !Base.Dev) return;     // dev knobs only count in dev mode (a saved "dev" stays ignored otherwise)
        foreach (var m in Modulos) { try { if (m.Receber(chave, v)) return; } catch (Exception e) { Log($"{m.Id} {chave}: {e.Message}"); } }
    }

    /// <summary>User order of the Som modules (UI key "ordem", e.g. ["eq"]; ids of absent modules are ignored). Som 7.1 always first (it needs the
    /// 8 raw channels), limiter (95+) always last; inside a module its effects keep their own Posicao.</summary>
    void Ordenar()
    {
        List<string> ordem = estado.TryGetValue("ordem", out var o) && o.ValueKind == JsonValueKind.Array
            ? [.. o.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)] : ["eq"];
        int Grupo(IModulo m, IEfeito e) { if (e.Posicao >= 90) return 99; if (m.Id == "som71") return 0; int i = ordem.IndexOf(m.Id); return i < 0 ? 50 : 1 + i; }
        Som.Ordenar(Modulos.SelectMany(m => m.Efeitos.Where(e => e.Lado == Lado.Som).Select(e => (e, g: Grupo(m, e))))
            .OrderBy(x => x.g).ThenBy(x => x.e.Posicao).Select(x => x.e));
        Log("ordem: " + string.Join(" > ", Som.Efeitos.Select(e => e.Id)));
    }

    public bool Ligar() => Ligar(false);

    bool Ligar(bool religar)
    {
        lock (trava)
        {
            if (fluxo != null) return true;
            if (encerrando) return false;
            Erro = null;
            if (!religar && guarda.Devolver()) Log("saída padrão devolvida (a última sessão caiu)");
            caboCaiu = false;
            // real output = the one the user picked (22/12, see MotorAparelhos.cs), else current system default (if it is not the cable), else the last one we played to
            // (reconnects run with the cable as default: 7.1 switch), else first real one
            var reais = Aparelhos.Listar(true).Where(a => !a.Virtual).ToList();
            var pad = reais.FirstOrDefault(a => a.Padrao);
            var ultima = estado.TryGetValue("saida", out var us) && us.ValueKind == JsonValueKind.String ? us.GetString() : null;
            var saida = reais.FirstOrDefault(a => a.Nome == Escolhida && a.Nome != escolhidaFalhou) ?? pad ?? reais.FirstOrDefault(a => a.Nome == ultima) ?? reais.FirstOrDefault();
            if (saida == null)
            {
                somSemAparelho = true; Erro = null; Status();
                Log("nenhuma saída de som real: o som espera um aparelho aparecer");
                AvisoGuardado("Sem saída de som. O FAH volta sozinho quando você conectar uma.");
                return false;
            }
            somSemAparelho = false;
            try
            {
                var d = new Destino(saida.Nome); d.AoPerder = x => PerdeuSaida(d, x); d.Abrir(); destinos.Add(d);
                if (!religar && d.CanaisReais > 2) Aviso("Essa saída tem mais de 2 canais: o som toca só na frente esquerda e direita.");
                if (saida.Nome != ultima || Historico("saida").Count == 0) lock (tEstado) { Lembrar("saida", saida.Nome); Base.GravarEstado(estado); }
                Cabo = Cabos.CriarSom();
                var f = new Fluxo(Cabo.Captar.Nome, Som, true); f.AoPerder = x => PerdeuCabo(f, x); f.DefinirDestinos(destinos); f.Abrir(Cabo.Captar); fluxo = f;
                volDe = ""; IgualarVolume(Pulso.Agora);     // cable starts at the real output's volume, before anything plays into it
                PrenderChamadas(saida);
                guarda.Trocar(Cabo.Tocar.Id, saida.Id);
                if (encerrando) guarda.Devolver();          // exit's restore ran while we were switching: undo ours
                LancarGuardiao();
            }
            catch (Exception e)
            {
                Fechar();
                guarda.Devolver(); try { Cabos.TirarSom(); } catch { }
                Log("não ligou: " + e);
                return Falha("Não deu para ligar o som. Os detalhes ficaram no relatório do FAH.");
            }
            Log($"ligado: {fluxo?.NomeReal} ({fluxo?.Canais} canais) -> {string.Join(", ", destinos.Select(d => d.NomeReal))}");
            Cabo71Status();
            Status();
            return true;
        }
    }

    /// <summary>Mixer "Padrão do Windows" (user OK 28/10: real switch). Mic, or FAH off = system default. Som with FAH on =
    /// FAH's real output moves (system default stays on the cable, else the EQ would be bypassed) and exit restores to it.</summary>
    public void TrocarPadrao(bool mic, string id)
    {
        try
        {
            var a = Aparelhos.Listar(!mic).FirstOrDefault(x => x.Id == id);
            if (a == null || a.Virtual) return;
            if (mic && fluxoMic != null) { TrocarMicReal(a); return; }
            lock (trava)
            {
                if (!mic) { escolhidaFalhou = null; lock (tEstado) { estado[ChaveEscolhida] = JsonSerializer.SerializeToElement(a.Nome); Base.GravarEstado(estado); } }
                if (mic || fluxo == null) { PadraoSistema.Definir(id, !mic); Log($"padrão do sistema ({(mic ? "microfone" : "som")}): {a.Nome}"); return; }
                lock (tEstado) { estado["saida"] = JsonSerializer.SerializeToElement(a.Nome); Base.GravarEstado(estado); }
                guarda.NovoOriginal(id);
                Fechar();
            }
            Log("saída do FAH trocada para " + a.Nome);
            Ligar(true);
        }
        catch (Exception e) { Log("trocar padrão: " + e.Message); }
    }

    public string? SaidaAtual => fluxo == null ? null : destinos.FirstOrDefault()?.NomeReal is { Length: > 0 } n ? n : destinos.FirstOrDefault()?.Nome;
    /// <summary>Endpoint programs play into while FAH routes sound; null = off.</summary>
    public string? CaboSomEntrada => fluxo != null ? Cabo?.Tocar.Id : null;

    public void Desligar()
    {
        lock (trava) { caboCaiu = false; somSemAparelho = false; Fechar(); guarda.Devolver(); Cabos.TirarSom(); Cabo = null; Status(); }
    }

    void Fechar()
    {
        fluxo?.Fechar(); fluxo = null;
        foreach (var d in destinos) d.Fechar();
        destinos.Clear();
    }

    bool Falha(string msg) { Erro = msg; Log(msg); Status(); return false; }

    /// <summary>Notice for the UI (ui\base\ponte.js): tipo "toast" = short transient balloon, "erro" = red banner (click = retry).</summary>
    public void Aviso(string texto, string tipo = "toast") => Enviar("aviso", new { texto, tipo });

    readonly List<string> pendentes = [];    // toasts raised before the page loaded (AoEnviar drops them)
    bool paginaPronta;
    /// <summary>Same as Aviso, but kept until the page is up (Janela calls PaginaPronta on NavigationCompleted).</summary>
    void AvisoGuardado(string texto)
    {
        lock (pendentes) { if (!paginaPronta) { pendentes.Add(texto); return; } }
        Aviso(texto);
    }
    public void PaginaPronta()
    {
        string[] fila;
        lock (pendentes) { paginaPronta = true; fila = [.. pendentes]; pendentes.Clear(); }
        foreach (var t in fila) Aviso(t);
    }

    /// <summary>A module may expose a public "Task Preparar()" (background load, e.g. Som 7.1 HRTF set). A fault there would be
    /// lost silently, so the host watches the task: log line + toast. Reflection keeps it out of the contract and the module.</summary>
    void ObservarPreparo(IModulo m)
    {
        if (m.GetType().GetMethod("Preparar", Type.EmptyTypes) is not { } mi || mi.ReturnType != typeof(Task)) return;
        try { if (mi.Invoke(m, null) is Task t) t.ContinueWith(x => FalhaPreparo(m, x.Exception!.GetBaseException()), TaskContinuationOptions.OnlyOnFaulted); }
        catch (Exception e) { FalhaPreparo(m, e.InnerException ?? e); }
    }
    void FalhaPreparo(IModulo m, Exception e)
    {
        Log($"{m.Id}: preparo falhou: {e.GetType().Name}: {e.Message}");
        AvisoGuardado($"O {m.Nome} não carregou, então o som vai tocar sem ele. O motivo ficou no log do FAH.");
    }

    /// <summary>Real output unplugged/invalidated while running (callback from NAudio's playback thread: only queue the work).
    /// 17/12: automatic, see MotorAparelhos.cs (previous device, or wait for one; no banner).</summary>
    void PerdeuSaida(Destino d, Exception? ex)
    {
        Log("saída perdeu o aparelho " + d.NomeReal + ": " + (ex?.Message ?? "parou sozinha"));
        Task.Run(() =>
        {
            Thread.Sleep(500);                                    // let Windows finish updating its device list
            lock (trava)
            {
                if (fluxo == null || !destinos.Contains(d)) return;
                Fechar();
                SaidaPerdida(d.NomeReal);
            }
        });
    }

    /// <summary>Input cable stopped by itself: same teardown, then the cable check (veil comes back if it is gone).</summary>
    void PerdeuCabo(Fluxo f, Exception? ex)
    {
        Log("cabo perdeu a captura " + f.NomeReal + ": " + (ex?.Message ?? "parou sozinha"));
        Task.Run(() =>
        {
            lock (trava)
            {
                if (fluxo != f) return;
                Fechar(); Cabo = null; Status();
                caboCaiu = true; relMudou?.Change(1000, Timeout.Infinite);   // sound server restarted: Conferir opens it again when it answers
            }
        });
    }

    public void Status() => Enviar("motor", new { ligado = Ligado, erro = Erro, entrada = fluxo?.NomeReal, saidas = destinos.Select(d => d.NomeReal).ToArray() });

    /// <summary>Levels for the UI meters (0..1 peaks since last call) + health.</summary>
    public object Niveis()
    {
        var f = fluxo;
        var fm = fluxoMic;
        var r = new { entrada = f?.Pico ?? 0, uso = Math.Round(f?.UsoPct ?? 0, 2), mic = fm?.Pico ?? 0, micSai = destMic?.Pico ?? 0,
            saidas = destinos.Select(d => new { nome = d.NomeReal, pico = d.Pico, fila = Math.Round(d.Principal.FilaMs, 1), faltas = d.Principal.Subcargas }).ToArray() };
        if (f != null) f.Pico = 0;
        if (fm != null) fm.Pico = 0;
        if (destMic != null) destMic.Pico = 0;
        foreach (var d in destinos) d.Pico = 0;
        return r;
    }

    /// <summary>Separate process waits for our PID; if we die with the guard pending, it gives the default back.</summary>
    bool guardiao;

    void LancarGuardiao()
    {
        if (guardiao) return;
        guardiao = true;
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--guardiao {Environment.ProcessId}") { UseShellExecute = false, CreateNoWindow = true }); }
        catch (Exception e) { Log("guardião: " + e.Message); }
    }

    [System.Runtime.InteropServices.DllImport("libc")] static extern nint syscall(nint n, nint a, nint b);
    [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)] static extern int poll(ref Olha p, nuint n, int ms);
    struct Olha { public int Fd; public short Quer, Veio; }

    /// <summary>Sleeps until the process ends. .NET asks 10 times a second for a process that is not a child; the kernel (5.3+) tells it
    /// at once through a pidfd (434 = pidfd_open on x64 and arm64). Older kernel = the .NET way.</summary>
    static void EsperarFim(int pid)
    {
        try
        {
            int fd = (int)syscall(434, pid, 0);
            if (fd >= 0) { var p = new Olha { Fd = fd, Quer = 1 }; int r; while ((r = poll(ref p, 1, -1)) < 0 && System.Runtime.InteropServices.Marshal.GetLastPInvokeError() == 4) { } if (r > 0) return; }
        }
        catch { }
        try { Process.GetProcessById(pid).WaitForExit(); } catch { }
    }

    public static void Guardiao(int pid)
    {
        EsperarFim(pid);
        Thread.Sleep(500);
        if (!Unica.Livre()) return;                                 // FAH was opened again meanwhile: it cleans up by itself
        PadraoSistema.Log = Pulso.Log = Base.Log;
        LimparOrfaos();
    }

    int devolvido;

    /// <summary>system defaults (sound + mic) back to what they were before FAH, right now. Exit, logoff/shutdown (Janela:
    /// WM_QUERYENDSESSION) and Dispose call it; runs once, without the engine lock (a stuck audio call must not keep Windows on the
    /// cable). Watching stops first so nothing pulls the default back to the cable afterwards.</summary>
    public void DevolverPadroes(string motivo)
    {
        if (Interlocked.Exchange(ref devolvido, 1) == 1) return;
        try { ducking?.Dispose(); } catch (Exception e) { Log("ducking: " + e.Message); }   // other programs' volumes back first
        PararVigiaPadrao();
        // wait (bounded) for a Tratar/Ligar already inside the lock to finish, so it can't put the cable back after the restore
        if (trava.TryEnter(500)) trava.Exit();
        try { Log($"saída ({motivo}): devolvendo o padrão do sistema"); guarda.Devolver(); } catch (Exception e) { Log("devolver padrão: " + e.Message); }
        try { guardaMic.Devolver(); } catch (Exception e) { Log("devolver microfone padrão: " + e.Message); }
        Log("saída: padrão do sistema devolvido");
    }

    public void Dispose()
    {
        // if exit hangs (even inside the restore), end the process anyway (the guardian process restores a guard that is still
        // pending and turns off the cables FAH turned on)
        new Thread(() => { Thread.Sleep(8000); Base.Log("saída travou: encerrando à força"); Process.GetCurrentProcess().Kill(); }) { IsBackground = true }.Start();
        DevolverPadroes("fechar");                              // 02/11: first, before any teardown that could hang
        saude.Dispose();
        PararChamadas();
        relInj?.Dispose(); relInj = null;
        lock (trava) { FecharMic(); guardaMic.Devolver(); }      // "micliga" stays: the mic comes back on next start
        Log("saída: microfone fechado");
        FecharClones();
        FecharBypass();
        Desligar();
        Log("saída: som fechado");
        foreach (var m in Modulos) { try { m.Parar(); } catch { } }
        try { Cabos.TirarSom(); Cabos.TirarMic(); } catch (Exception e) { Log("tirar cabos: " + e.Message); }
        Log("saída: pronto");
    }
}
