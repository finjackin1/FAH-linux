"""FAH window: GTK4 + WebKitGTK page, tray icon, global hotkeys, file dialogs. Started by FAH (Casca.cs), one JSON per line on
stdin/stdout. Ends when FAH closes the pipe."""
import contextlib, fcntl, json, os, re, shlex, sys, threading
import gi
for m, v in (("Gtk", "4.0"), ("Gdk", "4.0"), ("WebKit", "6.0"), ("GdkPixbuf", "2.0")): gi.require_version(m, v)
from gi.repository import Gdk, GdkPixbuf, Gio, GLib, Gtk, WebKit

ID = "io.github.finjackin1.FAH"
AQUI = os.path.dirname(os.path.abspath(__file__))
TAM = {"max": (1440, 810), "min": (1080, 608)}
BASE = (1280, 720)   # the page's own layout, zoomed to fit
AMBIENTE = os.environ.get("XDG_CURRENT_DESKTOP", "").split(":")
KDE = "KDE" in AMBIENTE
SAIDA = os.fdopen(os.dup(1), "w", encoding="utf-8", buffering=1)
os.dup2(2, 1)        # nothing else may write on the pipe
PONTE = """(()=>{const l=[];window.chrome={webview:{postMessage:(m)=>webkit.messageHandlers.fah.postMessage(JSON.stringify(m)),
addEventListener:(t,f)=>{if(t==='message')l.push(f)}}};window.__fah=(m)=>l.forEach((f)=>f({data:m}))})();"""


def falar(**k): SAIDA.write(json.dumps(k, ensure_ascii=False) + "\n")
def erro(t): print(t, file=sys.stderr, flush=True)


# ---------------------------------------------------------------- hotkeys (KGlobalAccel)
class Atalhos:
    NOME, COMP = "org.kde.kglobalaccel", "fah"
    MODS = {"shift": 0x02000000, "ctrl": 0x04000000, "alt": 0x08000000, "win": 0x10000000}
    TECLAS = {"←": 0x01000012, "↑": 0x01000013, "→": 0x01000014, "↓": 0x01000015, "espaço": 0x20, "enter": 0x01000004, "tab": 0x01000001, "backspace": 0x01000003,
              "insert": 0x01000006, "delete": 0x01000007, "home": 0x01000010, "end": 0x01000011, "pageup": 0x01000016, "pagedown": 0x01000017,
              **{f"f{i}": 0x0100002F + i for i in range(1, 25)}, **{f"num {i}": 0x20000030 + i for i in range(10)}}

    def __init__(self):
        self.bus, self.lista, self.tem = Gio.bus_get_sync(Gio.BusType.SESSION), None, set()
        for sinal in ("globalShortcutPressed", "globalShortcutReleased"):
            self.bus.signal_subscribe(self.NOME, "org.kde.kglobalaccel.Component", sinal, None, self.COMP, 0,
                                      lambda _b, _s, _c, _i, sig, p: falar(e="atalho", id=p.unpack()[1], baixo=sig.endswith("Pressed")))
        Gio.bus_watch_name(Gio.BusType.SESSION, self.NOME, Gio.BusNameWatcherFlags.AUTO_START, lambda *_: self.aplicar(), None)

    def codigo(self, texto):
        *mods, t = texto.lower().split(" + ")
        return sum(self.MODS[m] for m in mods) | (self.TECLAS.get(t) or ord(t.upper()))

    def ch(self, metodo, tipo, *a):
        return self.bus.call_sync(self.NOME, "/kglobalaccel", "org.kde.KGlobalAccel", metodo, GLib.Variant(tipo, a), None, 0, 2000, None).unpack()

    def aplicar(self, lista=None, programa=None):
        if lista is not None: self.lista = lista
        if self.lista is None: return
        falha = []
        try:
            novos = {a["id"] for a in self.lista}
            for i in self.tem - novos: self.ch("unregister", "(ss)", self.COMP, i)
            ids = {a["id"]: [self.COMP, a["id"], "FAH", a["nome"]] for a in self.lista}
            # release first: a key may be moving from one action to another
            for i in ids.values(): self.ch("doRegister", "(as)", i); self.ch("setShortcutKeys", "(asa(ai)u)", i, [], 6)
            self.tem = novos
            for a in self.lista:
                teve = self.ch("setShortcutKeys", "(asa(ai)u)", ids[a["id"]], [([self.codigo(a["teclas"]), 0, 0, 0],)], 6)[0]   # 6 = active now, keep these keys
                if not any(t[0][0] for t in teve): falha.append(a["id"])
        except (GLib.Error, KeyError, TypeError) as e: erro(f"atalhos: {e}"); falha = [a["id"] for a in self.lista]
        falar(e="atalhos", falha=falha)

    def soltar(self):
        for i in self.tem:
            try: self.ch("setInactive", "(as)", [self.COMP, i, "FAH", i])
            except GLib.Error: return


