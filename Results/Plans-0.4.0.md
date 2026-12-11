# Public plan sets used for 0.4.0

Phase 3 asked for real plan sets before building, to find out whether they are vector PDFs or
scans. You asked me to find them myself. This file lists what I could reach, what each one is,
and what 0.4.0 makes of every page. The PDFs themselves are **not** in the repository (their
licences are unknown or non-commercial); only their names, sources, sizes and checksums are.

## How they were found

This build environment can only reach a short list of sites. City permit portals and plan
publishers (Dublin OH, San Diego, Detroit, Santa Barbara, Winnipeg, Green Building Advisor and
others) were all blocked, so none of the permit sets found by web search could be downloaded.
GitHub is reachable, so I searched public GitHub repositories for drawing sets and read the
PDFs from there.

| Source (public GitHub repository) | Files | What it is |
|---|---|---|
| nickjudson/kgt-permit-drawings | kgt-house, kgt-adu1, kgt-adu2 | Owner-prepared building-permit sets for a house and two ADUs at 323 King George Terrace, Oak Bay, BC. Imperial (1/4" and 3/16" = 1'-0") plans, sections and details; metric site plans. The closest match to your work. |
| rubengmeza/symbol-tally (example/landscape_plans.pdf) | landscape | A 12-sheet US landscape/site plan set, 1" = 20'. |
| AustinFaulkner/BlueprintTo3D (src/terraforge/data/samples) | grading-* | Four US residential grading and site plan sets; slo-stanley also contains 1/4" architectural sheets. |
| zh23jemu/260331_PDF-architectural-drawings | zh-0 … zh-6 | Metric (millimetre) apartment-building drawings, A1 sheets, 1:200 plans and 1:5 – 1:20 details; parts redacted. |
| 20vision/house-plans (docs/books) | book-adu, book-2bed | Marketing plan books: every page is a picture, no vector lines or text. Stand-ins for scanned sets. |
| KamaiEnterprises/aec-geometric-bench (dataset/pdf) | sheet_01 … sheet_15 | 15 real construction sheets released with hand-annotated walls, rooms, doors and windows (licence CC BY-NC 4.0, non-commercial). Title blocks were removed before release, so most scale notes are gone. |

## Vector or scan?

All 176 pages of the other 30 files are **vector PDFs**: their walls and dimension lines are stored as
real lines, and nearly all have selectable text. The 62 pages of the 2 plan books are
**pictures only** (the app reports them as "looks like a scan"). No true scanned paper set was
found. That decided the approach for 0.4.0: read the PDF's own lines and text. OCR (reading text
from pictures) is not needed for any vector set seen so far, and is left for phase 5 if your
own jobs need it.

Some vector sets draw their text as shapes (grading-sanjose, grading-gilroy, most of zh-4):
the lines are there but no text can be read, so no scale is proposed on those pages.

## What 0.4.0 proposes, per file

"High" means a printed scale note and several dimension strings agree (or, with no note, at
least five dimension strings agree on a standard scale and clearly outnumber any other).
"Medium" means one source only, or a small disagreement. "Low" means several scales on the page.
Nothing is applied until you confirm it.

| File | Pages | Vector | Picture only | Pages with a scale note | High | Medium | Low | No proposal |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| kgt-house.pdf | 22 | 22 | 0 | 18 | 5 | 11 | 2 | 4 |
| kgt-adu1.pdf | 19 | 19 | 0 | 15 | 2 | 10 | 3 | 4 |
| kgt-adu2.pdf | 19 | 19 | 0 | 15 | 2 | 10 | 3 | 4 |
| landscape.pdf | 12 | 12 | 0 | 5 | 0 | 4 | 1 | 7 |
| grading-slo-stanley.pdf | 31 | 31 | 0 | 19 | 5 | 12 | 2 | 12 |
| grading-montoya.pdf | 4 | 4 | 0 | 3 | 0 | 3 | 0 | 1 |
| grading-gilroy.pdf | 2 | 2 | 0 | 0 | 0 | 0 | 0 | 2 |
| grading-sanjose.pdf | 8 | 8 | 0 | 0 | 0 | 0 | 0 | 8 |
| book-adu.pdf | 31 | 0 | 31 | 0 | 0 | 0 | 0 | 31 |
| book-2bed.pdf | 31 | 0 | 31 | 0 | 0 | 0 | 0 | 31 |
| zh-0.pdf | 1 | 1 | 0 | 0 | 1 | 0 | 0 | 0 |
| zh-1.pdf | 13 | 13 | 0 | 1 | 7 | 1 | 0 | 5 |
| zh-2.pdf | 8 | 8 | 0 | 1 | 4 | 1 | 0 | 3 |
| zh-3.pdf | 1 | 1 | 0 | 1 | 0 | 1 | 0 | 0 |
| zh-4.pdf | 7 | 7 | 0 | 0 | 3 | 0 | 0 | 4 |
| zh-5.pdf | 6 | 6 | 0 | 1 | 0 | 4 | 0 | 2 |
| zh-6.pdf | 8 | 8 | 0 | 3 | 0 | 3 | 0 | 5 |
| sheet_01.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_02.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_03.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_04.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_05.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_06.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_07.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_08.pdf | 1 | 1 | 0 | 0 | 1 | 0 | 0 | 0 |
| sheet_09.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_10.pdf | 1 | 1 | 0 | 1 | 0 | 1 | 0 | 0 |
| sheet_11.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_12.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_13.pdf | 1 | 1 | 0 | 1 | 1 | 0 | 0 | 0 |
| sheet_14.pdf | 1 | 1 | 0 | 0 | 0 | 0 | 0 | 1 |
| sheet_15.pdf | 1 | 1 | 0 | 0 | 1 | 0 | 0 | 0 |

Totals: 238 pages; 104 with a proposal (32 High, 61 Medium, 11 Low); 134 without.

- On every page where a scale note was read and a scale was proposed (84 pages with notes), the
  proposal is one of the printed notes. On 15 of those pages, dimension strings measured on the
  drawing independently confirmed the note (for example 15 of 19 dimensions on the Oak Bay
  ground floor plan measure exactly 1/4" = 1'-0").
