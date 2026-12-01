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
{{tool}} {{version}} gives an agent fast pictures of a webcam.
This page holds the whole basic workflow, **glance, then focus**: look
at the whole frame small and with a grid, then ask for only the part
that matters. Below, `<n>` is the camera number.

1. **List the cameras.** `{{tool}} cameras` prints every camera with its
   number and best format, and exits 0 when there is none. Use that number as
   `<n>`. It is the position in the list and can change; the `Id` or the
   name also select a camera.
2. **Start the daemon.** Opening a camera takes several seconds, so keep
   the cameras open with `{{tool}} start`. The daemon opens no camera by
   itself: the **first `snap` of a camera opens it**, which takes several
   seconds, and every `snap` after that is almost instant. To pay the
   start-up now instead, run `{{tool}} open --camera <n>` after `start`;
   it waits until the camera delivers. The daemon stays until you `stop`
   it.
3. **Glance.** Save the whole frame, small, with the labeled grid on it:

   ```text
   {{tool}} snap --camera <n> --output overview.png --max-size 640 --grid
   ```

   It prints a result line such as
   `Saved overview.png (640x360) from Webcam; frame 3840x2160, region 0,0,3840,2160`:
   the size of the saved picture, the size of the full frame, and the part
   of the frame that the picture shows. Look at overview.png and pick the
   cells that matter. The grid has 8 columns (`A` to `H`) and 6 rows (`1`
   to `6`), with `A1` at the top left.
4. **Focus.** Save only those cells, here the block `C3` to `D4`, at full
   resolution:

   ```text
   {{tool}} snap --camera <n> --output detail.png --cell C3:D4
   ```

   It prints
   `Saved detail.png (960x720) from Webcam; frame 3840x2160, region 960,720,960,720`.
5. **Stop.** `{{tool}} stop` closes the cameras and ends the daemon. It is
   safe to run when none runs.

The steps are also in the script that [[#workflow]] prints.

Steps 3 and 4 can be one command: repeat `--output` (see [[snap-output]]).

**Without the daemon**, `snap` opens the camera itself and closes it
again, which takes a few seconds per picture:

```text
{{tool}} snap --camera <n> --output frame.png
```

**What size do I get?** `--output` is always required. With no region,
scale, or grid option, the picture is the whole capture frame, such as
3840x2160 on a 4K camera. `--cell`, `--region`, and
`--crop` without `--max-size` or `--scale` give full-resolution pixels. The
cells follow the full-frame grid: on 3840x2160 with the default 8x6 grid
every cell is 480x360 pixels, so `C3:E5`, three by three cells, is
1440x1080. Add `--max-size <px>` (the longer side) or `--scale <f>` to
shrink a picture; a picture is never enlarged. See [[snap-output]] for
regions, cells, the grid size, and the other options.

**Slow overviews?** The default capture is the highest resolution (such as
4K): full detail for `--cell` zooms, but every snap decodes the full
frame. Open the camera smaller, such as
`{{tool}} open --camera <n> --capture-width 1920 --capture-height 1080`,
for faster overviews and less zoom detail; see [[snap-output]].

**Sharing a machine.** The daemon is per user, so every agent that runs as
the same user shares one daemon and its cameras. Agents that share a
machine each set the environment variable `AGENTVISION_INSTANCE` to their
own name before `start`, and use the same value for every command. In
bash, that is `export AGENTVISION_INSTANCE=agent1`; in PowerShell, it is
`$env:AGENTVISION_INSTANCE = 'agent1'`. The `status` command prints the
instance name in use, `default` when the variable is not set. See
[[daemon]].

**Quote values with commas.** PowerShell splits an unquoted comma list
into separate arguments, so write `--crop "100,50,400,300"` and
`--region "0.25,0.25,0.5,0.5"` with quotes. Quotes are right in every
shell.

**Install it.** The tool needs the .NET 10 SDK or later. For one machine,
install it globally and run it as `{{tool}}`:

```bash
dotnet tool install -g DemaConsulting.AgentVision.Tool
```

For a repository or CI, install it as a local tool. Run the commands that
[[#install-local]] prints once, without `dotnet new tool-manifest` when
`.config/dotnet-tools.json` exists, and commit that file. In GitHub
Actions, copy the steps that [[#ci-steps]] prints. They set up .NET 10
with `actions/setup-dotnet`, run `dotnet tool restore`, and then run
`dotnet {{tool}}`.

**Check it.** The command that [[#version]] prints shows the version.
The command from [[#validate]] runs the built-in self-tests and exits
0 when all pass; see [[self-validation]]. [[cameras]] lists the cameras,
also when there is none, and [[snap]] has every snap option.
[[command-line]] lists every option and command.

Print any help topic with `{{tool}} help <topic>`, as in the command that
[[#topic]] prints. Add `--search <words>` to find a topic, and `--json`
to get any help answer as JSON.
