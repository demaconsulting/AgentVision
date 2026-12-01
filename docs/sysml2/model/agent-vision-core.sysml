package AgentVisionCore {
    public import AgentVisionCore_CamerasSubsystem::*;
    public import AgentVisionCore_CaptureSubsystem::*;
    public import AgentVisionCore_ImagingSubsystem::*;
    public import AgentVisionCore_DaemonSubsystem::*;
    private import OtsDependencies::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * AgentVisionCore is the DemaConsulting.AgentVision.Core .NET library. It owns ALL camera
     * logic and is distributed as a NuGet package. It is consumed by the agentvision
     * command-line tool (a thin front-end) and by any other .NET application, and never depends
     * on the tool. The library enumerates cameras and streams them (the Cameras subsystem), keeps
     * cameras open so that frames can be read with almost no delay (the Capture subsystem),
     * decodes, crops, scales, grids, and saves pictures (the Imaging subsystem), and runs the background daemon
     * that keeps cameras open for other processes, with its protocol and client (the Daemon
     * subsystem); further camera capabilities are added as subsystems and units with their own
     * requirements, design, and verification.
     */

    part def AgentVisionCoreSystem {
        doc /* The DemaConsulting.AgentVision.Core library system as a whole: the home of all camera logic. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.AgentVision.Core.Tests/AgentVisionCoreTests.cs",
                "test/DemaConsulting.AgentVision.Core.Tests/Documentation/NamespaceExampleTests.cs"
            );
            designFiles = ("docs/design/agent-vision-core.md");
            verificationFiles = ("docs/verification/agent-vision-core.md");
            requirementFiles = ("docs/reqstream/agent-vision-core.yaml");
        }

        part cameras : CamerasSubsystem;
        part capture : CaptureSubsystem;
        part imaging : ImagingSubsystem;
        part daemon : DaemonSubsystem;

        // Runtime OTS dependencies: they ship as package dependencies of the library.
        part flashCap : FlashCap;
        part canvasNet : CanvasNet;
    }
}