# ---------------------------------------------------------------- hotkeys elsewhere: the desktop runs "FAH --atalho ID" (Unica.cs)
class AtalhosComando:
    TECLAS = {"←": "Left", "↑": "Up", "→": "Right", "↓": "Down", "espaço": "space", "enter": "Return", "tab": "Tab", "backspace": "BackSpace", "insert": "Insert",
              "delete": "Delete", "home": "Home", "end": "End", "pageup": "Page_Up", "pagedown": "Page_Down",
              **{f"f{i}": f"F{i}" for i in range(1, 25)}, **{f"num {i}": f"KP_{i}" for i in range(10)}}
    MEU = re.compile(r"(^|/)FAH['\"]? --atalho ")

    def __init__(self): self.sis = Cosmic() if "COSMIC" in AMBIENTE else Gnome() if Gnome.tem() else None

    def aplicar(self, lista=None, programa=None):
        if lista is None: return
        vao, falha, frases = [], [], []
        for a in lista:
            *mods, t = a["teclas"].lower().split(" + ")
            if a["id"] == "segurar": falha.append("segurar"); frases.append("Segurar uma tecla para o microfone ficar mudo só funciona no KDE Plasma.")
            else: vao.append(dict(id=a["id"], nome=a["nome"], teclas=a["teclas"], mods=set(mods), tecla=self.TECLAS.get(t, t), cmd=f"{shlex.quote(programa)} --atalho {a['id']}"))
        if self.sis:
            try: usados = self.sis.aplicar(vao)
            except (OSError, ValueError, GLib.Error) as e: erro(f"atalhos: {e}"); usados = vao; frases.append("O FAH não conseguiu gravar os atalhos no sistema.")
            else:
                if usados: frases.append("Atalho em uso por outro programa: " + ", ".join(a["teclas"] for a in usados) + ". Escolha outras teclas em Configurações.")
            falha += [a["id"] for a in usados]
        elif vao:
            falha += [a["id"] for a in vao]
            frases.append("Os atalhos do FAH não funcionam sozinhos neste ambiente. Crie o atalho nas configurações do sistema com o comando: " + vao[0]["cmd"])
        falar(e="atalhos", falha=falha, motivo=" ".join(frases))

    def soltar(self): pass                         # they stay: "Abrir o FAH" also works with FAH closed


class Cosmic:
    PASTA = "cosmic/com.system76.CosmicSettings.Shortcuts/v1"
    MODS = {"win": "Super", "ctrl": "Ctrl", "alt": "Alt", "shift": "Shift"}

    def __init__(self):
        self.arq = os.path.join(GLib.get_user_config_dir(), self.PASTA, "custom")
        self.padrao = next((p for d in GLib.get_system_data_dirs() if os.path.exists(p := os.path.join(d, self.PASTA, "defaults"))), "")

    @staticmethod
    def separar(texto):
        """entries of a RON map, each one as it was written"""
        t = texto.strip()
        if not t: return []
        if t[0] != "{" or t[-1] != "}": raise ValueError("arquivo de atalhos do COSMIC em formato desconhecido")
        itens, ini, nivel, aspas, pula = [], 1, 0, False, False
        for i in range(1, len(t) - 1):
            c = t[i]
            if pula: pula = False
            elif aspas: pula, aspas = c == "\\", c != '"'
            elif c == '"': aspas = True
            elif c in "([{": nivel += 1
            elif c in ")]}": nivel -= 1
            elif c == "," and nivel == 0: itens.append(t[ini:i].strip()); ini = i + 1
        if nivel or aspas: raise ValueError("arquivo de atalhos do COSMIC em formato desconhecido")
        return [x for x in (*itens, t[ini:-1].strip()) if x]

    def ler(self, arq):
        try:
            with open(arq, encoding="utf-8") as f: return self.separar(f.read())
        except FileNotFoundError: return []

    @staticmethod
    def combo(e):
        m, k = re.search(r"modifiers:\s*\[(.*?)\]", e, re.S), re.search(r'\bkey:\s*(?:Some\()?"([^"]+)"', e)
        return (frozenset(re.findall(r"\w+", m[1])), k[1].lower()) if m and k else None

    @staticmethod
    def comando(e):
        s = re.search(r':\s*Spawn\(("(?:[^"\\]|\\.)*")\)\s*$', e)
        try: return json.loads(s[1]) if s else ""
        except ValueError: return ""

    def aplicar(self, lista):
        with trava_cosmic():
            tem = self.ler(self.arq); outros = [e for e in tem if not AtalhosComando.MEU.search(self.comando(e))]
            soltos = {self.combo(e) for e in outros if re.search(r":\s*Disable\s*$", e)}
            ocup = {self.combo(e) for e in (*outros, *(self.ler(self.padrao) if self.padrao else []))} - soltos
            txt, meus, usados = lambda t: json.dumps(t, ensure_ascii=False), [], []
            for a in lista:
                mods = [m for k, m in self.MODS.items() if k in a["mods"]]
                if (frozenset(mods), a["tecla"].lower()) in ocup: usados.append(a); continue
                meus.append(f'(modifiers: [{", ".join(mods)}], key: "{a["tecla"]}", description: Some({txt("FAH: " + a["nome"])})): Spawn({txt(a["cmd"])})')
            if outros + meus != tem:
                os.makedirs(os.path.dirname(self.arq), exist_ok=True); tmp = self.arq + ".fah"
                with open(tmp, "w", encoding="utf-8") as f: f.write("{\n" + "".join(f"    {e},\n" for e in outros + meus) + "}\n")
                os.replace(tmp, self.arq)
            return usados


