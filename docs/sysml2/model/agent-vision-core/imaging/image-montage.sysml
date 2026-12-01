package AgentVisionCore_ImageMontage {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def ImageMontage {
        doc /* Composes the pictures of several cameras into one labeled picture with CanvasNet: tiles in ceil(sqrt(n)) columns, each fitted into a cell and centered, one scale for the whole picture (default longest side 1920, never enlarged, never above the imaging limit), every tile resampled once, the brightness measured before the labels, and a label (index and name, white outlined text on a translucent dark plate) at the top-left of each tile. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Imaging/ImageMontage.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Imaging/ImageMontageTests.cs");
            designFiles = ("docs/design/agent-vision-core/imaging/image-montage.md");
            verificationFiles = ("docs/verification/agent-vision-core/imaging/image-montage.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/imaging/image-montage.yaml");
        }
    }

    // The montage scales and measures the tiles with the camera image, resolves the scale of the whole picture, and
    // draws with CanvasNet, the runtime OTS imaging library.
    dependency ImageMontageUsesCameraImage from ImageMontage to AgentVisionCore_CameraImage::CameraImage;
    dependency ImageMontageUsesCanvasNet from ImageMontage to CanvasNet;
}
