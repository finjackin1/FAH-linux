// Mic path (B5, docs\contexto\plano-mic.md): real mic -> Fluxo -> Mic chain -> render side of the 2nd cable (VAC Line 2);
// Windows default mic (all roles) = capture side of that cable, so Discord/games get the clean voice. Guard file restores it.
// "Ouvir minha voz" = processed voice also on the headphones; "Gravar 5 s e ouvir" = record the processed voice, play it back.
using System.IO;
using System.Text.Json;
using FAH.Audio;
using FAH.Contrato;

namespace FAH;

sealed partial class Motor
{
    public readonly Cadeia Mic = new();
    readonly PadraoSistema guardaMic = new(Path.Combine(Base.Dados, "padrao-mic-original.json"), false);
    Fluxo? fluxoMic;
    Destino? destMic;
    Cabo? caboMic;
    public bool MicLigado => fluxoMic != null;
    public string? ErroMic { get; private set; }
    /// <summary>Real mic FAH records now (null = mic path off).</summary>
    public string? MicAtual => fluxoMic?.NomeReal;
    /// <summary>Endpoint id FAH plays the voice (+ programs sent into the mic) to; null = mic path off.</summary>
    public string? CaboMicAtual => fluxoMic != null ? caboMic?.Tocar.Id : null;
    /// <summary>Endpoint programs record the FAH mic from; null = mic path off.</summary>
    public string? CaboMicEntrada => fluxoMic != null ? caboMic?.Captar.Id : null;
    const string ChaveMic = "micliga";

    void IniciarMic()
    {
        Mic.Definir(Modulos.SelectMany(m => m.Efeitos).Where(e => e.Lado == Lado.Mic));
        Log("ordem mic: " + string.Join(" > ", Mic.Efeitos.Select(e => e.Id)));
    }

    /// <summary>At start: the mic path always comes on (31/10, user: Line 2 = Windows default mic whenever FAH is open).</summary>
    public void MicInicio() => LigarMic();

    public bool LigarMic() => LigarMic(false);

    bool LigarMic(bool religar)
    {
        lock (trava)
        {
            if (fluxoMic != null) { StatusMic(); return true; }
            if (encerrando) return false;
            ErroMic = null;
            if (!religar && guardaMic.Devolver()) Log("microfone padrão do sistema devolvido (a última sessão caiu)");
            micCaiu = false;
            var reais = Aparelhos.Listar(false).Where(a => !a.Virtual).ToList();
            var ultimo = estado.TryGetValue("mic", out var um) && um.ValueKind == JsonValueKind.String ? um.GetString() : null;
            var mic = reais.FirstOrDefault(a => a.Padrao) ?? reais.FirstOrDefault(a => a.Nome == ultimo) ?? reais.FirstOrDefault();
            if (mic == null)
            {
                micSemAparelho = true; ErroMic = null;
                Log("nenhum microfone real: o microfone espera um aparelho aparecer");
                StatusMic();
                AvisoGuardado("Sem microfone. O FAH volta sozinho quando você conectar um.");
                return false;
            }
            micSemAparelho = false;
            try
            {
                var cb = Cabos.CriarMic();
                var d = new Destino(cb.Tocar.Nome); d.AoPerder = x => PerdeuCaboMic(d, x); d.Abrir(); destMic = d;
                var f = new Fluxo(mic.Nome, Mic); f.AoPerder = x => PerdeuMic(f, x); f.DefinirDestinos([d]); f.Escutas = [.. f.Escutas, MedirVoz]; f.Abrir(mic); fluxoMic = f; caboMic = cb;
                guardaMic.Trocar(cb.Captar.Id, mic.Id);   // 29/11 user: exit always gives the real mic back, never leaves the cable as default mic
                if (encerrando) guardaMic.Devolver();       // exit's restore ran while we were switching: undo ours
                LancarGuardiao();
                lock (tEstado) { Lembrar("mic", mic.Nome); estado[ChaveMic] = JsonSerializer.SerializeToElement(true); Base.GravarEstado(estado); }
            }
            catch (Exception e)
            {
                FecharMic();
                guardaMic.Devolver();
                Log("o microfone não ligou: " + e);
                return FalhaMic("O microfone não ligou. Os detalhes ficaram no relatório do FAH.");
            }
            Log($"microfone ligado: {mic.Nome} ({fluxoMic?.Canais} canais, {fluxoMic?.TaxaAparelho} Hz) -> {caboMic?.Tocar.Nome}; programas gravam {caboMic?.Captar.Nome}");
            SincronizarInjecoes();
        }
        StatusMic();
        return true;
    }

