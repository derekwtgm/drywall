# Development progress • 0.4.0

11 December 2026 | Development build | Unsigned | Windows x64

This file describes what the app actually does today, how each part has been checked, and
what has not been checked. The 0.1.0 evidence files are still under Results for reference.

## What the app does today

You add PDFs, set the scale of each page and trace walls and ceilings by clicking corners. Since
0.4.0 the app reads the PDF's own lines and text to help: clicks snap to line ends and corners,
and Find scale proposes the page scale for you to confirm. Walls, rooms and openings are not yet
detected automatically (that is 0.6.0).

| Area | Current behaviour |
|---|---|
| Projects | Create, edit details, search and reopen. One local SQLite database per Windows user, under %LOCALAPPDATA%\DrywallEstimatorPro. |
| Drawings (0.3.0) | Several unlocked PDFs per project, up to 512 MiB each. Original bytes stored and checked by SHA-256 on every open. Replace with revision moves the takeoff to a new PDF and marks it for re-checking; the old PDF stays as a view-only superseded revision until removed. |
| Viewing (0.3.0) | Page navigation, wheel zoom up to 16×, pan, fit. Sharp zoom re-renders the visible part of the page at screen resolution shortly after zooming or panning stops. |
| Units (0.3.0) | Lengths typed as feet-and-inches (8' 6", 8-6, 8' 6 1/2", 102"), decimal feet or metric (2.6 m, 260 cm, 2600 mm). Per-project display in feet-and-inches and sq ft, or metres and m². Everything is stored in feet internally. |
| Snapping (0.4.0) | While tracing, calibrating, checking scale, drawing a scale area or moving a point, the click snaps to the nearest line end (■) or corner (●) within 10 screen pixels, read from the PDF's vector lines. A corner is where two straight lines meet or cross, including lines that stop just short. Snap checkbox turns it off; hold Alt to place one point freely. Pages with no vector lines (pictures, scans) place points exactly where you click. |
| Find scale (0.4.0) | Reads the page's scale notes (1/4" = 1'-0", 1" = 20', 1:50 …) and its dimension strings (12'-6", 9'-6 3/4", 41'-0¾", 12 ft, metric 3600), measures each dimension line on the drawing, and proposes a scale with a confidence and its reasons. Matched dimensions are shown green (agree) or red (disagree) on the page. Applied only when you click Use this scale; undo works. |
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

| Exact reference | Expected | Computed in 0.4.0 |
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
database. 0.4.0 does not change how anything is measured or priced: snapping only changes where a
new click lands, and a proposed scale is applied through the same Calibrate step as before.

## Changes in 0.4.0

Before building, I looked for real plan sets as you asked. Your own past jobs were not available,
so I found public ones: 32 PDFs, 238 pages, listed with sources and results in
Results/Plans-0.4.0.md. Every architectural, site and grading set found was a **vector PDF**
(real lines and, nearly always, selectable text). The only picture-only pages were two marketing
plan books. So 0.4.0 reads the PDF's own lines and text; it does not need OCR for any set seen.

1. **Reading the page.** PDFium (already used to show the page) now also reads every straight
   line and curve, including lines inside reused blocks and on rotated pages, and every character
   with its position. This runs in the background when a page opens: 60 ms or less on most real
   pages, 440 ms on a 1.28-million-line grading plan.
2. **Snapping.** Explained in the table above. Snapping is a click aid only: the stored point is
   the snapped point, and everything after that is the same as a manual click.
3. **Find scale.** The rules, in plain terms:
   - A scale note is read from the page text. A bare "1:n" counts only for common drawing ratios
     (1:4 on a ramp or a time like 11:30 is ignored) unless the word SCALE is in front of it.
   - A dimension string needs a foot mark or "ft" (or is a whole number of millimetres on its own).
     It is paired with the line it labels: a straight line parallel to the text, right beside it
     (or broken around it), ending at extension lines, ticks or arrows. Its length is measured
     between those ends.
   - If several dimensions agree with the note: **High**. If the dimensions agree with each other
     but not the note, by more than 3%, the PDF was probably printed reduced (for example half
     size), so the measured scale is proposed and the reason says so. Within 3%, the note is kept
     and you are told to check. A note on its own, or dimensions on their own that are not a
     standard scale, are at most **Medium**. Several different notes on one page: **Low**, with a
     reminder that details need a Scale area.
   - Nothing is proposed when the page has no note and too few agreeing dimensions. Then the
     dialog says why (no text, looks like a scan, not to scale, dimensions disagree).

## Saved data and upgrades

- **0.4.0 does not change what is saved.** Schema version 3 and record format 3, as in 0.3.0
  (0.2.1: 2; 0.1.0 and 0.2.0: 1). Lines and text read from PDFs are not stored; they are read
  again from the stored PDF when a page opens. A proposed scale is saved as an ordinary page
  scale. The 0.2.0 and 0.2.1 fixture databases still upgrade and open with their numbers.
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

