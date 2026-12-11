# Development progress • 0.3.0

11 December 2026 | Development build | Unsigned | Windows x64

This file describes what the app actually does today, how each part has been checked, and
what has not been checked. The 0.1.0 evidence files are still under Results for reference.

## What the app does today

Everything is manual. You add PDFs, set the scale of each page, and trace walls and ceilings by
clicking corners. Nothing is detected automatically yet (that starts in 0.4.0).

| Area | Current behaviour |
|---|---|
| Projects | Create, edit details, search and reopen. One local SQLite database per Windows user, under %LOCALAPPDATA%\DrywallEstimatorPro. |
| Drawings (0.3.0) | Several unlocked PDFs per project, up to 512 MiB each. Original bytes stored and checked by SHA-256 on every open. Replace with revision moves the takeoff to a new PDF and marks it for re-checking; the old PDF stays as a view-only superseded revision until removed. |
| Viewing (0.3.0) | Page navigation, wheel zoom up to 16×, pan, fit. Sharp zoom re-renders the visible part of the page at screen resolution shortly after zooming or panning stops. |
| Units (0.3.0) | Lengths typed as feet-and-inches (8' 6", 8-6, 8' 6 1/2", 102"), decimal feet or metric (2.6 m, 260 cm, 2600 mm). Per-project display in feet-and-inches and sq ft, or metres and m². Everything is stored in feet internally. |
| Scale (0.3.0) | Per page: a preset (1/16" to 3" = 1'-0", 1" = 10' to 100', 1:10 to 1:500) from the PDF's stored page size, or two-click calibration. Check scale compares a printed dimension and can recalibrate from it. Scale areas give a detail its own scale on the same page. |
| Takeoff | Open or closed wall runs with height and one or two faces; flat ceiling polygons; openings as width × height × count deducted from a run's total (not placed on a segment). |
| Editing | Wall height, faces and openings can be edited. Any corner of a saved wall or ceiling can be moved. Measurements can be removed. |
| Undo / redo | Every saved change to the open project, up to 200 steps (Ctrl+Z, Ctrl+Y). Adding, replacing or removing a PDF clears the history because stored PDFs are not undone. |
| Quantities | Wall length, gross, deductions, net, ceiling and installed area. Preliminary sheets = installed area × (1 + waste) ÷ sheet area, rounded up. |
| Pricing | Level 4 finishing selling rate per installed sq ft, or cost-based target margin or markup with optional board supply, overhead and tax. Every rate is editable per project under Board & pricing. Rates stay per square foot in metric projects. |
| Schedule | Weeks = installed area ÷ (crew × production per person per week). Blank production means no schedule. |
| Customer PDF | One-page preliminary estimate in the project's units. Internal costs are not printed. |
| Files | Export PDF and Backup can replace an existing file after Windows asks you to confirm. |
| Safety | Transactional saves, backup and restore with a safety copy, versioned database upgrades. |

### Worked example (unchanged)

| Exact reference | Expected | Computed in 0.3.0 |
|---|---:|---:|
| Wall runs | 44 ft | 44 ft |
| Gross walls | 352 sq ft | 352 sq ft |
| Door deduction | 21 sq ft | 21 sq ft |
| Net walls | 331 sq ft | 331 sq ft |
| Flat ceiling | 120 sq ft | 120 sq ft |
| Installed | 451 sq ft | 451 sq ft |
| Sheets, 4 × 8 ft + 10% | 16 | 16 |
| Level 4 finishing before tax | $383.35 | $383.35 |

The same numbers come out with metric display, after a revision, and after upgrading a 0.2.0
database.

## Changes in 0.3.0

1. **Feet-and-inches and metric input.** Every length box accepts the forms above and shows,
   underneath, how it read your entry in both systems. "8 6" without a foot mark or hyphen is
   refused as ambiguous, as is 8' 14". In a metric project a bare number means metres. A box you
   don't touch keeps its exact stored value, so showing a decimal as feet-and-inches never
   changes it by rounding.
2. **Scale presets and scale check.** The preset uses the page width stored in the PDF. That is
   only correct when the PDF is at full printed size, so the dialog shows the stored paper size
   and the app prompts you to check the scale. Check scale reports the percentage difference
   against a printed dimension and offers to recalibrate if it is more than 0.5% off.
3. **Sharp zoom.** The whole page is still rendered once (up to 4,800 pixels across). Zoomed in
   past that, only the visible window is rendered again, capped at 16 million pixels (64 MB).
   Memory depends on the window size, not the zoom level.
4. **More than one scale on a page.** A scale area is a named rectangle with its own scale. A
   measurement uses the area it lies completely inside, otherwise the page scale. A measurement
   that crosses an area edge is refused rather than guessed. Areas cannot overlap. An area with
   measurements inside cannot be removed (that would silently re-measure them). Adding an area
   around existing measurements asks first.
5. **Several PDFs and revisions.** Add PDF adds a drawing set; a list beside the page arrows
   switches between them. Replace with revision requires the new PDF to have at least as many
   pages as the takeoff uses, moves measurements and scales to the same page numbers, marks
   each ⚠, and recalculates preset scales for the new paper size. Two-click calibrations are
   kept as they were and are marked for checking. Coordinates are kept as a fraction of page
   width, so if the revision's layout moved, the traces will sit in the wrong place until you
   move them — that is what the ⚠ check is for.

## Saved data and upgrades

- Schema version 3 and record format 3 in 0.3.0 (0.2.1: 2; 0.1.0 and 0.2.0: 1).
- Upgrading copies the database first (`projects.db.before-v3-<date-time>.depbackup`), applies
  each step in one transaction, reloads and recalculates every project, and rolls everything
  back if anything fails.
- Version 3 step: the single-drawing table becomes a `drawings` table keyed by drawing ID (bytes
  and checksums copied unchanged). In each project, the drawing name and page count become one
  entry in the drawing list, page calibrations become whole-page scales for that drawing, each
  measurement records its drawing, and units are set to feet-and-inches. Nothing else changes.
- A 0.2.0 database goes through both steps (version 1 → 2 → 3) in one upgrade.
- Newer databases are refused untouched. Backups from 0.2.0 and 0.2.1 restore and upgrade.
- Going back: older versions cannot open a version 3 database. Start the older version, accept
  its offer to restore, and choose the matching before-v3 copy (0.2.1) or before-v2 copy
  (0.2.0). Changes since the upgrade are lost. Reasoned from the code, not tested.

## How it is verified

**Checks runner.** 304 checks pass on Linux x64 (.NET 10.0.16), recorded in
Results/Checks-0.3.0-Linux.txt. On the Windows runner the same checks plus 4 Windows-only ones
pass. New in 0.3.0:

- 54 length-parsing and display checks, including rejected entries and round trips;
- presets measured through PDFium on a test PDF drawn at true scale: a 10 ft line at
  1/4" = 1'-0" on letter paper measures 10 ft, a 100 mm line at 1:50 on A4 measures 5.00 m;
  a wrong known dimension shows 5.26% off;
- scale areas: containment, refusal of edge-crossing traces and overlapping areas, removal rules,
  recalibration affecting only the area, a page with areas but no page scale;
- several drawings and revisions through the real database: two PDFs saved and byte-identical,
  revision stored beside the superseded original, removing it deletes its PDF, backup and
  restore keep every PDF;
- `Checks/Fixtures/projects-0.2.1.db`, written by the unmodified 0.2.1 code, upgrades with the
  same wall runs, area, sheets, subtotal, total, schedule and drawing checksum; an interrupted
  version 3 step leaves it untouched; the 0.2.0 fixture still upgrades with its original numbers;
- sharp zoom: a rendered region matches the same part of a full render pixel for pixel; at
  20,000 pixels across, the 5-point wall line is a solid 100-pixel band with white either side;
  regions over 16 million pixels are refused.

Deliberate breakage: 15 changes to the new code (unit conversions, rounding, preset maths,
containment, revision flags, migration steps, region offset and cap). 14 were caught. The miss
showed that the "no measuring on a superseded revision" rule was only being exercised through a
second rule that backs it up; a separate check now covers that second rule and was confirmed to
fail when it is broken.

**Windows workflow.** Builds, runs the checks on Windows, packages, and runs the app's smoke test
from the extracted ZIP and the installed copy, then uninstalls. The smoke test now also switches
to metric and back, zooms in and confirms the sharp region rendered, reads the PDF page size and
applies a 1/4" preset, adds a scale area and a measurement inside it, adds a second PDF, replaces
the first with a revision, opens the superseded revision to confirm it is view-only, marks every
item checked, and backs up — checking the database after each step.

## Not verified

- Nobody has used 0.3.0 by hand. Dialog boxes, the drawing list, mouse clicks for scale areas and
  scale checks, keyboard shortcuts and how sharp zoom feels while panning are untested by a person.
- Sharp zoom has not been measured for speed or memory on a large real plan.
- Presets have only been tested on PDFs made at true size. Real plan sets may be scaled.
- The upgrade has only been run on the test databases, not on a real contractor database.
- The hosted Windows runner is Windows Server, not a clean Windows 11 PC. DPI scaling is untested.

## Known limits

- Openings are deducted from a run's total, not placed on a segment.
- A revision keeps trace positions as fractions of the page; nothing detects that the layout moved.
- No rotation. Scale areas are rectangles.
- Sheet count is area-based. No layout, orientation or offcut reuse.
- Pricing covers Level 4 finishing labour and optionally board supply. Rates are per sq ft even in
  metric projects.
- Inherited defaults ($0.85 Level 4 rate, 10% waste, 4 × 8 board, crew of 2) are not market figures.
  They are editable per project.
- Undo history is lost when the app closes, and does not cover adding, replacing or removing PDFs.
- Backups are manual and unencrypted. The app and installer are unsigned.

## History

**0.2.1:** safe overwrite for Export PDF and Backup; crew size counts in the schedule (production per
person); undo and redo; move-point logic in Engine; versioned database migrations with a record
format number.

**0.2.0:** move a saved point. **0.1.0:** foundation.

## Roadmap

| Version | Scope |
|---|---|
| 0.4.0 | Read vector linework and snap to it; propose the page scale from the scale note or a dimension. Starts with a review of real plan sets |
| 0.5.0 | Wall and ceiling types, openings placed on segments, full-scope pricing from an editable material catalogue, sheet counts by height and board length, customer PDF by wall type |
| 0.6.0 | Proposed walls, rooms and openings with confidence and a review screen, OCR only if needed, and an accuracy benchmark against hand takeoffs |
