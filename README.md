<p align="center"><img src="Resources/Brand/NashiIcon.png" width="112" alt="Nashi"></p>
<h1 align="center">Nashi for Linux</h1>
<p align="center">Point at a file, press a key, pick what to do with it.<br>An unofficial Linux version of <a href="https://github.com/orkunisitmak/nashi-app">Nashi</a>, made to feel at home on Hyprland.</p>
<p align="center"><a href="README.tr.md">Türkçe</a> · <a href="linux/README.md">Full guide</a> · <a href="#install">Install</a> · <a href="LICENSE">MIT</a></p>

![The Nashi wheel open over a photo in Dolphin on Hyprland](docs/assets/linux/wheel-dolphin.png)

Nashi converts and edits files on your own computer: images, PDFs, audio, video, documents and archives. You reach everything from one wheel that opens at the pointer. Originals are never overwritten.

> **Status: beta.** This fork is developed and used on Hyprland with Dolphin (CachyOS). Other desktops have had less testing. It is not made or supported by the Nashi project, so please report Linux problems [here](../../issues), not there.

## What it does

- **Hover and go.** On Hyprland, point at a file in Dolphin and press `Super+Space`. You don't have to select it first.
- **Drag and drop.** Press the same key while you drag files, or drag them to the screen edge, then drop them on a petal.
- **27 tools.** Convert, compress, crop, edit, annotate, redact, trim video, build PDFs and collages, read QR codes and more, for 46 input formats.
- **Linux extras.** Copy text out of images (OCR), batch rename, send to a phone with KDE Connect, share with LocalSend, set a wallpaper.
- **Watched folders.** New files in a folder are converted automatically, for example HEIC to JPG.
- **A terminal command.** `nashi convert --to jpg *.heic`

| Home | Crop |
| :---: | :---: |
| ![Home with two photos and the actions that fit them](docs/assets/linux/home.png) | ![Crop editor](docs/assets/linux/crop.png) |

## It takes your desktop's colors

The **Desktop** theme uses the colors of your Hyprland window border. If a script sets the border from your wallpaper, Nashi changes with it while it is running. Lightness is adjusted so text stays readable with any color. On other desktops it uses the accent color.

![The Desktop theme with blue, red, green and violet borders](docs/assets/linux/desktop-theme.png)

Four more looks are built in: Classic, Glass, Frosted glass and Brutalist, each in light and dark.

## Make your own theme

A theme is a small JSON file. Three colors are enough:

```json
{
  "name": "Night",
  "dark": { "background": "#1a1b26", "text": "#c0caf5", "accent": "#7aa2f7" }
}
```

**Settings → Appearance → Make your own** creates one and opens it in your text editor. Nashi changes each time you save. Themes contain no code, so one from someone else is safe to add. Catppuccin, Dracula, Gruvbox, Nord, Rosé Pine and Tokyo Night are included, and you can [send yours](linux/themes/README.md#share-it) to be added for everyone.

![Six themes made from files](docs/assets/linux/file-themes.png)

| Themes in Settings | Brutalist |
| :---: | :---: |
| ![Theme cards in Settings](docs/assets/linux/settings.png) | ![The Brutalist theme](docs/assets/linux/brutalist.png) |

## Install

Download the [latest beta](https://github.com/Erdemina/nashi-linux/releases) for x64 PCs. You don't need .NET.

```sh
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.tar.gz
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.tar.gz.sha256
sha256sum -c Nashi-Linux-x64.tar.gz.sha256 && tar -xzf Nashi-Linux-x64.tar.gz && Nashi/install.sh
```

This installs for your user only, without a password. `uninstall.sh` in the same folder removes the app and keeps your settings. On first start, **Finish setup** shows which optional helpers are missing (FFmpeg, LibreOffice, Tesseract) and how to add them.

### AppImage

One file, nothing to install. Keep it in a folder where it can stay, for example `~/Applications`:

```sh
curl -LO https://github.com/Erdemina/nashi-linux/releases/download/v0.2.0-beta/Nashi-Linux-x64.AppImage
chmod +x Nashi-Linux-x64.AppImage
./Nashi-Linux-x64.AppImage
```

It is the same app, but it does not add a menu entry, Dolphin's **Open in Nashi** or the `nashi` command. In key bindings, use the full path of the file instead of `nashi`. Each start takes about a tenth of a second longer, so for the wheel on a key the normal install feels quicker.

### Build it yourself

To build it yourself instead, you need the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```sh
git clone https://github.com/Erdemina/nashi-linux.git
cd nashi-linux
scripts/build-linux.sh
build/linux/Nashi/install.sh
```

### Hyprland

Add this to your Lua config (Hyprland 0.55 or newer):

```lua
hl.bind("SUPER + SPACE", hl.dsp.exec_cmd("nashi press gesture"), { description = "Nashi wheel" })
hl.on("hyprland.start", function() hl.exec_cmd("nashi --background") end)
```

Nashi sets its own window rules, so dialogs float and your layout stays where it is. A Dolphin window that was open before Nashi started has to be opened again for hovering to work.

### Other desktops

| Desktop | How it runs |
| --- | --- |
| Hyprland | Native Wayland windows, wheel, hovering and border colors |
| KDE Plasma | XWayland windows, system-wide shortcuts, wheel while dragging |
| Sway and other wlroots compositors | XWayland windows, wheel through your own key binding |
| GNOME, Xfce, Cinnamon, X11 | The app window with its own wheel; no wheel over other apps on GNOME Wayland |

The [full guide](linux/README.md) covers shortcuts, the hot edge, watched folders, the terminal commands and Sway.

## Credits

- **[Nashi](https://github.com/orkunisitmak/nashi-app)** by Orkun Işıtmak and contributors: the app, its engine, design and artwork. Use the original for macOS and Windows.
- **[Oktay Yavuz](https://github.com/oktayyavuz)** wrote the Linux app this fork is built on ([PR #782](https://github.com/orkunisitmak/nashi-app/pull/782)). The full commit history is kept.
- **[Erdemina](https://github.com/Erdemina)**: Hyprland support, hovering, the Desktop theme and upkeep of this fork.
- Nashi's wheel is inspired by [Tangerine](https://tangerineformac.com/).

[MIT license](LICENSE). Bundled components keep [their own licenses](Resources/THIRD-PARTY-NOTICES.txt).
