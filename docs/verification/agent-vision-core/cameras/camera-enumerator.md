### CameraEnumerator

#### Verification Approach

`CameraEnumerator` is verified with unit tests defined in `CameraEnumeratorTests.cs`. Its only collaborator is the
`ICameraSource` interface, so the tests replace the source with a hand-written fake that returns a configured list,
counts its calls, and can be told to fail or to break its contract. No mocking library is needed, and the real
FlashCap is never involved.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures.
- Every camera of the source is reported with all its details.
- Cameras and formats are in the documented order, and a duplicate format is reported once.
- The backend entries of one device are one camera with alternatives, and the raw listing shows every entry.
- A camera is found by index, name, or backend identifier exactly as the list shows it.
- A camera and a format describe themselves in one line that shows the backends, the sizes, and the rate, without
  dependence on the culture.
- The result does not change when the source's own list changes afterward.
- An empty source gives an empty list.
- A null source, a source that returns no list, and a failing source are handled as documented.

#### Test Scenarios

**CameraEnumerator_Constructor_NullSource_ThrowsArgumentNullException**: A null source is passed to the constructor;
an `ArgumentNullException` that names the `source` parameter is thrown. This scenario is tested by
`CameraEnumerator_Constructor_NullSource_ThrowsArgumentNullException`.

**CameraEnumerator_Enumerate_SourceWithCameras_ReportsEveryCameraWithDetails**: The source has one camera with two
formats; the identifier, name, description, backend, and both formats are reported. This scenario is tested by
`CameraEnumerator_Enumerate_SourceWithCameras_ReportsEveryCameraWithDetails`.

**CameraEnumerator_Enumerate_UnorderedSource_SortsByNameThenDeviceKey**: Four entries of two backends are given in the
wrong order; the name (ignoring letter case) decides the order first and the device key decides between two cameras of
one name. This scenario is tested by `CameraEnumerator_Enumerate_UnorderedSource_SortsByNameThenDeviceKey`.

**CameraEnumerator_Enumerate_BackendEntriesOfOneDevice_ReportsOneCameraWithAlternatives**: The source reports the
DirectShow and Media Foundation entries of one webcam, a legacy entry, and a second camera; two cameras are listed,
the webcam as its Media Foundation entry with the DirectShow entry as its alternative, each with its own ordered
formats, and the legacy entry is not listed. This scenario is tested by
`CameraEnumerator_Enumerate_BackendEntriesOfOneDevice_ReportsOneCameraWithAlternatives`.

**CameraEnumerator_EnumerateBackends_ReportsEveryEntryIncludingTheHiddenOne**: The same source is listed raw; all four
entries appear, ordered by backend and then identifier, none with alternatives. This scenario is tested by
`CameraEnumerator_EnumerateBackends_ReportsEveryEntryIncludingTheHiddenOne`.

**CameraEnumerator_EnumerateAll_SourceChangesBetweenCalls_ReadsTheSourceOnce**: One snapshot reads the source once and
holds the cameras and the raw entries of that read, every member of a listed camera being among the entries; after the
source loses its cameras a later snapshot is empty in both views. This scenario is tested by
`CameraEnumerator_EnumerateAll_SourceChangesBetweenCalls_ReadsTheSourceOnce`.

**CameraEnumerator_Find_IndexNameAndId_AgreeWithEnumerate**: The camera is found by its index as a number and as text,
by its name in other letter case, and by the identifier of its preferred entry; all four give the listed camera. This
scenario is tested by `CameraEnumerator_Find_IndexNameAndId_AgreeWithEnumerate`.

**CameraEnumerator_Find_BackendId_SelectsThatEntryOnly**: The identifier of the alternative selects that entry with no
alternatives. This scenario is tested by `CameraEnumerator_Find_BackendId_SelectsThatEntryOnly`.

**CameraEnumerator_Find_Unknown_ThrowsNotFound**: An unknown name, an index beyond the list, and the identifier of the
hidden entry are not found, a negative index throws `ArgumentOutOfRangeException`, and an empty selector throws an
`ArgumentException`. This scenario is tested by `CameraEnumerator_Find_Unknown_ThrowsNotFound`.

