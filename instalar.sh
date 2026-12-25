#!/usr/bin/env bash
# Põe o FAH no menu e cria o comando `fah`. Na primeira vez traz os ajustes do FAH do Windows, se ele estiver ao lado. Pode rodar de novo sem problema.
set -e
D="$(cd "$(dirname "$0")" && pwd)"; A="$D/dist/FAH"; W="$D/../FAH/dist/FAH/usuario"; ID=io.github.finjackin1.FAH
[ -x "$A/FAH" ] || { echo "Falta gerar o programa: bash ferramentas/empacotar.sh"; exit 1; }
if ! /usr/bin/python3 -I -c 'import gi
for m, v in (("Gtk", "4.0"), ("WebKit", "6.0")): gi.require_version(m, v)
from gi.repository import Gtk, WebKit' 2>/dev/null; then
  echo "Falta o GTK 4 com WebKitGTK 6.0 para Python. Instale e rode de novo:"
  if command -v apt >/dev/null; then echo "  sudo apt install python3-gi gir1.2-gtk-4.0 gir1.2-webkit-6.0"
  elif command -v dnf >/dev/null; then echo "  sudo dnf install python3-gobject gtk4 webkitgtk6.0"
  elif command -v pacman >/dev/null; then echo "  sudo pacman -S --needed python-gobject gtk4 webkitgtk-6.0"
  elif command -v zypper >/dev/null; then echo "  sudo zypper install python3-gobject typelib-1_0-Gtk-4_0 typelib-1_0-WebKit-6_0"
  else echo "  python3 com PyGObject, GTK 4 e WebKitGTK 6.0"; fi
  exit 1
fi
if [ ! -e "$A/usuario/config/estado.json" ] && [ -e "$W/config/estado.json" ]; then
  mkdir -p "$A/usuario/config" "$A/usuario/dados"
  cp "$W/config/estado.json" "$A/usuario/config/"; [ -e "$W/config/dev" ] && cp "$W/config/dev" "$A/usuario/config/"
  [ -d "$W/dados/mic" ] && cp -r "$W/dados/mic" "$A/usuario/dados/"
fi
mkdir -p ~/.local/bin ~/.local/share/applications ~/.local/share/icons/hicolor/256x256/apps
install -m644 "$A/casca/fah.png" ~/.local/share/icons/hicolor/256x256/apps/$ID.png
printf '#!/bin/sh\nexec "%s/FAH" "$@"\n' "$A" > ~/.local/bin/fah; chmod +x ~/.local/bin/fah
cat > ~/.local/share/applications/$ID.desktop <<F
[Desktop Entry]
Type=Application
Name=FAH
Comment=Som 3D, equalizador, mixer e microfone limpo
Exec="$A/FAH"
Icon=$ID
Categories=AudioVideo;Audio;Mixer;
StartupWMClass=$ID
F
command -v kbuildsycoca6 >/dev/null && kbuildsycoca6 >/dev/null 2>&1 || true
echo "Pronto: abra FAH no menu ou rode ~/.local/bin/fah"
