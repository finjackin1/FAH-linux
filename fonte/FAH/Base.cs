// Folders next to the exe (portable), log, saved UI state.
using System.IO;
using System.Text.Json;

namespace FAH;

static class Base
{
    public static readonly string Raiz = AppContext.BaseDirectory;
    /// <summary>User folders (config/dados/webview/relatorios/backup) live together in usuario\ beside the exe; if that folder is
    /// read-only (Program Files), ~/.local/share/FAH. "modulos" and "ui" always stay beside the exe (installed with it, never written).</summary>
    public static readonly string[] PastasUsuario = ["config", "dados", "relatorios", "webview", "backup"];
    public static string RaizUsuario => Path.Combine(Raiz, "usuario");
    static readonly Lazy<string> gravavel = new(AcharGravavel);
    static string AcharGravavel()
    {
        var u = RaizUsuario;
        try
        {
            var raiz = u;
            var t = Path.Combine(raiz, "config"); Directory.CreateDirectory(t);
            var prova = Path.Combine(t, ".escrita-" + Environment.ProcessId);
            File.WriteAllText(prova, ""); File.Delete(prova);
            return raiz;
        }
        catch
        {
            if (File.Exists(Path.Combine(u, "config", "estado.json"))) return u;   // saved state is here even if writing fails: never hide it
            var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FAH");
            try { Directory.CreateDirectory(p); } catch { }
            return p;
        }
    }

    public static string Pasta(string nome) { var p = Path.Combine(nome == "modulos" ? Raiz : gravavel.Value, nome); Directory.CreateDirectory(p); return p; }
    public static string Ui => Path.Combine(Raiz, "ui");
    public static string Modulos => Pasta("modulos");
    public static string Dados => Pasta("dados");
    public static string Config => Pasta("config");
    /// <summary>08/11 dev mode: flag file usuario\config\dev (never in the release zip). Off = no Dev screen and the "dev" key is never applied.</summary>
    public static bool Dev => File.Exists(Path.Combine(Config, "dev"));
    /// <summary>08/11 Dev "Iniciar do zero": flag file usuario\config\zero (dev mode only). On = every start ignores estado.json and nothing is saved;
    /// the flag is the only thing kept between runs. Decided once per run (first LerEstado), so toggling mid-session counts from the next start.</summary>
    public static bool Zero => Dev && File.Exists(Path.Combine(Config, "zero"));
    static bool zeroSessao;
    public static void PorZero(bool on)
    {
        try { var f = Path.Combine(Config, "zero"); if (on) File.WriteAllText(f, ""); else File.Delete(f); Log("iniciar do zero: " + (on ? "ligado" : "desligado") + " (vale ao abrir de novo)"); }
        catch (Exception ex) { Log("iniciar do zero: " + ex.Message); }
    }
    // zero state = flat / off: every module switch off, both EQs on Plano with tone 0, Estéreo+ off. Missing keys = factory defaults.
    const string BandasZero = "[{\"t\":\"grave\",\"f\":90,\"g\":0,\"q\":0.7,\"on\":1},{\"t\":\"pico\",\"f\":900,\"g\":0,\"q\":1.4,\"on\":1},{\"t\":\"pico\",\"f\":3500,\"g\":0,\"q\":1,\"on\":1},{\"t\":\"agudo\",\"f\":10000,\"g\":0,\"q\":0.7,\"on\":1}]";
    const string EqZero = "{\"modo\":\"grafico\",\"equ\":true,\"tone\":true,\"limit\":false,\"pre\":0,\"g\":[0,0,0,0,0,0,0,0,0,0],\"bass\":0,\"treble\":0,\"teto\":0,\"preset\":\"Plano\",\"sel\":0,\"bandas\":" + BandasZero + ",\"meus\":{}}";
    const string EstadoZero = "{\"ligado\":{\"eq\":false,\"efeitos\":false,\"som71\":false,\"eqmic\":false,\"ruido\":false,\"voz\":false},\"eq2\":" + EqZero + ",\"eqmic\":" + EqZero
        + "}";
    static readonly Lock trava = new();

    public static void Log(string t)
    {
        try { lock (trava) File.AppendAllText(Path.Combine(Pasta("relatorios"), "fah.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {t}{Environment.NewLine}"); }
        catch { }
    }

    static string ArqEstado => Path.Combine(Config, "estado.json");

    /// <summary>UI state keys (eq2, ...) saved between runs.</summary>
    public static Dictionary<string, JsonElement> LerEstado()
    {
        zeroSessao = Zero;
        if (zeroSessao) { Log("iniciar do zero: estado salvo ignorado nesta sessão"); return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(EstadoZero)!; }
        try { return SemChavesVelhas(JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(ArqEstado)) ?? []); }
        catch { return []; }
    }

    /// <summary>11/12: "Reforçar voz" and the mic EQ's voice volume (vm comp / ganho / alvo) went into "Cancelar ruído": their saved keys go.</summary>
    static Dictionary<string, JsonElement> SemChavesVelhas(Dictionary<string, JsonElement> e)
    {
        e.Remove("reforco");
        static void Tirar(Dictionary<string, JsonElement> e, string chave, params string[] nomes)
        {
            if (!e.TryGetValue(chave, out var v) || v.ValueKind != JsonValueKind.Object) return;
            var o = System.Text.Json.Nodes.JsonObject.Create(v)!;
            bool mudou = false;
            foreach (var n in nomes) mudou |= o.Remove(n);
            if (mudou) e[chave] = JsonSerializer.SerializeToElement(o);
        }
        Tirar(e, "ligado", "reforco");
        Tirar(e, "vm", "comp", "ganho", "alvo");
        return e;
    }

    public static void GravarEstado(Dictionary<string, JsonElement> e)
    {
        if (zeroSessao) return;                         // zero session: estado.json keeps the last normal session, untouched
        try { var tmp = ArqEstado + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(e)); File.Move(tmp, ArqEstado, true); }
        catch (Exception ex) { Log("gravar estado: " + ex.Message); }
    }
}
