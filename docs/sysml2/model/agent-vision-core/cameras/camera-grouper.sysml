package AgentVisionCore_CameraGrouper {
    private import SoftwareItemMetadata::*;

    part def CameraGrouper {
        doc /* Turns the backend entries that a camera source reports into one description per physical camera: entries with the same device identity are one camera, an entry without an identity joins a camera of the same name only when that camera has no entry of its backend yet, the entry of the preferred backend is the listed camera with the others as alternatives, Video for Windows entries are hidden, and the cameras have a stable order. A pure function of the entries, tested exactly. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Cameras/CameraGrouper.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Cameras/CameraGrouperTests.cs");
            designFiles = ("docs/design/agent-vision-core/cameras/camera-grouper.md");
            verificationFiles = ("docs/verification/agent-vision-core/cameras/camera-grouper.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/cameras/camera-grouper.yaml");
        }
    }
}
