# FAH para Linux

Equalizador, Som 3D e 7.1 para fone e tratamento de microfone para todo o som do Linux. É a versão para Linux com PipeWire do [FAH do Windows](https://github.com/finjackin1/FAH).

O FAH cria os próprios cabos virtuais no PipeWire, recebe o som dos programas, aplica os ajustes e entrega na sua saída real. O mesmo vale para o microfone. Não precisa instalar cabo nenhum.

## O que ele faz

- **Equalizador** gráfico e paramétrico, com tom, limitador e predefinições presas a cada aparelho.
- **AutoEQ** com 8.850 correções para 6.033 modelos de fone, a partir do projeto [AutoEq](https://github.com/jaakkopasanen/AutoEq).
- **Som 3D e 7.1 para fone**, com medições de cabeça MIT KEMAR e SADIE II.
- **Microfone:** cancelamento de ruído com IA (DPDFNet), detecção de voz (Silero VAD), corte de tosse e espirro, volume da voz acertado sozinho (AGC2 do WebRTC) e equalizador.
- **Mixer:** volume por programa, cópia do som para outra saída e envio do som de um programa para o microfone.

## Requisitos

- Linux de 64 bits (x86-64) com PipeWire, `pipewire-pulse` e WirePlumber.
- Ícone da bandeja: qualquer ambiente com StatusNotifierItem (KDE Plasma, COSMIC; no GNOME, com a extensão AppIndicator).
- Atalhos globais: KDE Plasma, COSMIC e GNOME. Nos outros, crie o atalho nas configurações do sistema com o comando `fah --atalho mic` (ou `ligar`, `preset`, `abrir`). Segurar uma tecla para o microfone ficar mudo só funciona no KDE.
- Python 3 com PyGObject, GTK 4 e WebKitGTK 6.0.

No Arch e derivados:

```
sudo pacman -S --needed python-gobject gtk4 webkitgtk-6.0 libpulse pipewire-pulse wireplumber
```

No Debian, Ubuntu, Pop!_OS e derivados:

```
sudo apt install python3-gi gir1.2-gtk-4.0 gir1.2-webkit-6.0 libpulse0 pipewire-pulse wireplumber
```

No Fedora:

```
sudo dnf install python3-gobject gtk4 webkitgtk6.0 pulseaudio-libs pipewire-pulseaudio wireplumber
```

O FAH foi testado no CachyOS (KDE Plasma) e no Pop!_OS (COSMIC). Em outras distribuições e ambientes ainda não foi testado.

## Como usar

1. Baixe `FAH-linux-x64.tar.gz` em [Releases](https://github.com/finjackin1/FAH-linux/releases).
2. Extraia a pasta onde ela vai ficar.
3. Dentro dela, rode `./instalar.sh` para pôr o FAH no menu e criar o comando `fah`. Ou abra direto o arquivo `FAH`.

Os ajustes ficam em `usuario`, ao lado do programa. Em uma pasta sem permissão de escrita, ficam em `~/.local/share/FAH`.

Ao fechar, o FAH devolve a saída e o microfone padrão e remove os cabos. Para desinstalar, feche o FAH e apague a pasta, `~/.local/bin/fah` e `~/.local/share/applications/io.github.finjackin1.FAH.desktop`. Se você ligou o início automático, apague também `~/.config/autostart/io.github.finjackin1.FAH.desktop`.

## Como compilar

Precisa do [SDK do .NET 10](https://dotnet.microsoft.com/download) e do `rsync`.

```
git clone https://github.com/finjackin1/FAH-linux.git
cd FAH-linux
bash ferramentas/empacotar.sh
./instalar.sh
```

O programa sai em `dist/FAH`.

## Licença

GPLv3, veja [LICENSE](LICENSE). Componentes de terceiros em [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
