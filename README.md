# ![AgentVision: Low-latency webcam capture for AI agents][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet][badge-nuget]][link-nuget]
[![NuGet][badge-nuget-core]][link-nuget-core]

AgentVision gives AI agents fast access to webcams. It keeps cameras open ("hot") so that frames can be captured,
cropped, scaled, and saved with almost no delay, using [FlashCap][link-flashcap] and
[DemaConsulting.CanvasNet][link-canvasnet]. It is delivered as the `DemaConsulting.AgentVision.Core` .NET library and
the `DemaConsulting.AgentVision.Tool` .NET tool (command `agentvision`), which is a thin command-line front-end for the
library.

**Status**: under active development. Both packages can already list cameras, save pictures (whole or in part, scaled
down, with a labeled grid), and keep cameras open; the tool reaches the hot cameras through a background daemon.

The workflow below shows how an AI agent uses it: the agent runs `agentvision` commands, the daemon holds the cameras
hot, and each picture comes back to the agent as an image file.

![Workflow: an AI agent runs agentvision commands, the commands talk through a per-user pipe to a daemon that keeps
the cameras open, the daemon writes PNG, JPEG, or BMP image files, and the agent opens the files and looks at the
pictures][workflow]

## Features

AgentVision provides:

- 📷 **Camera Listing**: Lists each physical camera once, with its formats; opening a camera then picks the best backend
- 🔥 **Hot Cameras**: A background daemon keeps opened cameras hot, so after the first snap each picture is a read of
  the newest frame
- 🔍 **Glance, Then Focus**: Takes a small overview with a labeled grid, then crops cells or regions that keep full
  resolution unless you scale them
- 🖼️ **Several Pictures per Frame**: Saves an overview and details from one frame in a single command
- 🧩 **All Cameras in One Picture**: Composes every camera into one labeled picture
- 🌑 **Dark-Picture Warning**: Flags pictures that are too dark, for example behind a closed privacy shutter
- 🤖 **JSON Output**: `--json` writes exactly one JSON object per command, for programs that drive the tool
- 📦 **Reusable Library**: Opens cameras, takes snapshots, and edits and saves frames from any .NET application
- ✅ **Self-Validation**: Built-in validation tests with TRX and JUnit output
- ❓ **Built-in Help**: `agentvision help` serves help topics with runnable examples, search, and JSON output for AI
  agents ([DemaConsulting.HelpCards][link-helpcards])
- 🖥️ **Multi-Platform Support**: Builds and runs on Windows and Linux
- ⚙️ **Multi-Runtime Support**: Targets .NET 10 and 11
- 🔁 **Comprehensive CI/CD**: GitHub Actions workflows for quality checks, builds, and tests
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]
- 📚 **Documentation Tooling**: Automates build notes, user guide, and compliance reports

## Installation

Install the tool globally using the .NET CLI (installing requires the [.NET SDK][dotnet-download]):

```bash
dotnet tool install -g DemaConsulting.AgentVision.Tool
```

Add the reusable library to a project with:

```bash
dotnet add package DemaConsulting.AgentVision.Core
```

## Tool Quick Start

```bash
# List the built-in help topics, then the cameras of this machine (<n> below is the camera number it shows)
agentvision help
agentvision cameras

# Start the background daemon that keeps opened cameras hot, then pre-warm camera <n> (otherwise its first snap opens it)
agentvision start
agentvision open --camera <n>

# Glance at the whole frame, small and with a labeled grid, then focus on cells C3 to D4 (a crop keeps full
# resolution unless scaled; here it is scaled down to 800), both from one frame
agentvision snap --camera <n> --output glance.png --max-size 640 --grid --output focus.png --cell C3:D4 --max-size 800

# Close the cameras and end the daemon
agentvision stop
```

Without a daemon, `agentvision snap` opens the camera itself, which is slower.

## Library Quick Start

Open a camera once, keep it hot, and save an overview and a detail of one frame:

