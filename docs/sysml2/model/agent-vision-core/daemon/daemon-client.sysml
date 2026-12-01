package AgentVisionCore_DaemonClient {
    private import SoftwareItemMetadata::*;

    part def DaemonClient {
        doc /* Asks the daemon from another process: connects to its per-user pipe, sends one request, and returns the typed answer, with a missing daemon detected from its lock, every wait bounded, the protocol version checked, and failures reported as exceptions. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Daemon/DaemonClient.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonClientTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/daemon-client.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/daemon-client.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/daemon-client.yaml");
        }
    }

    // The client finds the pipe and the lock of the daemon through the endpoint.
    dependency DaemonClientUsesDaemonEndpoint from DaemonClient to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;

    // The client speaks the protocol.
    dependency DaemonClientUsesDaemonProtocol from DaemonClient to AgentVisionCore_DaemonProtocol::DaemonProtocol;

    // A snap takes the request value of the one-shot snapshot, and the options of opening a camera; its output options
    // are sent as protocol members that follow the way the region and the scale were named.
    dependency DaemonClientUsesCameraSnapper from DaemonClient to AgentVisionCore_CameraSnapper::CameraSnapper;
    dependency DaemonClientUsesImageOutput from DaemonClient to AgentVisionCore_ImageOutput::ImageOutput;
    dependency DaemonClientUsesImageGrid from DaemonClient to AgentVisionCore_ImageGrid::ImageGrid;
    dependency DaemonClientUsesCameraSession from DaemonClient to AgentVisionCore_CameraSession::CameraSession;
}
