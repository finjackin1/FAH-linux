// Host side of the window: engine <-> page. The window itself (GTK, page, tray, hotkeys, dialogs) is the helper of Casca.cs.
// Page -> here: {tipo, ...}; here -> page: {tipo, dados} (ui/base/ponte.js dispatches). Everything runs on one queue thread (Rodar).
using System.Collections.Concurrent;
using System.Text.Json;
using FAH.Audio;

namespace FAH;

sealed class Janela
{
    readonly Motor motor;
    readonly Mesa mesa = new();
    readonly Casca casca;
    readonly BlockingCollection<Action> fila = [];
    readonly System.Threading.Timer relogio, relogioEsp;
    volatile bool sair; bool pronto, micIniciado;
    volatile bool oculta;                             // in the tray or minimised: only messages the page must act on go through
    readonly bool comecaOculta;
    Cfg cfg = new();                                  // Settings screen values (estado key "cfg")
    bool? iconeLig, iconeModo;                        // what the tray icon shows now (sent only on change)
    readonly List<string> atalhosFalha = [];
    static readonly string[] IdsAtalho = ["ligar", "mic", "preset", "abrir"];
    static readonly Dictionary<string, string> NomesAtalho = new() { ["ligar"] = "Ligar ou desligar o FAH", ["mic"] = "Microfone no mudo", ["preset"] = "Próximo preset", ["abrir"] = "Abrir o FAH", ["segurar"] = "Segurar para mudo" };
    bool micAntes;                                    // mic chain was on when the hotkey turned everything off
    readonly List<DateTime> quedas = [];              // helper crashes

    public Janela(Motor m, bool oculto = false)
    {
        motor = m;
        cfg = Cfg.De(m.Estado.TryGetValue("cfg", out var c0) ? c0 : null);
        comecaOculta = oculta = oculto && cfg.Minimizado;
        casca = new(e => Fazer(() => Evento(e)), () => Fazer(CascaCaiu));
        vigia.AoMudar = a => MandarUI("programas", new { abertos = a });
        if (m.Estado.TryGetValue("eq2", out var e2)) EqExtras(e2);
        if (cfg.Inicio) Configuracoes.AplicarInicio(true);       // also rewrites the path if the folder moved
        motor.AoEnviar = (t, d) => { if (!(oculta && t is "micvoz" or "micauto")) MandarUI(t, d); };
        mesa.ArqDesligados = Path.Combine(Base.Dados, "aparelhos-desligados.json");
        mesa.Log = Base.Log; mesa.SaidaFah = () => motor.SaidaAtual; mesa.MicFah = () => motor.MicAtual; mesa.CaboMicFah = () => motor.CaboMicAtual;
        mesa.AoMudar = d => MandarUI("mixer", d);
        mesa.AoNivel = d => MandarUI("mixniv", d);
        mesa.Aviso = t => MandarUI("aviso", new { tipo = "erro", texto = t });
        mesa.AoFixar = l => motor.Receber("mixfixos", JsonSerializer.SerializeToElement(l));
        if (m.Estado.TryGetValue("mixfixos", out var fx)) try { mesa.Fixos = fx.Deserialize<List<Fixo>>() ?? []; } catch { }
        // copies with their own volume: Mesa holds the original's stream at the floor, the copy undoes it (MotorCopiaVol)
        mesa.Independente = motor.Independente; mesa.HaCopias = motor.HaCopiasProprias;
        motor.Sessao = x => mesa.Sessao.TryGetValue(x, out var s) ? s : null; motor.AoMudarCopias = mesa.Acordar;
        mesa.Vigiar();
        relogio = new(_ => Fazer(() =>
        {
            AtualizarBandeja();
            if (pronto && !oculta && (motor.Ligado || motor.MicLigado)) Mandar("niveis", motor.Niveis());
        }), null, Timeout.Infinite, Timeout.Infinite);
        relogioEsp = new(_ => Fazer(MandarEspectro), null, Timeout.Infinite, Timeout.Infinite);
        Task.Run(async () =>
        {
            await Task.Delay(60000);
            while (true)                              // left in the tray for days: next day's backup too (Diario skips if today's exists)
            {
                var c = cfg;
                if (c.BackupDiario) { Configuracoes.Diario(c.BackupQtd); MandarUI("cfginfo", InfoCfg()); }
                await Task.Delay(TimeSpan.FromHours(1));
            }
        });
    }

