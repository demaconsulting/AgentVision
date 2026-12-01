// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Globalization;
using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;
using DemaConsulting.AgentVision.Core.Tests.TestSupport;

namespace DemaConsulting.AgentVision.Core.Tests.Cameras;

/// <summary>
///     Unit tests for the CameraEnumerator class.
/// </summary>
public class CameraEnumeratorTests
{
    /// <summary>
    ///     Creates a camera description for a test.
    /// </summary>
    /// <param name="backend">The backend of the camera.</param>
    /// <param name="id">The identifier of the camera.</param>
    /// <param name="formats">The formats of the camera.</param>
    /// <returns>The camera description.</returns>
    private static CameraInfo Camera(string backend, string id, params CameraFormat[] formats) =>
        new(id, $"Name of {id}", $"Description of {id}", backend, formats);

    /// <summary>
    ///     Test that a null source is rejected.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Constructor_NullSource_ThrowsArgumentNullException()
    {
        // Arrange: no setup; null is the input under test

        // Act / Assert: a null source throws and names the parameter
        var exception = Assert.Throws<ArgumentNullException>(() => new CameraEnumerator(null!));
        Assert.Equal("source", exception.ParamName);
    }

    /// <summary>
    ///     Test that every camera of the source is reported with all its details.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_SourceWithCameras_ReportsEveryCameraWithDetails()
    {
        // Arrange: a source with one camera that has two formats
        var source = new FakeCameraSource(
        [
            new CameraInfo(
                "V4L2:/dev/video0",
                "Desk Camera",
                "Desk Camera (V4L2)",
                "V4L2",
                [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 15)])
        ]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the camera is reported with its identifier, names, backend, and both formats
        var camera = Assert.Single(cameras);
        Assert.Equal("V4L2:/dev/video0", camera.Id);
        Assert.Equal("Desk Camera", camera.Name);
        Assert.Equal("Desk Camera (V4L2)", camera.Description);
        Assert.Equal("V4L2", camera.Backend);
        Assert.Equal(
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 15)],
            camera.Formats);
    }

    /// <summary>
    ///     Test that cameras are ordered by name and then by the key of the device, whatever the backends and the
    ///     order of the source.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_UnorderedSource_SortsByNameThenDeviceKey()
    {
        // Arrange: entries in an order that is wrong for every key; two cameras share a name and differ in the
        // instance of their device path
        var enumerator = new CameraEnumerator(new FakeCameraSource(
        [
            new CameraInfo("V4L2:/dev/video2", "charlie", "charlie", "V4L2", []),
            new CameraInfo(@"DirectShow:\\?\usb#vid_1&pid_1#6&bb&0&0000#{65e8773d}\global", "Bravo", "Bravo", "DirectShow", []),
            new CameraInfo("V4L2:/dev/video0", "Alpha", "Alpha", "V4L2", []),
            new CameraInfo(@"DirectShow:\\?\usb#vid_1&pid_1#6&aa&0&0000#{65e8773d}\global", "Bravo", "Bravo", "DirectShow", [])
        ]));

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the name decides first (ignoring letter case), and the device key decides between the two Bravos
        Assert.Equal(
            [
                "V4L2:/dev/video0",
                @"DirectShow:\\?\usb#vid_1&pid_1#6&aa&0&0000#{65e8773d}\global",
                @"DirectShow:\\?\usb#vid_1&pid_1#6&bb&0&0000#{65e8773d}\global",
                "V4L2:/dev/video2"
            ],
            cameras.Select(camera => camera.Id));
    }

    /// <summary>
    ///     Test that formats are ordered from the largest frame size and the highest frame rate down.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_UnorderedFormats_SortsLargestAndFastestFirst()
    {
        // Arrange: formats in an order that is wrong for every key
        var enumerator = new CameraEnumerator(new FakeCameraSource(
        [
            Camera(
                "V4L2",
                "V4L2:/dev/video0",
                new CameraFormat(640, 480, "YUYV", 30),
                new CameraFormat(1920, 1080, "YUYV", 5),
                new CameraFormat(1920, 1080, "JPEG", 30),
                new CameraFormat(1920, 1080, "YUYV", 30),
                new CameraFormat(1280, 720, "JPEG", 60))
        ]));

        // Act: enumerate the cameras
        var formats = enumerator.Enumerate()[0].Formats;

        // Assert: frame size decides first, then frame rate, then the pixel format name
        Assert.Equal(
            [
                new CameraFormat(1920, 1080, "JPEG", 30),
                new CameraFormat(1920, 1080, "YUYV", 30),
                new CameraFormat(1920, 1080, "YUYV", 5),
                new CameraFormat(1280, 720, "JPEG", 60),
                new CameraFormat(640, 480, "YUYV", 30)
            ],
            formats);
    }

    /// <summary>
    ///     Test that formats that tie on area, rate, and pixel format are ordered the same whatever order the source
    ///     reports them in: the wider one comes first.
    /// </summary>
    /// <param name="reverse">Whether the source reports the two formats in reverse order.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CameraEnumerator_Enumerate_FormatsTieOnAreaAndRate_OrdersWiderFirstForAnySourceOrder(bool reverse)
    {
        // Arrange: two formats of the same area, rate, and pixel format
        CameraFormat[] reported = [new CameraFormat(1800, 800, "JPEG", 30), new CameraFormat(1600, 900, "JPEG", 30)];
        if (reverse)
        {
            Array.Reverse(reported);
        }

        var enumerator = new CameraEnumerator(new FakeCameraSource([Camera("V4L2", "V4L2:/dev/video0", reported)]));

        // Act: enumerate the cameras
        var formats = enumerator.Enumerate()[0].Formats;

        // Assert: the order is fixed, with the wider format first
        Assert.Equal([new CameraFormat(1800, 800, "JPEG", 30), new CameraFormat(1600, 900, "JPEG", 30)], formats);
    }

    /// <summary>
    ///     Test that the formats of a camera in the result are a copy: changing the list that the source reported
    ///     afterwards does not change what was listed.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_FormatListOfSourceChangedLater_ResultKeepsItsFormats()
    {
        // Arrange: a camera whose formats are a list that the source can change
        var reportedFormats = new List<CameraFormat> { new(640, 480, "YUYV", 30), new(1280, 720, "JPEG", 30) };
        var enumerator = new CameraEnumerator(new FakeCameraSource(
            [new CameraInfo("V4L2:/dev/video0", "Cam", "Cam", "V4L2", reportedFormats)]));
        var cameras = enumerator.Enumerate();

        // Act: the source changes its list after the enumeration
        reportedFormats.Clear();

        // Assert: the result still has both formats, in order
        Assert.Equal([new CameraFormat(1280, 720, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 30)], cameras[0].Formats);
    }

    /// <summary>
    ///     Test that the documented invariants of a camera format are enforced, when it is made and when it is changed.
    /// </summary>
    [Fact]
    public void CameraFormat_InvalidValues_Throw()
    {
        // Arrange / Act / Assert: a size that is not positive, an empty pixel format name, and a rate that is negative
        // or not a number are refused by the constructor and by a with expression
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFormat(0, 480, "JPEG", 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFormat(640, -1, "JPEG", 30));
        Assert.Throws<ArgumentException>(() => new CameraFormat(640, 480, " ", 30));
        Assert.Throws<ArgumentNullException>(() => new CameraFormat(640, 480, null!, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFormat(640, 480, "JPEG", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFormat(640, 480, "JPEG", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CameraFormat(640, 480, "JPEG", double.PositiveInfinity));
        var valid = new CameraFormat(640, 480, "JPEG", 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { Width = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => valid with { FramesPerSecond = -5 });
        Assert.Equal(0, valid.FramesPerSecond);
    }

    /// <summary>
    ///     Test that the documented invariants of a camera description are enforced, when it is made and when it is
    ///     changed.
    /// </summary>
    [Fact]
    public void CameraInfo_InvalidValues_Throw()
    {
        // Arrange / Act / Assert: an empty identifier or backend, and a missing name, description, or format list
        Assert.Throws<ArgumentException>(() => new CameraInfo("", "n", "d", "b", []));
        Assert.Throws<ArgumentException>(() => new CameraInfo("i", "n", "d", " ", []));
        Assert.Throws<ArgumentNullException>(() => new CameraInfo("i", null!, "d", "b", []));
        Assert.Throws<ArgumentNullException>(() => new CameraInfo("i", "n", null!, "b", []));
        Assert.Throws<ArgumentNullException>(() => new CameraInfo("i", "n", "d", "b", null!));
        var valid = new CameraInfo("i", "", "", "b", []);
        Assert.Throws<ArgumentException>(() => valid with { Id = "" });
        Assert.Throws<ArgumentNullException>(() => valid with { Formats = null! });
        Assert.Empty(valid.Formats);
    }

    /// <summary>
    ///     Test that a format reported twice is listed once.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_DuplicateFormats_ReportsOnce()
    {
        // Arrange: a camera that reports the same format twice
        var enumerator = new CameraEnumerator(new FakeCameraSource(
        [
            Camera(
                "V4L2",
                "V4L2:/dev/video0",
                new CameraFormat(640, 480, "YUYV", 30),
                new CameraFormat(640, 480, "YUYV", 30))
        ]));

        // Act: enumerate the cameras
        var formats = enumerator.Enumerate()[0].Formats;

        // Assert: the format appears once
        Assert.Single(formats);
    }

    /// <summary>
    ///     Test that a source without cameras gives an empty list and not an error.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_EmptySource_ReturnsEmptyList()
    {
        // Arrange: a source that reports no camera
        var enumerator = new CameraEnumerator(new FakeCameraSource([]));

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: the list is empty, which is a valid answer
        Assert.NotNull(cameras);
        Assert.Empty(cameras);
    }

    /// <summary>
    ///     Test that the result does not change when the source's own list changes afterward.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_ResultIsIndependentOfSourceList_KeepsReportedCameras()
    {
        // Arrange: a source whose list is a mutable list that the test changes after enumerating
        var sourceList = new List<CameraInfo> { Camera("V4L2", "V4L2:/dev/video0") };
        var enumerator = new CameraEnumerator(new FakeCameraSource(sourceList));
        var cameras = enumerator.Enumerate();

        // Act: change the source's list after the result was taken
        sourceList.Add(Camera("V4L2", "V4L2:/dev/video1"));
        sourceList.Clear();

        // Assert: the result still holds the camera that was reported
        Assert.Equal("V4L2:/dev/video0", Assert.Single(cameras).Id);
    }

    /// <summary>
    ///     Test that two calls give equal results and ask the source each time.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_CalledTwice_ReturnsEqualResultsFromFreshQueries()
    {
        // Arrange: a source with one camera that has one format
        var source = new FakeCameraSource([Camera("V4L2", "V4L2:/dev/video0", new CameraFormat(640, 480, "YUYV", 30))]);
        var enumerator = new CameraEnumerator(source);

        // Act: enumerate twice
        var first = enumerator.Enumerate();
        var second = enumerator.Enumerate();

        // Assert: the same cameras and formats are reported, and the source was asked both times
        Assert.Equal(first.Select(camera => camera.Id), second.Select(camera => camera.Id));
        Assert.Equal(first[0].Formats, second[0].Formats);
        Assert.Equal(2, source.CallCount);
    }

    /// <summary>
    ///     Test that a source that returns no list is reported as a failure of the source.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_SourceReturnsNull_ThrowsInvalidOperationException()
    {
        // Arrange: a source that breaks its contract by returning null
        var enumerator = new CameraEnumerator(new FakeCameraSource([]) { Cameras = null! });

        // Act / Assert: the broken contract is reported
        Assert.Throws<InvalidOperationException>(() => enumerator.Enumerate());
    }

    /// <summary>
    ///     Test that a failure of the source reaches the caller unchanged.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_SourceThrows_PropagatesTheException()
    {
        // Arrange: a source that fails
        var failure = new IOException("The capture library failed.");
        var enumerator = new CameraEnumerator(new FakeCameraSource([]) { Failure = failure });

        // Act / Assert: the same exception object reaches the caller
        var thrown = Assert.Throws<IOException>(() => enumerator.Enumerate());
        Assert.Same(failure, thrown);
    }

    /// <summary>
    ///     The three entries that a real machine reports for one integrated webcam, plus a second camera.
    /// </summary>
    private static readonly CameraInfo[] WindowsEntries =
    [
        new(
            @"DirectShow:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
            "Integrated Webcam",
            "Integrated Webcam",
            "DirectShow",
            [new CameraFormat(640, 480, "YUYV", 30), new CameraFormat(1920, 1080, "JPEG", 30)]),
        new(
            @"MediaFoundation:\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global",
            "Integrated Webcam",
            "Integrated Webcam",
            "MediaFoundation",
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(1920, 1080, "NV12", 30)]),
        new("VideoForWindows:0", "Default", "Default", "VideoForWindows", [new CameraFormat(640, 480, "RGB24", 30)]),
        new(
            @"DirectShow:\\?\usb#vid_291a&pid_3369&mi_00#7&2d1c3a5b&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
            "Alpha Webcam",
            "Alpha Webcam",
            "DirectShow",
            [new CameraFormat(3840, 2160, "JPEG", 30)])
    ];

    /// <summary>
    ///     Test that the backend entries of one device are reported as one camera that keeps the other entry as an
    ///     alternative.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Enumerate_BackendEntriesOfOneDevice_ReportsOneCameraWithAlternatives()
    {
        // Arrange: a source with the entries of an integrated webcam, a legacy entry, and a second camera
        var enumerator = new CameraEnumerator(new FakeCameraSource(WindowsEntries));

        // Act: enumerate the cameras
        var cameras = enumerator.Enumerate();

        // Assert: two cameras ordered by name; the webcam is the Media Foundation entry with the DirectShow entry as its
        // alternative, each with its own formats in order, and the legacy entry is not listed
        Assert.Equal(["Alpha Webcam", "Integrated Webcam"], cameras.Select(camera => camera.Name));
        var webcam = cameras[1];
        Assert.Equal("MediaFoundation", webcam.Backend);
        Assert.Equal(
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(1920, 1080, "NV12", 30)],
            webcam.Formats);
        var alternative = Assert.Single(webcam.Alternatives);
        Assert.Equal("DirectShow", alternative.Backend);
        Assert.Equal(
            [new CameraFormat(1920, 1080, "JPEG", 30), new CameraFormat(640, 480, "YUYV", 30)],
            alternative.Formats);
        Assert.Empty(cameras[0].Alternatives);
    }

    /// <summary>
    ///     Test that the backend listing shows every entry, including the one that the normal list hides, with no
    ///     grouping.
    /// </summary>
    [Fact]
    public void CameraEnumerator_EnumerateBackends_ReportsEveryEntryIncludingTheHiddenOne()
    {
        // Arrange: the same source as the grouped list
        var enumerator = new CameraEnumerator(new FakeCameraSource(WindowsEntries));

        // Act: list the backend entries
        var entries = enumerator.EnumerateBackends();

        // Assert: all four entries, ordered by backend and then identifier, none with alternatives
        Assert.Equal(
            ["DirectShow", "DirectShow", "MediaFoundation", "VideoForWindows"],
            entries.Select(entry => entry.Backend));
        Assert.Contains(entries, entry => entry.Id == "VideoForWindows:0");
        Assert.True(entries[0].Id.CompareTo(entries[1].Id) < 0);
        Assert.All(entries, entry => Assert.Empty(entry.Alternatives));
    }

    /// <summary>
    ///     Test that the grouped list and the raw entries of one snapshot come from a single read of the source, even
    ///     when the source reports another list the next time it is asked.
    /// </summary>
    [Fact]
    public void CameraEnumerator_EnumerateAll_SourceChangesBetweenCalls_ReadsTheSourceOnce()
    {
        // Arrange: a source that reports the Windows entries now and then loses its cameras
        var source = new FakeCameraSource(WindowsEntries);
        var enumerator = new CameraEnumerator(source);

        // Act: take one snapshot, detach every camera, and take another
        var snapshot = enumerator.EnumerateAll();
        var readsAfterFirst = source.CallCount;
        source.Cameras = [];
        var later = enumerator.EnumerateAll();

        // Assert: the first snapshot asked the source once and holds both views of that read, ordered like the single views
        Assert.Equal(1, readsAfterFirst);
        Assert.Equal(["DirectShow", "DirectShow", "MediaFoundation", "VideoForWindows"], snapshot.Backends.Select(entry => entry.Backend));
        Assert.Equal(2, snapshot.Cameras.Count);
        Assert.Equal(
            snapshot.Cameras.Select(camera => camera.Id),
            new CameraEnumerator(new FakeCameraSource(WindowsEntries)).Enumerate().Select(camera => camera.Id));
        Assert.All(
            snapshot.Cameras.SelectMany(camera => camera.Alternatives.Prepend(camera)),
            member => Assert.Contains(snapshot.Backends, entry => entry.Id == member.Id));

        // Assert: the later snapshot is empty in both views
        Assert.Empty(later.Cameras);
        Assert.Empty(later.Backends);
    }

    /// <summary>
    ///     Test that an index, a name, and the identifier of the preferred entry find the same camera that the list
    ///     shows.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Find_IndexNameAndId_AgreeWithEnumerate()
    {
        // Arrange: the enumerator and the list it reports
        var enumerator = new CameraEnumerator(new FakeCameraSource(WindowsEntries));
        var listed = enumerator.Enumerate()[1];

        // Act: find the camera by index (as number and as text), by name, and by the identifier of its preferred entry
        var byIndex = enumerator.Find(1);
        var byText = enumerator.Find("1");
        var byName = enumerator.Find("integrated WEBCAM");
        var byId = enumerator.Find(listed.Id);

        // Assert: all of them are the listed camera
        Assert.Equal(listed.Id, byIndex.Id);
        Assert.Equal(listed.Id, byText.Id);
        Assert.Equal(listed.Id, byName.Id);
        Assert.Equal(listed.Id, byId.Id);
        Assert.Single(byIndex.Alternatives);
        Assert.Single(byName.Alternatives);
    }

    /// <summary>
    ///     Test that the identifier of the alternative selects that backend entry alone.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Find_BackendId_SelectsThatEntryOnly()
    {
        // Arrange: the identifier of the DirectShow entry of the integrated webcam
        var enumerator = new CameraEnumerator(new FakeCameraSource(WindowsEntries));
        var directShowId = enumerator.Enumerate()[1].Alternatives[0].Id;

        // Act: find by that identifier
        var camera = enumerator.Find(directShowId);

        // Assert: exactly that entry, with no alternative to fall back to
        Assert.Equal(directShowId, camera.Id);
        Assert.Equal("DirectShow", camera.Backend);
        Assert.Empty(camera.Alternatives);
    }

    /// <summary>
    ///     Test that an unknown selector or an index beyond the list is not found, and that a negative index is a
    ///     mistake of the caller.
    /// </summary>
    [Fact]
    public void CameraEnumerator_Find_Unknown_ThrowsNotFound()
    {
        // Arrange: an enumerator with two cameras
        var enumerator = new CameraEnumerator(new FakeCameraSource(WindowsEntries));

        // Act / Assert: an unknown name, an index beyond the list, and the hidden entry are not found; a negative index
        // and an empty selector are argument errors
        Assert.Throws<CameraNotFoundException>(() => enumerator.Find("No such camera"));
        Assert.Throws<CameraNotFoundException>(() => enumerator.Find(2));
        Assert.Throws<CameraNotFoundException>(() => enumerator.Find("VideoForWindows:0"));
        Assert.Throws<ArgumentOutOfRangeException>(() => enumerator.Find(-1));
        Assert.Throws<ArgumentException>(() => enumerator.Find(" "));
    }

    /// <summary>
    ///     Test that the readable text of a format shows the size, the pixel format, and the rate.
    /// </summary>
    [Fact]
    public void CameraFormat_ToString_ShowsSizePixelFormatAndRate()
    {
        // Arrange: a whole-number rate and a fractional one, with a culture that writes a comma as the decimal mark
        var whole = new CameraFormat(1920, 1080, "JPEG", 30);
        var fractional = new CameraFormat(1280, 720, "YUYV", 29.97);
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");

        try
        {
            // Act: describe both
            var wholeText = whole.ToString();
            var fractionalText = fractional.ToString();

            // Assert: the text is the same in every culture, with at most three decimals
            Assert.Equal("1920x1080 JPEG 30 fps", wholeText);
            Assert.Equal("1280x720 YUYV 29.97 fps", fractionalText);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>
    ///     Test that a format with no reported rate is described without a rate.
    /// </summary>
    [Fact]
    public void CameraFormat_ToString_UnknownRate_OmitsTheRate()
    {
        // Arrange: a format whose camera reports no frame rate
        var format = new CameraFormat(640, 480, "NV12", 0);

        // Act / Assert: no rate is written
        Assert.Equal("640x480 NV12", format.ToString());
    }

    /// <summary>
    ///     Test that a camera is described by its name, its backends, and the number of its formats, and that a camera
    ///     with one format and no alternative reads in the singular.
    /// </summary>
    [Fact]
    public void CameraInfo_ToString_ShowsNameBackendsAndFormatCount()
    {
        // Arrange: a camera that two backends report (as the list gives it), and one with a single format
        var directShow = new CameraInfo("DirectShow:desk", "Desk Webcam", "Desk Webcam", "DirectShow", [new CameraFormat(640, 480, "JPEG", 30)]);
        var formats = Enumerable.Range(1, 17).Select(size => new CameraFormat(size * 64, size * 48, "JPEG", 30)).ToArray();
        var grouped = new CameraInfo("MediaFoundation:desk", "Desk Webcam", "Desk Webcam", "MediaFoundation", formats)
        {
            Alternatives = [directShow]
        };
        var single = Camera("V4L2", "V4L2:/dev/video0", new CameraFormat(640, 480, "YUYV", 30));

        // Act / Assert: the preferred backend comes first, the others follow, and the count is the one of the entry
        Assert.Equal("Desk Webcam (MediaFoundation + DirectShow, 17 formats)", grouped.ToString());
        Assert.Equal("Desk Webcam (DirectShow, 1 format)", directShow.ToString());
        Assert.Equal("Name of V4L2:/dev/video0 (V4L2, 1 format)", single.ToString());
        Assert.Equal("Name of V4L2:/dev/video1 (V4L2, 0 formats)", Camera("V4L2", "V4L2:/dev/video1").ToString());
    }
}
