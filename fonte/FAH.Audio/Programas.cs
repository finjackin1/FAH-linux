// Who a program is on Linux: key (executable name, what ProcessName was on Windows), the name people know and the icon (.desktop files).
using System.Text.RegularExpressions;

namespace FAH.Audio;

public static class Programas
{
    /// <summary>Key of a stream: its executable; Wine/Proton = the game's .exe; Electron = its app folder.</summary>
    public static string Chave(Sessao s)
    {
        // a sandboxed program (Flatpak) reports a pid of its own numbering: only trusted when that process really is this program
        var bin = Path.GetFileName(s.Binario);
        if (s.Pid != 0 && (bin == "" || Exe(s.Pid) == bin) && DoProcesso(s.Pid) is { Length: > 0 } x) return x;
        if (bin.StartsWith("wine") && s.App.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return SemExe(s.App);
        if (bin != "") return SemExe(bin);
        return s.App.Trim();
    }

    static string SemExe(string n) => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;

    static string Exe(uint pid)
    {
        string e; try { e = new FileInfo($"/proc/{pid}/exe").LinkTarget ?? ""; } catch { return ""; }
        return Path.GetFileName(e.EndsWith(" (deleted)") ? e[..^10] : e);         // program updated while open
    }

    /// <summary>Same key for any process (preset rules); "" = gone or not ours to read.</summary>
    public static string DoProcesso(uint pid)
    {
        var n = Exe(pid); if (n == "") return "";
        bool wine = n.StartsWith("wine", StringComparison.OrdinalIgnoreCase), interp = n.StartsWith("electron") || Regex.IsMatch(n, @"^(python|node|java|perl|ruby|bash|sh$)");
        if (!wine && !interp) return n;
        string[] a; try { a = File.ReadAllText($"/proc/{pid}/cmdline").Split('\0', StringSplitOptions.RemoveEmptyEntries); } catch { return n; }
        if (wine) { var e = a.FirstOrDefault(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)); return e == null ? n : SemExe(e.Split('\\', '/')[^1]); }
        var arq = a.Skip(1).FirstOrDefault(x => !x.StartsWith('-') && x.Contains('/'));
        if (arq == null) return n;
        var b = Path.GetFileName(arq);
        return b.StartsWith("app") || b.StartsWith("resources") ? Path.GetFileName(Path.GetDirectoryName(arq) ?? "") is { Length: > 0 } p ? p : n : Path.GetFileNameWithoutExtension(b);
    }

    public static IEnumerable<uint> Processos()
    {
        foreach (var d in Directory.EnumerateDirectories("/proc")) if (uint.TryParse(Path.GetFileName(d), out var p)) yield return p;
    }

    // ---- .desktop files, read once per run (again after 5 min: a program installed meanwhile)
    public sealed record Item(string Id, string Nome, string Icone, string Exe, string Classe, bool Escondido);
    static List<Item> itens = []; static long lido = long.MinValue / 2; static readonly object trava = new();

