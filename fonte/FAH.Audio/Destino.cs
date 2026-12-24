// A real output (or cable) that pulls from one or more readers, summing them (port of sistema/destino.py Destino).
// Several readers = N->1 mix, each on its own clock. Device format: whatever Windows mixes in (shared mode);
// engine side is always 48 kHz stereo float.
namespace FAH.Audio;

public sealed class Destino : IDisposable
{
    public const int Taxa = 48000;
    public readonly string Nome;
    public string NomeReal = "";
    public float Volume = 1;
    public bool Mudo;
    volatile Leitor[] leitores;
    Corrente? saida;
    float[] tmp = new float[8192];
    public long Blocos;
    public float Pico;                 // peak since last read by the UI
    public int LatenciaMs;
    public double MaiorVaoMs;          // longest gap between two pulls from Windows (output thread stalled)
    long ultimoPedido;

    public Destino(string nome, double alvoMs = 30) { Nome = nome; leitores = [new Leitor(nome, alvoMs)]; }

    public Leitor Principal => leitores[0];
    public IReadOnlyList<Leitor> Leitores => leitores;

    public Leitor NovoLeitor(string rotulo, double alvoMs = 30)
    {
        var lt = new Leitor(rotulo, alvoMs);
        leitores = [.. leitores, lt];          // swap whole array: the audio thread never sees half a list
        return lt;
    }

    public void Remover(Leitor lt) { if (lt != leitores[0]) leitores = [.. leitores.Where(x => x != lt)]; }

    public void Empurrar(ReadOnlySpan<float> lr) => leitores[0].Empurrar(lr);

    public int CanaisReais { get; private set; }

    public bool Aberto => saida != null;

    public void Abrir()
    {
        var ap = Aparelhos.Achar(true, Nome) ?? throw new InvalidOperationException($"saída não encontrada: {Nome}");
        CanaisReais = Aparelhos.Por(ap.Id)?.Canais ?? 2;
        // stereo at 48 kHz; PipeWire converts to the device and keeps it on front left/right only
        saida = Corrente.Tocar("FAH", ap.Id, Taxa, 2, Pedido, () => AoPerder?.Invoke(null));
        NomeReal = ap.Nome; LatenciaMs = 20;
    }

    void Pedido(Span<float> b)
    {
        long agora = System.Diagnostics.Stopwatch.GetTimestamp();
        if (ultimoPedido != 0) MaiorVaoMs = Math.Max(MaiorVaoMs, (agora - ultimoPedido) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        ultimoPedido = agora;
        if (tmp.Length < b.Length) tmp = new float[b.Length];
        Preencher(b, b.Length / 2, tmp);
    }

    /// <summary>Raised (once per loss) when the device stops by itself. Handler must be cheap: it runs on the audio thread.</summary>
    public Action<Exception?>? AoPerder;

    public void Fechar()
    {
        var o = saida; saida = null;
        try { o?.Dispose(); } catch { }
    }

    public void Dispose() => Fechar();

    /// <summary>Audio thread: sum of all readers at 48 kHz stereo.</summary>
    internal void Preencher(Span<float> outp, int quadros, Span<float> tmp)
    {
        Blocos++;
        outp[..(quadros * 2)].Clear();
        bool algum = false;
        foreach (var lt in leitores)
        {
            if (!lt.Ler(tmp, quadros) || lt.Mudo) continue;
            float v = (float)lt.Volume;
            for (int i = 0; i < quadros * 2; i++) outp[i] += tmp[i] * v;
            algum = true;
        }
        if (!algum) return;
        float g = Mudo ? 0 : Volume, pk = Pico;
        for (int i = 0; i < quadros * 2; i++) { outp[i] *= g; float a = Math.Abs(outp[i]); if (a > pk) pk = a; }
        Pico = pk;
    }
}