    void Fazer(Action a) { try { fila.Add(a); } catch (InvalidOperationException) { } }

    /// <summary>Runs until the user quits.</summary>
    public void Rodar()
    {
        AbrirCasca(comecaOculta);
        foreach (var a in fila.GetConsumingEnumerable()) try { a(); } catch (Exception e) { Base.Log("janela: " + e); }
        relogio.Dispose(); relogioEsp.Dispose(); vigia.Dispose();
        casca.Fechar();                                          // disappears at once; the shutdown below runs behind
        try { mesa.SoltarPisos(); } catch { }                    // originals held at the floor get their real volume back
    }

    void AbrirCasca(bool escondida)
    {
        pronto = false; iconeLig = null;
        var est = motor.Estado.TryGetValue("tam", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : "max";
        // saved state goes in before any screen script runs (modules read App.estado when they register)
        string script = "window.FAH_SALVO=" + JsonSerializer.Serialize(motor.Estado) + ";window.FAH_DEV=" + (Base.Dev ? "true" : "false") + ";window.FAH_ZERO=" + (Base.Zero ? "true" : "false") + ";window.FAH_DISP=" + JsonSerializer.Serialize(Dispositivos()) + ";";
        casca.Abrir(new { c = "inicio", ui = Base.Ui, webview = Base.Pasta("webview"), tam = est, oculta = escondida, script, devtools = Environment.GetEnvironmentVariable("FAH_DEVTOOLS") == "1" });
        AtualizarBandeja(); RegistrarAtalhos();
    }

    void CascaCaiu()
    {
        if (sair) return;
        var ag = DateTime.UtcNow; quedas.Add(ag); quedas.RemoveAll(q => (ag - q).TotalSeconds > 60);
        Base.Log($"a janela caiu ({quedas.Count})"); pronto = false;
        if (quedas.Count > 3) { Base.Log("a janela não fica de pé: fechando o FAH"); Sair(); return; }
        Task.Delay(1000).ContinueWith(_ => Fazer(() => { if (!sair) AbrirCasca(oculta); }));
    }

    static string Txt(JsonElement r, string k) => r.GetProperty(k).GetString() ?? "";
    static bool Sim(JsonElement r, string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;

    void Evento(JsonElement e)
    {
        switch (Txt(e, "e"))
        {
            case "ui": Recebeu(e.GetProperty("m")); break;
            case "carregou": Carregou(); break;
            case "janela": Visibilidade(!Sim(e, "visivel"), Sim(e, "max"), Txt(e, "tam")); break;
            case "tam": motor.Receber("tam", e.GetProperty("tam")); break;
            case "atalho": Atalho(Txt(e, "id"), Sim(e, "baixo")); break;
            case "atalhos": AtalhosProntos(e.GetProperty("falha"), e.TryGetProperty("motivo", out var mo) ? mo.GetString() ?? "" : ""); break;
            case "dialogo": if (dialogos.Remove(e.GetProperty("id").GetInt32(), out var f) && e.GetProperty("arq").GetString() is { Length: > 0 } arq) f(arq); break;
            case "menu": if (Txt(e, "acao") == "sair") Sair(); break;
            case "fechar": if (cfg.XBandeja) casca.Mandar(new { c = "esconder" }); else Sair(); break;      // Alt+F4 = same as the X
        }
    }

    bool maxAgora; string tamAgora = "max";
    void Visibilidade(bool esconde, bool max, string tam)
    {
        maxAgora = max; tamAgora = tam;
        if (esconde != oculta)
        {
            oculta = esconde;
            if (oculta) motor.SoltarAB();                 // a hidden window can not be holding the A/B button
            PorEspectro(); Relogio();
            if (!oculta && pronto)
            {
                foreach (var (t, d) in retido.ToList()) Mandar(t, d);
                retido.Clear();
                foreach (var (t, d) in avisos.ToList()) Mandar(t, d);
                avisos.Clear();
            }
        }
        if (pronto && !oculta) Mandar("janela", new { max, tam });
    }
    void Relogio() => relogio.Change(0, oculta ? 1000 : 100);

    void Carregou()
    {
        Tempo("página: carregada");
        pronto = true; Mandar("janela", new { max = maxAgora, tam = tamAgora }); motor.Status(); motor.CaboStatus(); motor.PaginaPronta(); Relogio();
        if (!micIniciado) { micIniciado = true; Task.Run(motor.MicInicio); } else motor.StatusMic();
        EnviarInfo();
        Mandar("programas", new { abertos = vigia.Abertos }); Mandar("eqatalhos", new { falha = atalhosPreFalha.ToArray() }); AvisarAtalhos();
        PorEspectro();
    }

    static void Tempo(string quando) => Base.Log($"tempo: {quando} +{(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms");

    // ---- tray icon follows the sound engine (gray = off)
    void AtualizarBandeja()
    {
        bool lig = motor.Ligado, modo = cfg.IconeEstado;
        if (iconeLig == lig && iconeModo == modo) return;
        iconeLig = lig; iconeModo = modo;
        casca.Mandar(new { c = "bandeja", cinza = modo && !lig, texto = modo ? (lig ? "FAH — som ligado" : "FAH — som desligado") : "FAH" });
    }

    // ---- global hotkeys: the desktop holds them (in the helper: KGlobalAccel, or commands "FAH --atalho ID" in COSMIC and GNOME). Ids: Settings ones by name, "segurar", presets "p0", "p1"...
    void RegistrarAtalhos()
    {
        var l = new List<object>(); atalhosFalha.Clear();
        foreach (var id in IdsAtalho.Append("segurar"))
        {
            string s = cfg.Atalhos.GetValueOrDefault(id, ""); if (s == "") continue;
            if (Configuracoes.Analisar(s, id == "segurar") == null) { if (id != "segurar") atalhosFalha.Add(id); Base.Log($"atalho {id} ({s}): teclas inválidas"); continue; }
            l.Add(new { id, teclas = s, nome = NomesAtalho[id] });
        }
        for (int i = 0; i < Math.Min(atalhosPre.Count, MaxPreset); i++) if (Configuracoes.Analisar(atalhosPre[i].Tecla) != null) l.Add(new { id = "p" + i, teclas = atalhosPre[i].Tecla, nome = "Preset: " + atalhosPre[i].Nome });
        casca.Mandar(new { c = "atalhos", lista = l, programa = Environment.ProcessPath });
    }

    string motivoDito = "", atalhosMotivo = "";                         // why this desktop could not hold them (plain sentence)
    void AtalhosProntos(JsonElement falha, string motivo)
    {
        atalhosMotivo = motivo;
        var f = falha.EnumerateArray().Select(x => x.GetString()!).ToList();
        foreach (var id in f.Where(x => (IdsAtalho.Contains(x) || x == "segurar" && motivo != "") && !atalhosFalha.Contains(x))) { atalhosFalha.Add(id); Base.Log($"atalho {id} ({cfg.Atalhos.GetValueOrDefault(id)}): {(motivo == "" ? "em uso por outro programa" : motivo)}"); }
        atalhosPreFalha.Clear();
        for (int i = 0; i < atalhosPre.Count; i++) if (f.Contains("p" + i) || Configuracoes.Analisar(atalhosPre[i].Tecla) == null) atalhosPreFalha.Add(atalhosPre[i].Nome);
        if (pronto) { Mandar("eqatalhos", new { falha = atalhosPreFalha.ToArray() }); EnviarInfo(); }
        AvisarAtalhos();
    }

    /// <summary>Hotkeys another program owns: one notice on the screen (Settings shows "Em uso" next to each).</summary>
    void AvisarAtalhos()
    {
        if (!pronto) return;
        if (atalhosMotivo != "" && atalhosMotivo != motivoDito) MandarUI("aviso", new { texto = motivoDito = atalhosMotivo });     // once, not at every list sent
        if (atalhosFalha.Count == 0 || atalhosMotivo != "") return;
        var nomes = atalhosFalha.Select(id => cfg.Atalhos.GetValueOrDefault(id, ""));
        MandarUI("aviso", new { texto = "Atalho em uso por outro programa: " + string.Join(", ", nomes) + ". Escolha outras teclas em Configurações." });
    }

    /// <summary>Hotkey that came as a command (Unica).</summary>
    public void AtalhoDeFora(string id, string passe) => Fazer(() => { if (id == "abrir") Mostrar(passe); else if (id != "segurar") Atalho(id, true); });

    void Atalho(string id, bool baixo)
    {
        if (id == "segurar") { motor.Momentaneo("micsegura", JsonSerializer.SerializeToElement(baixo)); MandarUI("micsegura", baixo); return; }
        if (!baixo) return;
        if (id.Length > 1 && id[0] == 'p' && int.TryParse(id[1..], out var i)) { if (pronto && i < atalhosPre.Count) Mandar("atalho", new { acao = "usar", nome = atalhosPre[i].Nome }); return; }
        switch (id)
        {
            case "ligar": AtalhoLigar(); break;
            case "mic": AtalhoMic(); break;
            case "preset": if (pronto) Mandar("atalho", new { acao = "preset" }); break;
            case "abrir": Mostrar(); break;
        }
    }

    // ---- preset hotkeys and program rules of the Som EQ preset manager (eq-presets.js), read from the eq2 state the page saves
    const int MaxPreset = 64;
    List<(string Nome, string Tecla)> atalhosPre = [];
    string assinaturaPre = "";
    readonly List<string> atalhosPreFalha = [];
    readonly VigiaProgramas vigia = new();

    void EqExtras(JsonElement eq)
    {
        if (eq.ValueKind != JsonValueKind.Object) return;
        var at = new List<(string, string)>();
        if (eq.TryGetProperty("teclas", out var a) && a.ValueKind == JsonValueKind.Object)
            foreach (var p in a.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String && p.Value.GetString() is { Length: > 0 } s) at.Add((p.Name, s));
        string sig = string.Join("\n", at.Select(x => x.Item1 + "\t" + x.Item2));
        if (sig != assinaturaPre) { assinaturaPre = sig; atalhosPre = at; RegistrarAtalhos(); }
        var r = new List<string>();
        if (eq.TryGetProperty("programas", out var pr) && pr.ValueKind == JsonValueKind.Object) foreach (var p in pr.EnumerateObject()) r.Add(p.Name);
        vigia.Regras(r);
    }


    // open programs for "Adicionar programa": rule key (program name), name people know, icon
    void ListarProgramas() => Task.Run(() =>
    {
        try { MandarUI("listaprogramas", new { itens = Programas.Abertos().Where(p => p.I.Id != "io.github.finjackin1.FAH").Select(p => Programa(p.X)).ToArray() }); }
        catch (Exception e) { Base.Log("listar programas: " + e.Message); MandarUI("listaprogramas", new { itens = Array.Empty<object>() }); }
    });

    static object Programa(string x) => new { x = x.ToLowerInvariant(), nome = Programas.Nome(x), arq = x, ico = Programas.Icone(x) };

    void ProcurarPrograma() => Dialogo("abrir", "Escolher programa", "Programas", "*", "/usr/share/applications", "", arq =>
        MandarUI("programaescolhido", Programa(arq.EndsWith(".desktop") && Programas.Itens().FirstOrDefault(i => arq.EndsWith("/" + i.Id + ".desktop")) is { Exe.Length: > 0 } i ? i.Exe : Path.GetFileNameWithoutExtension(arq))));

    void Icones(JsonElement arqs)
    {
        var l = arqs.ValueKind == JsonValueKind.Array ? arqs.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Distinct().Take(64).ToList() : [];
        Task.Run(() => { var r = new Dictionary<string, string>(); foreach (var a in l) if (Programas.Icone(a) is { } i) r[a] = i; MandarUI("icones", r); });
    }

    // ---- file dialogs (in the helper): answer comes back as an event; canceled = nothing
    readonly Dictionary<int, Action<string>> dialogos = []; int nDialogo;
    void Dialogo(string modo, string titulo, string filtro, string padrao, string pasta, string nome, Action<string> pronto)
    {
        dialogos[++nDialogo] = pronto;
        casca.Mandar(new { c = "dialogo", id = nDialogo, modo, titulo, filtro, padrao, pasta, nome });
    }
    static string Mesa_ => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    // preset export: the page has no file access, so the save window is here
    void SalvarArquivo(string nome, string texto)
    {
        nome = nome.Replace('/', ' ').Trim();
        Dialogo("salvar", "Exportar presets", "Presets do FAH (*.fahpreset)", "*.fahpreset", Mesa_, (nome == "" ? "Presets do FAH" : nome) + ".fahpreset", arq =>
        {
            try { File.WriteAllText(arq, texto, new System.Text.UTF8Encoding(false)); Mandar("arquivosalvo", new { ok = true, nome = Path.GetFileName(arq) }); }
            catch (Exception e) { Base.Log("exportar presets: " + e.Message); Mandar("arquivosalvo", new { ok = false }); }
        });
    }

    void Backup(string acao)
    {
        if (acao == "exportar")
            Dialogo("salvar", "Salvar backup do FAH", "Backup do FAH (*.zip)", "*.zip", Mesa_, $"FAH-backup-{DateTime.Now:yyyy-MM-dd}.zip", destino => Task.Run(() =>
            {
                try { Configuracoes.Exportar(destino); MandarUI("aviso", new { texto = "Backup salvo." }); }
                catch (Exception e) { Base.Log("backup exportar: " + e.Message); MandarUI("aviso", new { tipo = "erro", texto = "Não consegui salvar o backup." }); }
            }));
        else if (acao == "importar")
            Dialogo("abrir", "Escolher backup do FAH", "Backup do FAH (*.zip)", "*.zip", Mesa_, "", arq =>
            {
                if (!Configuracoes.EhBackup(arq)) { Mandar("aviso", new { tipo = "erro", texto = "Esse arquivo não é um backup do FAH." }); return; }
                try
                {
                    Configuracoes.PrepararImportacao(arq);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, $"--esperar {Environment.ProcessId}") { UseShellExecute = false });
                    Base.Log("backup importar: reiniciando");
                    Sair();
                }
                catch (Exception e)
                {
                    Base.Log("backup importar: " + e.Message); Configuracoes.CancelarImportacao();
                    Mandar("aviso", new { tipo = "erro", texto = "Não consegui usar esse backup." });
                }
            });
    }

