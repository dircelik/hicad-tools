# HiCAD Tools

Four automation tools for HiCAD 2026, grouped in a **Selection Tools** ribbon.

| Tool | Purpose | Changes the model? |
| --- | --- | --- |
| Select Geometric Equals | Select parts that match the active source using HiCAD's native geometry comparison | Selection only |
| Stud Holes | Create diameter 1 mm bores at supported stud contacts, to the next exit surface | Yes |
| Open Seperate Drawing | Find and open an existing single-part SZA using position text and number | Opens a drawing |
| Bulk Attribute Editor | Preview and batch-edit position text or catalogue material | Yes |

The existing **Open Seperate Drawing** button spelling is retained for compatibility. HELiOS is not required. These tools run inside a licensed HiCAD installation; they are not standalone CAD programs.

## Getting started

1. Choose your Windows installation guide: [English](docs/INSTALL.md) · [Deutsch](docs/INSTALL.de.md).
2. Build against your installed HiCAD API with `build.ps1`.
3. Close HiCAD and run `install.ps1` to install the four commands and ribbon. Existing files are backed up first.
4. Restart HiCAD and use **Selection Tools**.

See [tool usage and limitations](docs/TOOLS.md), [repository privacy](docs/PRIVACY.md), and [validation](docs/VALIDATION.md).

## Layout

```text
src/          C# sources for all four tools
launchers/    IronPython Main.py entry points
assets/icons/ Custom ribbon icons
ribbon/       Selection Tools ribbon definition
build.ps1     Compile with the locally installed SDK
install.ps1   Back up and install to a chosen HiCAD installation
docs/         Setup, usage, privacy and validation notes
```

`dist/` is generated locally and excluded from Git. ISD/HiCAD assemblies, CAD drawings, runtime reports, user settings and installation backups are not distributed. The dated assembly filenames are retained because the launchers use them; they are not release dates for this repository.

## Compatibility

The source snapshot compiles against HiCAD 2026 API 31.2.2 on Windows with the .NET Framework C# compiler. Other releases are unverified. Geometry and attribute behavior depend on the installed HiCAD runtime and model state. Use a disposable drawing copy for the first functional check.

## Licensing

No open-source license has been selected for this repository. HiCAD and the ISD API remain subject to their owners' licenses. No vendor assemblies are included.
