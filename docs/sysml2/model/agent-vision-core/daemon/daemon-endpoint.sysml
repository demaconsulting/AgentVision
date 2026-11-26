package AgentVisionCore_DaemonEndpoint {
    private import ScalarValues::*;
    private import SoftwareItemMetadata::*;

    part def DaemonEndpoint {
        doc /* Names the places where one daemon lives (its pipe, lock file, and log file) for one user and an optional instance, tells whether a daemon holds its lock, and takes that lock for a daemon that starts. Also owns the lock value. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.AgentVision.Core/Daemon/DaemonEndpoint.cs");
            testFiles = ("test/DemaConsulting.AgentVision.Core.Tests/Daemon/DaemonEndpointTests.cs");
            designFiles = ("docs/design/agent-vision-core/daemon/daemon-endpoint.md");
            verificationFiles = ("docs/verification/agent-vision-core/daemon/daemon-endpoint.md");
            requirementFiles = ("docs/reqstream/agent-vision-core/daemon/daemon-endpoint.yaml");
        }

        attribute instance : String [0..1];
        attribute userName : String;
        attribute pipeName : String;
        attribute stateFolder : String;
        attribute lockFilePath : String;
        attribute logFilePath : String;
    }
}
