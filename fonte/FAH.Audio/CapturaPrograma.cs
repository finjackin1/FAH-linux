// Sound of ONE program stream, straight from PipeWire (monitor of that stream). The program keeps playing where it plays;
// this is a copy, 48 kHz stereo float, pushed into a reader (e.g. the FAH mic mix). It carries the stream's own volume, as on Windows.
namespace FAH.Audio;

public sealed class CapturaPrograma(uint sessao, Leitor destino) : IDisposable
{
    public readonly uint Sessao = sessao;
    Corrente? c;
    float[] buf = new float[8192];
    public float Volume = 1;
    /// <summary>Copies sent into the mic: leveled to the voice before Volume (null = raw copy).</summary>
    public NivelPrograma? Nivel;
    public float Pico;
    /// <summary>Per packet: E = undo the program's stream volume (the copy carries it), V = copy volume (linear). Null = Volume only.</summary>
    public Func<(float E, float V)>? Ganho;
    float eAt = 1, vAt = 1; long eSobe = -1;                 // E in use; when a higher E was first asked (ms)
    readonly System.Diagnostics.Stopwatch rel = System.Diagnostics.Stopwatch.StartNew();

    public void Abrir() => c = Corrente.Gravar("cópia de programa", null, 48000, 2, Chegou, sessao: Sessao);

    void Chegou(ReadOnlySpan<float> p)
    {
        int k = p.Length; if (buf.Length < k) buf = new float[k];
        p.CopyTo(buf);
        float v = Volume, pk = Pico;
        if (Ganho != null) { (float e, v) = Ganho(); Volume = v; Desfazer(buf.AsSpan(0, k), e); }
        if (Nivel != null) Nivel.Processar(buf.AsSpan(0, k), v);
        else { float d = (v - vAt) / Math.Max(1, k / 2); for (int i = 0; i + 1 < k; i += 2) { vAt += d; buf[i] *= vAt; buf[i + 1] *= vAt; } vAt = v; }
        if (Ganho != null) for (int i = 0; i < k; i++) buf[i] = Math.Clamp(buf[i], -1f, 1f);
        for (int i = 0; i < k; i++) { float a = Math.Abs(buf[i]); if (a > pk) pk = a; }
        Pico = pk;
        destino.Empurrar(buf.AsSpan(0, k));
    }

    /// <summary>buf *= E, ramped over the packet. A lower E applies at once; a higher one only after 120 ms (the samples already in
    /// flight still carry the old, louder volume: raising at once would blast them).</summary>
    void Desfazer(Span<float> b, float e)
    {
        e = float.IsFinite(e) ? Math.Clamp(e, 0, 1f / Mesa.Piso) : 1;
        long t = rel.ElapsedMilliseconds; float alvo = eAt;
        if (e <= eAt * 1.001f) { alvo = e; eSobe = -1; }
        else if (eSobe < 0) eSobe = t;
        else if (t - eSobe >= 120) { alvo = e; eSobe = -1; }
        int q = b.Length / 2; float d = (alvo - eAt) / Math.Max(1, q), g = eAt;
        for (int i = 0; i < q; i++) { g += d; b[2 * i] *= g; b[2 * i + 1] *= g; }
        eAt = alvo;
    }

    public void Dispose() { c?.Dispose(); c = null; }

    /// <summary>Streams of a program playing now.</summary>
    public static uint[] Sessoes(string x) => [.. Pulso.Agora.Sessoes.Where(s => s.Som && s.X.Equals(x, StringComparison.OrdinalIgnoreCase)).Select(s => s.Indice)];
}
