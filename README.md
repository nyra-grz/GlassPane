# GlassPane

Windows-Overlay-Browser (`GlassPane.exe`), der immer über allen anderen Fenstern bleibt, nicht in der Taskleiste erscheint, Logins (z. B. Google) und die letzte geöffnete URL dauerhaft speichert, frei transparent einstellbar ist, Drag & Drop unterstützt, beim Start automatisch nach Updates sucht und sich ausschließlich über das Symbol im Infobereich (Pfeil `^` in der Taskleiste) beenden lässt.

## Ausführen (Windows 10 / 11, 64-Bit)

1. Lade die aktuelle `GlassPane.exe` unter [Releases](https://github.com/nyra-grz/GlassPane/releases/latest) herunter (keine Installation und keine .NET-Runtime erforderlich).
2. Starte `GlassPane.exe` per Doppelklick.
3. Beim ersten Start öffnet sich der Setup-Dialog: Lege dort deine persönliche Tastenkombination fest (z. B. `Strg + Umschalt + H`, `Alt + Q` oder `F9`).

> Hinweis: Auf Windows 11 ist die Microsoft Edge WebView2 Runtime standardmäßig vorinstalliert. Sollte sie auf einer älteren Windows-10-Installation fehlen, zeigt GlassPane direkt einen Button zum offiziellen Microsoft-Download.

## Funktionen

- **Immer im Vordergrund (Always on Top):** Bleibt über allen Fenstern sichtbar.
- **Unsichtbar in der Taskleiste & Alt+Tab:** Kein Taskleisten-Eintrag (`WS_EX_TOOLWINDOW` + `ShowInTaskbar = false`).
- **Beenden nur über den Infobereich (System Tray):** Kein Schließen-Button am Fenster, `Alt + F4` blockiert. Ein **Linksklick** (oder Rechtsklick) auf das GlassPane-Symbol im Infobereich (beim Pfeil `^` rechts in der Taskleiste) öffnet das Menü zum Beenden, Ein-/Ausblenden oder Update-Prüfen.
- **Letzte URL bleibt gespeichert:** Jede geöffnete URL (inkl. Single-Page-Apps wie YouTube, ChatGPT, Gmail) wird sofort gespeichert und beim nächsten Start automatisch wieder geöffnet.
- **Dauerhafte Logins (inkl. Google):** Persistentes Chromium/Edge-WebView2-Profil unter `%LOCALAPPDATA%\GlassPane\WebView2Profile`. OAuth-Popups („Mit Google anmelden“) öffnen sich in einem eigenen Overlay-Fenster ohne Taskleisten-Eintrag.
- **Transparenz (15 % – 100 %):** Direkter Schieberegler in der oberen Leiste (auch per Mausrad oder `Strg + Alt + ↑ / ↓`).
- **Drag & Drop:**
  - Fenster an der oberen Leiste frei verschieben und an allen Rändern/Ecken in der Größe ziehen.
  - Dateien, Bilder, PDFs und Links direkt in Websites oder auf die obere Leiste ziehen.
- **Automatischer Updater:** Prüft bei jedem Start im Hintergrund auf neue GitHub-Releases, zeigt Release-Notes an und fragt, ob das Update direkt heruntergeladen, installiert und neu gestartet werden soll.

## Selbst neu bauen

```bash
cd src
dotnet publish -c Release -r win-x64 --self-contained true -o ../dist
```
