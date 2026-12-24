// FAH's own virtual cables (no VAC / VB-CABLE on Linux): made when a path opens, removed when it closes.
//   Som: 7.1 output "fah_som"; FAH records its monitor. monitor.channel-volumes = the volume keys (which move the system default) really count.
//   Mic: output "fah_mic" FAH plays the voice into + input "fah_microfone" that the programs record.
namespace FAH.Audio;

/// <summary>Tocar = side sound is played into, Captar = side it is recorded from (Som: the same output, through its monitor).</summary>
public sealed record Cabo(Aparelho Tocar, Aparelho Captar);

public static class Cabos
{
    public const string Som = "fah_som", MicToca = "fah_mic", MicCapta = "fah_microfone";
    static readonly object trava = new();

    static Aparelho? Ap(string id, bool saida) => Aparelhos.Listar(saida).FirstOrDefault(a => a.Id == id);

    static void Criar(string modulo, string args, string id, bool saida)
    {
        if (Ap(id, saida) != null) return;
        if (Pulso.Modulo(modulo, args) == uint.MaxValue) throw new InvalidOperationException("o PipeWire não criou o cabo " + id);
        for (int i = 0; i < 40; i++) { Pulso.Ler(); if (Ap(id, saida) != null) return; Thread.Sleep(25); }
        throw new InvalidOperationException("o cabo " + id + " não apareceu");
    }

    public static Cabo CriarSom()
    {
        lock (trava)
        {
            Criar("module-null-sink", $"sink_name={Som} format=float32le rate=48000 channels=8 channel_map=front-left,front-right,front-center,lfe,rear-left,rear-right,side-left,side-right "
                + "sink_properties='device.description=\"FAH Som\" device.icon_name=audio-speakers monitor.channel-volumes=true'", Som, true);
            var a = Ap(Som, true)!; return new(a, a);
        }
    }

    public static Cabo CriarMic()
    {
        lock (trava)
        {
            Criar("module-null-sink", $"sink_name={MicToca} format=float32le rate=48000 channels=2 channel_map=front-left,front-right sink_properties='device.description=\"FAH Microfone (interno)\"'", MicToca, true);
            Criar("module-remap-source", $"master={MicToca}.monitor source_name={MicCapta} channels=2 channel_map=front-left,front-right master_channel_map=front-left,front-right remix=no "
                + "source_properties='device.description=\"FAH Microfone\" device.icon_name=audio-input-microphone'", MicCapta, false);
            return new(Ap(MicToca, true)!, Ap(MicCapta, false)!);
        }
    }

    public static void TirarSom() => Tirar(Som);
    public static void TirarMic() => Tirar(MicCapta, MicToca);

    static void Tirar(params string[] nomes)
    {
        lock (trava)
        {
            var m = Pulso.Modulos();
            foreach (var n in nomes) foreach (var (i, _) in m.Where(x => x.Args.Contains("sink_name=" + n + " ") || x.Args.Contains("source_name=" + n + " "))) Pulso.TirarModulo(i);
            Pulso.Ler();
        }
    }
}
