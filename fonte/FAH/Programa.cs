// Entry: single instance; --guardiao PID = restore guard; --esperar PID = restart after a backup import; --bandeja = start hidden;
// --aparelhos = lists what FAH sees; --atalho ID = a hotkey, where the desktop runs a command for it (COSMIC, GNOME); --teste-mic = mic modules on noise, no device.
using System.Runtime.InteropServices;

namespace FAH;

static class Programa
{
    static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--guardiao") { Motor.Guardiao(int.Parse(args[1])); return 0; }
        if (args.Length >= 1 && args[0] == "--teste-mic") return TesteMic();
        if (args.Length >= 1 && args[0] == "--aparelhos") return Aparelhos();
        if (args.Length >= 2 && args[0] == "--atalho" && (Unica.Atalho(args[1]) || args[1] != "abrir")) return 0;   // closed: only "abrir" opens it
        int ie = Array.IndexOf(args, "--esperar");
        if (ie >= 0 && ie + 1 < args.Length && int.TryParse(args[ie + 1], out var velho)) try { using var p = System.Diagnostics.Process.GetProcessById(velho); p.WaitForExit(30000); } catch { }
        bool bandeja = args.Contains("--bandeja");          // started by the system: hidden in the tray (unless cfg.minimizado is off)
        using var unica = Unica.Pegar(!bandeja);
        if (unica == null) return 0;                        // already open: that one shows itself
        try
        {
            Configuracoes.ImportarPendente();               // a backup chosen before the restart goes in before anything reads the state
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;   // no long blocking GC over the audio threads
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Base.Log("erro fatal: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (_, e) => Base.Log("erro: " + e.Exception.GetBaseException().Message);
            using var motor = new Motor();
            Base.Log($"aberto; módulos: {string.Join(", ", motor.Modulos.Select(m => m.Id))} (+{(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms desde o início)");
            Task.Run(motor.Ligar);
            var janela = new Janela(motor, bandeja);
            unica.AoMostrar(janela.Mostrar); unica.AoAtalho(janela.AtalhoDeFora);
            // logout / shutdown / kill: the defaults go back at once, then the normal exit
            void Fim(PosixSignalContext c) { c.Cancel = true; motor.DevolverPadroes("sessão terminando"); janela.Sair(); }
            using var s1 = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Fim); using var s2 = PosixSignalRegistration.Create(PosixSignal.SIGINT, Fim); using var s3 = PosixSignalRegistration.Create(PosixSignal.SIGHUP, Fim);
            janela.Rodar();
            return 0;
        }
        catch (Exception e) { Base.Log("não abriu: " + e); Console.Error.WriteLine("O FAH não conseguiu abrir: " + e.Message); return 1; }
    }

    static int Aparelhos()
    {
        var r = Audio.Pulso.Agora;
        foreach (var d in r.Disps) Console.WriteLine($"{(d.Saida ? "saída" : d.Monitor ? "monitor" : "entrada")} | {d.Nome} | {d.Id} | {d.Canais} canais {d.Taxa} Hz {d.Bits} bits | {d.Vol:P0}{(d.Mudo ? " mudo" : "")}{(d.Id == r.PadraoSaida || d.Id == r.PadraoEntrada ? " | padrão" : "")}");
        foreach (var s in r.Sessoes) Console.WriteLine($"{(s.Som ? "tocando" : "gravando")} | {s.X} | {Audio.Programas.Nome(s.X, s.App)} | pid {s.Pid} | {s.Vol:P0}{(s.Mudo ? " mudo" : "")}{(s.Parada ? " parado" : "")} | ícone {(Audio.Programas.Icone(s.X, s.Icone) == null ? "não" : "sim")}");
        foreach (var p in Audio.Programas.Abertos()) Console.WriteLine($"aberto | {p.X} | {p.I.Nome}");
        return r.Disps.Count > 0 ? 0 : 1;
    }

    /// <summary>Loads the modules like the app (own load contexts, onnxruntime from modulos\), runs the mic chain on noise for 4 s of
    /// audio (the suppressor model loads in the background meanwhile) and logs in/out level. 0 = model ran and lowered the noise.</summary>
    static int TesteMic()
    {
        var erros = new List<string>();
        var mods = Carregador.Carregar(Base.Modulos, erros);
        foreach (var e in erros) Base.Log("teste-mic: módulo recusado: " + e);
        var host = new HostTeste();
        foreach (var m in mods) { try { m.Iniciar(host); } catch (Exception e) { Base.Log("teste-mic: " + m.Id + ": " + e.Message); } }
        var vazio = System.Text.Json.JsonDocument.Parse("{}").RootElement;
        foreach (var m in mods) m.Receber("ligado", vazio);
        var c = new Audio.Cadeia(); c.Definir(mods.SelectMany(m => m.Efeitos).Where(e => e.Lado == Contrato.Lado.Mic));
        var rnd = new Random(1); var buf = new float[2048]; double ein = 0, eout = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int b = 0; b < 400; b++)                         // 400 x 1024 = 8.5 s of audio, paced so the model can load
        {
            for (int i = 0; i < 1024; i++) buf[2 * i] = buf[2 * i + 1] = (float)(0.03 * (rnd.NextDouble() * 2 - 1));
            double si = 0; for (int i = 0; i < 2048; i++) si += buf[i] * buf[i];
            c.Processar(buf, 1024);
            double so = 0; for (int i = 0; i < 2048; i++) so += buf[i] * buf[i];
            if (b >= 300) { ein += si; eout += so; }
            if (b < 100) Thread.Sleep(20);
        }
        double queda = 10 * Math.Log10(ein / Math.Max(eout, 1e-20));
        Base.Log($"teste-mic: {mods.Count} módulos, cadeia mic: {string.Join(" > ", c.Efeitos.Select(e => e.Id))}; ruído branco -{queda:F1} dB no fim, {sw.ElapsedMilliseconds} ms");
        foreach (var m in mods) try { m.Parar(); } catch { }
        return queda > 10 ? 0 : 1;
    }

    sealed class HostTeste : Contrato.IHost
    {
        public void Enviar(string tipo, object dados) { }
        public string PastaDados(string id) => Path.Combine(Path.GetTempPath(), "fah-teste-" + id);
        public void Log(string texto) => Base.Log("teste-mic: " + texto);
        public int Taxa => 48000;
    }
}
