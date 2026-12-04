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
  - name: several-views
    kind: snippet
    language: shell
    save-as: several-views.sh
    description: Take an overview and a detail from one frame in one command. Needs a camera.
    content: '{{tool}} snap --camera 1 --output overview.png --max-size 640 --grid --output dresser.png --cell A3:C5'
  - name: all-cameras
    kind: snippet
    language: shell
    save-as: all-cameras.sh
    description: Compose every camera into one labeled picture. Needs the cameras.
    content: '{{tool}} snap --camera all --output room.png --max-size 1280'
  - name: option-before-output
    kind: command
    language: shell
    description: An option that shapes one picture must follow the --output it belongs to. Exits 1.
    content: '{{tool}} snap --camera 0 --cell C3 --output frame.png'
    exit: 1
    expect: 'must come after the --output'
---
Glance, then focus: save the whole frame small with a labeled grid, then save
only the cells that matter.

```shell
{{tool}} snap --camera 1 --output glance.png --max-size 640 --grid
{{tool}} snap --camera 1 --output focus.png --cell C3:D4 --max-size 800
```

The first command saves the whole frame at most 640 pixels on its longer side,
with grid lines and cell names such as C3 drawn on it. The second saves just
cells C3 to D4, at most 800 pixels. The grid always covers the full frame, so a
cell has the same name in both pictures.

## What size do I get?

- `--output` is always required: it names a file to write. With no region,
  scale, or grid option, the picture is the whole capture frame at full
  resolution, such as 3840x2160 on a 4K camera.
- --cell, --region, and --crop without --max-size or --scale return
  full-resolution pixels of that part of the frame.
- Cells follow the full-frame grid, not the picture. With the default 8x6 grid
  on a 3840x2160 frame every cell is 3840/8 by 2160/6 = 480x360 pixels, so C3 is
  480x360, C3:D4 is 960x720, and C3:E5 (3x3 cells) is 1440x1080
  ([[#full-resolution]]).
- --max-size PX or --scale F shrinks the result; a picture is never enlarged.

The steps always run in the same order: select the region, scale it, then draw
the grid.

## Capture resolution trade-off

The default capture is the highest resolution that offers 15 frames per second,
such as 4K: full detail for zooms, but every snap decodes the full frame, which
takes up to about a second at 4K. A lower capture size makes every snap faster,
at the cost of zoom detail. The capture size is decided when the camera is
opened, by open or by the first snap of a camera (more in [[open]]):

```shell
{{tool}} open --camera N --capture-width 1920 --capture-height 1080
```

## Grid size and regions

--grid-size CxR (up to 26x26, default 8x6) sets the grid ([[#grid-size]]); use
the same size for the glance and the focus. PowerShell splits an unquoted comma
list into separate arguments, so quote --crop (pixels) and --region (fractions)
([[#region]]).

The line that snap prints for each output names the size of the saved picture,
the size of the full frame, and the part of the frame that the picture shows,
written the way --crop takes it; a snap that opens the camera adds
"; camera opened for this snap":

```text
Saved focus.png (480x360) from Webcam; frame 1920x1080, region 480,360,480,360
```

## Several pictures, one frame

Repeat --output. The options --crop, --region, --cell, --max-size, --scale,
--grid, and --grid-size after an --output apply to that picture only
([[#several-views]]):

```shell
{{tool}} snap --camera 1 --output overview.png --max-size 640 --grid --output dresser.png --cell A3:C5
```

All files come from the same captured frame of the camera (at most 16, with different names).
--camera, the capture options, and --json are global: give each once, anywhere.
A picture option before the first --output is an error
([[#option-before-output]]).

## All cameras

`--camera all` composes the latest frame of every camera into one picture, each
tile labeled with its number and name ([[#all-cameras]]). --max-size and --scale
shape the whole picture (default: longer side at most 1920); a region or grid is
refused. With the daemon it uses the cameras open in it, and no open camera is
an error; without the daemon, it opens every camera in turn.

## Errors

At most one of --crop, --region, and --cell, and at most one of --max-size and
--scale, may be given ([[#two-regions]] and [[#two-scales]]). A grid size
without --grid or --cell is an error ([[#grid-size-alone]]), and so is a cell
outside the grid ([[#cell-outside]]). All are found before a camera is touched.
