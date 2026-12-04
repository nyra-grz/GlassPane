# GlassPane

Windows-Overlay-Browser (`GlassPane.exe`), der immer über allen anderen Fenstern bleibt, nicht in der Taskleiste erscheint, Logins (z. B. Google) dauerhaft speichert, frei transparent einstellbar ist, Drag & Drop unterstützt und sich ausschließlich über deine selbst festgelegte Tastenkombination aus- und wieder einblenden lässt.

## Ausführen (Windows 10 / 11, 64-Bit)

1. Kopiere `dist/GlassPane.exe` auf einen Windows-PC (keine Installation und keine .NET-Runtime erforderlich).
2. Starte `GlassPane.exe` per Doppelklick.
3. Beim ersten Start öffnet sich direkt der Setup-Dialog: Lege dort deine persönliche Tastenkombination fest (z. B. `Strg + Umschalt + H`, `Alt + Q` oder `F9`).

> Hinweis: Auf Windows 11 ist die Microsoft Edge WebView2 Runtime standardmäßig vorinstalliert. Sollte sie auf einer älteren Windows-10-Installation fehlen, zeigt GlassPane direkt einen Button zum offiziellen Microsoft-Download.

## Funktionen

- **Immer im Vordergrund (Always on Top):** Bleibt über allen Fenstern sichtbar.
- **Unsichtbar in der Taskleiste & Alt+Tab:** Nutzt `WS_EX_TOOLWINDOW` + `ShowInTaskbar = false`.
- **Dauerhafte Logins (inkl. Google):** Verwendet ein persistentes Chromium/Edge-WebView2-Profil unter `%LOCALAPPDATA%\GlassPane\WebView2Profile`. OAuth-Popups („Mit Google anmelden“) öffnen sich in einem eigenen Overlay-Fenster ohne Taskleisten-Eintrag.
- **Transparenz (15 % – 100 %):** Direkter Schieberegler in der oberen Leiste (auch per Mausrad oder `Strg + Alt + ↑ / ↓`).
- **Drag & Drop:**
  - Fenster überall über die obere Leiste verschieben und an allen Rändern/Ecken in der Größe ziehen.
  - Dateien, Bilder, PDFs und Links direkt in Websites (z. B. Google Drive, ChatGPT, Gmail) oder auf die obere Leiste ziehen.
- **Eigene Tastenkombination (kein X-Button, kein Alt+F4):**
  - Fenster hat keinen Schließen- oder Minimieren-Button und blockiert `Alt + F4`.
  - Ein- und Ausblenden funktioniert systemweit nur über deine konfigurierte Tastenkombination.
  - Optional lässt sich eine zweite Tastenkombination zum kompletten Beenden festlegen (oder über das Zahnrad-Menü beenden).
  - Falls das Fenster ausgeblendet ist und `GlassPane.exe` erneut gestartet wird, holt sich die laufende Instanz automatisch wieder nach vorne.

## Selbst neu bauen

```bash
cd src
dotnet publish -c Release -r win-x64 --self-contained true -o ../dist
```
