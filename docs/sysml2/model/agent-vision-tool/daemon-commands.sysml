package AgentVisionTool_DaemonCommandsSubsystem {
    public import AgentVisionTool_StartCommand::*;
    public import AgentVisionTool_DaemonHostCommand::*;
    public import AgentVisionTool_DaemonControlCommands::*;
    private import SoftwareItemMetadata::*;

    part def DaemonCommandsSubsystem {
        doc /* The command-line front-end of the background daemon: the start command starts a detached copy of the tool and waits until it answers, the hidden daemon argument makes a process the daemon, and the stop, status, open, and close commands control a running daemon through the library's client. Process-level glue only; the daemon itself belongs to the AgentVisionCore library. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.AgentVision.Tool.Tests/DaemonCommands/DaemonCommandsSubsystemTests.cs",
                "test/DemaConsulting.AgentVision.Tool.Tests/Hardware/DaemonToolHardwareSmokeTests.cs"
            );
            designFiles = ("docs/design/agent-vision-tool/daemon-commands.md");
            verificationFiles = ("docs/verification/agent-vision-tool/daemon-commands.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/daemon-commands.yaml");
        }

        part startCommand : StartCommand;
        part daemonHostCommand : DaemonHostCommand;
        part daemonControlCommands : DaemonControlCommands;
    }
}
