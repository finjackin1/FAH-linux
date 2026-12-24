// The window lives in a small helper (casca/casca.py: GTK4 + WebKitGTK, tray icon, global hotkeys, file dialogs). One JSON per line each way:
// here -> helper {"c": command, ...}; helper -> here {"e": event, ...}. If it dies the sound keeps going and it is started again.
using System.Diagnostics;
using System.Text.Json;

namespace FAH;

sealed class Casca(Action<JsonElement> aoEvento, Action aoMorrer)
{
    Process? p;
    readonly Lock trava = new();

    public void Abrir(object inicio)
    {
        var i = new ProcessStartInfo("/usr/bin/python3") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false), StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
        i.ArgumentList.Add("-I"); i.ArgumentList.Add(Environment.GetEnvironmentVariable("FAH_CASCA") ?? Path.Combine(Base.Raiz, "casca", "casca.py"));
        var n = Process.Start(i) ?? throw new InvalidOperationException("python3 não abriu");
        lock (trava) p = n;
        new Thread(() =>
        {
            while (n.StandardOutput.ReadLine() is { } l)
                try { aoEvento(JsonDocument.Parse(l).RootElement.Clone()); } catch (Exception e) { Base.Log("casca: " + e.Message + ": " + l[..Math.Min(l.Length, 200)]); }
            n.WaitForExit(); aoMorrer();
        }) { IsBackground = true, Name = "casca" }.Start();
        new Thread(() => { while (n.StandardError.ReadLine() is { } l) if (l.Trim() != "") Base.Log("casca: " + l); }) { IsBackground = true, Name = "casca-erros" }.Start();
        Mandar(inicio);
    }

    public void Mandar(object o)
    {
        try { var l = JsonSerializer.Serialize(o); lock (trava) { if (p is { HasExited: false }) { p.StandardInput.WriteLine(l); p.StandardInput.Flush(); } } }
        catch (Exception e) when (e is IOException or InvalidOperationException) { }      // closing: aoMorrer handles it
    }

    public void Fechar()
    {
        Mandar(new { c = "sair" });
        try { if (p is { } x && !x.WaitForExit(2000)) x.Kill(); } catch { }
    }
}
