package AgentVisionCore_CameraRegistry {
    private import SoftwareItemMetadata::*;

    part def CameraRegistry {
        doc /* Holds the open ("hot") cameras of the daemon, one session for each physical camera: opens each camera once however many requests ask for it (by index, name, or backend identifier), keeps cameras independent, caches the camera list, closes cameras, removes sessions that failed, and describes what is open. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Daemon/CameraRegistry.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/CameraRegistryTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/camera-registry.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/camera-registry.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/camera-registry.yaml");
        }
    }

    // The registry opens its cameras with the opener, and keeps the sessions that the opener returns.
    dependency CameraRegistryUsesCameraOpener from CameraRegistry to AgentVisionCore_CameraOpener::CameraOpener;
    dependency CameraRegistryUsesCameraSession from CameraRegistry to AgentVisionCore_CameraSession::CameraSession;

    // A selector from a client is resolved against the cached camera list with the selection rules of the library.
    dependency CameraRegistryUsesCameraSelector from CameraRegistry to AgentVisionCore_CameraSelector::CameraSelector;
    dependency CameraRegistryUsesCameraEnumerator from CameraRegistry to AgentVisionCore_CameraEnumerator::CameraEnumerator;
}
