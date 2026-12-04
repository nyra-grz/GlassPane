# GlassPane

Windows-Overlay-Browser (`GlassPane.exe`), der immer über allen anderen Fenstern bleibt, dauerhaft in der Windows-Taskleiste sichtbar & schließbar ist, Logins (z. B. Google) und die letzte geöffnete URL speichert, frei transparent einstellbar ist, Drag & Drop unterstützt, beim Start automatisch nach Updates sucht und alte Versionen selbstständig löscht.

## Ausführen (Windows 10 / 11, 64-Bit)

1. Lade die aktuelle `GlassPane.exe` unter [Releases](https://github.com/nyra-grz/GlassPane/releases/latest) herunter (keine Installation und keine .NET-Runtime erforderlich).
2. Starte `GlassPane.exe` per Doppelklick.
3. Beim ersten Start öffnet sich der Setup-Dialog: Lege dort deine persönliche Tastenkombination fest (z. B. `Strg + Umschalt + H`, `Alt + Q` oder `F9`).

> Hinweis: Auf Windows 11 ist die Microsoft Edge WebView2 Runtime standardmäßig vorinstalliert. Sollte sie auf einer älteren Windows-10-Installation fehlen, zeigt GlassPane direkt einen Button zum offiziellen Microsoft-Download.

## Funktionen

- **Immer im Vordergrund (Always on Top):** Bleibt über allen Fenstern sichtbar.
- **Immer als App in der Taskleiste:** Auch wenn das Fenster per eigener Tastenkombination ausgeblendet (minimiert) wird, bleibt GlassPane in der normalen Taskleiste sichtbar und lässt sich dort jederzeit schließen oder wieder öffnen. Am Overlay-Fenster selbst gibt es keinen X-Button und `Alt + F4` ist blockiert.
- **Letzte URL bleibt gespeichert:** Jede geöffnete URL (inkl. Single-Page-Apps wie YouTube, ChatGPT, Gmail) wird sofort gespeichert und beim nächsten Start automatisch wieder geöffnet.
- **Dauerhafte Logins (inkl. Google):** Persistentes Chromium/Edge-WebView2-Profil unter `%LOCALAPPDATA%\GlassPane\WebView2Profile`. OAuth-Popups („Mit Google anmelden“) öffnen sich in einem eigenen Overlay-Fenster mit geteilter Session.
- **Transparenz (15 % – 100 %):** Direkter Schieberegler in der oberen Leiste (auch per Mausrad oder `Strg + Alt + ↑ / ↓`).
- **Drag & Drop:**
  - Fenster an der oberen Leiste frei verschieben und an allen Rändern/Ecken in der Größe ziehen.
  - Dateien, Bilder, PDFs und Links direkt in Websites oder auf die obere Leiste ziehen.
- **Automatischer Updater & Selbst-Aufräumen:** Prüft bei jedem Start im Hintergrund auf neue GitHub-Releases, fragt vor der Installation, ersetzt die alte `GlassPane.exe` automatisch und löscht ältere `GlassPane*.exe`-Dateien sowie alte Update-Reste selbstständig.

## Selbst neu bauen

```bash
cd src
dotnet publish -c Release -r win-x64 --self-contained true -o ../dist
```