```csharp
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Imaging;

// Opening is the slow step: do it once and keep the session for as long as pictures may be wanted.
// The camera is an index, a name, or an Id from CameraEnumerator.Enumerate (the numbers that `agentvision cameras` shows)
using var session = new CameraOpener().Open("0", new CameraOpenOptions { Width = 1920, Height = 1080 });

// Every snapshot after the first one is almost free: it returns the latest frame
var frame = session.Snapshot();
Console.WriteLine($"Frame {frame.Sequence}: {frame.EncodedData.Length} bytes");

// SaveAll decodes the frame once and writes every picture; the extension chooses the format (png, jpg, jpeg, or bmp)
var saved = frame.SaveAll(
[
    ("overview.png", new ImageOutputOptions { Scale = ImageScale.FromMaxSize(640), ShowGrid = true }),
    ("detail.png", new ImageOutputOptions { Region = ImageRegion.FromCells("A3:C5") })
]);
Console.WriteLine(saved[0].IsDark ? "Very dark picture." : $"Saved {saved[0].Width}x{saved[0].Height}.");
```

Failures are reported with documented exceptions that derive from `CameraException`, and disposing the session stops
the camera.

## More Information

The [User Guide][link-guide] covers everything else:

- [Listing Cameras][link-guide-cameras], [Saving a Picture][link-guide-snap], and
  [Glance, Then Focus][link-guide-glance]
- [Running the Daemon][link-guide-daemon], its [Security Model][link-guide-security], and
  [Camera Quirks][link-guide-quirks]
- [Capturing Frames with the Library][link-guide-library] and [Troubleshooting Pictures][link-guide-pictures]
- [Command-Line Options][link-guide-options], [JSON Output][link-guide-json], and [Error Handling][link-guide-errors]
- [Built-in Help][link-guide-help] and [Self-Validation][link-guide-validation]

See also [CONTRIBUTING.md][link-contributing] for how to report bugs, suggest features, run the hardware tests, and
submit pull requests, and the [releases][link-releases] and the NuGet packages ([tool][link-nuget],
[library][link-nuget-core]) for downloads.

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/AgentVision?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/AgentVision?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/AgentVision?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/AgentVision?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/AgentVision/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_AgentVision&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_AgentVision&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.AgentVision.Tool?style=plastic
[badge-nuget-core]: https://img.shields.io/nuget/v/DemaConsulting.AgentVision.Core?style=plastic

<!-- Link References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/AgentVision/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/AgentVision/main/docs/images/workflow.png
[link-forks]: https://github.com/demaconsulting/AgentVision/network/members
[link-stars]: https://github.com/demaconsulting/AgentVision/stargazers
[link-contributors]: https://github.com/demaconsulting/AgentVision/graphs/contributors
[link-license]: https://github.com/demaconsulting/AgentVision/blob/main/LICENSE
[link-contributing]: https://github.com/demaconsulting/AgentVision/blob/main/CONTRIBUTING.md
[link-build]: https://github.com/demaconsulting/AgentVision/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_AgentVision
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_AgentVision
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.AgentVision.Tool
[link-nuget-core]: https://www.nuget.org/packages/DemaConsulting.AgentVision.Core
[link-releases]: https://github.com/demaconsulting/AgentVision/releases
[link-flashcap]: https://github.com/kekyo/FlashCap
[link-canvasnet]: https://github.com/demaconsulting/CanvasNet
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-helpcards]: https://www.nuget.org/packages/DemaConsulting.HelpCards
[dotnet-download]: https://dotnet.microsoft.com/download
[link-guide]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md
[link-guide-cameras]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#listing-cameras
[link-guide-snap]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#saving-a-picture
[link-guide-glance]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#glance-then-focus
[link-guide-daemon]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#running-the-daemon
[link-guide-security]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#security-model
[link-guide-quirks]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#camera-quirks
[link-guide-library]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#capturing-frames-with-the-library
[link-guide-pictures]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#troubleshooting-pictures
[link-guide-options]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-json]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#json-output
[link-guide-errors]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#error-handling
[link-guide-help]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/AgentVision/blob/main/docs/user_guide/introduction.md#self-validation
