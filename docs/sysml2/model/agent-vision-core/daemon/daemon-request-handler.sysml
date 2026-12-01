package AgentVisionCore_DaemonRequestHandler {
    private import SoftwareItemMetadata::*;

    part def DaemonRequestHandler {
        doc /* Turns one request of the daemon protocol into one response with no input or output of its own: answers ping, status, open, close, snap, and shutdown, takes pictures with the steps of the one-shot snapshot (region, scale, and grid included, with the frame size, the region, and the mean brightness in the answer), reports the format that the capture options of a snap would have selected when a camera is already open in another one, and turns every failure of a request into an error response. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Daemon/DaemonRequestHandler.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonRequestHandlerTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/daemon-request-handler.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/daemon-request-handler.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/daemon-request-handler.yaml");
        }
    }

    // The handler reads the requests and writes the responses of the protocol.
    dependency DaemonRequestHandlerUsesDaemonProtocol from DaemonRequestHandler to AgentVisionCore_DaemonProtocol::DaemonProtocol;

    // Every camera operation goes through the registry of open cameras.
    dependency DaemonRequestHandlerUsesCameraRegistry from DaemonRequestHandler to AgentVisionCore_CameraRegistry::CameraRegistry;

    // A picture is validated, given its region, scale, and grid, and saved with the shared steps of the one-shot snapshot,
    // so it is identical.
    dependency DaemonRequestHandlerUsesCameraSnapper from DaemonRequestHandler to AgentVisionCore_CameraSnapper::CameraSnapper;

    // The output options of a snap are built from the members of the request with the factories of the library.
    dependency DaemonRequestHandlerUsesImageOutput from DaemonRequestHandler to AgentVisionCore_ImageOutput::ImageOutput;
    dependency DaemonRequestHandlerUsesImageGrid from DaemonRequestHandler to AgentVisionCore_ImageGrid::ImageGrid;

    // A snap whose capture options select another format than the open one is detected with the selector of the format.
    dependency DaemonRequestHandlerUsesCameraSelector from DaemonRequestHandler to AgentVisionCore_CameraSelector::CameraSelector;

    // The failures of the sessions and the frames are mapped to error kinds.
    dependency DaemonRequestHandlerUsesCameraSession from DaemonRequestHandler to AgentVisionCore_CameraSession::CameraSession;
    dependency DaemonRequestHandlerUsesCameraEnumerator from DaemonRequestHandler to AgentVisionCore_CameraEnumerator::CameraEnumerator;

    // A snap of all cameras composes the open cameras with the image montage.
    dependency DaemonRequestHandlerUsesImageMontage from DaemonRequestHandler to AgentVisionCore_ImageMontage::ImageMontage;
}
