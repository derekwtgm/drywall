# Development progress • 0.2.1

11 December 2026 | Development build | Unsigned | Windows x64

This file describes what the app actually does today, how each part has been checked, and
what has not been checked. It replaces the 0.1.0 checkpoint text. The 0.1.0 evidence files
are still under Results for reference.

## What the app does today

Everything is manual. You import a PDF, calibrate each page from a known dimension, and trace
walls and ceilings by clicking corners. Nothing is detected automatically.

| Area | Current behaviour |
|---|---|
| Projects | Create, edit details, search and reopen. One local SQLite database per Windows user, under %LOCALAPPDATA%\DrywallEstimatorPro. |
| Drawings | One unlocked PDF per project, up to 512 MiB. The original bytes are stored and checked by SHA-256 on every open. Page navigation, wheel zoom, pan, fit. |
| Scale | Two-click calibration per page, decimal feet. One scale per page. |
| Takeoff | Open or closed wall runs with height and one or two faces; flat ceiling polygons; openings as width × height × count deducted from a run's total (not placed on a segment). |
| Editing | Wall height, faces and openings can be edited. Any corner of a saved wall or ceiling can be moved (0.2.0). Measurements can be removed. |
| Undo / redo (0.2.1) | Every saved change to the open project can be undone and redone: adding, editing, moving a point, removing, adding openings, calibrating, pricing and project details. Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z), or the Undo / Redo buttons. Up to 200 steps. |
| Quantities | Wall length, gross, deductions, net, ceiling and installed area. Preliminary sheet count = installed area × (1 + waste) ÷ sheet area, rounded up. |
| Pricing | Level 4 finishing selling rate per installed sq ft, or cost-based target margin or markup with optional board supply, overhead and tax. Unknown costs stay blank and block a price that needs them. |
| Schedule (0.2.1) | Weeks = installed area ÷ (crew size × production per person per week), shown as a fast–slow range. Production is blank for new projects, so no schedule is shown until you enter your own figures. |
| Customer PDF | One-page preliminary estimate. Shows measured scope, subtotal, tax and total. Internal costs are not printed. |
| Files (0.2.1) | Export PDF and Backup can replace an existing file after Windows asks you to confirm. |
| Safety | Transactional saves, backup and restore with a safety copy, versioned database upgrades (0.2.1). |

### Worked example (unchanged)

| Exact reference | Expected | Computed in 0.2.1 |
|---|---:|---:|
| Wall runs | 44 ft | 44 ft |
| Gross walls | 352 sq ft | 352 sq ft |
| Door deduction | 21 sq ft | 21 sq ft |
| Net walls | 331 sq ft | 331 sq ft |
| Flat ceiling | 120 sq ft | 120 sq ft |
| Installed | 451 sq ft | 451 sq ft |
| Sheets, 4 × 8 ft + 10% | 16 | 16 |
| Level 4 finishing before tax | $383.35 | $383.35 |

## Changes in 0.2.1

1. **Overwriting files.** Export PDF and Backup used to refuse a file name that already existed,
   even after Windows had asked you to confirm. Now the new file is written to a hidden temporary
   file in the same folder and only takes the old file's place once it is complete. If anything
   fails part way (disk full, file open in a PDF viewer, read-only file), the old file is left
   exactly as it was and you get a plain message. The app refuses to write over its own project
   database.
2. **Crew size now counts.** Before, production was "sq ft per crew-week", so the crew size was
   shown but changed nothing. Production is now entered per person per week and the schedule
   divides by crew size × production. Existing projects were converted automatically (see
   "Saved data" below) so their schedule shows the same weeks as before.
3. **Undo and redo** for saved changes (see table above). History is kept while a project is
   open and cleared when you open another project, go back to the start screen, or import a
   drawing. It is not kept after closing the app. Importing a PDF cannot be undone.
4. **Move-a-point logic moved into Engine.** The rules (closed rooms keep their first and last
   corner together, openings stay attached, invalid shapes are refused) are now in Engine and
   covered by checks instead of living in window code.
5. **Versioned database upgrades** (see below).

## Saved data and upgrades

- The database carries a schema version (SQLite user_version) and every project row carries a
  record format number (projects.format). Both are 2 in 0.2.1. 0.1.0 and 0.2.0 used version 1.
- When 0.2.1 opens a version 1 database it first copies it beside itself as
  `projects.db.before-v2-<date-time>.depbackup`, then applies every upgrade step in one
  transaction, then re-opens and recalculates every project before keeping the change. If any
  step or check fails, the whole upgrade is rolled back and the database stays as it was.
- The 0.2.1 upgrade adds the format column and converts production from per crew-week to per
  person: the old figure divided by the saved crew size, rounded to the cent of a square foot
  (for example crew 2 at 12,000–18,000 per crew-week becomes 6,000–9,000 per person). Nothing
  else in a project changes. Measurements, prices and drawings are untouched.
