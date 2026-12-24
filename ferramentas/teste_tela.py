"""Screens on an invisible desktop (nested virtual KWin, own D-Bus): real window + page + engine, one PNG per screen.
Usage: python3 -I teste_tela.py <folder with FAH> <folder for the PNGs>. As FAH_CASCA it is the window itself, with the camera."""
import os, sys, time, subprocess as sp
from pathlib import Path
AQUI = Path(__file__).resolve()
if "FAH_FOTOS" in os.environ:
    sys.path.insert(0, os.environ["FAH_CASCA_PASTA"]); sys.argv = sys.argv[:1]
    import casca
    from gi.repository import GLib, WebKit
    passos = [("inicio", ""), ("inicio-mic", "App.vista.troca('inicio')"), ("equalizador", "App.ir('modulo',{id:'eq'})"), ("eq-dock", "document.querySelectorAll('#dock [data-dock]')[1].click()"), ("mixer", "App.ir('mixer')"), ("config", "App.ir('config')"), ("telas", "document.title=JSON.stringify([App.estado.tela,[...document.querySelectorAll('#dock [data-dock]')].map(b=>b.dataset.dock),innerWidth,innerHeight,App.estado.cabo,App.estado.motor,document.hidden])")]
    def seguir(app, i=0):
        if i == len(passos): casca.erro("titulo: " + str(app.j.web.get_title()) + " atalhos: " + str(app.atalhos and [app.atalhos.ch("shortcutKeys", "(as)", ["fah", i, "FAH", i]) for i in app.atalhos.tem])); casca.falar(e="menu", acao="sair"); return False
        nome, js = passos[i]
        if js: app.j.web.evaluate_javascript(js, -1, None, None, None, None)
        def foto():
            def fim(v, r):
                try: v.get_snapshot_finish(r).save_to_png(f"{os.environ['FAH_FOTOS']}/{i}-{nome}.png")
                except GLib.Error as e: casca.erro(f"foto: {e}")
                seguir(app, i + 1)
            app.j.web.get_snapshot(WebKit.SnapshotRegion.VISIBLE, WebKit.SnapshotOptions.NONE, None, fim); return False
        GLib.timeout_add(1800, foto); return False
    GLib.set_prgname(casca.ID); a = casca.App(); GLib.timeout_add(4000, seguir, a); GLib.timeout_add(9000, lambda: sp.run(["busctl", "--user", "call", "org.kde.kglobalaccel", "/component/fah", "org.kde.kglobalaccel.Component", "invokeShortcut", "s", "mic"], stdout=2) and False); a.app.run(None); casca.SAIDA.flush(); os._exit(0)
if os.path.exists(os.path.join(os.environ.get("XDG_RUNTIME_DIR", "/tmp"), "fah.sock")): sys.exit("feche o FAH antes: o teste usa os mesmos cabos")
app, fotos = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(); (fotos / "cfg").mkdir(parents=True, exist_ok=True)
env = dict(os.environ, XDG_CONFIG_HOME=str(fotos / "cfg"), XDG_RUNTIME_DIR=str(fotos / "rt"), FAH_FOTOS=str(fotos), FAH_CASCA=str(AQUI), FAH_CASCA_PASTA=str(app / "casca"), FAH_SOQUETE="fah-tela.sock", FAH_SIMULAR_PADRAO=str(fotos / "padrao"), FAH_SO_PROGRAMA="ninguem")
# own runtime folder (only the sound sockets of the real one): the nested desktop must not touch the session's services
rt = Path(os.environ["XDG_RUNTIME_DIR"]); novo = fotos / "rt"; novo.mkdir(mode=0o700, exist_ok=True)
for n in ("pipewire-0", "pulse"):
    if not (novo / n).is_symlink(): (novo / n).symlink_to(rt / n)
r = lambda *a: sp.run(["pactl", *a], capture_output=True, text=True).stdout.strip()
(fotos / "padrao").write_text(r("get-default-sink")); (fotos / "padrao.mic").write_text(r("get-default-source"))
cmd = f"kwin_wayland --virtual --width 1600 --height 900 --no-lockscreen --socket fah-tela --exit-with-session '{app}/FAH'"
print(sp.run(["timeout", "45", "dbus-run-session", "sh", "-c", cmd], env=env, capture_output=True, text=True).stderr[-600:])