    /// <summary>Everything off (sound + mic chain, remembering which was on) or back on.</summary>
    void AtalhoLigar()
    {
        bool s = motor.Ligado, mc = motor.MicLigado;
        if (s || mc)
        {
            micAntes = mc;
            Task.Run(() => { try { if (s) motor.Desligar(); if (mc) motor.DesligarMic(); } catch (Exception e) { Base.Log("atalho ligar: " + e.Message); } });
        }
        else
        {
            bool volta = micAntes;
            Task.Run(() => { try { motor.Ligar(); if (volta) motor.LigarMic(); } catch (Exception e) { Base.Log("atalho ligar: " + e.Message); } });
        }
    }

    /// <summary>Mute inside FAH's mic chain (key "micmudo"): the voice going into the cable is silenced; no Windows device is touched.</summary>
    void AtalhoMic()
    {
        bool mudo = !(motor.Estado.TryGetValue("micmudo", out var v) && v.ValueKind == JsonValueKind.True);
        motor.Receber("micmudo", JsonSerializer.SerializeToElement(mudo));
        MandarUI("micmudo", mudo);
        MandarUI("aviso", new { texto = mudo ? "Microfone no mudo" : "Microfone ligado de novo" });
    }

    // ---- Settings (cfg) and info for the screen
    void AplicarCfg(JsonElement valor)
    {
        cfg = Cfg.De(valor);
        Configuracoes.AplicarInicio(cfg.Inicio);
        RegistrarAtalhos();
        AtualizarBandeja();
        if (pronto) EnviarInfo();
    }