- A database or backup from a newer version is refused and left untouched.
- Restore accepts 0.2.0 backups and upgrades them on the way in. The backup file itself is not
  modified.
- Going back: 0.2.0 cannot open an upgraded database. When 0.2.0 starts and cannot open it,
  it offers to restore a backup; choose the `before-v2` copy. Changes made in 0.2.1 since the
  upgrade are lost. (Restoring that copy inside 0.2.1 simply upgrades it again.) This path was
  reasoned from the 0.2.0 code, not tested.
- Rule for future versions: every change to what is saved needs a new numbered migration step
  and a check that a 0.2.0 database still opens with its projects intact. Released steps are
  never edited.

## How it is verified

**Checks runner (Linux and Windows).** 177 checks passed on Linux x64 (.NET 10.0.16), recorded in
Results/Checks-0.2.1-Linux.txt. On the Windows runner the same runner passed 181: the 177 plus 4
Windows-only checks. They cover:

- the worked example numbers above, pricing and rounding (the original 71 checks);
- schedule maths, including that doubling the crew halves the weeks and does not change price;
- moving points on closed walls (first and closing point stay together), open walls, ceilings,
  walls with openings (opening kept; refused if the wall becomes shorter than the opening),
  self-crossing shapes, repeated points and points off the drawing;
- undo and redo, including through the real database;
- replacing existing estimate and backup files, failed and empty writes leaving the old file
  untouched, refusal to overwrite the database, and on Windows only: a file held open by another
  program and a read-only file;
- upgrading a real 0.2.0 database. `Checks/Fixtures/projects-0.2.0.db` was written by the
  unmodified 0.2.0 code and contains three projects (the worked example, a richer priced project
  with a two-sided open wall and openings, and a project with no drawing). After upgrade every
  project opens with the same area, sheets, subtotal, total and drawing checksum that 0.2.0
  produced;
- rollback: four deliberately broken upgrades (crash after changing data, an unreadable project,
  a missing step, a step that forgets the format number) each leave the 0.2.0 file unchanged;
- refusal of newer databases and backups, and restoring a 0.2.0 backup.

To make sure the new checks can fail, the new code was deliberately broken in nine ways
(closed wall losing its closing point, crew ignored, no overwrite, deleting the old file before
writing, migration skipping the crew conversion, committing instead of rolling back, no safety
copy, redo surviving a new change, nearest-point choosing the closing copy). Eight were caught.
The ninth turned out not to change behaviour (both copies of the corner are at the same distance
and the first always wins).

**Windows workflow** ("Build and exercise Windows x64", GitHub Actions, windows-2025 runner).
It builds, runs the checks on Windows, publishes the self-contained app, builds the ZIP and
installer, then launches the extracted app and the installed app with `--smoke` and uninstalls.
The smoke test opens the worked example, saves, reopens, moves a ceiling point and a wall point,
removes a wall, undoes and redoes the removal, exports a PDF twice to the same name and backs
up twice to the same name, checking each result from the database or file.

## Not verified

- Nobody has clicked through 0.2.1 by hand. The smoke test drives the app's own code paths but
  not the mouse, keyboard shortcuts, Windows file dialogs or the overwrite confirmation prompt.
- Ctrl+Z / Ctrl+Y handling and the Undo / Redo buttons have not been pressed by a person.
- The upgrade has been tested on the generated fixture, not on a contractor's real database.
- DPI scaling, drag and zoom feel, and large real plan sets remain untested, as in 0.1.0.
- The hosted Windows runner is Windows Server, not a clean Windows 11 PC.

## Known limits

- One PDF per project. One scale per page. Decimal feet only. No rotation.
- Openings are deducted from a run's total, not placed on a segment. Overlapping or duplicate
  traces across pages are not detected (exact duplicates on one page are).
- Sheet count is area-based. No layout, orientation or offcut reuse.
- Pricing covers Level 4 finishing labour and optionally board supply. No hanging labour, mud,
  tape, screws, bead or other trades.
- Inherited defaults: the $0.85 Level 4 selling rate, 10% waste, 4 × 8 board and crew of 2 come
  from 0.1.0 and drive the worked example. They are not market figures. Check them for your work.
- Undo history is lost when the app closes.
- Backups are manual and unencrypted. The app and installer are unsigned.

## Roadmap

| Version | Scope |
|---|---|
| 0.3.0 | Feet-and-inches and metric input, scale presets and scale verification, sharp zoom, several scales per page, several PDFs per project and drawing revisions |
| 0.4.0 | Read vector linework and snap to it; propose the page scale. Starts with a review of real plan sets |
| 0.5.0 | Wall and ceiling types, openings placed on segments, full-scope pricing from an editable material catalogue, sheet counts by height and board length, customer PDF by wall type |
| 0.6.0 | Proposed walls, rooms and openings with confidence and a review screen, OCR only if needed, and an accuracy benchmark against hand takeoffs |
