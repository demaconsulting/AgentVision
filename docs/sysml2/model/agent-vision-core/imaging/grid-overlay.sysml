package AgentVisionCore_GridOverlay {
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;

    part def GridOverlay {
        doc /* Draws the labeled grid over a picture with CanvasNet: a double-stroked line at every full-frame cell boundary strictly inside the visible region, and the full-frame name of each cell in white outlined text at the top-left of its visible part (left out when it does not fit). Internal. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Imaging/GridOverlay.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Imaging/GridOverlayTests.cs");
            designFiles = ("docs/design/agent-vision-core/imaging/grid-overlay.md");
            verificationFiles = ("docs/verification/agent-vision-core/imaging/grid-overlay.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/imaging/grid-overlay.yaml");
        }
    }

    // The overlay takes its cell edges and names from the grid, and draws with CanvasNet, the runtime OTS imaging library.
    dependency GridOverlayUsesImageGrid from GridOverlay to AgentVisionCore_ImageGrid::ImageGrid;
    dependency GridOverlayUsesCanvasNet from GridOverlay to CanvasNet;
}
