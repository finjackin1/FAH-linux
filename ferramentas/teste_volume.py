"""Bluetooth volume echo (24/12): the speaker answers on its own 0..127 scale; the user's number must stay. Own PipeWire, silent.
Usage: . amb.sh; python3 -I teste_volume.py [folder with FAH]."""
import json, os, re, shutil, subprocess as sp, sys, tempfile, time
from pathlib import Path
R = Path(__file__).resolve().parent.parent
ORIG = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else R / "fonte/FAH/bin/Release/net10.0"
tmp = Path(tempfile.mkdtemp(prefix="fah-vol-")); APP = tmp / "FAH"
shutil.copytree(ORIG, APP, ignore=shutil.ignore_patterns("usuario", "linux-x64"))
(tmp / "run").mkdir(mode=0o700); wp = tmp / "cfg/wireplumber/wireplumber.conf.d"; wp.mkdir(parents=True)
(wp / "t.conf").write_text("wireplumber.profiles = { main = { hardware.audio = disabled, hardware.bluetooth = disabled, hardware.video-capture = disabled } }\n")
env = {k: v for k, v in os.environ.items() if k not in ("WAYLAND_DISPLAY", "DISPLAY", "PULSE_SERVER", "PIPEWIRE_REMOTE")}
env.update(XDG_RUNTIME_DIR=str(tmp / "run"), XDG_CONFIG_HOME=str(tmp / "cfg"), XDG_STATE_HOME=str(tmp / "state"), LC_ALL="C", FAH_SOQUETE="fah-vol.sock")
ruim = 0; procs = []; BT = "bluez_output.teste.1"; CABO = "fah_som"
def pactl(*a): return sp.run(["pactl", *a], capture_output=True, text=True, env=env).stdout.strip()
def vol(s): m = re.search(r": (\d+) /", pactl("get-sink-volume", s)); return int(m[1]) / 655.36 if m else -1
def por(s, v): pactl("set-sink-volume", s, str(round(v * 655.36))); time.sleep(.8)
def bt(k): pactl("set-sink-volume", BT, str(round(k / 127 * 65536))); time.sleep(.8)   # the speaker reports step k
def ok(nome, certo):
    global ruim; ruim += not certo; print("ok   " if certo else "FALHA", nome, f"(cabo {vol(CABO):.2f}, caixa {vol(BT):.2f})", flush=True)
def perto(a, b): return abs(a - b) < .15
try:
    for c in (["pipewire"], ["wireplumber"], ["pipewire-pulse"]): procs.append(sp.Popen(c, env=env, stdout=sp.DEVNULL, stderr=sp.DEVNULL)); time.sleep(.7)
    e = APP / "usuario/config/estado.json"; e.parent.mkdir(parents=True); e.write_text(json.dumps({"ligado": {k: False for k in ("eq", "efeitos", "som71", "eqmic", "ruido", "voz", "ducking")}}))
    pactl("load-module", "module-null-sink", f"sink_name={BT}", "channels=2", "sink_properties=device.description=Caixa")
    pactl("load-module", "module-null-sink", "sink_name=placa", "channels=2", "sink_properties=device.description=Placa")
    time.sleep(.3); pactl("set-default-sink", BT); time.sleep(.4)
    procs.append(sp.Popen([str(APP / "FAH"), "--bandeja"], env=env, stdout=sp.DEVNULL, stderr=sp.DEVNULL))
    t = time.time()
    while time.time() - t < 8 and pactl("get-default-sink") != CABO: time.sleep(.1)
    time.sleep(1.5)
    por(CABO, 70); ok("tecla: 70 chega na caixa", perto(vol(CABO), 70) and perto(vol(BT), 70))
    bt(88); ok("caixa responde 88/127 (69,29): o numero fica em 70", perto(vol(CABO), 70))
    bt(88); por(CABO, 75); ok("proxima tecla: 75 nos dois", perto(vol(CABO), 75) and perto(vol(BT), 75))
    bt(95); bt(94); bt(93); ok("tres respostas seguidas nao vao descendo", perto(vol(CABO), 75))
    bt(80); ok("botao da caixa (degrau grande) continua valendo", perto(vol(CABO), 80 / 1.27))
    por(BT, 60); ok("Mixer: 60 na caixa vai para o cabo", perto(vol(CABO), 60))
    por(BT, 59); ok("Mixer: 1 a menos tambem vai", perto(vol(CABO), 59))
    pactl("set-sink-mute", BT, "1"); time.sleep(.6); ok("mudo na caixa vai para o cabo", "yes" in pactl("get-sink-mute", CABO))
    pactl("set-sink-mute", CABO, "0"); time.sleep(.6); ok("tirar o mudo volta nos dois", "no" in pactl("get-sink-mute", BT))
    por(CABO, 70); pactl("set-default-sink", "placa"); time.sleep(3); bt(88); pactl("set-default-sink", BT); time.sleep(3)
    ok("volta para a caixa, que diz 88/127: segue em 70", perto(vol(CABO), 70) and perto(vol(BT), 69.29))
    por(BT, 100); ok("Mixer: 100 vai para o cabo", perto(vol(CABO), 100))
finally:
    for p in reversed(procs):
        if p.poll() is None: p.terminate()
    time.sleep(1); [p.kill() for p in procs if p.poll() is None]; shutil.rmtree(tmp, ignore_errors=True)
print(f"{ruim} falhas"); sys.exit(ruim > 0)
