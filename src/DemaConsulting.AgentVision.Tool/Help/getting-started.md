---
title: Getting started
summary: Install the tool, check that it works, and find the other topics.
aliases:
  - quickstart
  - examples
tags:
  - tutorial
order: 1
see-also:
  - command-line
  - cameras
  - snap
  - daemon
  - self-validation
examples:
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
  - name: cameras
    kind: command
    language: shell
    description: List the cameras of this machine. Exits 0, also when there is no camera.
    content: '{{tool}} cameras'
  - name: snap
    kind: snippet
    language: shell
    save-as: snap.sh
    description: Save one picture of the first camera to a file. Needs a camera.
    content: '{{tool}} snap --camera 0 --output frame.png'
  - name: daemon
    kind: snippet
    language: shell
    save-as: daemon.sh
    description: Keep a camera open for fast pictures, then stop. Needs a camera.
    content: |
      {{tool}} start
      {{tool}} snap --camera 0 --output first.png
      {{tool}} snap --camera 0 --output second.png
      {{tool}} stop
---
{{tool}} {{version}} is a .NET tool.
It reads and writes only the files that options name, apart from a temporary folder that `--validate` uses and
the small lock and log files of the daemon. It looks at the video capture devices of the machine when you run
`cameras`, and it switches a camera on for a moment when you run `snap`. The daemon, which you start yourself with
`start`, keeps cameras on until you `stop` it.

1. **Install it.** The tool needs the .NET 10 SDK or later. For a
   repository or CI, install it as a local tool. Run the commands
   that [[#install-local]] prints once, without
   `dotnet new tool-manifest` when `.config/dotnet-tools.json` exists, and
   commit that file. In GitHub Actions, copy the steps that
   [[#ci-steps]] prints. They set up .NET 10 with
   `actions/setup-dotnet`, run `dotnet tool restore`, and then run
   `dotnet {{tool}}`. For one machine, install it globally and run it
   as `{{tool}}`:

   ```bash
   dotnet tool install -g DemaConsulting.AgentVision.Tool
   ```

2. **Check it.** The command that [[#version]] prints shows the version.
   The command from [[#validate]] runs the built-in self-tests and exits 0
   when all pass; see [[self-validation]].
3. **Learn the options.** [[command-line]] lists every option and
   command. With no arguments, the tool prints a banner and one line
   that points to the usage text and the help topics.
4. **List your cameras.** The command that [[#cameras]] prints lists
   the cameras of the machine and the video formats each one
   supports. It exits 0 when there is no camera too; see [[cameras]].
5. **Save a picture.** The command that [[#snap]] prints saves one
   picture of a camera to a file. Use the index or the `Id` that `cameras`
   shows; see [[snap]] for cropping, the capture format, and the warm-up. By
   default a camera opens at its highest resolution that offers 15 frames per
   second or more; ask for less with `--capture-width` and `--capture-height`.
6. **Make it fast.** Opening a camera takes several seconds. The commands
   that [[#daemon]] prints start a background daemon that keeps the
   camera open, so that every later `snap` is almost instant, and then stop
   it. See [[daemon]] for the details and the camera quirks.

Print any help topic with `{{tool}} help <topic>`, as in the command that
[[#topic]] prints. Add `--search <words>` to find a topic, and `--json` to
get any help answer as JSON.
