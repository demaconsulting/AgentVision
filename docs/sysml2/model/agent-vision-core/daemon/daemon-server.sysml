package AgentVisionCore_DaemonServer {
    private import SoftwareItemMetadata::*;

    part def DaemonServer {
        doc /* The transport and lifetime of the daemon: takes the exclusive lock, removes a stale socket, listens on a pipe that only the current user may use, serves clients concurrently, survives bad clients, and stops in order after a shutdown request or a cancellation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Daemon/DaemonServer.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonServerTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/daemon-server.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/daemon-server.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/daemon-server.yaml");
        }
    }

    // The server takes the lock of its endpoint and listens on its pipe.
    dependency DaemonServerUsesDaemonEndpoint from DaemonServer to AgentVisionCore_DaemonEndpoint::DaemonEndpoint;

    // The server reads and writes the JSON lines of the protocol.
    dependency DaemonServerUsesDaemonProtocol from DaemonServer to AgentVisionCore_DaemonProtocol::DaemonProtocol;

    // Every request is handled by the handler, over the registry that the server creates and shuts down.
    dependency DaemonServerUsesDaemonRequestHandler from DaemonServer to AgentVisionCore_DaemonRequestHandler::DaemonRequestHandler;
    dependency DaemonServerUsesCameraRegistry from DaemonServer to AgentVisionCore_CameraRegistry::CameraRegistry;

    // The cameras come from a source that the caller supplies.
    dependency DaemonServerUsesCameraEnumerator from DaemonServer to AgentVisionCore_CameraEnumerator::CameraEnumerator;
}
