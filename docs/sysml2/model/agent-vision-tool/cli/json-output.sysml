package AgentVisionTool_JsonOutput {
    private import SoftwareItemMetadata::*;

    part def JsonOutput {
        doc /* The schema of the result that the commands write with --json: the stable error kinds, the shape of the shared objects (format, camera, output), and the compact one-line writer. Internal. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Tool/Cli/JsonOutput.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Tool.Tests/Cli/JsonOutputTests.cs");
            designFiles = ("docs/design/agent-vision-tool/cli/json-output.md");
            verificationFiles = ("docs/verification/agent-vision-tool/cli/json-output.md");
            requirementFiles = ("docs/reqstream/agent-vision-tool/cli/json-output.yaml");
        }
    }

    // The schema describes the cameras, the saved pictures, and the daemon results of the library.
    dependency JsonOutputUsesCameraEnumerator from JsonOutput to AgentVisionCore_CameraEnumerator::CameraEnumerator;
    dependency JsonOutputUsesCameraSnapper from JsonOutput to AgentVisionCore_CameraSnapper::CameraSnapper;
}