    static readonly string Versao = typeof(Janela).Assembly.GetName().Version?.ToString(3) ?? "";
    object InfoCfg() => new { versao = Versao, inicio = Configuracoes.InicioAtivo(), atalhosFalha = atalhosFalha.ToArray(), atalhosMotivo, podeAtualizar = false, ultimoBackup = Configuracoes.UltimoBackup() };
    void EnviarInfo() => Mandar("cfginfo", InfoCfg());

    /// <summary>Message to the page from any thread.</summary>
    void MandarUI(string tipo, object dados) => Fazer(() => Mandar(tipo, dados));

    void Mandar(string tipo, object dados)
    {
        if (!pronto) return;
        if (oculta && !Acordam.Contains(tipo)) { Reter(tipo, dados); return; }
        retido.Remove(tipo);                           // goes now: an older copy must not land again when the window shows
        casca.Mandar(new { c = "ui", m = new { tipo, dados } });
    }

    // hidden or minimised = nothing is posted; what the page missed (last state of each kind, notices in order) goes in one go when the window
    // is back. Level meters are not kept. These need the page to act now: a preset hotkey, a program with a preset, the output switching.
    static readonly HashSet<string> Acordam = ["atalho", "programas", "motor"];
    readonly Dictionary<string, object> retido = [];
    readonly List<(string, object)> avisos = [];

