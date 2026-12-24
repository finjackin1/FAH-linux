// Speaker module: UI state "s71" (ui\modulos\efeitos71.js: d3 = the dock "3D", sub, ouvido) + "ligado" (dock toggles "7.1" / "3D" = som71, and the Estéreo+ card = efeitos) -> Caixas.
// All three play through the ideal speakers (Caixas.cs): each speaker stands in its place and plays the whole sound from there.
//   7.1 = 7 speakers + sub, 3D = 15 speakers + sub (they need a cable that carries 8 channels), Estéreo+ = the 2 front speakers (FL FR) + sub fed by plain stereo
//   (works on any cable, 2 channels). At most one is lit: 7.1 / 3D wins over Estéreo+. Chain position 10.
using System.Text.Json;
using FAH.Contrato;

namespace FAH.Espacial;

[ModuloFAH(Versao.Contrato)]
public sealed class Modulo : IModulo
{
    readonly Caixas caixas = new();
    readonly Lock trava = new();
    bool on = true, estOn = true, d3, sub = true;         // dock "7.1" / "3D"; Estéreo+ card; s71.sub = the sub plays
    string ouvido = "h11";                                    // HRIR set (Brir.Ouvidos), s71.ouvido; user picked "2" = h11 (29/10)
    IHost? host;
    Task? preparo;

    public string Id => "som71";
    public string Nome => "Som 7.1";
    public IReadOnlyList<IEfeito> Efeitos { get; }

    public Modulo() => Efeitos = [new Efeito(caixas, () => on)];

    public void Iniciar(IHost h)
    {
        host = h;
        caixas.Iniciar(h);
        Preparar();
    }

    public void Parar() { }

    /// <summary>Loads the HRTF set in the background, then builds the speakers (the sound passes through until then).</summary>
    public Task Preparar() => preparo ??= Task.Run(() => { try { Brir.Preparar(); Brir.Usar(ouvido); Aplicar(); } catch (Exception e) { host?.Log("som71: " + e.Message); } });

    public bool Receber(string chave, JsonElement v)
    {
        if (chave == "ligado")
        {
            on = Bool(v, "som71", true);          // 29/10: 7.1 is a dock toggle, not tied to any other switch
            estOn = Bool(v, "efeitos", true);     // the Estéreo+ card switch
            if (Brir.Pronto) Aplicar();
            return false;                       // shared key
        }
        if (chave != "s71") return false;
        lock (trava)
        {
            d3 = Bool(v, "d3", false);            // 10/11 dock "3D": all 15 speakers; "7.1" = the 7 of the layout
            sub = Bool(v, "sub", true);
            if (v.TryGetProperty("ouvido", out var ou) && ou.ValueKind == JsonValueKind.String && ou.GetString() is { } o && o != ouvido) { ouvido = o; if (Brir.Pronto) { Brir.Usar(ouvido); caixas.Pedir(); } }   // the speakers follow the HRIR set
        }
        if (Brir.Pronto) Aplicar();
        return true;
    }

    void Aplicar()
    {
        bool l, e, t, s; lock (trava) { l = on; e = estOn; t = d3; s = sub; }
        // Estéreo+ = the two speakers a stereo track uses (FL FR + sub), stereo in. With nothing lit they are still built, so the card switches on instantly.
        if (l) caixas.Ajustar(true, t ? 15 : 7, s);
        else caixas.Ajustar(e, 2, true);
    }

    static bool Bool(JsonElement o, string k, bool pad) => o.TryGetProperty(k, out var x)
        ? x.ValueKind == JsonValueKind.True || (x.ValueKind == JsonValueKind.Number && x.GetDouble() != 0) : pad;

    sealed class Efeito(Caixas c, Func<bool> sete1) : IEfeitoMulticanal
    {
        public string Id => "som71";
        public Lado Lado => Lado.Som;
        public int Posicao => 10;
        public bool QuerMulticanal => sete1() && c.Pedido;       // Estéreo+ stays on plain stereo (any cable)
        public void Preparar(int taxa) { }
        public void Processar(Span<float> lr, int quadros) { if (c.Ligado) c.ProcessarJogo(lr, 2, lr, quadros); }
        public void ProcessarMulticanal(ReadOnlySpan<float> src, Span<float> lr, int quadros)
        {
            if (c.Ligado) { c.ProcessarJogo(src, 8, lr, quadros); return; }
            for (int i = 0; i < quadros; i++) { lr[2 * i] = src[8 * i]; lr[2 * i + 1] = src[8 * i + 1]; }   // filters not built yet: FL / FR untouched
        }
    }
}