@contextlib.contextmanager
def trava_cosmic():
    """FAH, FHub and Mirra change the same file, often all at once when the session starts"""
    with open(os.path.join(GLib.get_user_runtime_dir(), "atalhos-cosmic.lock"), "w") as f: fcntl.flock(f, fcntl.LOCK_EX); yield


class Gnome:
    """Settings > Keyboard > custom shortcuts"""
    ESQ = "org.gnome.settings-daemon.plugins.media-keys"
    BASE = "/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/"
    MODS = {"win": "<Super>", "ctrl": "<Control>", "alt": "<Alt>", "shift": "<Shift>"}

    @classmethod
    def tem(cls):
        f = Gio.SettingsSchemaSource.get_default()
        return bool({"GNOME", "Unity", "Budgie"} & set(AMBIENTE) and f and f.lookup(cls.ESQ, True) and f.lookup(cls.ESQ + ".custom-keybinding", True))

    def um(self, onde): return Gio.Settings.new_with_path(self.ESQ + ".custom-keybinding", onde)

    def aplicar(self, lista):
        s = Gio.Settings.new(self.ESQ); tem = list(s.get_strv("custom-keybindings"))
        outros = [p for p in tem if not p.startswith(self.BASE + "fah-")]
        ocup = {self.um(p).get_string("binding").lower() for p in outros}; meus, usados = [], []
        for a in lista:
            b = "".join(m for k, m in self.MODS.items() if k in a["mods"]) + a["tecla"]
            if b.lower() in ocup: usados.append(a); continue
            p = f"{self.BASE}fah-{a['id']}/"; u = self.um(p); meus.append(p)
            for k, v in (("name", "FAH: " + a["nome"]), ("command", a["cmd"]), ("binding", b)): u.set_string(k, v)
        for p in set(tem) - set(outros) - set(meus): [self.um(p).reset(k) for k in ("name", "command", "binding")]
        if outros + meus != tem: s.set_strv("custom-keybindings", outros + meus)
        Gio.Settings.sync(); return usados