    public void DesligarMic()
    {
        lock (trava)
        {
            micCaiu = false; micSemAparelho = false; 
            FecharMic(); guardaMic.Devolver(); Cabos.TirarMic();
            lock (tEstado) { estado[ChaveMic] = JsonSerializer.SerializeToElement(false); Base.GravarEstado(estado); }
        }
        Log("microfone desligado: o sistema voltou a usar o microfone direto");
        StatusMic();
    }

    void FecharMic()
    {
        PararOuvir(); PararOuvirSaida();
        FecharInjecoes();
        fluxoMic?.Fechar(); fluxoMic = null; errosMic = 0;
        destMic?.Fechar(); destMic = null; caboMic = null;
    }

    bool FalhaMic(string msg) { ErroMic = msg; Log(msg); StatusMic(); return false; }

    /// <summary>Real mic unplugged while running (capture thread callback: only queue). 17/12: automatic, see MotorAparelhos.cs
    /// (previous mic, or wait for one; no banner).</summary>
    void PerdeuMic(Fluxo f, Exception? ex)
    {
        Log("microfone perdeu o aparelho " + f.NomeReal + ": " + (ex?.Message ?? "parou sozinho"));
        Task.Run(() => { Thread.Sleep(500); lock (trava) { if (fluxoMic != f) return; MicPerdido(f.NomeReal); } });
    }

    /// <summary>Second cable (where the clean voice is played) lost while running.</summary>
    void PerdeuCaboMic(Destino d, Exception? ex)
    {
        Log("cabo do microfone perdeu o aparelho: " + (ex?.Message ?? "parou sozinho"));
        Task.Run(() => { lock (trava) { if (destMic != d) return; FecharMic(); StatusMic(); micCaiu = true; relMudou?.Change(1000, Timeout.Infinite); } });
    }

    /// <summary>Mixer "Padrão do Windows" on the mic side while the mic path is on: FAH records another real mic (Windows stays on the cable).</summary>
    void TrocarMicReal(Aparelho a)
    {
        lock (tEstado) { Lembrar("mic", a.Nome); Base.GravarEstado(estado); }
        guardaMic.NovoOriginal(a.Id);
        bool ouvia = leitorOuvir != null, ouviaSai = fluxoSai != null;
        lock (trava) FecharMic();
        Log("microfone do FAH trocado para " + a.Nome);
        LigarMicCom(a);
        if (ouvia) Ouvir(true);
        if (ouviaSai) OuvirSaida(true);
    }

    void LigarMicCom(Aparelho a)
    {
        lock (trava)
        {
            if (fluxoMic != null || encerrando) return;
            try
            {
                var cb = Cabos.CriarMic();
                var d = new Destino(cb.Tocar.Nome); d.AoPerder = x => PerdeuCaboMic(d, x); d.Abrir(); destMic = d;
                var f = new Fluxo(a.Nome, Mic); f.AoPerder = x => PerdeuMic(f, x); f.DefinirDestinos([d]); f.Escutas = [.. f.Escutas, MedirVoz]; f.Abrir(a); fluxoMic = f; caboMic = cb;
                guardaMic.Trocar(cb.Captar.Id, a.Id);   // 29/11: same, real mic replaces the cable on exit
                if (encerrando) guardaMic.Devolver();       // exit's restore ran while we were switching: undo ours
            }
            catch (Exception e)
            {
                FecharMic(); guardaMic.Devolver();
                Log("o microfone não ligou: " + e);
                FalhaMic("O microfone não ligou. Os detalhes ficaram no relatório do FAH."); return;
            }
            SincronizarInjecoes();
        }
        StatusMic();
    }

    public void StatusMic() => Enviar("mic", new
    {
        ligado = MicLigado, erro = ErroMic, semCabo = false, podeInstalar = false, instalaErro = (string?)null, entrada = fluxoMic?.NomeReal, saida = caboMic?.Captar.Nome, ouvir = leitorOuvir != null, ouvirSai = fluxoSai != null, injeta = Injetados(),
        uso = Math.Round(fluxoMic?.UsoPct ?? 0, 1), taxa = fluxoMic?.TaxaAparelho ?? 0, ouvirVol = VolumeOuvir(),
    });

    // ---- hearing yourself
    Destino? destOuvir;                 // own output when the Som path is off
    Leitor? leitorOuvir;
    Action<ReadOnlySpan<float>>? escutaOuvir;

