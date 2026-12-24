"""Silent test of the Mixer functions, driven like the page would: fake output and fake mic (null sinks), system defaults untouched (FAH_SIMULAR_PADRAO).
Usage: python3 -I teste_mixer.py [folder with FAH]. Prints one line per check; exit 1 if any fails."""
import socket, threading, json, os, signal, struct, subprocess as sp, sys, tempfile, time, math, random
from pathlib import Path
if os.path.exists(os.path.join(os.environ.get("XDG_RUNTIME_DIR", "/tmp"), "fah.sock")): sys.exit("feche o FAH antes: o teste usa os mesmos cabos")
R = Path(__file__).resolve().parent.parent
APP = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else R / "fonte/FAH/bin/Release/net10.0"
tmp = Path(tempfile.mkdtemp(prefix="fah-teste-")); mods = []; ruim = 0
env = dict(os.environ, FAH_SIMULAR_PADRAO=str(tmp / "padrao"), FAH_SOQUETE="fah-teste.sock", FAH_SO_PROGRAMA="pacat", LC_ALL="C", FAH_CASCA=str(R / "ferramentas/casca_falsa.py"), FAH_CASCA_SOQ=str(tmp / "soq"))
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
log = APP / "usuario/relatorios/fah.log"; est = APP / "usuario/config/estado.json"
for a in (log, est): a.unlink(missing_ok=True)
est.parent.mkdir(parents=True, exist_ok=True)
est.write_text(json.dumps({"ligado": {"efeitos": False, "som71": False, "eqmic": False, "ruido": True, "voz": False, "ducking": False}, "eq2": PLANO, "eqmic": PLANO, "cabo71liga": True}))
msgs = {}; srv = socket.socket(socket.AF_UNIX); srv.bind(str(tmp / "soq")); srv.listen(1); con = None
def ouvir():
    global con; con, _ = srv.accept(); f = con.makefile("r", encoding="utf-8")
    con.sendall(b'{"e":"janela","visivel":true,"max":false,"tam":"max"}\n{"e":"carregou"}\n')
    for l in f:
        d = json.loads(l)
        if d["c"] == "ui": msgs.setdefault(d["m"]["tipo"], []).append(d["m"]["dados"])
def ui(**m): con.sendall((json.dumps({"e": "ui", "m": m}) + "\n").encode())
def ate(f, seg=4):
    t = time.time()
    while time.time() - t < seg:
        try:
            if f(): return True
        except (KeyError, IndexError, StopIteration): pass
        time.sleep(.05)
    return False
def sessao():
    return next(s for s in json.loads(pactl("-f", "json", "list", "sink-inputs")) if s["properties"].get("application.name") == "pacat")
