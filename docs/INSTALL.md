# Installation on Windows

English · [Deutsch](INSTALL.de.md)

## Requirements

- HiCAD 2026, started at least once for the installing Windows user.
- The installed HiCAD API under `exe\API`, and the Windows .NET Framework C# compiler.
- PowerShell and write access to the chosen HiCAD installation. For a protected Program Files installation, use an administrator PowerShell window for installation.

## Build and install

1. Download or clone this repository into a local folder. If downloaded as a ZIP, use **Properties → Unblock** on the trusted ZIP before extracting it.
2. Open PowerShell in the repository folder. Substitute your own HiCAD installation root:

   ```powershell
   .\build.ps1 -HiCadRoot 'C:\HiCAD'
   .\install.ps1 -HiCadRoot 'C:\HiCAD' -Preview
   ```

   A Program Files installation can be passed as a quoted path in exactly the same way. The build reads your installed API assemblies; it does not redistribute them.
3. Close HiCAD, then install:

   ```powershell
   .\install.ps1 -HiCadRoot 'C:\HiCAD'
   ```

4. Restart HiCAD. Open **Selection Tools**. If the category is hidden, check the ribbon category list in **Einstellungen → Ribbonkategorien…**. This installer targets the standard HiCAD 2026 user profile; pass `-ProfileRoot` explicitly if yours differs.
5. For Open Seperate Drawing, choose the single-part folder on this computer. Other users' saved folder paths are not installed.

The installer adds only missing command-ID entries, choosing unused numbers, and creates a free user-ribbon slot. An existing ribbon named Selection Tools is updated. Review any personal edits to that ribbon before updating. Other ribbons and unrelated command entries are retained.

The installer backs up and verifies existing destination files before writing, under `Backups/<timestamp>/`. A local restore manifest records destinations. If installation fails while copying, it attempts to restore prior files. Keep these backups private; their manifests contain local paths. No drawings or attribute-dialog configurations are changed.

## Troubleshooting

- **Nothing happens:** restart HiCAD; check that `Main.py` and its DLLs exist in the corresponding `Script` subfolder. Check the selected profile and ribbon category visibility.
- **Assembly/network-location warning:** keep the package on a local drive and unblock the trusted downloaded archive before extraction. The installer unblocks only its copied payload. Do not enable global remote-assembly loading as a workaround.
- **Access denied:** close HiCAD and use an administrator PowerShell window if the install folder requires it.
- **Script execution blocked:** follow your machine's approved PowerShell policy; do not change organizational security settings. You can inspect and run the scripts using your administrator's approved process.
- **Slow geometry search:** Select Geometric Equals performs a native geometry comparison for scene candidates. Compilation does not remove this cost.

## Restore or uninstall

Close HiCAD. Use the appropriate timestamped backup and `restore-manifest.json` to restore each previously existing file to its recorded destination. For entries marked `Existed: false`, remove only that exact installed file. Do not delete whole shared folders. If other software or commands were installed later, merge command-ID changes rather than replacing a newer ID file wholesale.

Saved Open Seperate Drawing preferences and runtime reports are separate and are not removed by restoring command files.
