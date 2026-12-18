# Installation unter Windows

[English](INSTALL.md) · Deutsch

## Voraussetzungen

Sie benötigen HiCAD 2026 mit der installierten API im Unterordner `exe\API`, den C#-Compiler des .NET Frameworks und PowerShell. Starten Sie HiCAD einmal mit dem Windows-Konto, für das die Registerkarte eingerichtet werden soll.

## Installation

1. Laden Sie das Repository herunter und entpacken Sie es in einen lokalen Ordner. Bei einem vertrauenswürdigen ZIP-Archiv aus dem Internet öffnen Sie vor dem Entpacken die **Eigenschaften** der ZIP-Datei. Aktivieren Sie **Zulassen**, falls Windows diese Option anzeigt.
2. Öffnen Sie PowerShell im entpackten Ordner. Tragen Sie bei `$HiCadRoot` den Pfad Ihrer HiCAD-Installation ein. Kompilieren Sie die vier Werkzeuge und prüfen Sie die Installationsvorschau.

   ```powershell
   $HiCadRoot = 'C:\HiCAD'
   .\build.ps1 -HiCadRoot $HiCadRoot
   .\install.ps1 -HiCadRoot $HiCadRoot -Preview
   ```

3. Schließen Sie HiCAD und führen Sie im selben PowerShell-Fenster die Installation aus. Für eine Installation unter `C:\Program Files` können Administratorrechte erforderlich sein. Wenn Ihr Benutzerprofil vom Standard abweicht, geben Sie dessen Ordner bei Vorschau und Installation mit `-ProfileRoot` an.

   ```powershell
   .\install.ps1 -HiCadRoot $HiCadRoot
   ```

4. Starten Sie HiCAD und öffnen Sie die Registerkarte **Selection Tools**. Falls sie ausgeblendet ist, aktivieren Sie sie über das Zahnrad unter **Ribbonkategorien…**.
5. Öffnen Sie **Open Seperate Drawing** und wählen Sie mit **Change Folder** den Ordner mit Ihren Einzelteilzeichnungen.

Das Installationsskript ergänzt fehlende Befehls-IDs und richtet die Registerkarte ein. Eine vorhandene Registerkarte mit dem Namen **Selection Tools** wird aktualisiert. Prüfen Sie vor dem Aktualisieren, ob Sie dort eigene Schaltflächen ergänzt haben.

## Fehlerbehebung

- **Eine Schaltfläche reagiert nicht.** Prüfen Sie, ob im zugehörigen Unterordner von `Script` die Datei `Main.py` und die DLL-Dateien liegen. Prüfen Sie das Benutzerprofil und starten Sie HiCAD neu.
- **Windows meldet einen Netzwerkspeicherort für eine DLL.** Entpacken Sie das vertrauenswürdige Archiv nach der Freigabe in den Dateieigenschaften erneut auf ein lokales Laufwerk.
- **Zugriff verweigert.** Schließen Sie HiCAD. Verwenden Sie für einen geschützten Installationsordner PowerShell mit Administratorrechten. Beachten Sie bei gesperrter Skriptausführung die PowerShell-Richtlinien Ihrer IT.
- **Die Geometriesuche dauert lange.** Select Geometric Equals vergleicht die Geometrie der Teile einzeln. Bei großen Konstruktionen kann der Vergleich mehrere Minuten dauern.

## Sicherung und Wiederherstellung

Vor dem Überschreiben sichert und prüft das Skript die vorhandenen Zieldateien unter `Backups/<Zeitstempel>/`. Die Datei `restore-manifest.json` enthält die lokalen Zielpfade. Bewahren Sie die Sicherung auf Ihrem Rechner auf.

Schließen Sie HiCAD zur Wiederherstellung. Kopieren Sie die gesicherten Dateien an die im Manifest angegebenen Ziele zurück. Bei Einträgen mit `Existed: false` entfernen Sie nur die jeweils genannte Datei. Wenn Sie inzwischen weitere Befehle installiert haben, führen Sie die Änderungen in der Befehls-ID-Datei einzeln zusammen. Die Ordnerauswahl für Einzelteilzeichnungen und die erzeugten Berichte werden separat gespeichert.
