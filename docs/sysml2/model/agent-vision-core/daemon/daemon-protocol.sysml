package AgentVisionCore_DaemonProtocol {
    private import ScalarValues::*;
    private import SoftwareItemMetadata::*;

    part def DaemonProtocol {
        doc /* The wire protocol (version 2) between a client and the daemon: command names, the version, the request, response, and error records, and how they become JSON lines on a stream with a size limit. Also owns the exception types of the daemon. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.AgentVision.Core/Daemon/DaemonProtocol.cs",
                "src/DemaConsulting.AgentVision.Core/Daemon/DaemonResults.cs",
                "src/DemaConsulting.AgentVision.Core/Daemon/DaemonException.cs"
            );
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonProtocolTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/daemon-protocol.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/daemon-protocol.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/daemon-protocol.yaml");
        }

        attribute protocolVersion : Integer;
        attribute maxLineBytes : Integer;
    }

    // A crop travels in a snap request as a rectangle of the Imaging subsystem; the answer carries the region of the frame
    // as such a rectangle too.
    dependency DaemonProtocolUsesCameraImage from DaemonProtocol to AgentVisionCore_CameraImage::CameraImage;

    // A camera format travels in the answers about open cameras.
    dependency DaemonProtocolUsesCameraEnumerator from DaemonProtocol to AgentVisionCore_CameraEnumerator::CameraEnumerator;
}
