---
title: Getting started
summary: The basic workflow, glance then focus, plus install and check.
aliases:
  - quickstart
  - examples
tags:
  - tutorial
order: 1
see-also:
  - snap-output
  - daemon
  - command-line
examples:
  - name: workflow
    kind: snippet
    language: shell
    save-as: workflow.sh
    description: List the cameras, glance at camera 0, focus on cells C3 to D4, and stop. Needs a camera.
    content: |
      {{tool}} cameras
      {{tool}} start
      {{tool}} snap --camera 0 --output overview.png --max-size 640 --grid
      {{tool}} snap --camera 0 --output detail.png --cell C3:D4
      {{tool}} stop
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.AgentVision.Tool
  - name: ci-steps
    kind: snippet
    language: yaml
    save-as: ci-steps.yaml
    description: GitHub Actions steps that set up .NET and run the tool.
    content: |
      - name: Check out the repository
        uses: actions/checkout@v4
      - name: Set up .NET 10
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.x
      - name: Restore the local .NET tools
        run: dotnet tool restore
      - name: Run {{tool}}
        run: dotnet {{tool}} --log {{tool}}.log
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: validate
    kind: command
    language: shell
    description: Run the built-in self-tests. Exits 0 when every test passes.
    content: '{{tool}} --validate'
    expect: 'Failed: 0'
  - name: topic
    kind: command
    language: shell
    description: Print a help topic, here the list of options.
    content: '{{tool}} help command-line'
    expect: '--validate'
---
{{tool}} {{version}} gives an agent fast pictures of a webcam. The basic
workflow is glance, then focus: save the whole frame small with a labeled grid,
then save only the cells that matter. N is the camera number that
`{{tool}} cameras` prints:

```shell
{{tool}} cameras
{{tool}} start
{{tool}} snap --camera N --output overview.png --max-size 640 --grid
{{tool}} snap --camera N --output detail.png --cell C3:D4
{{tool}} stop
```

(as a script: [[#workflow]])

## Step by step

1. List the cameras. `{{tool}} cameras` prints every camera with its number
   and best format, and exits 0 also when there is none. The number is the
   position in the list and can change; the `Id` or the name also select a
   camera.
2. Start the daemon. Opening a camera takes several seconds, so
   `{{tool}} start` keeps the cameras open. The daemon opens no camera by
   itself: the first snap of a camera opens it, which takes several seconds,
   and every snap after that is almost instant. To pay the start-up now
   instead, run `{{tool}} open --camera N` after start; it waits until the
   camera delivers. The daemon runs until you stop it.
3. Glance. The first snap saves the whole frame, at most 640 pixels on its
   longer side, with the labeled grid on it. It is the first snap of the camera,
   so it opens the camera and prints a result line such as:

   ```text
   Saved overview.png (640x360) from Webcam; frame 3840x2160, region 0,0,3840,2160; camera opened for this snap
   ```

   That is the size of the saved picture, the size of the full frame, the part
   of the frame that the picture shows, and that this snap opened the camera;
   after open, the line ends with the region. Look at overview.png and pick
   the cells that matter. The grid has 8 columns (A to H) and 6 rows (1 to 6),
   with A1 at the top left.
4. Focus. The second snap saves only the block of cells C3 to D4, at full
   resolution. The camera is open now, so it prints:

   ```text
   Saved detail.png (960x720) from Webcam; frame 3840x2160, region 960,720,960,720
   ```

5. Stop. `{{tool}} stop` closes the cameras and ends the daemon. It is safe to
   run when no daemon runs.

Steps 3 and 4 can be one command: repeat --output (more in [[snap-output]]).

Without the daemon, snap opens the camera itself and closes it again, which
takes a few seconds for each picture:

```shell
{{tool}} snap --camera N --output frame.png
```

## What size do I get?

`--output` is always required. With no region, scale, or grid option, the
picture is the whole capture frame, such as 3840x2160 on a 4K camera.
--cell, --region, and --crop without --max-size or --scale give full-resolution
pixels, and a picture is never enlarged (cell sizes, regions, the grid size, and
a smaller capture for faster overviews: [[snap-output]]).

## Sharing a machine and quoting

The daemon is per user. Agents that share a machine each set the environment
variable AGENTVISION_INSTANCE to their own name before start, and keep the same
value for every command (more in [[daemon]]).

Quote a value with commas, as in `--crop "100,50,400,300"`: PowerShell splits
an unquoted comma list into separate arguments.

## Check the tool

```shell
{{tool}} --version
{{tool}} --validate
```

The first command prints the version. The second runs the built-in self-tests
and exits 0 when all pass (more in [[self-validation]]; every option and
command: [[command-line]]).

Print any help topic with `{{tool}} help TOPIC`, such as
`{{tool}} help command-line`. Add --search WORDS to find a topic, and --json to
get any help answer as JSON.

## Install

The tool needs the .NET 10 SDK or later. For one machine, install it globally:

```shell
dotnet tool install -g DemaConsulting.AgentVision.Tool
```

It then runs as {{tool}}. Every {{tool}} command in this help, in all topics and
examples, is in this global form, except the CI steps below.

For a repository or CI, install it as a local tool once, and commit
.config/dotnet-tools.json. Skip the first command when that file exists:

```shell
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.AgentVision.Tool
```

A local tool runs as `dotnet {{tool}}`, so put dotnet before every other
{{tool}} command in this help. In GitHub Actions, set up .NET 10 with
actions/setup-dotnet, run `dotnet tool restore`, and then run
`dotnet {{tool}}` (steps: [[#ci-steps]]).