    void Reter(string tipo, object dados)
    {
        if (tipo is "niveis" or "micvoz" or "micauto" or "mixniv" or "espectro") return;
        if (tipo == "aviso") { if (avisos.Count < 20) avisos.Add((tipo, dados)); return; }
        retido[tipo] = dados;
    }

    // Início bars: spectrum before/after the equalizer, only for the view on screen and only while the window shows.
    // "som" / "mic" = around the equalizer; "micetapas" = Início Microfone tab: voice leaving, dB taken by Cancelar ruído {f, n}
    readonly int[] espAntes = new int[Espectro.Bandas], espDepois = new int[Espectro.Bandas];
    string espLado = "";
    Espectro? esp;

    void PorEspectro()
    {
        esp = oculta || espLado == "" ? null : new Espectro { Auto = espLado == "som", Etapas = espLado == "micetapas" };
        motor.Som.Medidor = espLado == "som" ? esp : null;
        motor.Mic.Medidor = espLado is "mic" or "micetapas" ? esp : null;
        relogioEsp.Change(esp != null ? 0 : Timeout.Infinite, 30);
    }

    void MandarEspectro()
    {
        if (!pronto || oculta || esp == null) return;
        if (esp.Etapas) { if (esp.LerEtapas(espAntes, espDepois)) Mandar("espectro", new { f = espAntes, n = espDepois }); }
        else if (esp.Ler(espAntes, espDepois)) Mandar("espectro", new { a = espAntes, d = espDepois });
    }