# ---------------------------------------------------------------- tray (StatusNotifierItem + its menu)
SNI = """<node><interface name="org.kde.StatusNotifierItem">
<property name="Category" type="s" access="read"/><property name="Id" type="s" access="read"/><property name="Title" type="s" access="read"/>
<property name="Status" type="s" access="read"/><property name="IconName" type="s" access="read"/><property name="IconPixmap" type="a(iiay)" access="read"/>
<property name="ToolTip" type="(sa(iiay)ss)" access="read"/><property name="ItemIsMenu" type="b" access="read"/><property name="Menu" type="o" access="read"/>
<method name="Activate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
<method name="SecondaryActivate"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
<method name="ContextMenu"><arg type="i" direction="in"/><arg type="i" direction="in"/></method>
<method name="ProvideXdgActivationToken"><arg type="s" direction="in"/></method>
<method name="Scroll"><arg type="i" direction="in"/><arg type="s" direction="in"/></method>
<signal name="NewIcon"/><signal name="NewToolTip"/></interface></node>"""
MENU = """<node><interface name="com.canonical.dbusmenu">
<property name="Version" type="u" access="read"/><property name="Status" type="s" access="read"/><property name="TextDirection" type="s" access="read"/><property name="IconThemePath" type="as" access="read"/>
<method name="GetLayout"><arg type="i" direction="in"/><arg type="i" direction="in"/><arg type="as" direction="in"/><arg type="u" direction="out"/><arg type="(ia{sv}av)" direction="out"/></method>
<method name="GetGroupProperties"><arg type="ai" direction="in"/><arg type="as" direction="in"/><arg type="a(ia{sv})" direction="out"/></method>
<method name="GetProperty"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="out"/></method>
<method name="Event"><arg type="i" direction="in"/><arg type="s" direction="in"/><arg type="v" direction="in"/><arg type="u" direction="in"/></method>
<method name="EventGroup"><arg type="a(isvu)" direction="in"/><arg type="ai" direction="out"/></method>
<method name="AboutToShow"><arg type="i" direction="in"/><arg type="b" direction="out"/></method>
<method name="AboutToShowGroup"><arg type="ai" direction="in"/><arg type="ai" direction="out"/><arg type="ai" direction="out"/></method>
<signal name="LayoutUpdated"><arg type="u"/><arg type="i"/></signal></interface></node>"""
ITENS = {1: "Abrir FAH", 2: "Sair"}


class Bandeja:
    def __init__(self, abrir, alternar):
        self.abrir, self.alternar, self.cinza, self.texto, self.passe = abrir, alternar, False, "FAH", None
        self.pix = {c: self._pix(c) for c in (False, True)}
        self.bus = Gio.bus_get_sync(Gio.BusType.SESSION)
        self.nome = f"org.kde.StatusNotifierItem-{os.getpid()}-1"
        for xml, onde, met, prop in ((SNI, "/StatusNotifierItem", self._sni, self._sni_prop), (MENU, "/MenuBar", self._menu, self._menu_prop)):
            self.bus.register_object(onde, Gio.DBusNodeInfo.new_for_xml(xml).interfaces[0], met, prop, None)
        Gio.bus_own_name_on_connection(self.bus, self.nome, 0, None, None)
        # again whenever the bar restarts
        Gio.bus_watch_name(Gio.BusType.SESSION, "org.kde.StatusNotifierWatcher", 0, lambda *_: self.bus.call(
            "org.kde.StatusNotifierWatcher", "/StatusNotifierWatcher", "org.kde.StatusNotifierWatcher", "RegisterStatusNotifierItem",
            GLib.Variant("(s)", (self.nome,)), None, 0, 2000, None, None), None)

    def _pix(self, cinza):
        r = []
        for t in (22, 32, 48, 64):
            p = GdkPixbuf.Pixbuf.new_from_file_at_size(os.path.join(AQUI, "fah.png"), t, t).add_alpha(False, 0, 0, 0)
            b, passo, d = p.get_pixels(), p.get_rowstride(), bytearray()
            for y in range(p.get_height()):
                for x in range(p.get_width()):
                    R, G, B, A = b[y * passo + x * 4:y * passo + x * 4 + 4]
                    if cinza: R = G = B = int(R * .299 + G * .587 + B * .114)
                    d += bytes((A, R, G, B))
            r.append((p.get_width(), p.get_height(), bytes(d)))
        return r

    def por(self, cinza, texto):
        self.cinza, self.texto = cinza, texto
        for s in ("NewIcon", "NewToolTip"): self.bus.emit_signal(None, "/StatusNotifierItem", "org.kde.StatusNotifierItem", s, None)

    def _sni(self, _c, _s, _o, _i, metodo, p, inv):
        if metodo == "ProvideXdgActivationToken": self.passe = p.unpack()[0]      # comes just before the click: lets the window take the front
        if metodo in ("Activate", "SecondaryActivate"): self.alternar()
        inv.return_value(None)

    def _sni_prop(self, _c, _s, _o, _i, p):
        return {"Category": GLib.Variant("s", "ApplicationStatus"), "Id": GLib.Variant("s", "fah"), "Title": GLib.Variant("s", "FAH"), "Status": GLib.Variant("s", "Active"),
                "IconName": GLib.Variant("s", ""), "IconPixmap": GLib.Variant("a(iiay)", self.pix[self.cinza]), "ToolTip": GLib.Variant("(sa(iiay)ss)", ("", [], self.texto, "")),
                "ItemIsMenu": GLib.Variant("b", False), "Menu": GLib.Variant("o", "/MenuBar")}[p]

    def _menu_prop(self, _c, _s, _o, _i, p):
        return {"Version": GLib.Variant("u", 3), "Status": GLib.Variant("s", "normal"), "TextDirection": GLib.Variant("s", "ltr"), "IconThemePath": GLib.Variant("as", [])}[p]

    def _menu(self, _c, _s, _o, _i, metodo, par, inv):
        a = par.unpack()
        props = lambda i: {"label": GLib.Variant("s", ITENS[i])} if i else {"children-display": GLib.Variant("s", "submenu")}
        if metodo == "GetLayout":
            filhos = [GLib.Variant("(ia{sv}av)", (i, props(i), [])) for i in ITENS] if a[0] == 0 else []
            inv.return_value(GLib.Variant("(u(ia{sv}av))", (1, (a[0], props(a[0]), filhos))))
        elif metodo == "GetGroupProperties": inv.return_value(GLib.Variant("(a(ia{sv}))", ([(i, props(i)) for i in (a[0] or [0, *ITENS]) if i == 0 or i in ITENS],)))
        elif metodo == "GetProperty": inv.return_value(GLib.Variant("(v)", (props(a[0]).get(a[1], GLib.Variant("s", "")),)))
        elif metodo == "Event": self._clique(a[0], a[1]); inv.return_value(None)
        elif metodo == "EventGroup": [self._clique(e[0], e[1]) for e in a[0]]; inv.return_value(GLib.Variant("(ai)", ([],)))
        elif metodo == "AboutToShow": inv.return_value(GLib.Variant("(b)", (False,)))
        else: inv.return_value(GLib.Variant("(aiai)", ([], [])))

    def _clique(self, i, ev):
        if ev == "clicked": self.abrir() if i == 1 else falar(e="menu", acao="sair")