    /// <summary>Output for hearing the mic: FAH's Som output when on, else the Windows default real output.</summary>
    (Destino d, bool proprio)? SaidaOuvir()
    {
        if (destinos.Count > 0) return (destinos[0], false);
        var reais = Aparelhos.Listar(true).Where(a => !a.Virtual).ToList();
        var ultima = estado.TryGetValue("saida", out var us) && us.ValueKind == JsonValueKind.String ? us.GetString() : null;
        var s = reais.FirstOrDefault(a => a.Padrao) ?? reais.FirstOrDefault(a => a.Nome == ultima) ?? reais.FirstOrDefault();
        if (s == null) return null;
        var d = new Destino(s.Nome); d.Abrir(); return (d, true);
    }

    public void Ouvir(bool on)
    {
        lock (trava)
        {
            PararOuvir();
            if (on && fluxoMic is { } f)
            {
                try
                {
                    if (SaidaOuvir() is not var (d, proprio)) { Log("ouvir: nenhuma saída real"); Aviso("Sem saída de som para ouvir."); }
                    else
                    {
                        var lt = d.NovoLeitor("ouvir-mic", 40);
                        lt.Volume = VolumeOuvir();
                        escutaOuvir = lr => lt.Empurrar(lr);
                        f.Escutas = [.. f.Escutas, escutaOuvir];
                        leitorOuvir = lt; destOuvir = proprio ? d : null; donoOuvir = d;
                    }
                }
                catch (Exception e) { Log("ouvir: " + e.Message); }
            }
        }
        StatusMic();
    }

    Destino? donoOuvir;

    void PararOuvir()
    {
        if (fluxoMic is { } f && escutaOuvir != null) f.Escutas = [.. f.Escutas.Where(x => x != escutaOuvir)];
        if (leitorOuvir != null) donoOuvir?.Remover(leitorOuvir);
        destOuvir?.Fechar();
        destOuvir = null; donoOuvir = null; leitorOuvir = null; escutaOuvir = null;
    }

    // ---- 01/11 "Ouvir o que sai no microfone": records the cable's capture side (= exactly what Discord gets: voice + programs) onto the headphones
    Fluxo? fluxoSai;
    Leitor? leitorSai;
    Destino? donoSai, destSai;

    public void OuvirSaida(bool on)
    {
        lock (trava)
        {
            PararOuvirSaida();
            if (on && fluxoMic != null && caboMic is { } cb)
            {
                try
                {
                    if (SaidaOuvir() is not var (d, proprio)) { Log("ouvir saída do mic: nenhuma saída real"); Aviso("Sem saída de som para ouvir."); }
                    else
                    {
                        var lt = d.NovoLeitor("ouvir-saida-mic", 60);
                        leitorSai = lt; donoSai = d; destSai = proprio ? d : null;
                        var f = new Fluxo(cb.Captar.Nome, new Cadeia()) { Escutas = [lr => lt.Empurrar(lr)] };
                        f.Abrir(cb.Captar); fluxoSai = f;
                    }
                }
                catch (Exception e) { Log("ouvir saída do mic: " + e.Message); PararOuvirSaida(); }
            }
        }
        StatusMic();
    }

    void PararOuvirSaida()
    {
        try { fluxoSai?.Fechar(); } catch { }
        if (leitorSai != null) donoSai?.Remover(leitorSai);
        destSai?.Fechar();
        fluxoSai = null; leitorSai = null; donoSai = null; destSai = null;
    }

    // ---- "Gravar e comparar": 8 s recorded at once before the chain (original) and after it (with effects); played back on the
    // headphones, switching A/B at the same spot. UI: 'micteste' {fase: gravando|pronto|tocando, resta, lado, pos, dur, tem}.
    const int SegTeste = 8;
    int testando;
    float[]? gravCru, gravFx;
    int gravN;
    volatile string? tocarLado;          // "cru" | "fx" while playing
    volatile int tocarGeracao;