    void Recebeu(JsonElement r)
    {
        try
        {
            switch (r.GetProperty("tipo").GetString())
            {
                case "estado": { string chave = r.GetProperty("chave").GetString()!; var valor = r.GetProperty("valor"); motor.Receber(chave, valor); if (chave == "cfg") AplicarCfg(valor); else if (chave == "eq2") EqExtras(valor); break; }
                case "programas?": ListarProgramas(); break;
                case "programa-procurar": ProcurarPrograma(); break;
                case "icones?": Icones(r.TryGetProperty("arqs", out var ia) ? ia : default); break;
                case "salvararquivo": SalvarArquivo(Txt(r, "nome"), Txt(r, "texto")); break;
                case "backup": Backup(Txt(r, "acao")); break;
                case "ligar": Task.Run(motor.Ligar); break;
                case "cabo71": { bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.Cabo71(on)); break; }
                case "cabo71?": Task.Run(() => motor.Cabo71Status()); break;
                case "desligar": Task.Run(motor.Desligar); break;
                case "micligar": Task.Run(motor.LigarMic); break;
                case "micdesligar": Task.Run(motor.DesligarMic); break;
                case "micouvirsai": { bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.OuvirSaida(on)); break; }
                case "micouvir": { bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.Ouvir(on)); break; }
                case "micteste": motor.GravarTeste(); break;
                case "mictocar": { string l = Txt(r, "lado"); motor.TocarTeste(l == "" ? null : l); break; }
                case "micouvirvol": { double v = r.TryGetProperty("v", out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : 1; motor.OuvirVolume(v); break; }
                case "mic?": motor.StatusMic(); break;
                case "chamadaslimpas?": motor.StatusChamadasLimpas(); break;
                case "minhavoz": motor.Momentaneo(r.GetProperty("tipo").GetString()!, r.Clone()); break;   // Microfone module command (enroll voice)
                case "clonar": { string x = Txt(r, "x"), ap = Txt(r, "ap"); bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.Clonar(x, ap, on)); break; }
                case "clones?": motor.StatusClones(); motor.StatusCopiaVol(); motor.StatusBypass(); break;
                case "bypass": { string lado = Txt(r, "lado"), id = Txt(r, "id"); bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.Bypass(lado, id, on)); break; }
                case "copiavol": { string x = Txt(r, "x"), ap = Txt(r, "ap"); int? vol = r.TryGetProperty("vol", out var cv) && cv.ValueKind == System.Text.Json.JsonValueKind.Number ? cv.GetInt32() : null;
                    bool? B(string k) => r.TryGetProperty(k, out var e) ? e.ValueKind switch { System.Text.Json.JsonValueKind.True => true, System.Text.Json.JsonValueKind.False => false, System.Text.Json.JsonValueKind.Number => e.GetDouble() != 0, _ => null } : null;
                    bool? cm = B("m"), cs = B("segue"); Task.Run(() => motor.VolumeCopia(ap, x, vol, cm, cs)); break; }
                case "micinjetar": { string x = Txt(r, "x"); bool on = r.GetProperty("on").GetBoolean(); Task.Run(() => motor.Injetar(x, on)); break; }
                case "comparar": motor.Som.Desviar = r.GetProperty("on").GetBoolean(); break;
                case "ab": motor.AB(r); break;
                case "espectro": espLado = Txt(r, "lado"); PorEspectro(); break;
                case "esconder": if (cfg.XBandeja) casca.Mandar(new { c = "esconder" }); else Sair(); break;
                case "sair": Sair(); break;
                case "mixer": mesa.Mostrar(r.GetProperty("on").GetBoolean()); break;
                case "mixvol": mesa.Volume(Txt(r, "id"), r.GetProperty("vol").GetInt32()); break;
                case "mixmudo": mesa.Mudo(Txt(r, "id"), r.GetProperty("m").GetBoolean()); break;
                case "mixapp": mesa.VolumePrograma(Txt(r, "lado"), Txt(r, "x"), r.TryGetProperty("vol", out var av) ? av.GetInt32() : null, r.TryGetProperty("m", out var am) ? am.GetBoolean() : null); break;
                case "mixfmt?": { string id = Txt(r, "id"); Task.Run(() => motor.FormatoLista(id)); break; }
                case "mixfixar": mesa.Fixar(Txt(r, "lado"), Txt(r, "x"), Txt(r, "n"), r.TryGetProperty("id", out var fi) && fi.ValueKind == JsonValueKind.String ? fi.GetString() : null); break;
                case "mixativar": { string id = Txt(r, "id"); bool desativar = r.GetProperty("desativar").GetBoolean(); mesa.Desativar(id, desativar); break; }
                case "mixpadrao": { bool mic = Txt(r, "lado") == "mic"; string id = Txt(r, "id"); Task.Run(() => { motor.TrocarPadrao(mic, id); mesa.Fazer(() => { }); }); break; }
                case "cabo?": Task.Run(motor.RefazerCabo); break;
                case "abrir": Abrir(Txt(r, "url")); break;
                case "zero": if (Base.Dev) Base.PorZero(r.GetProperty("on").GetBoolean()); break;
                case "log": Base.Log("ui: " + r.GetProperty("texto").GetString()); break;
            }
        }
        catch (Exception e) { Base.Log("mensagem da tela: " + e.Message); }
    }

    // cable veil: FAH page and system sound settings only (never any URL from the page)
    static readonly string[] Sites = ["ms-settings:sound", "https://github.com/finjackin1/FAH-linux/releases"];

    static void Abrir(string url)
    {
        if (!Sites.Any(url.StartsWith)) { Base.Log("abrir recusado: " + url); return; }
        if (url != Sites[0]) { try { System.Diagnostics.Process.Start("xdg-open", [url]); } catch (Exception e) { Base.Log("abrir " + url + ": " + e.Message); } return; }
        // each desktop has its own sound settings; the one in use first, then whatever is installed
        (string De, string Prog, string Arg)[] som = [("KDE", "systemsettings", "kcm_pulseaudio"), ("COSMIC", "cosmic-settings", "sound"), ("GNOME", "gnome-control-center", "sound"),
            ("X-Cinnamon", "cinnamon-settings", "sound"), ("", "pavucontrol", ""), ("", "pwvucontrol", "")];
        var aqui = (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Split(':');
        foreach (var (_, prog, arg) in som.OrderBy(s => aqui.Contains(s.De) ? 0 : 1))
            try { System.Diagnostics.Process.Start(prog, arg == "" ? [] : [arg]); return; } catch (System.ComponentModel.Win32Exception) { }
        Base.Log("ajustes de som: nenhum programa de som do sistema encontrado");
    }

    /// <summary>This PC's real devices for the screens (cables and hidden sides left out).</summary>
    static object Dispositivos()
    {
        object Lista(bool saida) => Aparelhos.Listar(saida).Where(a => !a.Virtual).Select((a, i) => new
        {
            id = (saida ? "s" : "m") + i, n = a.Nome, t = saida ? "Saída" : "Microfone", f = 1, p = a.Padrao ? 1 : 0,
            ic = saida ? "fone" : "mic", vol = (int)Math.Round(Math.Min(1, Aparelhos.Por(a.Id)?.Vol ?? 1) * 100),
        }).ToList();
        try { return new { som = Lista(true), mic = Lista(false) }; }
        catch (Exception e) { Base.Log("aparelhos: " + e.Message); return new { som = Array.Empty<object>(), mic = Array.Empty<object>() }; }
    }

    public void Mostrar(string passe = "") => casca.Mandar(new { c = "mostrar", passe });

    public void Sair() { if (sair) return; sair = true; pronto = false; fila.CompleteAdding(); }
}
