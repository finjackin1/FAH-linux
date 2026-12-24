// Single instance: a Unix socket in the session's runtime folder. A second FAH says "mostrar" to the first and leaves.
using System.Net.Sockets;

namespace FAH;

sealed class Unica : IDisposable
{
    static string Arq => Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Path.GetTempPath(), Environment.GetEnvironmentVariable("FAH_SOQUETE") ?? "fah.sock");
    readonly Socket s;
    Action? aoMostrar;

    Unica(Socket s) { this.s = s; new Thread(Ouvir) { IsBackground = true, Name = "unica" }.Start(); }

    public void AoMostrar(Action a) => aoMostrar = a;

    static bool Falar(string t)
    {
        try { using var c = new Socket(AddressFamily.Unix, SocketType.Stream, 0); c.Connect(new UnixDomainSocketEndPoint(Arq)); if (t != "") c.Send(System.Text.Encoding.UTF8.GetBytes(t)); return true; }
        catch (SocketException) { return false; }
    }

    /// <summary>No FAH running.</summary>
    public static bool Livre() => !Falar("");

    /// <summary>null = another one is running (told to show itself when <paramref name="mostrar"/>).</summary>
    public static Unica? Pegar(bool mostrar)
    {
        if (Falar(mostrar ? "mostrar" : "")) return null;
        try { File.Delete(Arq); } catch { }                       // left by a FAH that died
        var s = new Socket(AddressFamily.Unix, SocketType.Stream, 0);
        s.Bind(new UnixDomainSocketEndPoint(Arq)); s.Listen(4);
        return new(s);
    }

    void Ouvir()
    {
        var b = new byte[64];
        while (true)
            try { using var c = s.Accept(); c.ReceiveTimeout = 1000; int n = c.Receive(b); if (n > 0 && System.Text.Encoding.UTF8.GetString(b, 0, n) == "mostrar") aoMostrar?.Invoke(); }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { if (!s.IsBound) return; }
    }

    public void Dispose() { s.Dispose(); try { File.Delete(Arq); } catch { } }
}