# ---------------------------------------------------------------- window x tray icon (22/12 user)
# Icon visible in the tray = the window stays out of the taskbar, the icon is the way in and out. Icon inside the tray's arrow = the window
# is in the taskbar again. Wayland has no "skip taskbar" for programs, only KWin can do it: small scripts sent to it
# (Window.skipTaskbar, develop.kde.org/docs/plasma/kwin/api). The tray keeps its arrow list in the Plasma file below (hiddenItems, by SNI Id).
class Painel:
    ARQ = os.path.join(GLib.get_user_config_dir(), "plasma-org.kde.plasma.desktop-appletsrc")
    IFACE = "io.github.finjackin1.FAH.Janela"

    def __init__(self, esconder):
        self.bus, self.fora, self.espera, self.conta, self.barra = Gio.bus_get_sync(Gio.BusType.SESSION), None, 0, 0, None
        no = Gio.DBusNodeInfo.new_for_xml(f'<node><interface name="{self.IFACE}"><method name="Esconder"/></interface></node>')
        self.bus.register_object("/Janela", no.interfaces[0], lambda *a: (esconder(), a[6].return_value(None)), None, None)
        self.vigia = Gio.File.new_for_path(self.ARQ).monitor_file(Gio.FileMonitorFlags.WATCH_MOVES, None)
        self.vigia.connect("changed", lambda *_: self._logo())
        Gio.bus_watch_name(Gio.BusType.SESSION, "org.kde.KWin", 0, lambda *_: self.aplicar(True), None)

    def _logo(self):
        if not self.espera: self.espera = GLib.timeout_add(300, lambda: (setattr(self, "espera", 0), self.aplicar(), False)[2])

    def na_bandeja(self):
        """the icon is in sight, beside the clock"""
        try:
            with open(self.ARQ, encoding="utf-8") as f: l = f.read().splitlines()
        except OSError: return False
        return "plugin=org.kde.plasma.systemtray" in l and not any("fah" in x[12:].split(",") for x in l if x.startswith("hiddenItems="))

    def _kwin(self, nome, js):
        """loads and runs a script, returns its name. Never by its number (/Scripting/ScriptN): KWin repeats numbers after an unload
        (id = scripts.size(), scripting.cpp), start() runs whatever has not run yet"""
        self.conta += 1; nome = f"{nome}-{os.getpid()}-{self.conta}"; arq = os.path.join(GLib.get_user_runtime_dir(), nome + ".js")
        with open(arq, "w", encoding="utf-8") as f: f.write(js)
        try: self._ch("loadScript", GLib.Variant("(ss)", (arq, nome))); self._ch("start")
        finally: GLib.timeout_add(1000, lambda: os.path.exists(arq) and os.remove(arq) and False)
        return nome

    def _ch(self, metodo, a=None):
        return self.bus.call_sync("org.kde.KWin", "/Scripting", "org.kde.kwin.Scripting", metodo, a, None, Gio.DBusCallFlags.NO_AUTO_START, 1500, None)

    def _tirar(self, nome):
        try: nome and self._ch("unloadScript", GLib.Variant("(s)", (nome,)))
        except GLib.Error: pass
        return False

    def aplicar(self, sempre=False):
        # the window only appears when asked for: KWin would leave it behind the one in use ("clico e nada", 22/12), so the script brings it forward
        fora = self.na_bandeja()
        if fora == self.fora and not sempre: return
        try:
            self._tirar(self.barra); self.barra = None
            self.barra = self._kwin("fah-barra", f"function por(w){{if(w&&w.pid==={os.getpid()}&&w.normalWindow)w.skipTaskbar={str(fora).lower()}}}workspace.windowList().forEach(por);workspace.windowAdded.connect(w=>{{por(w);if(w&&w.pid==={os.getpid()}&&w.normalWindow)workspace.activeWindow=w}});")
            self.fora = fora
        except (GLib.Error, OSError) as e: erro(f"barra: {e}")

    def clicar(self, alternar):
        """window already open: minimized or mostly covered comes to the front; in sight and alternar = hides. False = no KWin"""
        try:
            n = self._kwin("fah-clique", """(()=>{const l=workspace.stackingOrder,i=l.findIndex(w=>w.pid===%d&&w.normalWindow),w=l[i];if(!w)return;
const a=w.frameGeometry,d=workspace.currentDesktop,aqui=x=>!x.minimized&&(x.onAllDesktops||x.desktops.includes(d));let c=0;
for(const x of l.slice(i+1)){if(!x.normalWindow||!aqui(x)||x.pid===w.pid)continue;const b=x.frameGeometry;
c=Math.max(c,Math.max(0,Math.min(a.x+a.width,b.x+b.width)-Math.max(a.x,b.x))*Math.max(0,Math.min(a.y+a.height,b.y+b.height)-Math.max(a.y,b.y)));}
if(%s&&aqui(w)&&c<a.width*a.height/2)callDBus("%s","/Janela","%s","Esconder");else{w.minimized=false;workspace.activeWindow=w;}})()"""
                       % (os.getpid(), str(alternar).lower(), self.bus.get_unique_name(), self.IFACE))
            GLib.timeout_add(300, self._tirar, n); return True
        except (GLib.Error, OSError) as e: erro(f"clique: {e}"); return False

    def soltar(self): self._tirar(self.barra)


