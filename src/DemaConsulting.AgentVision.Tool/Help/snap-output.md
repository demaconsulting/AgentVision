---
title: Region, scale, and grid
summary: Glance at the whole frame with a grid, then focus on the cells that matter.
aliases:
  - grid
  - cell
  - glance
  - focus
  - scale
  - region
tags:
  - tutorial
order: 4
see-also:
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
  - name: region
    kind: snippet
    language: shell
    save-as: region.sh
    description: Keep the middle half of the frame, as fractions of its size, at half the size. Needs a camera.
    content: '{{tool}} snap --camera 0 --output middle.png --region 0.25,0.25,0.5,0.5 --scale 0.5'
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
A large frame costs time and tokens that a first look does not need. Look at
the whole frame first, small and with a grid, and then ask for only the part
that matters: **glance, then focus**. The command that [[#glance]] prints
saves the whole frame at most 640 pixels wide, with grid lines and cell names
such as `C3` drawn on it. Then the command that [[#focus]] prints saves just
cells `C3` to `D4`. The grid always covers the full frame, so a cell has the
same name and the same pixels in both pictures.

| Option | Meaning |
| --- | --- |
| `--crop <x,y,w,h>` | Keep this region, in pixels of the full frame. |
| `--region <x,y,w,h>` | Keep this region as fractions of the frame, 0 to 1. |
| `--cell <c>[:<c>]` | Keep one cell such as `C3`, or the block between two corners. |
| `--max-size <px>` | Shrink so that the longer side is at most this many pixels, 1 to 8192. |
| `--scale <f>` | Shrink both sides by this factor, above 0 and at most 1. |
| `--grid` | Draw the grid lines and cell names over the picture. |
| `--grid-size <c>x<r>` | Grid size, up to 26x26; default `8x6`. Needs `--grid` or `--cell`. |

**Order.** The steps always run in the same order: select the region, scale
it, then draw the grid. At most one of `--crop`, `--region`, and `--cell`, and
at most one of `--max-size` and `--scale`, may be given
([[#two-regions]] and
[[#two-scales]] show the errors). A picture is never
enlarged: a scale that would not make it smaller leaves it as it is.

**Cells.** Columns are letters from `A` at the left, rows are numbers from `1`
at the top, so `C3` is the third column in the third row. Either corner order
works in `C3:D4`, and letters may be lower case. A cell outside the grid is an
error, as the command that [[#cell-outside]] prints shows. `--grid-size` sets
the grid that the names refer to, as the command that [[#grid-size]] prints
shows, so use the same size for the glance and the focus.

**Result line.** The line that `snap` prints names the size of the saved
picture, the size of the full frame, and the region of the frame that the
picture shows, in pixels, such as
`Saved focus.png (480x360) from Webcam; frame 1920x1080, region 480,360,480,360`.
The region is written the way `--crop` takes it, so a crop of it reproduces the
same part of the frame. The options work the same with and without the daemon;
see [[snap]] and [[daemon]].