    public void GravarTeste()
    {
        if (fluxoMic is not { } f || Interlocked.Exchange(ref testando, 1) == 1) return;
        PararTocar();
        Task.Run(() =>
        {
            try
            {
                var cru = new float[Fluxo.Taxa * SegTeste * 2]; var fx = new float[cru.Length]; int nc = 0, nf = 0;
                Action<ReadOnlySpan<float>> gc = lr => { int k = Math.Min(lr.Length, cru.Length - nc); if (k > 0) { lr[..k].CopyTo(cru.AsSpan(nc)); nc += k; } };
                Action<ReadOnlySpan<float>> gf = lr => { int k = Math.Min(lr.Length, fx.Length - nf); if (k > 0) { lr[..k].CopyTo(fx.AsSpan(nf)); nf += k; } };
                f.EscutasCru = [.. f.EscutasCru, gc]; f.Escutas = [.. f.Escutas, gf];
                try { for (int s = SegTeste; s > 0; s--) { Enviar("micteste", new { fase = "gravando", resta = s }); Thread.Sleep(1000); } }
                finally { f.EscutasCru = [.. f.EscutasCru.Where(x => x != gc)]; f.Escutas = [.. f.Escutas.Where(x => x != gf)]; }
                // the chain delays the voice (AI ~40 ms): line "with effects" up on "original" so A/B switches land on the same word
                int n = Math.Min(nc, nf), atraso = AtrasoEntre(cru, fx, n);
                if (atraso > 0) { Array.Copy(fx, atraso * 2, fx, 0, n - atraso * 2); n -= atraso * 2; }
                gravCru = cru; gravFx = fx; gravN = n;
                Log($"mic gravar e comparar: {n / 2 / (double)Fluxo.Taxa:0.0} s, atraso dos efeitos {atraso * 1000.0 / Fluxo.Taxa:0} ms");
            }
            catch (Exception e) { Log("teste do mic: " + e.Message); }
            finally { Interlocked.Exchange(ref testando, 0); Enviar("micteste", new { fase = "pronto", tem = gravN > 0, dur = gravN / 2 / (double)Fluxo.Taxa }); }
        });
    }

    /// <summary>Chain delay in frames (0..100 ms): best match of the 2 ms energy envelopes.</summary>
    static int AtrasoEntre(float[] a, float[] b, int n)
    {
        const int Passo = 96; int m = n / 2 / Passo;
        if (m < 50) return 0;
        var ea = new double[m]; var eb = new double[m];
        for (int i = 0; i < m; i++) for (int k = 0; k < Passo; k++) { int j = 2 * (i * Passo + k); ea[i] += Math.Abs(a[j]); eb[i] += Math.Abs(b[j]); }
        int melhor = 0; double mv = double.MinValue;
        for (int lag = 0; lag <= 50; lag++)
        {
            double s = 0, na = 0, nb = 0;
            for (int i = 0; i + lag < m; i++) { s += ea[i] * eb[i + lag]; na += ea[i] * ea[i]; nb += eb[i + lag] * eb[i + lag]; }
            double c = s / Math.Sqrt(na * nb + 1e-20);
            if (c > mv) { mv = c; melhor = lag; }
        }
        return melhor * Passo;
    }

    /// <summary>lado = "cru" (original) | "fx" (with effects) | null (stop). Switching while playing keeps the position.</summary>
    public void TocarTeste(string? lado)
    {
        if (lado is not ("cru" or "fx")) { PararTocar(); return; }
        if (gravCru == null || gravN == 0) return;
        if (tocarLado != null) { tocarLado = lado; return; }        // A/B: same spot, other recording
        tocarLado = lado;
        int ger = ++tocarGeracao;
        Task.Run(() =>
        {
            int n = gravN; var cru = gravCru!; var fx = gravFx!;
            try
            {
                (Destino d, bool proprio)? alvo; lock (trava) alvo = SaidaOuvir();
                if (alvo is not var (d, proprio)) { Aviso("Sem saída de som para ouvir."); return; }
                try
                {
                    var lt = d.NovoLeitor("teste-mic", 60);
                    try
                    {
                        const int Pedaco = 4800;                            // 50 ms (stereo floats)
                        var sw = System.Diagnostics.Stopwatch.StartNew(); int tique = 0;
                        for (int p = 0; p < n && tocarGeracao == ger && tocarLado is { } l; p += Pedaco)
                        {
                            lt.Empurrar((l == "cru" ? cru : fx).AsSpan(p, Math.Min(Pedaco, n - p)));
                            if (++tique % 4 == 0) Enviar("micteste", new { fase = "tocando", lado = l, pos = p / 2 / (double)Fluxo.Taxa, dur = n / 2 / (double)Fluxo.Taxa });
                            int espera = (int)((p + Pedaco) / 2 * 1000L / Fluxo.Taxa - sw.ElapsedMilliseconds);   // paced on the clock, not on sleeps
                            if (espera > 0) Thread.Sleep(espera);
                        }
                        Thread.Sleep(150);
                    }
                    finally { d.Remover(lt); }
                }
                finally { if (proprio) d.Fechar(); }                    // own output never left open (it held the headphones)
            }
            catch (Exception e) { Log("teste do mic (tocar): " + e.Message); }
            finally { if (tocarGeracao == ger) { tocarLado = null; Enviar("micteste", new { fase = "pronto", tem = true, dur = n / 2 / (double)Fluxo.Taxa }); } }
        });
    }

    void PararTocar() { tocarGeracao++; tocarLado = null; }

