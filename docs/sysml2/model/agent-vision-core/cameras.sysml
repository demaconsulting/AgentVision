package AgentVisionCore_CamerasSubsystem {
    public import AgentVisionCore_CameraEnumerator::*;
    public import AgentVisionCore_CameraGrouper::*;
    public import AgentVisionCore_FlashCapCameraSource::*;
    public import AgentVisionCore_FlashCapCameraDevice::*;
    private import SoftwareItemMetadata::*;

    part def CamerasSubsystem {
        doc /* Enumerates the video capture devices of the host and the formats each supports, and starts a camera streaming: the enumerator owns the policy of the list, the grouper merges the backend entries of one physical camera into one camera, the FlashCap source discovers and opens the devices, and the FlashCap device streams one of them. The subsystem also documents its namespace (NamespaceDoc.cs) with a summary, remarks, and a compilable getting-started example. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Cameras/CamerasSubsystemTests.cs");
            designFiles = ("docs/design/agent-vision-core/cameras.md");
            verificationFiles = ("docs/verification/agent-vision-core/cameras.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/cameras.yaml");
        }

        part cameraEnumerator : CameraEnumerator;
        part cameraGrouper : CameraGrouper;
        part flashCapCameraSource : FlashCapCameraSource;
        part flashCapCameraDevice : FlashCapCameraDevice;
    }
}