    static IEnumerable<string> Pastas()
    {
        var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } h ? h : casa + "/.local/share";
        yield return casa + "/.local/share/flatpak/exports/share"; yield return "/var/lib/flatpak/exports/share";
        foreach (var p in (Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } d ? d : "/usr/local/share:/usr/share").Split(':', StringSplitOptions.RemoveEmptyEntries)) yield return p;
    }

    public static List<Item> Itens()
    {
        lock (trava)
        {
            if (Environment.TickCount64 - lido < 300000) return itens;
            var l = new List<Item>(); var vistos = new HashSet<string>();
            foreach (var pa in Pastas().Distinct().Select(p => Path.Combine(p, "applications")).Where(Directory.Exists))
                foreach (var f in Directory.EnumerateFiles(pa, "*.desktop", SearchOption.AllDirectories))
                    try
                    {
                        var id = Path.GetRelativePath(pa, f).Replace('/', '-')[..^8]; if (!vistos.Add(id)) continue;
                        var k = new Dictionary<string, string>(); bool dentro = false;
                        foreach (var li in File.ReadLines(f))
                        {
                            if (li.StartsWith('[')) { if (dentro) break; dentro = li.Trim() == "[Desktop Entry]"; continue; }
                            int i = li.IndexOf('='); if (dentro && i > 0) k.TryAdd(li[..i].Trim(), li[(i + 1)..].Trim());
                        }
                        if (k.GetValueOrDefault("Type") != "Application") continue;
                        var partes = k.GetValueOrDefault("Exec", "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim('"')).SkipWhile(x => x == "env" || x.Contains('=')).ToArray();
                        l.Add(new(id, k.GetValueOrDefault("Name[pt_BR]") ?? k.GetValueOrDefault("Name", id), k.GetValueOrDefault("Icon", ""), partes.Length > 0 ? SemExe(Path.GetFileName(partes[0])) : "",
                            k.GetValueOrDefault("StartupWMClass", ""), k.GetValueOrDefault("NoDisplay") == "true" || k.GetValueOrDefault("Hidden") == "true"));
                    }
                    catch { }
            itens = l; lido = Environment.TickCount64; return l;
        }
    }

    static Item? Achar(string x)
    {
        bool I(string a) => a.Equals(x, StringComparison.OrdinalIgnoreCase);
        var l = Itens();
        return l.FirstOrDefault(i => !i.Escondido && I(i.Exe)) ?? l.FirstOrDefault(i => I(i.Classe) || I(i.Id)) ?? l.FirstOrDefault(i => I(i.Id.Split('.')[^1])) ?? l.FirstOrDefault(i => I(i.Exe));
    }

    /// <summary>Name shown for a program: its menu entry, else what it told the sound server, else the key.</summary>
    public static string Nome(string x, string app = "") => Achar(x)?.Nome ?? (app is "" or "Chromium" ? (x.Length > 0 ? char.ToUpper(x[0]) + x[1..] : x) : app);

    /// <summary>Icon as a data URI, null = letter.</summary>
    public static string? Icone(string x, string dica = "")
    {
        foreach (var n in new[] { Achar(x)?.Icone, dica, x.ToLowerInvariant() })
            if (!string.IsNullOrEmpty(n) && Arquivo(n) is { } f)
                try { return $"data:image/{(f.EndsWith(".svg") ? "svg+xml" : "png")};base64," + Convert.ToBase64String(File.ReadAllBytes(f)); } catch { }
        return null;
    }

    static readonly string[] Tamanhos = ["64x64", "96x96", "128x128", "scalable", "256x256", "48x48", "512x512", "32x32"];
    static string? Arquivo(string n)
    {
        if (n.StartsWith('/')) return File.Exists(n) && (n.EndsWith(".png") || n.EndsWith(".svg")) ? n : null;
        foreach (var p in Pastas().Distinct())
            foreach (var t in Tamanhos)
                foreach (var e in new[] { ".png", ".svg" })
                    if (Path.Combine(p, "icons/hicolor", t, "apps", n + e) is var f && File.Exists(f)) return f;
        foreach (var f in new[] { $"/usr/share/pixmaps/{n}.png", $"/usr/share/pixmaps/{n}.svg", $"/usr/share/icons/breeze-dark/apps/48/{n}.svg", $"/usr/share/icons/breeze/apps/48/{n}.svg" }) if (File.Exists(f)) return f;
        return null;
    }

    /// <summary>Programs open now with a menu entry. The desktop starts each one in its own unit, app-[launcher-]ID[@x|-pid].service/.scope.</summary>
    public static List<(string X, Item I)> Abertos()
    {
        var r = new Dictionary<string, (string, Item)>(); var por = Itens().Where(i => !i.Escondido).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var p in Processos().Order())
        {
            string c; try { c = File.ReadAllText($"/proc/{p}/cgroup"); } catch { continue; }
            var m = Regex.Match(c, @"/app-([^/]+?)(@[^/]*)?\.(service|scope)"); if (!m.Success) continue;
            var u = Regex.Replace(m.Groups[1].Value, @"\\x([0-9a-f]{2})", k => ((char)Convert.ToInt32(k.Groups[1].Value, 16)).ToString()); u = Regex.Replace(u, @"-\d+$", "");
            Item? it = null; for (var t = u; it == null && t != ""; t = t.Contains('-') ? t[(t.IndexOf('-') + 1)..] : "") por.TryGetValue(t, out it);
            if (it == null || r.ContainsKey(it.Id)) continue;
            var x = DoProcesso(p); if (x is "" or "bash" or "sh" or "bwrap" || x.Contains("crashpad")) continue;
            r[it.Id] = (x, it);
        }
        return [.. r.Values.OrderBy(v => v.Item2.Nome, StringComparer.CurrentCultureIgnoreCase)];
    }
}
