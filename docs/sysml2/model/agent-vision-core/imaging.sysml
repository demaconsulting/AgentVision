package AgentVisionCore_ImagingSubsystem {
    public import AgentVisionCore_FrameDecoder::*;
    public import AgentVisionCore_CameraImage::*;
    public import AgentVisionCore_ImageGrid::*;
    public import AgentVisionCore_ImageOutput::*;
    public import AgentVisionCore_GridOverlay::*;
    private import SoftwareItemMetadata::*;

    part def ImagingSubsystem {
        doc /* Turns the bytes of a camera frame into a picture that can be cropped, scaled, given a labeled grid, and saved as PNG, JPEG, or BMP: the frame decoder decodes the frame and repairs the defects of camera frames, the camera image is the picture, the image grid names the cells of a grid over the full frame, the image output describes and applies region, scale, and grid, and the grid overlay draws the grid. The subsystem also documents its namespace (NamespaceDoc.cs) with a summary, remarks, and a compilable getting-started example. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Imaging/ImagingSubsystemTests.cs");
            designFiles = ("docs/design/agent-vision-core/imaging.md");
            verificationFiles = ("docs/verification/agent-vision-core/imaging.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/imaging.yaml");
        }

        part frameDecoder : FrameDecoder;
        part cameraImage : CameraImage;
        part imageGrid : ImageGrid;
        part imageOutput : ImageOutput;
        part gridOverlay : GridOverlay;
    }
}