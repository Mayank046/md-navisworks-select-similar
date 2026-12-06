# MD Select Similar — user guide

**Author:** MD (Mayank Dholariya)  
**Needs:** Navisworks Manage or Simulate 2017–2027 (64-bit). Freedom not supported.

## Install

1. Close Navisworks.
2. Run `MD_Navisworks_SelectSimilar_NoAdmin_Setup_v1.0.3.exe` (no administrator rights needed), or extract the portable zip and double-click `install.cmd`.
3. Start Navisworks.
4. Open Navisworks → the **MD Select Similar** ribbon tab → **MD Select Similar** (toggle the dock panel).

## Bare-NWD support schedule workflow

1. Open your NWD (attributes optional — geometry alone is enough).
2. Select **one** typical support (e.g. a primary shoe / clamp).
3. On the **Select Similar** card:
   - Set **Tolerance** (default 2%; raise if fillets/LOD differ, lower if too many false hits).
   - Optionally tick **Within current selection only** on huge models.
   - Click **Select Similar**. Status shows `Matched N of M items`.
4. Optional: type a set name → **Save Selection Set** (stored under folder **MD Select Similar**).
5. On **Support tag**:
   - Enter **Family** (Shoe, Guide, Spring, Clamp…).
   - Click **Mark Primary** or **Mark Secondary** (writes MD properties: `SupportType`, `SupportFamily`).
6. Repeat for other support families / secondary types.
7. On **Schedule**: choose current selection or all MD-tagged → **Export Support Schedule…**
   - Sheets: `Support Schedule` (grouped with Count) and `Instances` (every item).
   - Default file: `Support_Schedule_YYYYMMDD.xlsx`.

## What “similar” means

Matching uses each item’s axis-aligned bounding box:

- Extents sorted **L ≥ W ≥ H** (so swapped axes / many rotations still match).
- Relative tolerance on L, W, H (and volume / aspect proxies).
- Optional soft preference for the same `ClassDisplayName` — **never required**.

This is **not** mesh tessellation or CAD feature recognition. Slightly different
details or LODs may need a looser tolerance.

## MD properties written

Category **MD**:

| Property | Values |
|----------|--------|
| SupportType | Primary / Secondary / (cleared) |
| SupportFamily | text you typed |
| SupportMark | left blank for schedule auto-numbering (e.g. SHOE-001) |

An in-session list also keeps tags if a COM write fails on some items.

## Log

`%APPDATA%\MDSelectSimilar\mdselectsimilar.log`
