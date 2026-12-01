package AgentVisionTool {
    public import AgentVisionTool_Program::*;
    public import AgentVisionTool_CamerasCommand::*;
    public import AgentVisionTool_SnapCommand::*;
    public import AgentVisionTool_CliSubsystem::*;
    public import AgentVisionTool_DaemonCommandsSubsystem::*;
    public import AgentVisionTool_SelfTestSubsystem::*;
    public import AgentVisionTool_UtilitiesSubsystem::*;
    private import OtsDependencies::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * AgentVisionTool is the .NET command-line application (command agentvision) that
     * exposes AgentVision, low-latency webcam capture for AI agents, from the command
     * line. It is a thin front-end only: argument parsing, console and log output, exit
     * codes, built-in help, self-validation, and starting its own process as the background
     * daemon host (the DaemonCommands subsystem). All camera logic belongs in the
     * AgentVisionCore library.
     */

    part def AgentVisionToolSystem {
        doc /* The AgentVisionTool system as a whole: the thin command-line front-end. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/IntegrationTests.cs");
            designFiles = ("docs/design/agent-vision-tool.md");
            verificationFiles = ("docs/verification/agent-vision-tool.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool.yaml");
        }

        part program : Program;
        part camerasCommand : CamerasCommand;
        part snapCommand : SnapCommand;
        part cli : CliSubsystem;
        part daemonCommands : DaemonCommandsSubsystem;
        part selfTest : SelfTestSubsystem;
        part utilities : UtilitiesSubsystem;

        // Runtime OTS dependency: HelpCards ships as a package dependency of the tool and serves the built-in help.
        part helpCards : HelpCards;

        // Runtime OTS dependency: TestResults ships as a package dependency of the tool and carries the self-validation results.
        part testResults : TestResults;
    }

    // The tool is a thin front-end for the AgentVisionCore library, which never depends on the tool.
    dependency AgentVisionToolUsesAgentVisionCore from AgentVisionToolSystem to AgentVisionCore::AgentVisionCoreSystem;
}
