# Tool usage

## Select Geometric Equals

Activate one source part, then run the command. More than one selected source is rejected. The command compares scene nodes with the native `Identical2` API and selects matches including the source. The result dialog reports counts and startup, geometry-search and selection times. Closing the result retains the selection.

This is a geometry scan, not an attribute search: position numbers and names are not used as preliminary filters. Large drawings can take minutes because each candidate is compared. No new acceleration algorithm is claimed. Rotation, mirroring and special part types follow the native API; their behavior has not been exhaustively established here.

## Stud Holes

Run the command, start selection in its panel, then select the relevant geometry in HiCAD. Use Ctrl for multiple selection. Finish using the panel's Run action or its supported middle-click workflow; Escape cancels selection before execution.

The engine seeks supported analytical stud-cylinder contacts and creates **diameter 1 mm** bores to the **next exit surface**, rather than a blind or through-all depth. Ambiguous or unsupported cases can be skipped. Review the completion report and resulting bores. The engine uses HiCAD callbacks and native undo handling; save a drawing copy before the first run.

The modern panel wraps the existing geometry engine. The repository engine changes only its namespace packaging and diagnostic output folder. Its `last-run.txt` is stored under `%LOCALAPPDATA%\HiCADTools\StudHoles`.

## Open Seperate Drawing

Choose **Change Folder** once to select the directory containing single-part SZA models. **Open Selected** matches the selected/active part's position text (`$PTXT`) and position-number identity against filenames. For example, position text `AB10` and position `12345` can match `AB 10 12345.SZA`.

A negative raw number used as HiCAD's modified-part review marker is normalized for searching only. Zero is missing; unsupported values are rejected. Ambiguous matches require a choice. The selected attributes are checked again before opening.

An already-open matching path is reused; otherwise an unused drawing slot is used. Closing the panel does not close drawings. The command does not create separate drawings, rename files, renumber parts, validate positioning or save the assembly.

The chosen folder is saved in `%APPDATA%\HiCADTools\OpenSeparateDrawing\settings.xml`. A disconnected folder remains saved until changed.

## Bulk Attribute Editor

1. Choose **Search By**: Sachnummer or Position Text.
2. Enter the complete value to find. Matching is exact and case-sensitive.
3. Choose **Change Field**: Position Text or Material. For material, select a real catalogue entry; free text alone is insufficient.
4. Optionally enable **Selected parts only**, which includes selected roots and their descendants.
5. Click **Find & Select**, review the preview and uncheck unwanted editable rows.
6. Click **Apply Changes** and inspect the outcome.

Preview highlighting retains the original search scope. Locked, unsupported and already-equal targets are excluded. Assemblies and internal sheet components are not direct material targets; owned sheet components may follow their main part.

Before writing, the tool checks for stale data. It verifies protected values across the drawing and attempts native Undo if unexpected changes occur, then checks restoration. A failed or unverified rollback is reported. Material assignment may legitimately change a checked part's positive number to the same negative review-marker value; actual renumbering remains an error. The tool never assigns item numbers or runs automatic itemisation.

Reports are stored under `%LOCALAPPDATA%\HiCADTools\BulkAttributeEditor\Reports`. They may contain model names, attributes and identifiers. Do not commit or share production reports without reviewing them.