# ---------------------------------------------------------------- window
class Janela:
    def __init__(self, app, d):
        self.tam, self.ui = d["tam"] if d["tam"] in TAM else "max", os.path.realpath(d["ui"])
        self.w = w = Gtk.ApplicationWindow(application=app, title="FAH", icon_name=ID)
        w.set_titlebar(Gtk.Box(visible=False))        # own title bar is in the page; GTK still gives the shadow and the resize borders outside it
        css = Gtk.CssProvider(); css.load_from_string("window.fah,window.fah>*{background:#1c1c1e;}")
        Gtk.StyleContext.add_provider_for_display(Gdk.Display.get_default(), css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION); w.add_css_class("fah")
        ctx = WebKit.WebContext(); ctx.register_uri_scheme("fah", self._arquivo)
        seg = ctx.get_security_manager(); seg.register_uri_scheme_as_secure("fah"); seg.register_uri_scheme_as_cors_enabled("fah")
        uc = WebKit.UserContentManager(); uc.register_script_message_handler("fah", None)
        uc.connect("script-message-received::fah", self._da_pagina)
        uc.add_script(WebKit.UserScript.new(PONTE + d["script"], WebKit.UserContentInjectedFrames.TOP_FRAME, WebKit.UserScriptInjectionTime.START, None, None))
        s = WebKit.Settings(enable_developer_extras=d["devtools"], enable_smooth_scrolling=True, enable_back_forward_navigation_gestures=False)
        self.web = v = WebKit.WebView(web_context=ctx, network_session=WebKit.NetworkSession.new(d["webview"], d["webview"]), user_content_manager=uc, settings=s)
        v.set_background_color(self._cor("#1c1c1e"))
        v.connect("context-menu", lambda *_: not d["devtools"])
        v.connect("load-changed", lambda _v, e: e == WebKit.LoadEvent.FINISHED and falar(e="carregou"))
        v.connect("web-process-terminated", lambda *_: (erro("a página caiu"), v.reload()))
        v.connect("decide-policy", self._politica)
        w.set_child(v); w.set_size_request(800, 450)
        w.set_default_size(*self._cabe(self.tam))
        w.connect("close-request", lambda *_: (falar(e="fechar"), True)[1])
        w.connect("notify::maximized", lambda *_: self.contar()); w.connect("map", lambda *_: self.contar()); w.connect("unmap", lambda *_: self.contar())
        w.connect("realize", lambda *_: w.get_surface().connect("notify::state", lambda *_: self.contar()))
        self.zoom_indo = False
        self.tique = 0                                # follows the size only while the window is on screen: hidden, GTK kept calling it 60x/s
        v.connect("map", lambda *_: self._seguir(True)); v.connect("unmap", lambda *_: self._seguir(False))
        v.load_uri("fah://ui/index.html")
        self.antes = None
        if not d["oculta"]: w.present()

    @staticmethod
    def _cor(t): c = Gdk.RGBA(); c.parse(t); return c

    def _cabe(self, t):
        g = [m.get_geometry() for m in Gdk.Display.get_default().get_monitors()]
        if g and all(TAM[t][0] > m.width or TAM[t][1] > m.height for m in g): t = self.tam = "min"
        return TAM[t]

    def _arquivo(self, ped):
        arq = os.path.realpath(os.path.join(self.ui, GLib.Uri.unescape_string(ped.get_path().lstrip("/")) or "index.html"))
        try:
            if not arq.startswith(self.ui + "/"): raise OSError("fora da pasta")
            with open(arq, "rb") as f: b = f.read()
        except OSError as e: ped.finish_error(GLib.Error(f"{arq}: {e}")); return
        tipo = {"html": "text/html", "js": "text/javascript", "css": "text/css", "svg": "image/svg+xml", "json": "application/json"}.get(arq.rsplit(".", 1)[-1]) or Gio.content_type_get_mime_type(Gio.content_type_guess(arq, None)[0])
        ped.finish(Gio.MemoryInputStream.new_from_bytes(GLib.Bytes.new(b)), len(b), tipo)

    def _politica(self, _v, dec, tipo):
        if tipo == WebKit.PolicyDecisionType.RESPONSE: return False
        u = dec.get_navigation_action().get_request().get_uri()
        if u.startswith(("fah://", "about:", "blob:")): return False
        dec.ignore(); return True                      # the page never leaves its own files

    def _seguir(self, liga):
        if self.tique: self.web.remove_tick_callback(self.tique); self.tique = 0
        self.zoom_indo = False
        if liga: self.tique = self.web.add_tick_callback(self._zoom)

    def _zoom(self, *_):
        l, a = self.web.get_width(), self.web.get_height()
        # one at a time: each zoom lays the whole page out again; one per frame of a resize piled up and the page got seconds behind
        if l > 50 and a > 50 and not self.zoom_indo:
            z = max(.5, min(3, l / BASE[0], a / BASE[1]) if min(l / BASE[0], a / BASE[1]) < 3 else 3)
            if abs(self.web.get_zoom_level() - z) > .001:
                self.zoom_indo = True; self.web.set_zoom_level(z)
                self.web.evaluate_javascript("document.documentElement.offsetWidth", -1, None, None, None, lambda *_: setattr(self, "zoom_indo", False))
        return True

    def contar(self):
        s = self.w.get_surface(); mini = bool(s and self.w.get_mapped() and s.get_state() & Gdk.ToplevelState.MINIMIZED)
        e = dict(visivel=self.w.get_mapped() and not mini, max=self.w.is_maximized(), tam=self.tam)
        if e != self.antes: self.antes = e; falar(e="janela", **e)

    def _da_pagina(self, _uc, v):
        m = json.loads(v.to_string()); t = m.get("tipo")
        if t == "arrastar": self._mover()
        elif t == "redim": self._mover({12: Gdk.SurfaceEdge.NORTH, 13: Gdk.SurfaceEdge.NORTH_WEST}.get(m["ht"], Gdk.SurfaceEdge.NORTH))
        elif t == "minimizar": self.w.minimize()
        elif t == "maximizar": self.w.unmaximize() if self.w.is_maximized() else self.w.maximize()
        elif t == "tamanho":
            self.tam = m.get("tam") if m.get("tam") in TAM else "min" if self.tam == "max" else "max"
            if self.w.is_maximized(): self.w.unmaximize()
            self.w.set_default_size(*self._cabe(self.tam)); falar(e="tam", tam=self.tam); self.contar()
        else: falar(e="ui", m=m)

    def _mover(self, borda=None):
        s = self.w.get_surface(); ms = Gdk.Display.get_default().get_default_seat().get_pointer()
        ok, x, y, _ = s.get_device_position(ms)
        if borda is None: s.begin_move(ms, Gdk.BUTTON_PRIMARY, x, y, Gdk.CURRENT_TIME)
        elif not self.w.is_maximized(): s.begin_resize(borda, ms, Gdk.BUTTON_PRIMARY, x, y, Gdk.CURRENT_TIME)

    def mandar(self, m): self.web.evaluate_javascript(f"window.__fah&&__fah({json.dumps(m)})", -1, None, None, None, None)

    def dialogo(self, d):
        dl = Gtk.FileDialog(title=d["titulo"], modal=True)
        f = Gtk.FileFilter(); f.set_name(d["filtro"]); f.add_pattern(d["padrao"])
        l = Gio.ListStore.new(Gtk.FileFilter); l.append(f); dl.set_filters(l)
        if os.path.isdir(d["pasta"]): dl.set_initial_folder(Gio.File.new_for_path(d["pasta"]))
        if d["nome"]: dl.set_initial_name(d["nome"])
        salvar = d["modo"] == "salvar"

        def fim(dl, r):
            try: arq = (dl.save_finish(r) if salvar else dl.open_finish(r)).get_path()
            except GLib.Error: arq = None
            falar(e="dialogo", id=d["id"], arq=arq)
        (dl.save if salvar else dl.open)(self.w, None, fim)


