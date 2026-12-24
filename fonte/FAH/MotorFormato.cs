// Mixer "Formato": on Linux the device format is PipeWire's (it converts everything by itself), so the current one is shown and is the only choice.
using FAH.Audio;

namespace FAH;

sealed partial class Motor
{
    public void FormatoLista(string id)
    {
        var a = Formatos.Atual(id);
        Enviar("mixfmt", new { id, bits = a?.Bits ?? 0, taxa = a?.Taxa ?? 0, canais = a?.Canais ?? 0, lista = a == null ? [] : new[] { new[] { a.Bits, a.Taxa } }, erro = a == null ? "Não deu para ler o formato deste aparelho." : null });
    }
}