- No page produced a proposal that contradicted its printed note.
- Pages without a proposal are mostly cover sheets, notes, schedules, picture-only pages, pages
  with text drawn as shapes, and redacted benchmark sheets with no title block. In those cases
  the app says why and you calibrate with two clicks as before.
- These public drawings came without hand takeoffs, so this is not the accuracy benchmark of
  phase 5. That still needs your own jobs with your measured quantities.

Reading a page's lines and text took 440 ms at most (a 1.28-million-line grading plan) and
usually under 60 ms, on the Linux build machine.

## Files

```
kgt-house.pdf  16880027 bytes  sha256 7e49e4b6902b83354a2de6d519f49f4cbdc38942ba301736dfbd459649ef6365
kgt-adu1.pdf  21330013 bytes  sha256 c901517df50351ed352108f56c6a6252f9d8cade5ebd600fc730731afd7305e8
kgt-adu2.pdf  19022418 bytes  sha256 212c47c84204cc6fc490d3f8ae4978803da5130ea53f8df4ee8ef81008265f81
landscape.pdf  4700569 bytes  sha256 fc6c1c71d504990cd98053c00a0384132cb863b43805bf6bbc9355eccd4f92e9
grading-slo-stanley.pdf  6468510 bytes  sha256 2bc5f4dde91a7cc44a5d1fa391f055d554bf5fbf253eab22a9e713559fb4a632
grading-montoya.pdf  7959866 bytes  sha256 ef1b0c85394a6e35b0de6a24d57e15bbc15793c30a135839d669443fecb85745
grading-gilroy.pdf  659537 bytes  sha256 8d2ea94ec67f4287e51ea5436fcea5312e1d37d26dbce4434f4a6ab2971f450e
grading-sanjose.pdf  2496102 bytes  sha256 eb51ed6ae5c3392d5fa95a5a5285ee7e37d46b15b3d9108751284b843bcd7a32
book-adu.pdf  4085723 bytes  sha256 9a18319b699dec0ccf68a5e2a0cdbee6e43c41e0508dfb07ee88a9c9c9c678b6
book-2bed.pdf  4083878 bytes  sha256 f31bbf75034ac4e412635387b6b53d5652aa89be013a56169affa4c6c5f568bc
zh-0.pdf  296431 bytes  sha256 261fb90df983273cbba17cb65487c80f7a046887e5eaa616267392816e364a27
zh-1.pdf  3422666 bytes  sha256 c6f3a99437f6fa897614ea5c64dd26802f180ec20f82e9a811636ae28cceaf33
zh-2.pdf  11237220 bytes  sha256 07eabdcdf5bc17a1af2f19aee62987773dec18300e3655d1ca383018b29cfcbb
zh-3.pdf  3236473 bytes  sha256 b6a70bfbe6adf3afb389ff12457cccb440004e92f7fa3624e3153716fd804d12
zh-4.pdf  2971320 bytes  sha256 d54f7aeb296414cc68e557225111560440ae430d90b9aa4f74ff22036b171b7a
zh-5.pdf  1735807 bytes  sha256 45156729321abcfc8567650314aae225040787061241ee6d44d1c25f1ae1d914
zh-6.pdf  16841473 bytes  sha256 cb687e2b907ece494b9e6d643ca2aca36ecae8aa3ee0e1ba9258ecd60ff678f6
sheet_01.pdf  275035 bytes  sha256 cc8a42547d5bba90533a71c6450867a5d6cc71f634b141c21cceaa12e7dcad66
sheet_02.pdf  121772 bytes  sha256 7b09ac1712bea416aa2f525b3017ee2f961dc98e57785f595fc4fd4ae865a56a
sheet_03.pdf  83902 bytes  sha256 07ea25941774caa7e6e795bbe019c89a022f978b1143816e065c0326ab4462f9
sheet_04.pdf  318159 bytes  sha256 d3d2c35549bf9e72213d01520bb429eb84f8da5872f7050c6c27dfb098ef5b4f
sheet_05.pdf  291295 bytes  sha256 be713334b8aa835e86cb3403d3bcdd9aea663798daaf6bff04bb06671b7b5ac4
sheet_06.pdf  139214 bytes  sha256 9b87584d91535c376bedff55ba6243696bc2e995f49f5c02274fad84bab3e222
sheet_07.pdf  254268 bytes  sha256 ee322c20e25c0b37b5c5f617374675dc620e1aaedf153a2ed529343ebad71fde
sheet_08.pdf  168761 bytes  sha256 81e29552a9d4c6274d36e3723d24165e8336fe06ff01074d722b50bee0dd9889
sheet_09.pdf  721115 bytes  sha256 6a4d019972188b18380b5eccab4a8f74a480f12c9f40a266be3e3fe5b41b79d6
sheet_10.pdf  282586 bytes  sha256 1654b27b912fad5aa718e2fd822eddcf10d3ca75835ac45f4a944053d6a49031
sheet_11.pdf  2979768 bytes  sha256 c813554da9f2f2abfae66ff3ab292625d2a5b1eeadf170f68fb436b0df765e80
sheet_12.pdf  3108750 bytes  sha256 406afdba0df396df5840b413a7463680975926f12cf127bf55e90736860e74a0
sheet_13.pdf  378604 bytes  sha256 9f74efc2cb2b5f8ecd15a6eef3908e702f2c8b99dc36047ac8e269a802c5c54a
sheet_14.pdf  467875 bytes  sha256 b3acc037838ea47d6411acacc09cbed990f275e5b1e5152213f830f00fc1cc01
sheet_15.pdf  498448 bytes  sha256 e52e427decc435ff06d7ecc14fc015a40198ac6af580ebf7532a9501d0016731
```

## Full page-by-page output

Produced with `dotnet Checks.dll --survey <files>`. lines = straight segments read,
curvepieces = pieces of curves, runs = lines of text, notes = scale notes read,
dims = dimension strings matched to a dimension line, top = the largest group of matching scales.