class App:
    def __init__(self):
        self.app = Gtk.Application(application_id=ID, flags=Gio.ApplicationFlags.NON_UNIQUE); self.app.connect("activate", self._abrir); self.j = None

    def _abrir(self, _a):
        self.app.hold()
        c = Gtk.Settings.get_default().props
        if hasattr(Gtk, "InterfaceColorScheme"): c.gtk_interface_color_scheme = Gtk.InterfaceColorScheme.DARK
        else: c.gtk_application_prefer_dark_theme = True
        try: self.atalhos = Atalhos() if KDE else AtalhosComando()
        except GLib.Error as e: erro(f"atalhos: {e}"); self.atalhos = None
        try: self.bandeja = Bandeja(self.mostrar, self.alternar)
        except GLib.Error as e: erro(f"bandeja: {e}"); self.bandeja = None
        try: self.painel = Painel(lambda: self.j and self.j.w.set_visible(False)) if self.bandeja and KDE else None
        except GLib.Error as e: erro(f"barra: {e}"); self.painel = None
        threading.Thread(target=self._ler, daemon=True).start()

    def _ler(self):
        for l in sys.stdin.buffer: GLib.idle_add(self._comando, json.loads(l), priority=GLib.PRIORITY_DEFAULT)
        GLib.idle_add(self._sair)

    def mostrar(self, alternar=False, passe=None):
        if not self.j: return
        w = self.j.w
        if w.get_mapped() and self.painel and self.painel.clicar(alternar): return
        if alternar and w.get_mapped() and (KDE or w.is_active()): w.set_visible(False); return
        if self.bandeja: passe, self.bandeja.passe = passe or self.bandeja.passe, None
        if passe: w.set_startup_id(passe)
        w.present()

    def alternar(self): self.mostrar(True)

    def _sair(self):
        if self.j: self.j.w.set_visible(False)
        if self.atalhos: self.atalhos.soltar()
        if self.painel: self.painel.soltar()
        self.app.quit()

    def _comando(self, d):
        c = d["c"]
        try:
            if c == "inicio": self.j = Janela(self.app, d)
            elif c == "ui": self.j.mandar(d["m"])
            elif c == "mostrar": self.mostrar(passe=d["passe"])
            elif c == "esconder": self.j.w.set_visible(False)
            elif c == "bandeja" and self.bandeja: self.bandeja.por(d["cinza"], d["texto"])
            elif c == "atalhos" and self.atalhos: self.atalhos.aplicar(d["lista"], d["programa"])
            elif c == "dialogo": self.j.dialogo(d)
            elif c == "sair": self._sair()
        except Exception as e: erro(f"{c}: {type(e).__name__}: {e}")
        return False


if __name__ == "__main__":
    GLib.set_prgname(ID)
    App().app.run(None)
    SAIDA.flush(); os._exit(0)   # the reader thread is still blocked on stdin
