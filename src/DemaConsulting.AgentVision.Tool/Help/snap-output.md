---
title: Region, scale, and grid
summary: Glance with a grid, then focus on cells; the size you get.
aliases:
  - grid
  - cell
  - glance
  - focus
  - scale
  - region
  - size
tags:
  - tutorial
order: 4
see-also:
  - getting-started
  - snap
  - open
  - daemon
examples:
  - name: glance
    kind: snippet
    language: shell
    save-as: glance.sh
    description: Take a small picture of the whole frame with the labeled grid on it. Needs a camera.
    content: '{{tool}} snap --camera 1 --output glance.png --max-size 640 --grid'
  - name: focus
    kind: snippet
    language: shell
    save-as: focus.sh
    description: Then take a picture of cells C3 to D4 only, at most 800 pixels on the long side. Needs a camera.
    content: '{{tool}} snap --camera 1 --output focus.png --cell C3:D4 --max-size 800'
  - name: full-resolution
    kind: snippet
    language: shell
    save-as: full-resolution.sh
    description: Take cells C3 to E5 at full resolution, which is 1440x1080 on a 3840x2160 frame. Needs a camera.
    content: '{{tool}} snap --camera 1 --output block.png --cell C3:E5'
  - name: region
    kind: snippet
    language: shell
    save-as: region.sh
    description: Keep the middle half of the frame, as fractions of its size, at half the size. Needs a camera.
    content: '{{tool}} snap --camera 0 --output middle.png --region "0.25,0.25,0.5,0.5" --scale 0.5'
  - name: grid-size
    kind: snippet
    language: shell
    save-as: grid-size.sh
    description: Use a coarser grid of 4 columns and 3 rows. Needs a camera.
    content: '{{tool}} snap --camera 0 --output coarse.png --grid --grid-size 4x3'
  - name: two-regions
    kind: command
    language: shell
    description: A picture has one region, so the ways to name it cannot be combined. Exits 1.
    content: '{{tool}} snap --camera 0 --output frame.png --crop 0,0,10,10 --region 0,0,1,1'
    exit: 1
    expect: 'cannot be used together'
  - name: two-scales
    kind: command
    language: shell
    description: A picture is scaled one way only. Exits 1.
    content: '{{tool}} snap --camera 0 --output frame.png --max-size 640 --scale 0.5'
    exit: 1
    expect: 'cannot be used together'
  - name: grid-size-alone
    kind: command
    language: shell
    description: A grid size needs a grid or cells to apply to. Exits 1.
    content: '{{tool}} snap --camera 0 --output frame.png --grid-size 4x3'
    exit: 1
    expect: 'requires --grid or --cell'
  - name: cell-outside
    kind: command
    language: shell
    description: A cell must exist in the grid, which is 8 by 6 unless set. Exits 1, and no camera is touched.
    content: '{{tool}} snap --camera 0 --output frame.png --cell I9'
    exit: 1
    expect: 'does not exist'
---
**What size do I get?** A large frame costs time and tokens that a first look does not need, so know what a command
returns:

- `--output` is always required: it names the file to write. With no region, scale, or grid option, the
  picture is the whole capture frame at full resolution, such as 3840x2160 on a 4K camera.
- `--cell`, `--region`, and `--crop` **without `--max-size` or `--scale`** return **full-resolution pixels** of that
  part of the frame.
- Cells follow the **full-frame grid**, not the picture. With the default 8x6 grid on a 3840x2160 frame every cell is
  3840/8 by 2160/6 = 480x360 pixels, so `C3` is 480x360, `C3:D4` is 960x720, and `C3:E5` (3x3 cells) is 1440x1080, as
  the command that [[#full-resolution]] prints saves.
- `--max-size <px>` or `--scale <f>` shrinks the result; a picture is never enlarged.

**Capture resolution trade-off.** The default capture is the highest
resolution that offers 15 frames per second, such as 4K. That gives full
detail for `--cell` and `--region` zooms, but every snap, also a small
overview, decodes the **full frame**, which takes noticeably longer at 4K
(roughly up to a second, depending on the machine) than at 1080p. Opening
the camera at a lower capture size makes every snap, overviews included,
faster, at the cost of zoom detail: a cell then holds fewer pixels. The
capture size is decided when the camera is opened, so choose it with
`{{tool}} open --camera <n> --capture-width 1920 --capture-height 1080`, or
with the same options on the first snap of a camera (see [[open]]).

**Glance, then focus.** Look at the whole frame first, small and with a
grid, and then ask for only the part that matters. The command that
[[#glance]] prints saves the whole frame at most 640 pixels wide, with
grid lines and cell names such as `C3` drawn on it. Then the command that
[[#focus]] prints saves just cells `C3` to `D4`, shrunk to at most 800
pixels. The grid always covers the full frame, so a cell has the same
name and the same pixels in both pictures.

| Option | Meaning |
| --- | --- |
| `--cell <c>[:<c>]` | Keep one cell such as `C3`, or the block between two corners. |
| `--max-size <px>` | Shrink so that the longer side is at most this many pixels, 1 to 8192. |
| `--scale <f>` | Shrink both sides by this factor, above 0 and at most 1. |
| `--grid` | Draw the grid lines and cell names over the picture. |
| `--grid-size <c>x<r>` | Grid size, up to 26x26; default `8x6`. Needs `--grid` or `--cell`. |
| `--crop <x,y,w,h>` | Keep this region, in pixels of the full frame. |
| `--region <x,y,w,h>` | Keep this region as fractions of the frame, 0 to 1. |

**Quote the comma lists.** PowerShell splits an unquoted comma list into
separate arguments, so write `--crop "100,50,400,300"` and
`--region "0.25,0.25,0.5,0.5"` with quotes, as the command that
[[#region]] prints does. Quotes are right in every shell. A value that
arrives as a single number gets an error that says so.

**Cells.** Columns are letters from `A` at the left, rows are numbers from
`1` at the top, so `C3` is the third column in the third row. Either
corner order works in `C3:D4`, and letters may be lower case.
`--grid-size` sets the grid that the names refer to, as the command that
[[#grid-size]] prints shows, so use the same size for the glance and the
focus.

**Result line.** The line that `snap` prints names the size of the saved
picture, the size of the full frame, and the region of the frame that the
picture shows, in pixels, such as
`Saved focus.png (480x360) from Webcam; frame 1920x1080, region 480,360,480,360`.
The region is written the way `--crop` takes it, so a crop of it
reproduces the same part of the frame. The options work the same with and
without the daemon; see [[snap]] and [[daemon]].

**Order.** The steps always run in the same order: select the region,
scale it, then draw the grid.

**Errors.** At most one of `--crop`, `--region`, and `--cell`, and at
most one of `--max-size` and `--scale`, may be given; [[#two-regions]]
and [[#two-scales]] show the errors. A grid size without `--grid` or
`--cell` is an error ([[#grid-size-alone]]), and so is a cell outside the
grid ([[#cell-outside]]). All of them are found before a camera is
touched.