**CameraEnumerator_Enumerate_UnorderedFormats_SortsLargestAndFastestFirst**: Formats are given in the wrong order for
every sort key; the frame size decides first, then the frame rate, then the pixel format name. This scenario is tested
by `CameraEnumerator_Enumerate_UnorderedFormats_SortsLargestAndFastestFirst`.

**CameraEnumerator_Enumerate_DuplicateFormats_ReportsOnce**: A camera reports the same format twice; it is listed
once. This scenario is tested by `CameraEnumerator_Enumerate_DuplicateFormats_ReportsOnce`.

**CameraEnumerator_Enumerate_EmptySource_ReturnsEmptyList**: The source has no camera; the result is an empty list that
is not null. This scenario is tested by `CameraEnumerator_Enumerate_EmptySource_ReturnsEmptyList`.

**CameraEnumerator_Enumerate_ResultIsIndependentOfSourceList_KeepsReportedCameras**: The source's list is changed and
cleared after `Enumerate` returned; the result still holds the camera that was reported. This scenario is tested by
`CameraEnumerator_Enumerate_ResultIsIndependentOfSourceList_KeepsReportedCameras`.

**CameraEnumerator_Enumerate_CalledTwice_ReturnsEqualResultsFromFreshQueries**: `Enumerate` is called twice; both
results hold the same cameras and formats, and the source was asked both times, because nothing is cached. This
scenario is tested by `CameraEnumerator_Enumerate_CalledTwice_ReturnsEqualResultsFromFreshQueries`.

**CameraEnumerator_Enumerate_SourceReturnsNull_ThrowsInvalidOperationException**: The source breaks its contract by
returning no list; an `InvalidOperationException` is thrown. This scenario is tested by
`CameraEnumerator_Enumerate_SourceReturnsNull_ThrowsInvalidOperationException`.

**CameraEnumerator_Enumerate_SourceThrows_PropagatesTheException**: The source throws; the same exception object
reaches the caller. This scenario is tested by `CameraEnumerator_Enumerate_SourceThrows_PropagatesTheException`.

**CameraEnumerator_Enumerate_FormatsTieOnAreaAndRate_OrdersWiderFirstForAnySourceOrder**: Two formats of equal area,
rate, and pixel format (1800x800 and 1600x900) are reported in either order; the result is always the wider one first.
This scenario is tested by `CameraEnumerator_Enumerate_FormatsTieOnAreaAndRate_OrdersWiderFirstForAnySourceOrder`.

**CameraEnumerator_Enumerate_FormatListOfSourceChangedLater_ResultKeepsItsFormats**: The list of formats that the source
reported is cleared after the enumeration; the listed camera still has both formats, in order. This scenario is tested
by `CameraEnumerator_Enumerate_FormatListOfSourceChangedLater_ResultKeepsItsFormats`.

**CameraFormat_InvalidValues_Throw** and **CameraInfo_InvalidValues_Throw**: A size that is not positive, an empty or
missing pixel format name, a frame rate that is negative, infinite, or not a number, an empty identifier or backend, and
a missing name, description, or format list are refused by the constructors and by `with` expressions; a rate of zero
and empty names and descriptions are valid. Each scenario is tested by the test of the same name.

**CameraFormat_ToString_ShowsSizePixelFormatAndRate**: A 30 fps format and a 29.97 fps format are described while the
current culture is German; the texts are `1920x1080 JPEG 30 fps` and `1280x720 YUYV 29.97 fps`, with a point and not a
comma. This scenario is tested by `CameraFormat_ToString_ShowsSizePixelFormatAndRate`.

**CameraFormat_ToString_UnknownRate_OmitsTheRate**: A format whose rate is zero reads `640x480 NV12`. This scenario is
tested by `CameraFormat_ToString_UnknownRate_OmitsTheRate`.

**CameraInfo_ToString_ShowsNameBackendsAndFormatCount**: A camera with a DirectShow alternative and 17 formats reads
`Desk Webcam (MediaFoundation + DirectShow, 17 formats)`, a camera with one format reads `1 format`, and one with no
formats reads `0 formats`. This scenario is tested by `CameraInfo_ToString_ShowsNameBackendsAndFormatCount`.
