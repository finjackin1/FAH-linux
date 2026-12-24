"""Silent end-to-end test of the engine: fake output and fake mic (null sinks), system defaults untouched (FAH_SIMULAR_PADRAO).
Usage: python3 -I teste_som.py [folder with FAH]. Prints one line per check; exit 1 if any fails."""
import json, os, signal, struct, subprocess as sp, sys, tempfile, time, math, random
from pathlib import Path
if os.path.exists(os.path.join(os.environ.get("XDG_RUNTIME_DIR", "/tmp"), "fah.sock")): sys.exit("feche o FAH antes: o teste usa os mesmos cabos")
R = Path(__file__).resolve().parent.parent
APP = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else R / "fonte/FAH/bin/Release/net10.0"
tmp = Path(tempfile.mkdtemp(prefix="fah-teste-")); mods = []; ruim = 0
env = dict(os.environ, FAH_SIMULAR_PADRAO=str(tmp / "padrao"), FAH_SOQUETE="fah-teste.sock", FAH_SO_PROGRAMA="pacat", LC_ALL="C")
def pactl(*a): return sp.run(["pactl", *a], capture_output=True, text=True, env=env).stdout.strip()
def ok(nome, certo, val=""):
    global ruim; ruim += not certo; print(("ok   " if certo else "FALHA"), nome, val, flush=True)
def tocar(disp, canais, amostras, nome="t"):
    f = tmp / (nome + ".raw"); f.write_bytes(struct.pack(f"<{len(amostras)}f", *amostras))
    m = ["--channel-map=front-left,front-right,front-center,lfe,rear-left,rear-right,side-left,side-right"] if canais == 8 else []
    return sp.Popen(["pacat", "-p", f"--device={disp}", "--rate=48000", "--format=float32le", f"--channels={canais}", "--latency-msec=30", *m, str(f)], env=env)
def gravar(disp, seg, canais=2):
    p = sp.run(["timeout", str(seg), "pacat", "-r", f"--device={disp}", "--rate=48000", "--format=float32le", f"--channels={canais}", "--latency-msec=20", "--raw"], capture_output=True, env=env).stdout
    n = len(p) // 4; v = struct.unpack(f"<{n}f", p[:n * 4]); return [v[i::canais] for i in range(canais)]