def vol(s): return max(v["value"] for v in s["volume"].values()) / 65536
def sink(n): return next(s for s in json.loads(pactl("-f", "json", "list", "sinks")) if s["name"] == n)
def nivel(disp, seg=.8): e, _ = gravar(disp, seg); return db(rms(e[len(e) // 3:]))
def prog(lado="soltos"): return next(p for p in msgs["mixer"][-1][lado] if p["x"] == "pacat")
def no(n): return next(d for d in msgs["mixer"][-1]["som"] if d["n"] == n)
def voz():
    """8 s of real speech (the ALSA channel names), peak 0.5, the pauses cut."""
    import wave
    v = []
    for n in ("Front_Center", "Rear_Left", "Side_Right", "Front_Left", "Rear_Center", "Side_Left"):
        with wave.open(f"/usr/share/sounds/alsa/{n}.wav") as w: q = w.getnframes(); s = struct.unpack(f"<{q * w.getnchannels()}h", w.readframes(q))[::w.getnchannels()]
        m = max(map(abs, s)); a = [i for i, x in enumerate(s) if abs(x) > m * .03]; v += [x / m * .5 for x in s[a[0]:a[-1]]]
    f = tmp / "voz.raw"; v = (v * 3)[:48000 * 8]; f.write_bytes(struct.pack(f"<{2 * len(v)}f", *(x for x in v for _ in (0, 1)))); return f
fah = p = mic = None
try:
    for n in ("saida", "saida2", "saida3", "msink"): mods.append(pactl("load-module", "module-null-sink", f"sink_name=teste_{n}", "channels=2", f"sink_properties=device.description=Teste_{n}"))
    mods.append(pactl("load-module", "module-remap-source", "master=teste_msink.monitor", "source_name=teste_mic", "source_properties=device.description=TesteMic"))
    (tmp / "padrao").write_text("teste_saida"); (tmp / "padrao.mic").write_text("teste_mic")
    threading.Thread(target=ouvir, daemon=True).start()
    fah = sp.Popen([str(APP / "FAH"), "--bandeja"], env=env)
    ok("abriu", ate(lambda: msgs["mic"][-1]["ligado"] and msgs["motor"][-1]["ligado"], 12), str(msgs.get("cabo", [""])[-1])[:90])
    p = tocar("teste_saida2", 2, seno(1000, 50)); time.sleep(.6); ui(tipo="mixer", on=True)
    ok("programa aparece com nível", ate(lambda: prog()["v"] == 100 and msgs["mixniv"][-1]["a"]["som:pacat"] > .05), str(msgs["mixniv"][-1]["a"]) if "mixniv" in msgs else "")
    ok("nível do aparelho", ate(lambda: msgs["mixniv"][-1]["d"]["teste_saida2"][0] > .05) and "fah_" not in json.dumps([d["id"] for d in msgs["mixer"][-1]["som"] + msgs["mixer"][-1]["mic"]]))
    ui(tipo="mixapp", lado="som", x="pacat", vol=50); ok("volume do programa", ate(lambda: abs(vol(sessao()) - .5) < .01 and prog()["v"] == 50))
    ui(tipo="clonar", x="pacat", ap="Teste_saida", on=True); time.sleep(.8); a = nivel("teste_saida.monitor"); ok("cópia segue o volume", abs(a - (-23 - 18.06)) < 1, f"{a:.1f} dB (certo -41,1)")
    ui(tipo="copiavol", x="pacat", ap="Teste_saida", vol=100, segue=False); ui(tipo="mixapp", lado="som", x="pacat", m=True); time.sleep(.8)
    a, b = nivel("teste_saida.monitor"), nivel("teste_saida2.monitor"); ok("cópia própria com original no mudo", abs(a + 23) < 1 and b < -100 and prog()["m"] == 1, f"cópia {a:.1f}, original {b:.0f} dB")
    ui(tipo="clonar", x="pacat", ap="Teste_saida", on=False); ok("sem cópia volta ao mudo real", ate(lambda: sessao()["mute"] and abs(vol(sessao()) - .5) < .01))
    ui(tipo="mixapp", lado="som", x="pacat", vol=100, m=False); time.sleep(.3)
    ui(tipo="mixfixar", lado="som", x="pacat", n="pacat", id="teste_saida3"); ok("fixar em aparelho", ate(lambda: sessao()["sink"] == sink("teste_saida3")["index"] and no("Teste_saida3")["fixos"][0]["x"] == "pacat"))
    p.kill(); time.sleep(.3); p = tocar("teste_saida2", 2, seno(1000, 50)); ok("fixado vale ao reabrir", ate(lambda: sessao()["sink"] == sink("teste_saida3")["index"]))
    ui(tipo="micinjetar", x="pacat", on=True); time.sleep(1.5); a = nivel("fah_microfone"); ok("programa vai para o microfone", a > -45, f"{a:.1f} dB")
    ui(tipo="micinjetar", x="pacat", on=False); time.sleep(.5); a = nivel("fah_microfone"); ok("para de ir para o microfone", a < -80, f"{a:.1f} dB")
    pactl("set-sink-volume", "fah_som", "40%"); ok("teclas de volume mudam a saída", ate(lambda: abs(vol(sink("teste_saida")) - .4) < .01))
    ui(tipo="mixvol", id="teste_saida", vol=70); ok("Mixer muda a tecla de volta", ate(lambda: abs(vol(sink("fah_som")) - .7) < .01))
    ui(tipo="mixmudo", id="teste_saida", m=True); ok("mudo do aparelho", ate(lambda: sink("teste_saida")["mute"] and sink("fah_som")["mute"])); ui(tipo="mixmudo", id="teste_saida", m=False)
    ui(tipo="mixvol", id="teste_saida", vol=100); ui(tipo="bypass", lado="som", id="teste_saida3", on=True); time.sleep(1.5); a = nivel("teste_saida.monitor"); ok("bypass", abs(a + 23) < 1, f"{a:.1f} dB")
    ui(tipo="bypass", lado="som", id="teste_saida3", on=False)
    ui(tipo="mixfixar", lado="som", x="pacat", n="pacat", id=None); ok("soltar volta ao padrão", ate(lambda: sessao()["sink"] == sink("teste_saida")["index"] or sessao()["sink"] == sink("fah_som")["index"]))
    # ducking: real speech into the fake mic (same player as the tone: a pin would move it too)
    ui(tipo="estado", chave="ducking", valor={"db": -12, "fora": ["Discord"]}); ui(tipo="estado", chave="ligado", valor={"efeitos": False, "som71": False, "eqmic": False, "ruido": True, "voz": False, "ducking": True})
    mic = sp.Popen(["pacat", "-p", "--device=teste_msink", "--rate=48000", "--format=float32le", "--channels=2", "--latency-msec=30", str(voz())], env=env)
    ok("abaixa ao falar", ate(lambda: abs(vol(sessao()) - 10 ** (-12 / 60)) < .02, 7), f"{vol(sessao()):.2f} (certo 0,63)"); mic.wait(); ok("volta ao parar", ate(lambda: abs(vol(sessao()) - 1) < .01, 5))
    # output switched, then unplugged
    ui(tipo="mixpadrao", lado="som", id="teste_saida2"); ok("troca de saída", ate(lambda: msgs["motor"][-1]["ligado"] and msgs["motor"][-1]["saidas"] == ["Teste_saida2"]))
    pactl("unload-module", mods.pop(1)); ok("saída arrancada: volta para a anterior", ate(lambda: msgs["motor"][-1]["saidas"] == ["Teste_saida"], 8))
    ui(tipo="programas?"); ok("lista de programas abertos", ate(lambda: len(msgs["listaprogramas"][-1]["itens"]) > 1), ", ".join(i["nome"] for i in msgs.get("listaprogramas", [{"itens": []}])[-1]["itens"]))
    ui(tipo="desligar"); ok("desligar devolve", ate(lambda: not msgs["motor"][-1]["ligado"] and (tmp / "padrao").read_text() == "teste_saida" and "fah_som" not in pactl("list", "short", "sinks")))
    ui(tipo="ligar"); ok("ligar de novo", ate(lambda: msgs["motor"][-1]["ligado"]))
    e = [l for l in log.read_text().splitlines() if any(k in l.lower() for k in ("erro", "exception", "falhou", "recusado", "não moveu"))]; ok("sem erros no relatório", not e, " | ".join(e)[:500])
    ui(tipo="sair"); fah.wait(12); ok("padrão real intocado", (pactl("get-default-sink"), pactl("get-default-source")) == antes and "fah_" not in pactl("list", "short", "sinks"))
finally:
    for x in (p, mic, fah):
        if x and x.poll() is None: x.kill()
    for m in reversed(mods): pactl("unload-module", m)
print(f"{ruim} falhas; relatório: {log}"); sys.exit(ruim > 0)
