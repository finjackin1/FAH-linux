// Sound devices by NAME (what the saved settings hold), system default switch + guard
// (stores the original default on disk; restored on exit and on next start if we crashed).
using System.Text.Json;

namespace FAH.Audio;

public sealed record Aparelho(string Id, string Nome, bool Saida, bool Padrao, bool Virtual);

public static class Aparelhos
{
    /// <summary>Outputs or inputs. "Copy of an output" inputs (monitors) are never listed.</summary>
    public static List<Aparelho> Listar(bool saida)
    {
        var r = Pulso.Agora; var pad = PadraoSistema.Atual(saida);
        return [.. r.Disps.Where(d => d.Saida == saida && !d.Monitor && d.Id != "auto_null").Select(d => new Aparelho(d.Id, d.Nome, saida, d.Id == pad, d.Virtual))];
    }

    /// <summary>Exact name; else start of name; "" = default.</summary>
    public static Aparelho? Achar(bool saida, string nome)
    {
        var lst = Listar(saida);
        if (string.IsNullOrEmpty(nome)) return lst.FirstOrDefault(d => d.Padrao);
        var ex = lst.FirstOrDefault(d => d.Nome == nome);
        if (ex != null) return ex;
        var b = nome.Split('(')[0].Trim().ToLowerInvariant();
        return b == "" ? null : lst.FirstOrDefault(d => d.Nome.ToLowerInvariant().StartsWith(b)) ?? lst.FirstOrDefault(d => d.Nome.ToLowerInvariant().Contains(b));
    }

    public static Disp? Por(string id) => Pulso.Agora.Disps.FirstOrDefault(d => d.Id == id);
}

/// <summary>System default output (or input: <paramref name="saida"/> false = the mic guard). FAH_SIMULAR_PADRAO=&lt;file&gt; = tests:
/// reads/writes that file (mic: file + ".mic"), the system untouched.</summary>
public sealed class PadraoSistema(string arquivoGuarda, bool saida = true)
{
    public static bool Simulando => Environment.GetEnvironmentVariable("FAH_SIMULAR_PADRAO") != null;
    static string? SimuladoDe(bool saida) => Environment.GetEnvironmentVariable("FAH_SIMULAR_PADRAO") is { } f ? (saida ? f : f + ".mic") : null;

    public static string? Atual(bool saida = true)
    {
        if (SimuladoDe(saida) is { } f) return File.Exists(f) ? File.ReadAllText(f).Trim() : null;
        var r = Pulso.Agora; var id = saida ? r.PadraoSaida : r.PadraoEntrada;
        return id == "" ? null : id;
    }

    public static void Definir(string id, bool saida = true)
    {
        if (SimuladoDe(saida) is { } f) { File.WriteAllText(f, id); return; }
        if (!Pulso.Padrao(id, saida)) throw new InvalidOperationException("o sistema não aceitou o padrão " + id);
    }

    public static Action<string>? Log;
    readonly object trava = new();

    /// <summary>Switch the default to <paramref name="id"/> (FAH's cable), storing the original once (never overwrites a pending guard).
    /// The cable itself is never stored: <paramref name="real"/> goes in its place.</summary>
    public void Trocar(string id, string real)
    {
        lock (trava)
        {
            var o = Atual(saida); if (o == null || o.StartsWith("fah_")) o = real;
            if (!File.Exists(arquivoGuarda)) { Directory.CreateDirectory(Path.GetDirectoryName(arquivoGuarda)!); File.WriteAllText(arquivoGuarda, JsonSerializer.Serialize(new { saida = o })); }
            if (Atual(saida) != id) Definir(id, saida);
        }
    }

    /// <summary>User picked another default while FAH holds the cable: exit gives this one back instead.</summary>
    public void NovoOriginal(string id) { lock (trava) if (File.Exists(arquivoGuarda)) File.WriteAllText(arquivoGuarda, JsonSerializer.Serialize(new { saida = id })); }

    /// <summary>Give the original default back (on exit, or at start if the last run died).</summary>
    public bool Devolver()
    {
        lock (trava)
        {
            if (!File.Exists(arquivoGuarda)) return false;
            try
            {
                var id = JsonDocument.Parse(File.ReadAllText(arquivoGuarda)).RootElement.GetProperty("saida").GetString();
                if (!string.IsNullOrEmpty(id)) Definir(id, saida);
            }
            catch (InvalidOperationException e) { Log?.Invoke($"padrão {(saida ? "som" : "microfone")} não voltou: {e.Message}"); return false; }   // server down: guard kept for the guardian / next start
            catch (Exception e) { Log?.Invoke("guarda do padrão ilegível: " + e.Message); }
            try { File.Delete(arquivoGuarda); } catch { }
            return true;
        }
    }
}
