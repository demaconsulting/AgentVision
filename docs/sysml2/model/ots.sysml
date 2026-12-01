package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by AgentVision. */

    part def HelpCards {
        doc /* OTS: DemaConsulting.HelpCards. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/help-cards.md");
            verificationFiles = ("docs/verification/ots/help-cards.md");
            requirementFiles = ("docs/reqstream/ots/help-cards.yaml");
        }
    }

    part def TestResults {
        doc /* OTS: DemaConsulting.TestResults, which collects the results of the self-validation of the tool and serializes them as TRX and JUnit XML files. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/test-results.md");
            verificationFiles = ("docs/verification/ots/test-results.md");
            requirementFiles = ("docs/reqstream/ots/test-results.yaml");
        }
    }

    part def FlashCap {
        doc /* OTS: FlashCap, which discovers the video capture devices of the host, describes their formats, and opens, streams, and stops them. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/flashcap.md");
            verificationFiles = ("docs/verification/ots/flashcap.md");
            requirementFiles = ("docs/reqstream/ots/flashcap.yaml");
        }
    }

    part def CanvasNet {
        doc /* OTS: DemaConsulting.CanvasNet, the imaging library that decodes camera frames, crops and resizes them, draws the labeled grid on them, and saves them as PNG, JPEG, or BMP files. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/canvasnet.md");
            verificationFiles = ("docs/verification/ots/canvasnet.md");
            requirementFiles = ("docs/reqstream/ots/canvasnet.yaml");
        }
    }
}