def rms(x): return math.sqrt(sum(a * a for a in x) / max(1, len(x)))
def db(x): return 20 * math.log10(max(x, 1e-9))
def seno(f, seg, g=.1, canais=2, so=None): return [g * math.sin(2 * math.pi * f * i / 48000) if so is None or c in so else 0. for i in range(int(48000 * seg)) for c in range(canais)]
PLANO = {"modo": "grafico", "equ": True, "tone": True, "limit": False, "pre": 0, "g": [0] * 10, "bass": 0, "treble": 0, "teto": 0, "preset": "Plano", "sel": 0, "bandas": [], "meus": {}}
antes = (pactl("get-default-sink"), pactl("get-default-source"))
log = APP / "usuario/relatorios/fah.log"
est = APP / "usuario/config/estado.json"
for a in (log, est): a.unlink(missing_ok=True)
est.parent.mkdir(parents=True, exist_ok=True)
est.write_text(json.dumps({"ligado": {"eq": False, "efeitos": False, "som71": False, "eqmic": False, "ruido": True, "voz": False, "ducking": False}, "eq2": PLANO, "eqmic": PLANO}))
fah = None
try:
    mods.append(pactl("load-module", "module-null-sink", "sink_name=teste_saida", "channels=2", "sink_properties=device.description=TesteSaida"))
    mods.append(pactl("load-module", "module-null-sink", "sink_name=teste_msink", "channels=2", "sink_properties=device.description=TesteMSink"))
    mods.append(pactl("load-module", "module-remap-source", "master=teste_msink.monitor", "source_name=teste_mic", "source_properties=device.description=TesteMic"))
    (tmp / "padrao").write_text("teste_saida"); (tmp / "padrao.mic").write_text("teste_mic")
    fah = sp.Popen([str(APP / "FAH"), "--bandeja"], env=env); t0 = time.time()
    while time.time() - t0 < 20 and not (log.exists() and "microfone ligado" in log.read_text()): time.sleep(.2)
    txt = log.read_text()
    ok("som ligou", "ligado: FAH Som (8 canais) -> TesteSaida" in txt); ok("microfone ligou", "microfone ligado: TesteMic" in txt, f"{time.time() - t0:.1f} s")
    ok("padrão simulado no cabo", (tmp / "padrao").read_text() == "fah_som" and (tmp / "padrao.mic").read_text() == "fah_microfone")
    ok("padrão real intocado", (pactl("get-default-sink"), pactl("get-default-source")) == antes)
    # sound: stereo tone in = same tone out (all effects off)
    p = tocar("fah_som", 2, seno(1000, 4)); time.sleep(1.2); e, d = gravar("teste_saida.monitor", 2); p.kill()
    ok("som passa inteiro", abs(db(rms(e[24000:])) + 23.01) < .3 and abs(db(rms(d[24000:])) + 23.01) < .3, f"{db(rms(e[24000:])):.2f} dB (certo -23,01)")
    x = e[24000:]; f = sum((x[i] - 2 * math.cos(2 * math.pi * 1000 / 48000) * x[i - 1] + x[i - 2]) ** 2 for i in range(2, len(x)))
    ok("sem estalos", math.sqrt(f / len(x)) < 1e-4, f"resto {db(math.sqrt(f / len(x))):.0f} dB")
    # FAH's own streams cannot be turned down or muted from outside
    for l in pactl("list", "short", "sink-inputs").splitlines():
        if f"Sink Input #{l.split()[0]}\n" in (tudo := pactl("list", "sink-inputs") + "\n") and 'application.name = "FAH"' in tudo.split(f"Sink Input #{l.split()[0]}\n")[1].split("Sink Input #")[0]: pactl("set-sink-input-volume", l.split()[0], "10%"); pactl("set-sink-input-mute", l.split()[0], "1")
    p = tocar("fah_som", 2, seno(1000, 3)); time.sleep(1.2); e, d = gravar("teste_saida.monitor", 1.2); p.kill()
    ok("volume do FAH é travado", abs(db(rms(e[12000:])) + 23.01) < .3, f"{db(rms(e[12000:])):.2f} dB")
    # 7.1: only the side-right channel plays -> right only (0,5)
    p = tocar("fah_som", 8, seno(500, 3, canais=8, so=(7,))); time.sleep(1.2); e, d = gravar("teste_saida.monitor", 1.2); p.kill()
    ok("7.1 chega no canal certo", db(rms(d[12000:])) > -32 and rms(e[12000:]) < 1e-4, f"E {db(rms(e[12000:])):.0f} D {db(rms(d[12000:])):.1f} dB")
    # mic: noise in, clean out
    random.seed(1); p = tocar("teste_msink", 2, [a for _ in range(48000 * 8) for a in [random.uniform(-.03, .03)] * 2]); time.sleep(5); e, d = gravar("fah_microfone", 2); p.kill()
    ok("microfone tira o ruído", len(e) > 48000 and db(rms(e[12000:])) < -60, f"{db(.03 / math.sqrt(3)):.0f} -> {db(rms(e[12000:])):.0f} dB")
    log1 = log.read_text(); ok("sem erros no relatório", not any(k in log1.lower() for k in ("erro", "exception", "falhou", "recusado")), " | ".join(l for l in log1.splitlines() if any(k in l.lower() for k in ("erro", "exception", "falhou", "recusado")))[:400])
    # crash: guardian cleans up
    fah.send_signal(signal.SIGKILL); fah.wait(); time.sleep(2.5)
    ok("queda: guardião devolve tudo", (tmp / "padrao").read_text() == "teste_saida" and (tmp / "padrao.mic").read_text() == "teste_mic" and "fah_" not in pactl("list", "short", "sinks") + pactl("list", "short", "sources"))
    # normal exit
    fah = sp.Popen([str(APP / "FAH"), "--bandeja"], env=env); time.sleep(5); t = time.time(); fah.terminate(); fah.wait(12)
    ok("saída normal limpa", (tmp / "padrao").read_text() == "teste_saida" and "fah_" not in pactl("list", "short", "sinks"), f"{time.time() - t:.1f} s")
    ok("padrão real intocado no fim", (pactl("get-default-sink"), pactl("get-default-source")) == antes)
finally:
    if fah and fah.poll() is None: fah.kill()
    for m in reversed(mods): pactl("unload-module", m)
print(f"{ruim} falhas; relatório: {log}"); sys.exit(ruim > 0)