```
### kgt-house.pdf   pages=22
  p1: 36x24in  lines=68 curvepieces=0 runs=239  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 26 ms, total 53 ms
  p2: 36x24in  lines=4456 curvepieces=14080 runs=58  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 20 ms, total 21 ms
  p3: 36x24in  lines=62 curvepieces=0 runs=124  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 8 ms, total 9 ms
  p4: 36x24in  lines=6116 curvepieces=512 runs=128  notes=[1:100×1]  dims=0 top=0@1:0 next=0  => 1:100 (Medium)  read 8 ms, total 13 ms
  p5: 36x24in  lines=13710 curvepieces=1536 runs=392  notes=[1:100×2 | 1:200×1]  dims=0 top=0@1:0 next=0  => 1:100 (Low)  read 52 ms, total 58 ms
  p6: 36x24in  lines=2760 curvepieces=0 runs=539  notes=[2" = 1'-0"×12]  dims=0 top=0@1:0 next=0  => 2" = 1'-0" (Medium)  read 29 ms, total 38 ms
  p7: 36x24in  lines=74 curvepieces=0 runs=623  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 10 ms, total 14 ms
  p8: 36x24in  lines=24735 curvepieces=2284 runs=313  notes=[1:100×1]  dims=1 top=1@1:1.94 next=0  => 1:100 (Medium)  read 51 ms, total 58 ms
  p9: 36x24in  lines=2682 curvepieces=896 runs=103  notes=[1/4" = 1'-0"×1]  dims=19 top=15@1:48 next=2  => 1/4" = 1'-0" (High)  read 6 ms, total 12 ms
  p10: 36x24in  lines=1444 curvepieces=7236 runs=106  notes=[1/4" = 1'-0"×2]  dims=11 top=9@1:48 next=1  => 1/4" = 1'-0" (High)  read 5 ms, total 7 ms
  p11: 36x24in  lines=8737 curvepieces=17024 runs=193  notes=[1/4" = 1'-0"×2]  dims=18 top=17@1:47.98 next=1  => 1/4" = 1'-0" (High)  read 10 ms, total 12 ms
  p12: 36x24in  lines=6218 curvepieces=256 runs=71  notes=[1/4" = 1'-0"×2]  dims=5 top=5@1:47.88 next=0  => 1/4" = 1'-0" (High)  read 4 ms, total 5 ms
  p13: 36x24in  lines=7041 curvepieces=256 runs=71  notes=[1/4" = 1'-0"×2]  dims=5 top=5@1:47.88 next=0  => 1/4" = 1'-0" (High)  read 4 ms, total 5 ms
  p14: 36x24in  lines=4107 curvepieces=128 runs=52  notes=[1/4" = 1'-0"×1]  dims=2 top=2@1:47.92 next=0  => 1/4" = 1'-0" (Medium)  read 3 ms, total 5 ms
  p15: 36x24in  lines=6542 curvepieces=256 runs=88  notes=[1/4" = 1'-0"×2]  dims=5 top=3@1:47.88 next=2  => 1/4" = 1'-0" (Medium)  read 6 ms, total 7 ms
  p16: 36x24in  lines=20014 curvepieces=3444 runs=208  notes=[1:100×1 | 1/4" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 1/4" = 1'-0" (Low)  read 33 ms, total 35 ms
  p17: 36x24in  lines=36449 curvepieces=2176 runs=158  notes=[1" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 1" = 1'-0" (Medium)  read 21 ms, total 23 ms
  p18: 36x24in  lines=8146 curvepieces=43512 runs=457  notes=[1/4" = 1'-0"×3]  dims=5 top=2@1:10.37 next=1  => 1/4" = 1'-0" (Medium)  read 43 ms, total 53 ms
  p19: 36x24in  lines=5845 curvepieces=28236 runs=435  notes=[1/4" = 1'-0"×3]  dims=3 top=1@1:8.23 next=1  => 1/4" = 1'-0" (Medium)  read 22 ms, total 25 ms
  p20: 36x24in  lines=11702 curvepieces=31076 runs=379  notes=[1/4" = 1'-0"×3]  dims=11 top=2@1:3.09 next=2  => 1/4" = 1'-0" (Medium)  read 31 ms, total 35 ms
  p21: 36x24in  lines=9895 curvepieces=123500 runs=534  notes=[1/4" = 1'-0"×3]  dims=5 top=1@1:69.22 next=1  => 1/4" = 1'-0" (Medium)  read 48 ms, total 58 ms
  p22: 36x24in  lines=7134 curvepieces=123612 runs=531  notes=[1/4" = 1'-0"×4]  dims=20 top=2@1:46.73 next=2  => 1/4" = 1'-0" (Medium)  read 53 ms, total 77 ms
### kgt-adu1.pdf   pages=19
  p1: 18x12in  lines=69 curvepieces=0 runs=239  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 9 ms, total 14 ms
  p2: 18x12in  lines=4456 curvepieces=7104 runs=59  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 12 ms, total 13 ms
  p3: 18x12in  lines=57 curvepieces=0 runs=114  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 5 ms, total 8 ms
  p4: 18x12in  lines=6227 curvepieces=320 runs=107  notes=[1:250×1]  dims=0 top=0@1:0 next=0  => 1:250 (Medium)  read 7 ms, total 9 ms
  p5: 18x12in  lines=6139 curvepieces=1408 runs=391  notes=[1:250×1 | 1:200×1 | 1:300×1 | 1:1000×1]  dims=0 top=0@1:0 next=0  => 1:250 (Low)  read 33 ms, total 43 ms
  p6: 18x12in  lines=2208 curvepieces=0 runs=534  notes=[3/4" = 1'-0"×10]  dims=0 top=0@1:0 next=0  => 3/4" = 1'-0" (Medium)  read 22 ms, total 34 ms
  p7: 18x12in  lines=62 curvepieces=0 runs=475  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 17 ms, total 26 ms
  p8: 18x12in  lines=19795 curvepieces=2256 runs=245  notes=[1:200×1]  dims=0 top=0@1:0 next=0  => 1:200 (Medium)  read 28 ms, total 32 ms
  p9: 18x12in  lines=9359 curvepieces=15080 runs=240  notes=[3/16" = 1'-0"×3]  dims=55 top=14@1:63.99 next=3  => 3/16" = 1'-0" (High)  read 30 ms, total 38 ms
  p10: 18x12in  lines=6433 curvepieces=2944 runs=149  notes=[3/16" = 1'-0"×3]  dims=49 top=16@1:63.97 next=3  => 3/16" = 1'-0" (High)  read 19 ms, total 23 ms
  p11: 18x12in  lines=10643 curvepieces=2816 runs=87  notes=[3/16" = 1'-0"×3]  dims=2 top=1@1:7.32 next=1  => 3/16" = 1'-0" (Medium)  read 10 ms, total 11 ms
  p12: 18x12in  lines=12077 curvepieces=2816 runs=86  notes=[3/16" = 1'-0"×3]  dims=2 top=1@1:7.32 next=1  => 3/16" = 1'-0" (Medium)  read 7 ms, total 9 ms
  p13: 18x12in  lines=11651 curvepieces=1696 runs=92  notes=[3/16" = 1'-0"×3]  dims=18 top=10@1:62.99 next=4  => 3/16" = 1'-0" (Medium)  read 11 ms, total 14 ms
  p14: 18x12in  lines=17028 curvepieces=4412 runs=183  notes=[1:250×1 | 1/8" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 1/8" = 1'-0" (Low)  read 32 ms, total 34 ms
  p15: 18x12in  lines=11241 curvepieces=1024 runs=84  notes=[3/4" = 1'-0"×1]  dims=1 top=1@1:22.97 next=0  => 3/4" = 1'-0" (Medium)  read 9 ms, total 10 ms
  p16: 18x12in  lines=5498 curvepieces=13928 runs=255  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 32 ms, total 35 ms
  p17: 18x12in  lines=5334 curvepieces=11008 runs=198  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 18 ms, total 21 ms
  p18: 18x12in  lines=7625 curvepieces=39284 runs=268  notes=[3/16" = 1'-0"×2 | 1/16" = 1'-0"×1]  dims=1 top=1@1:46.65 next=0  => 3/16" = 1'-0" (Low)  read 35 ms, total 39 ms
  p19: 18x12in  lines=4281 curvepieces=11976 runs=245  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 15 ms, total 17 ms
### kgt-adu2.pdf   pages=19
  p1: 18x12in  lines=69 curvepieces=0 runs=239  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 10 ms, total 12 ms
  p2: 18x12in  lines=4456 curvepieces=7104 runs=59  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 11 ms, total 12 ms
  p3: 18x12in  lines=57 curvepieces=0 runs=111  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 4 ms, total 6 ms
  p4: 18x12in  lines=6227 curvepieces=320 runs=107  notes=[1:250×1]  dims=0 top=0@1:0 next=0  => 1:250 (Medium)  read 9 ms, total 10 ms
  p5: 18x12in  lines=7006 curvepieces=1408 runs=394  notes=[1:250×1 | 1:200×1 | 1:300×1 | 1:1000×1]  dims=0 top=0@1:0 next=0  => 1:250 (Low)  read 37 ms, total 41 ms
  p6: 18x12in  lines=2060 curvepieces=0 runs=526  notes=[3/4" = 1'-0"×10]  dims=0 top=0@1:0 next=0  => 3/4" = 1'-0" (Medium)  read 21 ms, total 26 ms
  p7: 18x12in  lines=62 curvepieces=0 runs=477  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 12 ms, total 17 ms
  p8: 18x12in  lines=19795 curvepieces=2256 runs=245  notes=[1:200×1]  dims=0 top=0@1:0 next=0  => 1:200 (Medium)  read 28 ms, total 32 ms
  p9: 18x12in  lines=7132 curvepieces=14056 runs=234  notes=[3/16" = 1'-0"×3]  dims=53 top=14@1:63.99 next=3  => 3/16" = 1'-0" (High)  read 26 ms, total 30 ms
  p10: 18x12in  lines=6204 curvepieces=2944 runs=148  notes=[3/16" = 1'-0"×3]  dims=49 top=14@1:63.97 next=3  => 3/16" = 1'-0" (High)  read 19 ms, total 25 ms
  p11: 18x12in  lines=12021 curvepieces=2816 runs=85  notes=[3/16" = 1'-0"×3]  dims=2 top=1@1:7.32 next=1  => 3/16" = 1'-0" (Medium)  read 9 ms, total 9 ms
  p12: 18x12in  lines=11840 curvepieces=2816 runs=86  notes=[3/16" = 1'-0"×3]  dims=2 top=1@1:7.32 next=1  => 3/16" = 1'-0" (Medium)  read 10 ms, total 10 ms
  p13: 18x12in  lines=11569 curvepieces=1696 runs=92  notes=[3/16" = 1'-0"×3]  dims=18 top=10@1:62.99 next=4  => 3/16" = 1'-0" (Medium)  read 11 ms, total 12 ms
  p14: 18x12in  lines=17183 curvepieces=4324 runs=183  notes=[1:250×1 | 1/8" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 1/8" = 1'-0" (Low)  read 32 ms, total 33 ms
  p15: 18x12in  lines=8539 curvepieces=992 runs=82  notes=[3/4" = 1'-0"×1]  dims=1 top=1@1:22.97 next=0  => 3/4" = 1'-0" (Medium)  read 10 ms, total 11 ms
  p16: 18x12in  lines=5504 curvepieces=13928 runs=254  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 31 ms, total 33 ms
  p17: 18x12in  lines=5340 curvepieces=11008 runs=197  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 19 ms, total 20 ms
  p18: 18x12in  lines=7631 curvepieces=39284 runs=267  notes=[3/16" = 1'-0"×2 | 1/16" = 1'-0"×1]  dims=1 top=1@1:46.65 next=0  => 3/16" = 1'-0" (Low)  read 35 ms, total 37 ms
  p19: 18x12in  lines=4287 curvepieces=11976 runs=244  notes=[3/16" = 1'-0"×2]  dims=0 top=0@1:0 next=0  => 3/16" = 1'-0" (Medium)  read 15 ms, total 16 ms
### landscape.pdf   pages=12
  p1: 42x30in  lines=16756 curvepieces=672 runs=258  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 11 ms, total 12 ms
  p2: 42x30in  lines=24073 curvepieces=2964 runs=162  notes=[1" = 20'×1 | 1 1/2" = 1'-0"×1]  dims=21 top=5@1:229.3 next=5  => 1" = 20' (Low)  read 34 ms, total 43 ms
  p3: 42x30in  lines=75422 curvepieces=7292 runs=200  notes=[1" = 20'×1]  dims=0 top=0@1:0 next=0  => 1" = 20' (Medium)  read 45 ms, total 45 ms
  p4: 42x30in  lines=78263 curvepieces=536 runs=88  notes=[1" = 20'×1]  dims=0 top=0@1:0 next=0  => 1" = 20' (Medium)  read 33 ms, total 33 ms
  p5: 42x30in  lines=714225 curvepieces=6372 runs=107  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 175 ms, total 175 ms
  p6: 42x30in  lines=179890 curvepieces=2324 runs=59  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 46 ms, total 46 ms
  p7: 42x30in  lines=42357 curvepieces=19604 runs=241  notes=[1" = 20'×1]  dims=0 top=0@1:0 next=0  => 1" = 20' (Medium)  read 38 ms, total 38 ms
  p8: 42x30in  lines=15547 curvepieces=1316 runs=175  notes=[1" = 20'×1]  dims=0 top=0@1:0 next=0  => 1" = 20' (Medium)  read 11 ms, total 12 ms
  p9: 42x30in  lines=260390 curvepieces=700 runs=80  notes=[]  dims=1 top=1@1:26.81 next=0  => no proposal (Low)  read 56 ms, total 56 ms
  p10: 42x30in  lines=8790 curvepieces=172 runs=213  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 15 ms, total 16 ms
  p11: 42x30in  lines=8784 curvepieces=172 runs=682  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 17 ms, total 20 ms
  p12: 42x30in  lines=8784 curvepieces=172 runs=687  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 14 ms, total 17 ms
### grading-slo-stanley.pdf   pages=31
  p1: 8.5x11in  lines=0 curvepieces=0 runs=2  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 5 ms, total 5 ms
  p2: 36x24in  lines=1307 curvepieces=4352 runs=374  notes=[]  dims=1 top=1@1:233.48 next=0  => no proposal (Low)  read 12 ms, total 13 ms
  p3: 36x24in  lines=4496 curvepieces=3408 runs=757  notes=[]  dims=1 top=1@1:233.48 next=0  => no proposal (Low)  read 43 ms, total 48 ms
  p4: 36x24in  lines=6826 curvepieces=3616 runs=244  notes=[]  dims=1 top=1@1:233.48 next=0  => no proposal (Low)  read 9 ms, total 10 ms
  p5: 36x24in  lines=103704 curvepieces=916 runs=106  notes=[1" = 10'×1]  dims=2 top=1@1:8.43 next=1  => 1" = 10' (Medium)  read 71 ms, total 72 ms
  p6: 36x24in  lines=73952 curvepieces=2664 runs=285  notes=[1" = 10'×1]  dims=0 top=0@1:0 next=0  => 1" = 10' (Medium)  read 123 ms, total 124 ms
  p7: 36x24in  lines=29128 curvepieces=72 runs=14  notes=[1" = 10'×1]  dims=0 top=0@1:0 next=0  => 1" = 10' (Medium)  read 40 ms, total 40 ms
  p8: 36x24in  lines=24673 curvepieces=232 runs=14  notes=[1" = 10'×1]  dims=0 top=0@1:0 next=0  => 1" = 10' (Medium)  read 20 ms, total 20 ms
  p9: 36x24in  lines=119189 curvepieces=1332 runs=218  notes=[1" = 10'×1]  dims=0 top=0@1:0 next=0  => 1" = 10' (Medium)  read 105 ms, total 106 ms
  p10: 36x24in  lines=4150 curvepieces=6804 runs=485  notes=[1/4" = 1'-0"×1]  dims=67 top=28@1:47.9 next=17  => 1/4" = 1'-0" (Medium)  read 34 ms, total 37 ms
  p11: 36x24in  lines=3971 curvepieces=5352 runs=424  notes=[1/4" = 1'-0"×1]  dims=64 top=50@1:47.94 next=6  => 1/4" = 1'-0" (High)  read 15 ms, total 18 ms
  p12: 36x24in  lines=2357 curvepieces=6784 runs=275  notes=[1/4" = 1'-0"×1]  dims=36 top=18@1:48 next=6  => 1/4" = 1'-0" (High)  read 12 ms, total 15 ms
  p13: 36x24in  lines=6519 curvepieces=20512 runs=217  notes=[1/4" = 1'-0"×2]  dims=21 top=13@1:47.95 next=1  => 1/4" = 1'-0" (High)  read 13 ms, total 14 ms
  p14: 36x24in  lines=3069 curvepieces=4672 runs=156  notes=[1/4" = 1'-0"×2]  dims=12 top=11@1:47.93 next=1  => 1/4" = 1'-0" (High)  read 7 ms, total 7 ms
  p15: 36x24in  lines=2493 curvepieces=4648 runs=148  notes=[1/4" = 1'-0"×2]  dims=13 top=12@1:47.98 next=1  => 1/4" = 1'-0" (High)  read 7 ms, total 7 ms
  p16: 36x24in  lines=8426 curvepieces=5052 runs=337  notes=[1/2" = 1'-0"×1 | 3/4" = 1'-0"×1]  dims=2 top=1@1:83.08 next=1  => 1/2" = 1'-0" (Low)  read 19 ms, total 20 ms
  p17: 36x24in  lines=12692 curvepieces=11072 runs=348  notes=[]  dims=1 top=1@1:233.48 next=0  => no proposal (Low)  read 26 ms, total 27 ms
  p18: 36x24in  lines=16875 curvepieces=17688 runs=1171  notes=[]  dims=17 top=3@1:12 next=2  => no proposal (Low)  read 34 ms, total 36 ms
  p19: 36x24in  lines=727 curvepieces=88 runs=732  notes=[]  dims=4 top=3@1:51.18 next=1  => no proposal (Low)  read 32 ms, total 42 ms
  p20: 36x24in  lines=775 curvepieces=88 runs=281  notes=[]  dims=1 top=1@1:301.06 next=0  => no proposal (Low)  read 12 ms, total 15 ms
  p21: 36x24in  lines=7455 curvepieces=5480 runs=494  notes=[1/4" = 1'-0"×1]  dims=14 top=2@1:47.19 next=2  => 1/4" = 1'-0" (Medium)  read 19 ms, total 20 ms
  p22: 36x24in  lines=4406 curvepieces=2088 runs=608  notes=[1/4" = 1'-0"×1]  dims=4 top=2@1:48 next=1  => 1/4" = 1'-0" (Medium)  read 11 ms, total 13 ms
  p23: 36x24in  lines=1889 curvepieces=1416 runs=521  notes=[1/4" = 1'-0"×1]  dims=6 top=3@1:48 next=2  => 1/4" = 1'-0" (Medium)  read 8 ms, total 9 ms
  p24: 36x24in  lines=8566 curvepieces=16132 runs=569  notes=[1:10×1 | 1:1×1]  dims=10 top=1@1:10.1 next=1  => 1:10 (Low)  read 21 ms, total 25 ms
  p25: 36x24in  lines=11511 curvepieces=9228 runs=650  notes=[]  dims=6 top=1@1:7.63 next=1  => no proposal (Low)  read 21 ms, total 22 ms
  p26: 36x24in  lines=26284 curvepieces=101784 runs=530  notes=[]  dims=6 top=3@1:18.59 next=1  => no proposal (Low)  read 40 ms, total 48 ms
  p27: 36x24in  lines=2767 curvepieces=10292 runs=395  notes=[1/4" = 1'-0"×1]  dims=1 top=1@1:233.48 next=0  => 1/4" = 1'-0" (Medium)  read 16 ms, total 18 ms
  p28: 36x24in  lines=3446 curvepieces=10584 runs=367  notes=[1/4" = 1'-0"×1]  dims=1 top=1@1:235.58 next=0  => 1/4" = 1'-0" (Medium)  read 14 ms, total 16 ms
  p29: 36x24in  lines=1601 curvepieces=5108 runs=164  notes=[1/4" = 1'-0"×1]  dims=1 top=1@1:235.58 next=0  => 1/4" = 1'-0" (Medium)  read 6 ms, total 6 ms
  p30: 36x24in  lines=3733 curvepieces=3408 runs=1328  notes=[]  dims=20 top=5@1:22.05 next=3  => no proposal (Low)  read 33 ms, total 41 ms
  p31: 36x24in  lines=15828 curvepieces=3408 runs=325  notes=[]  dims=24 top=4@1:39.46 next=2  => no proposal (Low)  read 15 ms, total 17 ms
### grading-montoya.pdf   pages=4
  p1: 36x24in  lines=1283239 curvepieces=312 runs=224  notes=[]  dims=1 top=1@1:12989.04 next=0  => no proposal (Low)  read 280 ms, total 282 ms
  p2: 36x24in  lines=1035447 curvepieces=6848 runs=926  notes=[1" = 20'×2]  dims=17 top=3@1:3531.87 next=2  => 1" = 20' (Medium)  read 250 ms, total 296 ms
  p3: 36x24in  lines=245488 curvepieces=420 runs=176  notes=[1" = 20'×2]  dims=11 top=1@1:32.21 next=1  => 1" = 20' (Medium)  read 53 ms, total 57 ms
  p4: 36x24in  lines=1202336 curvepieces=6488 runs=750  notes=[1" = 20'×1]  dims=16 top=3@1:3528.84 next=2  => 1" = 20' (Medium)  read 293 ms, total 313 ms
### grading-gilroy.pdf   pages=2
  p1: 36x24in  lines=53034 curvepieces=2336 runs=68  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 21 ms, total 21 ms
  p2: 36x24in  lines=38593 curvepieces=2552 runs=59  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 18 ms, total 18 ms
### grading-sanjose.pdf   pages=8
  p1: 36x24in  lines=151127 curvepieces=4064 runs=64  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 50 ms, total 51 ms
  p2: 36x24in  lines=186153 curvepieces=4116 runs=82  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 57 ms, total 57 ms
  p3: 36x24in  lines=58261 curvepieces=2056 runs=24  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 19 ms, total 20 ms
  p4: 36x24in  lines=74891 curvepieces=3656 runs=34  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 22 ms, total 22 ms
  p5: 36x24in  lines=52332 curvepieces=1336 runs=12  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 15 ms, total 16 ms
  p6: 36x24in  lines=56600 curvepieces=3100 runs=19  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 17 ms, total 17 ms
  p7: 36x24in  lines=54099 curvepieces=1008 runs=27  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 14 ms, total 15 ms
  p8: 36x24in  lines=39249 curvepieces=412 runs=21  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 10 ms, total 11 ms
### book-adu.pdf   pages=31
  p1: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p2: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p3: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p4: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p5: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p6: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p7: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p8: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p9: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p10: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p11: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p12: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p13: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p14: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p15: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p16: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p17: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p18: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p19: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p20: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p21: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p22: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p23: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p24: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p25: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p26: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p27: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p28: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p29: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p30: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p31: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
### book-2bed.pdf   pages=31
  p1: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p2: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p3: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p4: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p5: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p6: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p7: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p8: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p9: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p10: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p11: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p12: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p13: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p14: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p15: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p16: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p17: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p18: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p19: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p20: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p21: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p22: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p23: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p24: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p25: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p26: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p27: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p28: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p29: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p30: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
  p31: 8.5x11in  lines=0 curvepieces=0 runs=0 SCAN?  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 0 ms, total 0 ms
### zh-0.pdf   pages=1
  p1: 33.1x23.4in  lines=31129 curvepieces=0 runs=205  notes=[]  dims=21 top=18@1:199.97 next=1  => 1:200 (High)  read 19 ms, total 21 ms
### zh-1.pdf   pages=13
  p1: 33.1x23.4in  lines=37086 curvepieces=232 runs=195  notes=[]  dims=31 top=8@1:199.92 next=6  => no proposal (Low)  read 36 ms, total 37 ms
  p2: 33.1x23.4in  lines=47161 curvepieces=1628 runs=404  notes=[]  dims=24 top=4@1:1366.57 next=2  => no proposal (Low)  read 48 ms, total 50 ms
  p3: 33.1x23.4in  lines=25940 curvepieces=64 runs=338  notes=[]  dims=31 top=6@1:1366.56 next=3  => no proposal (Low)  read 25 ms, total 26 ms
  p4: 33.1x23.4in  lines=14674 curvepieces=80 runs=478  notes=[1:200×1]  dims=42 top=9@1:200.01 next=7  => 1:200 (Medium)  read 17 ms, total 20 ms
  p5: 33.1x23.4in  lines=12476 curvepieces=808 runs=386  notes=[]  dims=43 top=16@1:1317.76 next=5  => no proposal (Low)  read 14 ms, total 16 ms
  p6: 33.1x23.4in  lines=10701 curvepieces=152 runs=296  notes=[]  dims=30 top=17@1:200.06 next=10  => no proposal (Low)  read 11 ms, total 13 ms
  p7: 33.1x23.4in  lines=133258 curvepieces=472 runs=348  notes=[]  dims=47 top=35@1:200.01 next=4  => 1:200 (High)  read 166 ms, total 171 ms
  p8: 33.1x23.4in  lines=7641 curvepieces=120 runs=289  notes=[]  dims=53 top=24@1:200 next=9  => 1:200 (High)  read 9 ms, total 11 ms
  p9: 33.1x23.4in  lines=7379 curvepieces=80 runs=279  notes=[]  dims=52 top=36@1:200.01 next=3  => 1:200 (High)  read 9 ms, total 11 ms
  p10: 33.1x23.4in  lines=7134 curvepieces=88 runs=268  notes=[]  dims=54 top=39@1:200.03 next=3  => 1:200 (High)  read 8 ms, total 10 ms
  p11: 33.1x23.4in  lines=64828 curvepieces=532 runs=293  notes=[]  dims=53 top=36@1:200.04 next=3  => 1:200 (High)  read 70 ms, total 74 ms
  p12: 33.1x23.4in  lines=6662 curvepieces=168 runs=246  notes=[]  dims=50 top=13@1:199.96 next=5  => 1:200 (High)  read 8 ms, total 9 ms
  p13: 33.1x23.4in  lines=6677 curvepieces=1168 runs=233  notes=[]  dims=53 top=22@1:199.96 next=7  => 1:200 (High)  read 8 ms, total 10 ms
### zh-2.pdf   pages=8
  p1: 33.1x23.4in  lines=11965 curvepieces=48 runs=103  notes=[]  dims=72 top=61@1:149.98 next=2  => 1:150 (High)  read 11 ms, total 12 ms
  p2: 33.1x23.4in  lines=256568 curvepieces=768 runs=180  notes=[1:20×3]  dims=38 top=7@1:149.9 next=4  => 1:20 (Medium)  read 346 ms, total 355 ms
  p3: 33.1x23.4in  lines=19125 curvepieces=144 runs=122  notes=[]  dims=54 top=36@1:149.98 next=3  => 1:150 (High)  read 23 ms, total 24 ms
  p4: 33.1x23.4in  lines=37741 curvepieces=64 runs=159  notes=[]  dims=52 top=35@1:149.98 next=2  => 1:150 (High)  read 34 ms, total 36 ms
  p5: 33.1x23.4in  lines=38230 curvepieces=64 runs=157  notes=[]  dims=48 top=35@1:149.98 next=2  => 1:150 (High)  read 36 ms, total 38 ms
  p6: 33.1x23.4in  lines=138973 curvepieces=64 runs=132  notes=[]  dims=14 top=3@1:149.71 next=2  => no proposal (Low)  read 124 ms, total 128 ms
  p7: 33.1x23.4in  lines=27484 curvepieces=48 runs=89  notes=[]  dims=11 top=5@1:145.53 next=2  => no proposal (Low)  read 26 ms, total 27 ms
  p8: 33.1x23.4in  lines=27484 curvepieces=64 runs=94  notes=[]  dims=12 top=4@1:145.95 next=3  => no proposal (Low)  read 26 ms, total 27 ms
### zh-3.pdf   pages=1
  p1: 33.1x23.4in  lines=1252 curvepieces=672 runs=585  notes=[1:10×2]  dims=2 top=1@1:200.27 next=1  => 1:10 (Medium)  read 7 ms, total 8 ms
### zh-4.pdf   pages=7
  p1: 33.1x23.4in  lines=7449 curvepieces=48 runs=39  notes=[]  dims=6 top=3@1:199.62 next=3  => no proposal (Low)  read 7 ms, total 7 ms
  p2: 33.1x23.4in  lines=82319 curvepieces=48 runs=36  notes=[]  dims=6 top=5@1:199.98 next=1  => 1:200 (High)  read 71 ms, total 72 ms
  p3: 33.1x23.4in  lines=81411 curvepieces=72 runs=36  notes=[]  dims=6 top=5@1:199.98 next=1  => 1:200 (High)  read 64 ms, total 65 ms
  p4: 33.1x23.4in  lines=81054 curvepieces=48 runs=34  notes=[]  dims=6 top=5@1:199.98 next=1  => 1:200 (High)  read 63 ms, total 64 ms
  p5: 33.1x23.4in  lines=54545 curvepieces=48 runs=28  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 44 ms, total 44 ms
  p6: 33.1x23.4in  lines=54746 curvepieces=48 runs=28  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 44 ms, total 44 ms
  p7: 33.1x23.4in  lines=30551 curvepieces=48 runs=28  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 23 ms, total 23 ms
### zh-5.pdf   pages=6
  p1: 33.1x23.4in  lines=24869 curvepieces=136 runs=124  notes=[]  dims=6 top=3@1:200.06 next=2  => no proposal (Low)  read 26 ms, total 27 ms
  p2: 33.1x23.4in  lines=40815 curvepieces=136 runs=253  notes=[1:10×1]  dims=16 top=3@1:179.12 next=2  => 1:10 (Medium)  read 41 ms, total 42 ms
  p3: 33.1x23.4in  lines=45312 curvepieces=136 runs=171  notes=[]  dims=3 top=3@1:200.06 next=0  => 1:200 (Medium)  read 44 ms, total 44 ms
  p4: 33.1x23.4in  lines=40188 curvepieces=112 runs=152  notes=[]  dims=3 top=3@1:199.98 next=0  => 1:200 (Medium)  read 40 ms, total 40 ms
  p5: 33.1x23.4in  lines=29241 curvepieces=112 runs=140  notes=[]  dims=6 top=3@1:199.98 next=2  => no proposal (Low)  read 30 ms, total 30 ms
  p6: 33.1x23.4in  lines=24907 curvepieces=136 runs=124  notes=[]  dims=5 top=4@1:200.06 next=1  => 1:200 (Medium)  read 26 ms, total 26 ms
### zh-6.pdf   pages=8
  p1: 33.1x23.4in  lines=36660 curvepieces=0 runs=79  notes=[1:5×1]  dims=3 top=1@1:326.63 next=1  => 1:5 (Medium)  read 49 ms, total 49 ms
  p2: 33.1x23.4in  lines=115791 curvepieces=316 runs=237  notes=[1:5×1]  dims=16 top=1@1:246.91 next=1  => 1:5 (Medium)  read 139 ms, total 141 ms
  p3: 33.1x23.4in  lines=240692 curvepieces=412 runs=267  notes=[]  dims=23 top=2@1:284.88 next=2  => no proposal (Low)  read 318 ms, total 321 ms
  p4: 33.1x23.4in  lines=337098 curvepieces=708 runs=356  notes=[1:20×6]  dims=25 top=3@1:299.62 next=2  => 1:20 (Medium)  read 440 ms, total 445 ms
  p5: 33.1x23.4in  lines=332589 curvepieces=328 runs=296  notes=[]  dims=26 top=3@1:299.62 next=2  => no proposal (Low)  read 386 ms, total 390 ms
  p6: 33.1x23.4in  lines=326501 curvepieces=280 runs=292  notes=[]  dims=26 top=3@1:299.62 next=2  => no proposal (Low)  read 398 ms, total 403 ms
  p7: 33.1x23.4in  lines=319182 curvepieces=352 runs=294  notes=[]  dims=25 top=3@1:299.62 next=2  => no proposal (Low)  read 378 ms, total 382 ms
  p8: 33.1x23.4in  lines=208708 curvepieces=268 runs=221  notes=[]  dims=25 top=3@1:299.62 next=2  => no proposal (Low)  read 231 ms, total 235 ms
### sheet_01.pdf   pages=1
  p1: 36x24in  lines=15246 curvepieces=0 runs=286  notes=[]  dims=156 top=22@1:4611.06 next=8  => no proposal (Low)  read 14 ms, total 18 ms
### sheet_02.pdf   pages=1
  p1: 11.7x7.6in  lines=18269 curvepieces=2108 runs=133  notes=[]  dims=12 top=4@1:177.95 next=2  => no proposal (Low)  read 9 ms, total 10 ms
### sheet_03.pdf   pages=1
  p1: 16.5x11.7in  lines=5466 curvepieces=0 runs=177  notes=[]  dims=24 top=8@1:93.19 next=2  => no proposal (Low)  read 5 ms, total 6 ms
### sheet_04.pdf   pages=1
  p1: 36x24in  lines=34055 curvepieces=10876 runs=90  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 30 ms, total 30 ms
### sheet_05.pdf   pages=1
  p1: 36x24in  lines=41763 curvepieces=144 runs=206  notes=[]  dims=70 top=15@1:48.04 next=13  => no proposal (Low)  read 34 ms, total 40 ms
### sheet_06.pdf   pages=1
  p1: 36x24in  lines=17053 curvepieces=788 runs=17  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 7 ms, total 7 ms
### sheet_07.pdf   pages=1
  p1: 42x30in  lines=11148 curvepieces=452 runs=111  notes=[]  dims=4 top=2@1:158.44 next=1  => no proposal (Low)  read 9 ms, total 9 ms
### sheet_08.pdf   pages=1
  p1: 36x24in  lines=21649 curvepieces=524 runs=231  notes=[]  dims=99 top=38@1:48.04 next=5  => 1/4" = 1'-0" (High)  read 19 ms, total 22 ms
### sheet_09.pdf   pages=1
  p1: 42x30in  lines=87258 curvepieces=46100 runs=790  notes=[]  dims=329 top=47@1:63.44 next=30  => no proposal (Low)  read 66 ms, total 88 ms
### sheet_10.pdf   pages=1
  p1: 42x30in  lines=36650 curvepieces=976 runs=267  notes=[1 1/2" = 1'-0"×1]  dims=0 top=0@1:0 next=0  => 1 1/2" = 1'-0" (Medium)  read 28 ms, total 29 ms
### sheet_11.pdf   pages=1
  p1: 33.1x23.4in  lines=348685 curvepieces=32468 runs=207  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 330 ms, total 330 ms
### sheet_12.pdf   pages=1
  p1: 33.1x23.4in  lines=358060 curvepieces=35440 runs=205  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 320 ms, total 320 ms
### sheet_13.pdf   pages=1
  p1: 48x36in  lines=39944 curvepieces=2514 runs=853  notes=[1:50×1]  dims=156 top=40@1:49.97 next=18  => 1:50 (High)  read 33 ms, total 45 ms
### sheet_14.pdf   pages=1
  p1: 42x30in  lines=19815 curvepieces=6704 runs=24  notes=[]  dims=0 top=0@1:0 next=0  => no proposal (Low)  read 17 ms, total 17 ms
### sheet_15.pdf   pages=1
  p1: 42x30in  lines=63927 curvepieces=944 runs=280  notes=[]  dims=38 top=9@1:75.11 next=4  => 1:75 (High)  read 45 ms, total 47 ms
```
