### CameraGrouper

#### Verification Approach

`CameraGrouper` is verified with unit tests defined in `CameraGrouperTests.cs`. The unit is a pure function of plain
`CameraInfo` descriptions, so the tests build the entries by hand, with no source, no mock, and no hardware. The
identifiers of the first scenario are the real ones that a Windows machine reported for its integrated webcam. Every
scenario is deterministic: there is no clock, no file, and no thread.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- The DirectShow and Media Foundation entries of one device are one camera, and two cameras of one model are two.
- The preferred backend is listed and the other entries are alternatives, in order, and never nested.
- Video for Windows entries are hidden.
- Entries without a device identity are grouped by name only across backends, never within one backend.
- The order of the cameras is the same for any order of the entries and for any preferred backend.

#### Test Scenarios

**CameraGrouper_Group_DirectShowAndMediaFoundationOfOneDevice_FormOneCamera**: The three real entries of an integrated
webcam are grouped; one camera of the Media Foundation backend with the DirectShow entry as its alternative remains, and
the legacy entry is gone. This scenario is tested by
`CameraGrouper_Group_DirectShowAndMediaFoundationOfOneDevice_FormOneCamera`.

**CameraGrouper_Group_TwoCamerasOfOneModel_StayTwoCameras**: Two USB cameras of one model and one name, each reported
by both backends, differ in the instance of the device path; two cameras with two backends each result. This scenario is
tested by `CameraGrouper_Group_TwoCamerasOfOneModel_StayTwoCameras`.

**CameraGrouper_Group_OneDevice_PrefersMediaFoundationOverDirectShow**: The two entries of one device are given in
either order; Media Foundation is listed in both cases. This scenario is tested by
`CameraGrouper_Group_OneDevice_PrefersMediaFoundationOverDirectShow`.

**CameraGrouper_Group_BackendRanks_FollowThePreferenceOrder**: The ranks of Media Foundation, DirectShow, AVFoundation,
V4L2, and an unknown backend rise in that order. This scenario is tested by
`CameraGrouper_Group_BackendRanks_FollowThePreferenceOrder`.

**CameraGrouper_Group_VideoForWindowsEntry_IsHidden**: A Video for Windows entry with the name of a real camera is not
merged into it and not listed. This scenario is tested by `CameraGrouper_Group_VideoForWindowsEntry_IsHidden`.

**CameraGrouper_Group_NoDeviceIdentity_GroupsByNameAcrossBackends**: DirectShow and Media Foundation entries without a
device path and with names that differ in letter case are one camera. This scenario is tested by
`CameraGrouper_Group_NoDeviceIdentity_GroupsByNameAcrossBackends`.

**CameraGrouper_Group_SameNameSameBackendWithoutIdentity_StaysSeparate**: Two DirectShow entries and one Media
Foundation entry of one name, none with a device path; two cameras result, the Media Foundation entry joined one of
them, and the two DirectShow entries are in different cameras. This scenario is tested by
`CameraGrouper_Group_SameNameSameBackendWithoutIdentity_StaysSeparate`.

**CameraGrouper_Group_V4l2Entries_AreNotGrouped**: Three V4L2 nodes, two with one name, are three cameras. This scenario
is tested by `CameraGrouper_Group_V4l2Entries_AreNotGrouped`.

**CameraGrouper_Group_InterfaceGuidAndCase_DoNotChangeTheDeviceKey**: The same device with both interface classes and in
upper case has one key, and identifiers that are not device paths, or lack the interface class, have none. This scenario
is tested by `CameraGrouper_Group_InterfaceGuidAndCase_DoNotChangeTheDeviceKey`.

**CameraGrouper_Group_Order_NameThenKeyIndependentOfPreference**: Five entries of four cameras are grouped as given,
reversed, and without the Media Foundation entries; the cameras are ordered by name ignoring case and then by key, and
the keys are the same in all three runs. This scenario is tested by
`CameraGrouper_Group_Order_NameThenKeyIndependentOfPreference`.

**CameraGrouper_Group_AlternativesAreNotNested**: One device reported by four backends, one of them hidden, gives the
preferred entry with the other two visible entries in preference order, none with alternatives. This scenario is tested
by `CameraGrouper_Group_AlternativesAreNotNested`.

**CameraGrouper_Group_NullEntries_ThrowsArgumentNullException**: A null list throws an `ArgumentNullException` that
names the `entries` parameter. This scenario is tested by `CameraGrouper_Group_NullEntries_ThrowsArgumentNullException`.
