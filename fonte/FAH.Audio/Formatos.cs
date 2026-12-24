// Device format shown in the Mixer. On Linux the format belongs to PipeWire (it follows what is playing): FAH shows it, there is no per-device setting to change.
namespace FAH.Audio;

public sealed record FormatoAparelho(int Bits, int Taxa, int Canais);

public static class Formatos
{
    public static FormatoAparelho? Atual(string id) => Aparelhos.Por(id) is { } d ? new(d.Bits, d.Taxa, d.Canais) : null;
}