**Checks runner.** 381 checks pass on Linux x64 (.NET 10.0.16), recorded in
Results/Checks-0.4.0-Linux.txt (304 in 0.3.0; 77 new). On the Windows runner the same checks plus
4 Windows-only ones run. New in 0.4.0:

- 15 scale notes read correctly, including ¼", curly quotes, '' for inches, "3/4 IN = 1 FT",
  "1 : 200@A1" and "2\" = 1'-0\"", and 6 things that must not be read as scales (ramp 1:4, a
  time, sheet numbers, 1/4" PLYWOOD, a dimension);
- 10 dimension strings read correctly and 7 rejected (6", 12'-13", room numbers, scale notes);
- snapping on hand-made line sets: line ends, crossings, near-miss corners, tolerance edge, no
  corner between parallel lines, curve middles not snapped; 300,000 random lines indexed in
  about 35 ms and 2,000 snaps in about 165 ms;
- a generated 17 × 11 in plan set read through PDFium: the room corner snaps exactly; a wall
  between snapped corners measures 10.000 ft at 1/4"; a reused block placed twice (once double
  size) is found at both places; a triangle closed by the PDF "close" operator has its closing
  side; an invisible clipping outline is not read; on a rotated page every line read sits on ink
  in the rendered picture; 4 of 4 dimensions (including a vertical one and one broken around its
  text) match 1/4" = 1'-0" → High; a half-size copy proposes 1/8" = 1'-0" and says the PDF may be
  reduced; an empty page explains it may be a scan; a metric page reads 1:50 confirmed by three
  millimetre dimensions; a NOT TO SCALE page proposes nothing; one dimension with no note is too
  little to propose;
- the practice drawing: snapping lands on all 4 worked-example corners; 451 sq ft unchanged.

Deliberate breakage: 11 changes to the new code. 9 were caught. The 2 that were not turned out to
change nothing: PDFium itself already adds the closing side of a closed outline, and it does not
create a line object for an invisible clipping outline. The code for both stays as a safeguard.

**Real plan sets.** Results/Plans-0.4.0.md: 238 pages from public sources. No proposal ever
contradicted the page's printed scale note; on 15 pages dimensions independently confirmed it.
Snapping was checked by eye on overlays of the lines read against the rendered page for several
real sheets (they sat exactly on the drawing). These sets have no hand takeoffs, so they do not
measure takeoff accuracy.

**Windows workflow.** As before, plus the smoke test now waits for the page's lines and text to
be read on Windows, enters Wall mode and checks a click near the practice room's corner snaps to
exactly (250, 180), checks the snap marker appears, checks Snap off leaves the click alone, and
runs the scale proposal and its on-page display.

## Not verified

- Nobody has used 0.4.0 by hand. How snapping feels (the 10-pixel reach, the marker, Alt to place
  freely) and the Find scale dialog are untested by a person.
- None of the plan sets are yours. Canadian residential sets from your area may differ (other
  CAD programs, other ways of writing dimensions). Phase 5 still needs your own jobs.
- Find scale works on whole pages. It does not yet propose scales for scale areas, and on a page
  with several viewports it proposes the most common scale and tells you so.
- Dimension strings in decimal feet (12.50'), metres (3.60) or with text before the number on the
  same line are not used. Text drawn as shapes cannot be read (seen on 3 sets).
- The hosted Windows runner is Windows Server, not a clean Windows 11 PC. DPI scaling is untested.
- Everything listed as not verified for 0.3.0 (presets on scaled sets, upgrade on a real database,
  sharp zoom speed on a large plan) still applies.

## Known limits

- Openings are deducted from a run's total, not placed on a segment.
- A revision keeps trace positions as fractions of the page; nothing detects that the layout moved.
- No rotation. Scale areas are rectangles.
- Snapping does not snap to the middle of a line or to a point along it, only to ends and corners.
- Sheet count is area-based. No layout, orientation or offcut reuse.
- Pricing covers Level 4 finishing labour and optionally board supply. Rates are per sq ft even in
  metric projects.
- Inherited defaults ($0.85 Level 4 rate, 10% waste, 4 × 8 board, crew of 2) are not market figures.
  They are editable per project.
- Undo history is lost when the app closes, and does not cover adding, replacing or removing PDFs.
- Backups are manual and unencrypted. The app and installer are unsigned.

## History

**0.3.0:** feet-and-inches and metric input; scale presets and Check scale; sharp zoom; scale areas;
several PDFs and Replace with revision; database version 3.

**0.2.1:** safe overwrite for Export PDF and Backup; crew size counts in the schedule (production per
person); undo and redo; move-point logic in Engine; versioned database migrations with a record
format number.

**0.2.0:** move a saved point. **0.1.0:** foundation.

## Roadmap

| Version | Scope |
|---|---|
| 0.5.0 | Wall and ceiling types, openings placed on segments, full-scope pricing from an editable material catalogue, sheet counts by height and board length, customer PDF by wall type |
| 0.6.0 | Proposed walls, rooms and openings with confidence and a review screen, OCR only if needed, and an accuracy benchmark against hand takeoffs |
