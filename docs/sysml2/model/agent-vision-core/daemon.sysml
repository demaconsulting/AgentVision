package AgentVisionCore_DaemonSubsystem {
    public import AgentVisionCore_DaemonEndpoint::*;
    public import AgentVisionCore_DaemonProtocol::*;
    public import AgentVisionCore_CameraRegistry::*;
    public import AgentVisionCore_DaemonRequestHandler::*;
    public import AgentVisionCore_DaemonServer::*;
    public import AgentVisionCore_DaemonClient::*;
    private import SoftwareItemMetadata::*;

    part def DaemonSubsystem {
        doc /* The background daemon that keeps cameras open for other processes: the endpoint names the pipe, lock, and log of one daemon per user, the protocol defines the versioned JSON lines, the registry holds the open cameras, the handler turns one request into one response, the server is the transport and lifetime, and the client asks the daemon from another process. The subsystem documents its namespaces (NamespaceDoc.cs and ProtocolNamespaceDoc.cs for the child namespace Daemon.Protocol, which holds the answer records and the error kinds) with a summary, remarks, and compilable getting-started examples. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonSubsystemTests.cs",
                "test/DemaConsulting.AgentVision.Core.Tests/Hardware/DaemonHardwareSmokeTests.cs"
            );
            designFiles = ("docs/design/agent-vision-core/daemon.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon.yaml");
        }

        part daemonEndpoint : DaemonEndpoint;
        part daemonProtocol : DaemonProtocol;
        part cameraRegistry : CameraRegistry;
        part daemonRequestHandler : DaemonRequestHandler;
        part daemonServer : DaemonServer;
        part daemonClient : DaemonClient;
    }
}
