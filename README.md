<div align="center">

<img src="assets/icon.png" width="128" alt="Pixora icon">

# Pixora

**If you can see it on screen, you can copy it.**

<img src="https://img.shields.io/badge/version-0.1.0-FFE14D?style=for-the-badge&labelColor=0F1B33" alt="Version 0.1.0">
<img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20(x64)-3D7BFF?style=for-the-badge&labelColor=0F1B33" alt="Windows 10 and 11">
<img src="https://img.shields.io/badge/OCR-100%25%20offline-F5F7FB?style=for-the-badge&labelColor=0F1B33" alt="Fully offline">

<br><br>

<img src="docs/hero.svg" width="100%" alt="Animation: the screen is scanned, text gets boxed, selected and copied">

### [Download the latest release](https://github.com/iMaBoLi/Pixora/releases/latest)

</div>

## How it works

<img src="docs/flow.svg" width="100%" alt="Press the shortcut, the screen freezes, text is found, drag and copy">

Text in a picture, a paused video, an error dialog, an app that won't let you select, or a site that blocks copying: scan the screen and drag over it.

## Features

| Feature | What it does |
| --- | --- |
| **Two engines** | Windows' built-in OCR for English (instant) and Tesseract for Persian and other languages |
| **Image enhancement** | Enlarges small text and reads light and dark areas separately |
| **Close-up reading** | Press R and box small or faint text |
| **Quick copy** | Box some text and it's copied with no further clicks |
| **Easy selection** | Drag over text, box select, double-click a line, search |
| **Editor** | Fix the text, join lines, save to a file |
| **Always at hand** | Floating button, tray icon, configurable shortcuts, starts with Windows |
| **Multiple monitors** | Scans the monitor under the mouse; press Tab for the next one |
| **History** | Your last 200 copies, stored only on your computer; can be turned off |
| **Appearance** | Dark, light, or follow Windows |

## Install

1. Download from the [latest release](https://github.com/iMaBoLi/Pixora/releases/latest): `setup.exe` to install, or `portable.zip` to run without installing.
2. Run Pixora. From then on it starts with Windows (you can turn this off in Settings).
3. On the **Languages** page, download the **Persian** and **English** models (about 19 MB). No internet is needed after that.

The files are not code-signed. If SmartScreen warns you, choose **More info**, then **Run anyway**.

## Build from source

Requires the .NET SDK 10.

```powershell
dotnet build src/Pixora/Pixora.csproj -c Release
```

Pushing a tag such as `v0.1.0` builds the installer and portable zip and publishes a release.

## Shortcuts

| Key | Action |
| --- | --- |
| `Ctrl + Shift + X` | Scan screen text |
| `Ctrl + Alt + X` | Quick copy a region |
| `Ctrl + C` or `Enter` | Copy the selection (or everything if nothing is selected) |
| `Ctrl + Shift + C` | Copy all |
| `Ctrl + A` | Select all |
| `Ctrl + F` | Search the text on screen |
| `E` | Edit the text |
| `R` | Read a region closely |
| `T` | Move the toolbar to the top or bottom |
| `Tab` | Next monitor |
| `Esc` | Close |

## Lightweight

Pixora uses .NET Framework 4.8, which ships with Windows 10 and 11. A language model stays in memory only while scanning and is released about a minute later.

## Accuracy

No OCR is 100% accurate. Very small text, handwriting, decorative fonts and text on busy backgrounds can be misread. Close-up reading (R) improves most of these.

## Privacy

Screen images are never saved or sent. The app only goes online to download language models from the official Tesseract repository.

## Project layout

```
src/Pixora/
  Core/    settings, history, shortcuts, screen capture, startup
  Ocr/     engines, image processing, reading order, models
  UI/      overlay, floating button, main window, themes
installer/ Inno Setup script
```

## Third-party components

[Tesseract](https://github.com/tesseract-ocr/tesseract) and [its models](https://github.com/tesseract-ocr/tessdata_best) (Apache 2.0), the [.NET wrapper](https://github.com/charlesw/tesseract) (Apache 2.0), and the [Vazirmatn](https://github.com/rastikerdar/vazirmatn) font (OFL).

<div align="center">

Made by [iMaBoLi](https://github.com/iMaBoLi)

</div>
