package AgentVisionCore_CameraSnapper {
    private import SoftwareItemMetadata::*;

    part def CameraSnapper {
        doc /* Takes one picture with one call: checks the request, opens a camera, waits for the warm-up, takes one frame, applies the output options (region, scale, grid), saves it, reports the size, the region, and the mean brightness of the picture, and always closes the camera. Also owns the request and result values, and shares its validation, pixel crop check, and decode, apply-output-options, and save steps with the daemon. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Capture/CameraSnapper.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Capture/CameraSnapperTests.cs");
            designFiles = ("docs/design/agent-vision-core/capture/camera-snapper.md");
            verificationFiles = ("docs/verification/agent-vision-core/capture/camera-snapper.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/capture/camera-snapper.yaml");
        }
    }

    dependency CameraSnapperUsesCameraOpener from CameraSnapper to AgentVisionCore_CameraOpener::CameraOpener;
    dependency CameraSnapperUsesCameraSelector from CameraSnapper to AgentVisionCore_CameraSelector::CameraSelector;
    dependency CameraSnapperUsesCameraImage from CameraSnapper to AgentVisionCore_CameraImage::CameraImage;

    // The output options (region, scale, grid) are applied to the decoded frame by the image output pipeline.
    dependency CameraSnapperUsesImageOutput from CameraSnapper to AgentVisionCore_ImageOutput::ImageOutput;
    dependency CameraSnapperUsesCameraEnumerator from CameraSnapper to AgentVisionCore_CameraEnumerator::CameraEnumerator;

    // The picture of all cameras is composed by the image montage.
    dependency CameraSnapperUsesImageMontage from CameraSnapper to AgentVisionCore_ImageMontage::ImageMontage;
}