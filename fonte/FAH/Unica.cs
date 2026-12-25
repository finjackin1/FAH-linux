// Single instance: a Unix socket in the session's runtime folder. A second FAH says "mostrar" or "atalho ID" to the first and leaves.
using System.Net.Sockets;

namespace FAH;

sealed class Unica : IDisposable
{
    static string Arq => Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Path.GetTempPath(), Environment.GetEnvironmentVariable("FAH_SOQUETE") ?? "fah.sock");
    readonly Socket s;
    Action<string>? aoMostrar;
    Action<string, string>? aoAtalho;
    /// <summary>What the desktop hands to a program it starts so its window may come to the front.</summary>
    static string Passe => (Environment.GetEnvironmentVariable("XDG_ACTIVATION_TOKEN") ?? Environment.GetEnvironmentVariable("DESKTOP_STARTUP_ID") ?? "").Trim();

    Unica(Socket s) { this.s = s; new Thread(Ouvir) { IsBackground = true, Name = "unica" }.Start(); }

    public void AoMostrar(Action<string> a) => aoMostrar = a;
    public void AoAtalho(Action<string, string> a) => aoAtalho = a;

    static bool Falar(string t)
    {
        try { using var c = new Socket(AddressFamily.Unix, SocketType.Stream, 0); c.Connect(new UnixDomainSocketEndPoint(Arq)); if (t != "") c.Send(System.Text.Encoding.UTF8.GetBytes(t)); return true; }
        catch (SocketException) { return false; }
    }

    /// <summary>Hotkey run as a command by the desktop. False = no FAH running.</summary>
    public static bool Atalho(string id) => Falar($"atalho {id} {Passe}");

    /// <summary>No FAH running.</summary>
    public static bool Livre() => !Falar("");

    /// <summary>null = another one is running (told to show itself when <paramref name="mostrar"/>).</summary>
    public static Unica? Pegar(bool mostrar)
    {
        if (Falar(mostrar ? "mostrar " + Passe : "")) return null;
        try { File.Delete(Arq); } catch { }                       // left by a FAH that died
        var s = new Socket(AddressFamily.Unix, SocketType.Stream, 0);
        s.Bind(new UnixDomainSocketEndPoint(Arq)); s.Listen(4);
        return new(s);
    }

    void Ouvir()
    {
        var b = new byte[512];
        while (true)
            try { using var c = s.Accept(); c.ReceiveTimeout = 1000; int n = c.Receive(b); var t = System.Text.Encoding.UTF8.GetString(b, 0, Math.Max(n, 0)); var p = t.Split(' '); if (p[0] == "mostrar") aoMostrar?.Invoke(p.ElementAtOrDefault(1) ?? ""); else if (p[0] == "atalho" && p.Length > 1) aoAtalho?.Invoke(p[1], p.ElementAtOrDefault(2) ?? ""); }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { if (!s.IsBound) return; }
    }

    public void Dispose() { s.Dispose(); try { File.Delete(Arq); } catch { } }
}
