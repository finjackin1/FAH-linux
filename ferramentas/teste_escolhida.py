"""Picked output comes back (22/12): own PipeWire without hardware, so FAH can stay open and nothing is heard.
Usage: python3 -I teste_escolhida.py [folder with FAH]. Null sinks stand for the speaker (Caixa) and the USB card (Placa)."""
import json, os, shutil, subprocess as sp, sys, tempfile, time
from pathlib import Path
R = Path(__file__).resolve().parent.parent
ORIG = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else R / "fonte/FAH/bin/Release/net10.0"
tmp = Path(tempfile.mkdtemp(prefix="fah-esc-")); APP = tmp / "FAH"
shutil.copytree(ORIG, APP, ignore=shutil.ignore_patterns("usuario", "linux-x64"))
(tmp / "run").mkdir(mode=0o700); wp = tmp / "cfg/wireplumber/wireplumber.conf.d"; wp.mkdir(parents=True)
(wp / "t.conf").write_text("wireplumber.profiles = { main = { hardware.audio = disabled, hardware.bluetooth = disabled, hardware.video-capture = disabled } }\n")
env = {k: v for k, v in os.environ.items() if k not in ("WAYLAND_DISPLAY", "DISPLAY", "PULSE_SERVER", "PIPEWIRE_REMOTE")}
env.update(XDG_RUNTIME_DIR=str(tmp / "run"), XDG_CONFIG_HOME=str(tmp / "cfg"), XDG_STATE_HOME=str(tmp / "state"), LC_ALL="C", FAH_SOQUETE="fah-esc.sock")
ruim = 0; procs = []
def pactl(*a): return sp.run(["pactl", *a], capture_output=True, text=True, env=env).stdout.strip()
def sink(n): return pactl("load-module", "module-null-sink", f"sink_name={n.lower()}", "channels=2", f"sink_properties=device.description={n}")
def ok(nome, certo):
    global ruim; ruim += not certo; print("ok   " if certo else "FALHA", nome, flush=True)
log = APP / "usuario/relatorios/fah.log"; est = APP / "usuario/config/estado.json"
def ate(f, s=5):
    t = time.time()
    while time.time() - t < s:
        if f(): return True
        time.sleep(.1)
    return False
def tocando(n):
    i = {l.split()[0]: l.split()[1] for l in pactl("list", "short", "sinks").splitlines()}
    return any(i.get(l.split()[1]) == n.lower() for l in pactl("list", "short", "sink-inputs").splitlines())
def salvo(k): 
    try: return json.loads(est.read_text()).get(k)
    except Exception: return None
def abrir(): 
    p = sp.Popen([str(APP / "FAH"), "--bandeja"], env=env, stdout=sp.DEVNULL, stderr=sp.DEVNULL); procs.append(p); return p
try:
    for c in (["pipewire"], ["wireplumber"], ["pipewire-pulse"]): procs.append(sp.Popen(c, env=env, stdout=sp.DEVNULL, stderr=sp.DEVNULL)); time.sleep(.7)
    est.parent.mkdir(parents=True); est.write_text(json.dumps({"ligado": {k: False for k in ("eq", "efeitos", "som71", "eqmic", "ruido", "voz", "ducking")}}))
    sink("Placa"); caixa = sink("Caixa"); pactl("set-default-sink", "placa"); time.sleep(.5)
    f = abrir(); ok("abre na Placa", ate(lambda: tocando("Placa")) and ate(lambda: pactl("get-default-sink") == "fah_som")); time.sleep(1.5)
    pactl("set-default-sink", "caixa"); ok("escolha à mão vai para a Caixa", ate(lambda: tocando("Caixa")) and salvo("saidaEscolhida") == "Caixa"); time.sleep(1)
    pactl("unload-module", caixa); ok("Caixa some: toca na Placa", ate(lambda: tocando("Placa"))); ok("a escolha continua guardada", salvo("saidaEscolhida") == "Caixa")
    caixa = sink("Caixa"); ok("Caixa volta: o som volta para ela", ate(lambda: tocando("Caixa"))); time.sleep(1)
    # restart with the speaker still off, as after a reboot
    f.terminate(); f.wait(12); pactl("unload-module", caixa); time.sleep(.5)
    f = abrir(); ok("abre sem a Caixa: Placa", ate(lambda: tocando("Placa"))); time.sleep(4); ok("a escolha sobrevive ao reinício", salvo("saidaEscolhida") == "Caixa")
    caixa = sink("Caixa"); ok("Caixa conecta depois: o som vai para ela", ate(lambda: tocando("Caixa"))); ok("o cabo segue como padrão", ate(lambda: pactl("get-default-sink") == "fah_som")); time.sleep(1)
    # another pick wins over the old one
    pactl("set-default-sink", "placa"); ok("nova escolha: Placa", ate(lambda: tocando("Placa")) and salvo("saidaEscolhida") == "Placa"); time.sleep(1)
    pactl("unload-module", caixa); time.sleep(1); sink("Caixa"); time.sleep(3); ok("Caixa reconecta e a Placa continua", tocando("Placa") and not tocando("Caixa"))
    f.terminate(); f.wait(12); f = abrir(); ok("reabre na Placa escolhida", ate(lambda: tocando("Placa")))
    t = log.read_text(); ok("sem erros no relatório", not any(k in t.lower() for k in ("exception", "não ligou")))
    if ruim: print(pactl("list", "short", "sinks"), pactl("info"));print("\n".join(l for l in t.splitlines() if any(k in l for k in ("ligado", "saída", "padrão", "aparelho", "ligou", "aberto"))))
finally:
    for p in reversed(procs):
        if p.poll() is None: p.terminate()
    time.sleep(1); [p.kill() for p in procs if p.poll() is None]; shutil.rmtree(tmp, ignore_errors=True)
print(f"{ruim} falhas"); sys.exit(ruim > 0)
