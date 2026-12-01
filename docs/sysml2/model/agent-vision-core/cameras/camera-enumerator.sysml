package AgentVisionCore_CameraEnumerator {
    private import SoftwareItemMetadata::*;

    part def CameraEnumerator {
        doc /* Lists the cameras of the host in a deterministic order, one per physical camera: copies what a camera source reports, orders the formats, removes duplicate formats, groups the backend entries of one device with the grouper, lists every raw backend entry on request, finds one camera by index, name, or backend identifier with the selection rules, and treats an empty answer as valid. Also owns the public camera types (CameraInfo, CameraFormat, and the ICameraSource seam). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.AgentVision.Core/Cameras/CameraEnumerator.cs",
                "src/DemaConsulting.AgentVision.Core/Cameras/CameraEnumeration.cs",
                "src/DemaConsulting.AgentVision.Core/Cameras/CameraInfo.cs",
                "src/DemaConsulting.AgentVision.Core/Cameras/CameraFormat.cs",
                "src/DemaConsulting.AgentVision.Core/Cameras/ICameraSource.cs"
            );
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Cameras/CameraEnumeratorTests.cs");
            designFiles = ("docs/design/agent-vision-core/cameras/camera-enumerator.md");
            verificationFiles = ("docs/verification/agent-vision-core/cameras/camera-enumerator.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/cameras/camera-enumerator.yaml");
        }
    }

    // The default constructor creates the FlashCap-backed source; the item is named with its qualified
    // package so that no import (and no import cycle) is created between the two units.
    dependency CameraEnumeratorUsesFlashCapCameraSource from CameraEnumerator to AgentVisionCore_FlashCapCameraSource::FlashCapCameraSource;

    // The enumerator groups the entries of its source with the grouper, and Find resolves a selector with the selector of
    // the Capture subsystem (a dependency between the subsystems that the model records on the items it connects).
    dependency CameraEnumeratorUsesCameraGrouper from CameraEnumerator to AgentVisionCore_CameraGrouper::CameraGrouper;
    dependency CameraEnumeratorUsesCameraSelector from CameraEnumerator to AgentVisionCore_CameraSelector::CameraSelector;
}