    /// <summary>"Ouvir minha voz" volume, 0..1.5 (saved; applied live).</summary>
    public void OuvirVolume(double v)
    {
        v = Math.Clamp(double.IsFinite(v) ? v : 1, 0, 1.5);
        lock (tEstado) { estado["micouvirvol"] = JsonSerializer.SerializeToElement(v); Base.GravarEstado(estado); }
        if (leitorOuvir is { } lt) lt.Volume = v;
    }

    double VolumeOuvir() { lock (tEstado) return estado.TryGetValue("micouvirvol", out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), 0, 1.5) : 1; }

    // ---- program sound sent into the mic (Mixer: "Mandar para o microfone"). One process-loopback capture per process,
    // each on its own reader of the cable output (the Destino sums them with the voice). Programs restart = new PIDs: resynced every 1.5 s.
    public Func<string, uint[]>? PidsDe = CapturaPrograma.Sessoes;
    readonly Dictionary<uint, (CapturaPrograma c, Leitor l)> capturas = [];
    readonly HashSet<uint> recusados = [];
    readonly HashSet<string> injAvisados = [];
    System.Threading.Timer? relInj;
    int tiqueInj;

    string[] Injetados()
    {
        lock (tEstado) return estado.TryGetValue("micinjeta", out var v) && v.ValueKind == JsonValueKind.Array
            ? [.. v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)] : [];
    }

    public void Injetar(string x, bool on)
    {
        var l = Injetados().ToList();
        if (on && !l.Contains(x)) l.Add(x); else if (!on) l.Remove(x);
        lock (tEstado) { estado["micinjeta"] = JsonSerializer.SerializeToElement(l); Base.GravarEstado(estado); }
        Log((on ? "mandando para o microfone: " : "parou de mandar para o microfone: ") + x);
        SincronizarInjecoes();
        StatusMic();
    }

    void SincronizarInjecoes()
    {
        lock (trava)
        {
            relInj ??= new System.Threading.Timer(_ => { try { SincronizarInjecoes(); } catch { } }, null, 1500, 1500);
            var d = destMic;
            var quer = d == null || PidsDe == null ? [] : Injetados().SelectMany(x => PidsDe(x).Select(p => (p, x))).DistinctBy(q => q.p).ToDictionary(q => q.p, q => q.x);
            foreach (var pid in capturas.Keys.Where(p => !quer.ContainsKey(p)).ToList())
            {
                var (c, l) = capturas[pid]; c.Dispose(); d?.Remover(l); capturas.Remove(pid); xInj.Remove(pid);
            }
            // 01/11 diagnosis (friends: music louder than voice, meter: music low): levels every ~15 s while something is sent
            if (capturas.Count > 0 && ++tiqueInj % 10 == 0)
                Log($"mic nível: alvo {NivelPrograma.AlvoVoz:F0} dB, voz medida {VozDb:F1} dB; " + string.Join("; ", capturas.Select(k => $"{xInj.GetValueOrDefault(k.Key)} {k.Key}: programa {k.Value.c.Nivel?.NivelDb:F1} dB, ganho {k.Value.c.Nivel?.GanhoDb:F1} dB, vol {k.Value.c.Volume:F2}")));
            if (d == null) { AtualizarVivas(true); return; }
            foreach (var (pid, x) in quer.Where(q => !capturas.ContainsKey(q.Key) && !recusados.Contains(q.Key)))
            {
                var l = d.NovoLeitor("programa-" + pid, 60);
                var xx = x; var c = new CapturaPrograma(pid, l) { Ganho = () => GanhoDe("mic", xx), Nivel = new() };
                try { c.Abrir(); capturas[pid] = (c, l); xInj[pid] = x; }
                catch (Exception e)
                {
                    c.Dispose(); d.Remover(l); recusados.Add(pid); Log($"mandar para o microfone (processo {pid}): {e.Message}");
                    if (injAvisados.Add(x)) Aviso(($"Não deu para mandar o som de {x} para o microfone."));   // once per program per run
                }
            }
            AtualizarVivas(true);
        }
    }

    // voice loudness in the call: only logged (02/11: programs go to the fixed NivelPrograma.AlvoVoz, see NivelPrograma.cs)
    readonly NivelVoz nivelVoz = new();
    float VozDb => nivelVoz.Db;
    void MedirVoz(ReadOnlySpan<float> lr) => nivelVoz.Medir(lr);

    void FecharInjecoes()
    {
        foreach (var (c, l) in capturas.Values) { c.Dispose(); destMic?.Remover(l); }
        capturas.Clear(); xInj.Clear(); recusados.Clear(); AtualizarVivas(true);
    }
}
