package AgentVisionCore_ImageGrid {
    private import SoftwareItemMetadata::*;

    part def ImageGrid {
        doc /* The grid of named cells (A1 to H6 by default, up to 26 by 26) laid over a whole camera frame: its size, the cell names, the reading of grid sizes and cell ranges from text, and the exact pixels of a cell or a block of cells on a frame of any size. Also owns the cell and cell range values. Pure arithmetic with no imaging library. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.AgentVision.Core/Imaging/ImageGrid.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/GridCell.cs",
                "src/DemaConsulting.AgentVision.Core/Imaging/GridCellRange.cs"
            );
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Imaging/ImageGridTests.cs");
            designFiles = ("docs/design/agent-vision-core/imaging/image-grid.md");
            verificationFiles = ("docs/verification/agent-vision-core/imaging/image-grid.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/imaging/image-grid.yaml");
        }
    }
}
