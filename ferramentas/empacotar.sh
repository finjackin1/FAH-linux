#!/usr/bin/env bash
# Builds dist/FAH: one self-contained program + modulos + ui + casca. The user's folder dist/FAH/usuario is kept.
set -e
. "$(cd "$(dirname "$0")" && pwd)/amb.sh"
P="$(cd "$(dirname "$0")/.." && pwd)"; D="${FAH_DIST:-$P/dist/FAH}"; N="$(mktemp -d)"; trap 'rm -rf "$N"' EXIT
cd "$P/fonte"
for m in Equalizador Espacial Microfone; do dotnet build "Modulos/$m/$m.csproj" -c Release -v q -nologo "-p:PathMap=$P=/fah"; done
dotnet publish FAH/FAH.csproj -c Release -r linux-x64 --self-contained true -o "$N/FAH" -v q -nologo -p:PublicandoFAH=1 "-p:PathMap=$P=/fah"
cp -r FAH/bin/Release/net10.0/modulos "$N/FAH/"
cp "$P/LICENSE" "$N/FAH/LICENSE.txt"; cp "$P/THIRD-PARTY-NOTICES.txt" "$N/FAH/"
O="${NUGET_PACKAGES:-$HOME/.nuget/packages}/microsoft.ml.onnxruntime/1.31.1/ThirdPartyNotices.txt"; [ -e "$O" ] && cp "$O" "$N/FAH/modulos/onnxruntime-ThirdPartyNotices.txt"
sed "s,\$D/dist/FAH,\$D," "$P/instalar.sh" > "$N/FAH/instalar.sh"
find "$N/FAH" \( -name '*.pdb' -o -name '*.xml' -o -name '__pycache__' -o -name createdump \) -exec rm -rf {} +
for a in FAH modulos/FAH.Espacial.dll modulos/FAH.Microfone.dll modulos/FAH.Equalizador.dll modulos/libonnxruntime.so ui/index.html ui/dados/autoeq.js casca/casca.py; do [ -e "$N/FAH/$a" ] || { echo "faltando: $a"; exit 1; }; done
mkdir -p "$D"
rsync -a --delete --exclude=/usuario "$N/FAH/" "$D/"
chmod +x "$D/FAH" "$D/instalar.sh"; du -sh --exclude=usuario "$D"; ls "$D"
