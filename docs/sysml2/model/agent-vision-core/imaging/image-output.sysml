package AgentVisionCore_ImageOutput {
    private import SoftwareItemMetadata::*;

    part def ImageOutput {
        doc /* Describes what happens to a decoded frame before it is saved and applies it: the region to keep (pixels, fractions of the frame, or grid cells), the scale (a longest side or a factor, never enlarging), and the grid, applied in the order region, scale, grid, and reports the mean brightness of the picture before the grid is drawn. Consists of the region, scale, options, rendered image, and saved image information types. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.AgentVision.Core/Imaging/ImageRegion.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/ImageScale.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/ImageOutputOptions.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/RenderedImage.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/SavedImageInfo.cs"
            );
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Imaging/ImageOutputTests.cs");
            designFiles = ("docs/design/agent-vision-core/imaging/image-output.md");
            verificationFiles = ("docs/verification/agent-vision-core/imaging/image-output.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/imaging/image-output.yaml");
        }
    }

    // The pipeline crops, scales, and draws through the camera image, and names cells through the grid.
    dependency ImageOutputUsesCameraImage from ImageOutput to AgentVisionCore_CameraImage::CameraImage;
    dependency ImageOutputUsesImageGrid from ImageOutput to AgentVisionCore_ImageGrid::ImageGrid;
}
