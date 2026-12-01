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

using DemaConsulting.AgentVision.Core.Cameras;
using DemaConsulting.AgentVision.Core.Capture;

namespace DemaConsulting.AgentVision.Core.Tests.Capture;

/// <summary>
///     Unit tests for the CameraSelector unit: which camera and which format a request means.
/// </summary>
public class CameraSelectorTests
{
    /// <summary>
    ///     Creates a camera description for a test.
    /// </summary>
    /// <param name="backend">The backend of the camera.</param>
    /// <param name="id">The identifier of the camera.</param>
    /// <param name="name">The name of the camera.</param>
    /// <param name="formats">The formats of the camera.</param>
    /// <returns>The camera description.</returns>
    private static CameraInfo Camera(string backend, string id, string name, params CameraFormat[] formats) =>
        new(id, name, name + " (" + backend + ")", backend, formats);

    /// <summary>
    ///     Creates a camera with the given formats for the format tests.
    /// </summary>
    /// <param name="formats">The formats of the camera.</param>
    /// <returns>The camera.</returns>
    private static CameraInfo WithFormats(params CameraFormat[] formats) => Camera("V4L2", "V4L2:/dev/video0", "Cam", formats);

    /// <summary>
    ///     The cameras of a Windows machine as the list shows them: one physical camera that two backends report
    ///     (the preferred backend with the other as its alternative), a second camera, and a camera named like a number.
    /// </summary>
    private static readonly CameraInfo[] Cameras =
    [
        Camera("MediaFoundation", "MediaFoundation:a", "Desk Camera") with
        {
            Alternatives = [Camera("DirectShow", "DirectShow:a", "Desk Camera")],
            GroupKey = "desk"
        },
        Camera("DirectShow", "DirectShow:b", "Side Camera") with { GroupKey = "side" },
        Camera("V4L2", "V4L2:/dev/video4", "7") with { GroupKey = "seven" }
    ];

    /// <summary>
    ///     Test that a numeric selector is the position in the list.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_Index_ReturnsCameraAtIndex()
    {
        // Arrange: three cameras

        // Act: select by index
        var camera = CameraSelector.SelectCamera(Cameras, "1");

        // Assert: the camera at that position is returned
        Assert.Equal("DirectShow:b", camera.Id);
    }

    /// <summary>
    ///     Test that an index beyond the list is an error and is not tried as a name.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_IndexOutOfRange_ThrowsNotFoundAndIgnoresName()
    {
        // Arrange: three cameras, one of which is named "7"

        // Act / Assert: the index 7 does not exist, so the camera named "7" is not returned
        var exception = Assert.Throws<CameraNotFoundException>(() => CameraSelector.SelectCamera(Cameras, "7"));
        Assert.Equal("7", exception.Selector);
    }

    /// <summary>
    ///     Test that a numeric selector too large for an integer is an out-of-range index and is not tried as a name,
    ///     even when a camera has exactly that name.
    /// </summary>
    [Theory]
    [InlineData("2147483648")]
    [InlineData("99999999999999999999999999")]
    public void CameraSelector_SelectCamera_IndexBeyondIntegerRange_ThrowsNotFoundAndIgnoresName(string selector)
    {
        // Arrange: three cameras and a fourth that has the huge number as its name
        var cameras = Cameras.Append(Camera("V4L2", "V4L2:/dev/video9", selector)).ToArray();

        // Act / Assert: the number is an index that does not exist, so the camera with that name is not returned
        var exception = Assert.Throws<CameraNotFoundException>(() => CameraSelector.SelectCamera(cameras, selector));
        Assert.Equal(selector, exception.Selector);
    }

    /// <summary>
    ///     Test that an exact identifier selects its camera.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_Id_ReturnsCamera()
    {
        // Arrange: three cameras

        // Act: select by identifier
        var camera = CameraSelector.SelectCamera(Cameras, "DirectShow:b");

        // Assert: the camera with that identifier is returned
        Assert.Equal("DirectShow", camera.Backend);
        Assert.Equal("DirectShow:b", camera.Id);
    }

    /// <summary>
    ///     Test that the identifier of a backend entry selects exactly that entry: the entry carries no alternatives, so
    ///     no other backend is used, and it keeps the key of its camera.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_BackendEntryId_ReturnsThatEntryWithoutAlternatives()
    {
        // Arrange: the desk camera, whose preferred entry is Media Foundation and whose alternative is DirectShow

        // Act: select each entry by its identifier
        var alternative = CameraSelector.SelectCamera(Cameras, "DirectShow:a");
        var preferred = CameraSelector.SelectCamera(Cameras, "MediaFoundation:a");

        // Assert: each is that entry alone, still known as the desk camera
        Assert.Equal("DirectShow", alternative.Backend);
        Assert.Empty(alternative.Alternatives);
        Assert.Equal("desk", alternative.GroupKeyOrId);
        Assert.Equal("MediaFoundation", preferred.Backend);
        Assert.Empty(preferred.Alternatives);
        Assert.Equal("desk", preferred.GroupKeyOrId);
    }

    /// <summary>
    ///     Test that a name is matched without regard to letter case.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_Name_IsCaseInsensitive()
    {
        // Arrange: three cameras

        // Act: select by a name in other letter case, with surrounding blanks
        var camera = CameraSelector.SelectCamera(Cameras, "  side CAMERA ");

        // Assert: the camera of that name is returned
        Assert.Equal("DirectShow:b", camera.Id);
    }

    /// <summary>
    ///     Test that the name of a camera that two backends report selects the camera as it is listed: the preferred
    ///     entry, with its alternatives.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_NameOfGroupedCamera_ReturnsPreferredEntry()
    {
        // Arrange: "Desk Camera" is one camera with a Media Foundation entry and a DirectShow alternative

        // Act: select by the name
        var camera = CameraSelector.SelectCamera(Cameras, "Desk Camera");

        // Assert: the listed camera is returned, preferred entry first, with its alternative kept
        Assert.Equal("MediaFoundation:a", camera.Id);
        Assert.Equal("DirectShow:a", Assert.Single(camera.Alternatives).Id);
    }

    /// <summary>
    ///     Test that a name that two different cameras share is ambiguous, with advice on what to use.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_NameSharedByTwoCameras_ThrowsWithGuidance()
    {
        // Arrange: two different cameras with the same name
        CameraInfo[] cameras =
        [
            Camera("V4L2", "V4L2:/dev/video0", "Twin"),
            Camera("V4L2", "V4L2:/dev/video2", "Twin")
        ];

        // Act / Assert: the name is ambiguous, and the message gives the indexes and identifiers to use instead
        var exception = Assert.Throws<ArgumentException>(() => CameraSelector.SelectCamera(cameras, "Twin"));
        Assert.Contains("0 (V4L2:/dev/video0)", exception.Message);
        Assert.Contains("1 (V4L2:/dev/video2)", exception.Message);
        Assert.Contains("index", exception.Message);
    }

    /// <summary>
    ///     Test that an unknown selector gives a message that lists the available cameras.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_Unknown_MessageListsAvailable()
    {
        // Arrange: three cameras

        // Act / Assert: nothing matches, and the message names the selector and every camera with its index
        var exception = Assert.Throws<CameraNotFoundException>(() => CameraSelector.SelectCamera(Cameras, "Missing"));
        Assert.Contains("'Missing' was not found", exception.Message);
        Assert.Contains("0: Desk Camera (MediaFoundation)", exception.Message);
        Assert.Contains("2: 7 (V4L2)", exception.Message);
        Assert.Equal(3, exception.Available.Count);
    }

    /// <summary>
    ///     Test that the message says so when the machine has no camera.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_NoCameras_MessageSaysNone()
    {
        // Arrange: no camera

        // Act / Assert: nothing can match, and the message says that no camera is available
        var exception = Assert.Throws<CameraNotFoundException>(() => CameraSelector.SelectCamera([], "0"));
        Assert.Contains("no camera is available", exception.Message);
        Assert.Empty(exception.Available);
    }

    /// <summary>
    ///     Test that empty and null selectors are rejected as argument errors.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectCamera_EmptyOrNull_ThrowsArgumentException()
    {
        // Arrange: three cameras

        // Act / Assert: an empty selector is an argument error, and so is a null one
        Assert.Throws<ArgumentException>(() => CameraSelector.SelectCamera(Cameras, "  "));
        Assert.Throws<ArgumentNullException>(() => CameraSelector.SelectCamera(Cameras, null!));
        Assert.Throws<ArgumentNullException>(() => CameraSelector.SelectCamera(null!, "0"));
    }

    /// <summary>
    ///     Test that without a request the default is the highest resolution with a usable frame rate, in the preferred
    ///     pixel format.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_PrefersHighestResolutionJpeg()
    {
        // Arrange: a camera with 4K in two pixel formats, full HD, and VGA
        var camera = WithFormats(
            new CameraFormat(3840, 2160, "YUYV", 30),
            new CameraFormat(3840, 2160, "JPEG", 30),
            new CameraFormat(1920, 1080, "JPEG", 30),
            new CameraFormat(640, 480, "JPEG", 30));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the highest resolution in the compressed format; there is no upper limit
        Assert.Equal(new CameraFormat(3840, 2160, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that a larger size with a rate below the default minimum loses to a smaller size that is fast enough.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_SkipsFormatsBelowMinimumRate()
    {
        // Arrange: 4K at 5 fps and 1080p at 30 fps
        var camera = WithFormats(
            new CameraFormat(3840, 2160, "JPEG", 5),
            new CameraFormat(1920, 1080, "JPEG", 30));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the fast format wins
        Assert.Equal(new CameraFormat(1920, 1080, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that a larger size at 30 frames per second beats a smaller size at 60, because the resolution comes
    ///     before the rate once the rate is high enough.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_ResolutionBeatsHigherRate()
    {
        // Arrange: 4K at 30 fps and full HD at 60 fps
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "JPEG", 60),
            new CameraFormat(3840, 2160, "JPEG", 30));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: 4K at 30 fps
        Assert.Equal(new CameraFormat(3840, 2160, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that the exact rate gate is 15 frames per second: 15 is fast enough, below it is not.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_FifteenFpsIsEnoughAndJustBelowIsNot()
    {
        // Arrange: 4K at exactly 15 fps, and 4K-like at 14.9 fps (larger) next to VGA at 30 fps
        var atGate = WithFormats(
            new CameraFormat(3840, 2160, "JPEG", 15),
            new CameraFormat(640, 480, "JPEG", 30));
        var belowGate = WithFormats(
            new CameraFormat(3840, 2160, "JPEG", 14.9),
            new CameraFormat(640, 480, "JPEG", 30));

        // Act: choose without a request
        var chosenAtGate = CameraSelector.SelectFormat(atGate, new CameraOpenOptions());
        var chosenBelowGate = CameraSelector.SelectFormat(belowGate, new CameraOpenOptions());

        // Assert: 15 fps passes the gate, 14.9 fps does not
        Assert.Equal(new CameraFormat(3840, 2160, "JPEG", 15), chosenAtGate);
        Assert.Equal(new CameraFormat(640, 480, "JPEG", 30), chosenBelowGate);
    }

    /// <summary>
    ///     Test that at the same resolution the higher frame rate wins, and at the same rate too the compressed pixel
    ///     format.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_SameResolutionPrefersHigherRateThenJpeg()
    {
        // Arrange: one size at three rates, and the highest rate in two pixel formats
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "YUYV", 30),
            new CameraFormat(1920, 1080, "JPEG", 20),
            new CameraFormat(1920, 1080, "YUYV", 60),
            new CameraFormat(1920, 1080, "JPEG", 60));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the highest rate, in JPEG
        Assert.Equal(new CameraFormat(1920, 1080, "JPEG", 60), format);
    }

    /// <summary>
    ///     Test that a camera that offers only slow formats gets its fastest one, and the highest resolution among
    ///     the fastest.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_OnlySlowFormats_HighestRateWins()
    {
        // Arrange: nothing reaches 15 fps
        var camera = WithFormats(
            new CameraFormat(3840, 2160, "JPEG", 5),
            new CameraFormat(1920, 1080, "JPEG", 10),
            new CameraFormat(1280, 720, "JPEG", 10),
            new CameraFormat(640, 480, "JPEG", 7));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the highest rate; at that rate the larger size
        Assert.Equal(new CameraFormat(1920, 1080, "JPEG", 10), format);
    }

    /// <summary>
    ///     Test that a camera that reports no frame rate counts as fast enough, so that its largest size is chosen.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NoRequest_UnknownRate_CountsAsFastEnough()
    {
        // Arrange: a camera that reports no rate for its large format, next to a small fast one
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "JPEG", 0),
            new CameraFormat(640, 480, "JPEG", 30));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the large format
        Assert.Equal(new CameraFormat(1920, 1080, "JPEG", 0), format);
    }

    /// <summary>
    ///     Test that a camera that only offers sizes above full HD opens at its highest resolution, because the old
    ///     limit of 1920x1080 is gone.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_Only4kFormats_ChoosesHighestAtLeast15Fps()
    {
        // Arrange: a camera with only large formats
        var camera = WithFormats(
            new CameraFormat(3840, 2160, "JPEG", 30),
            new CameraFormat(2592, 1944, "JPEG", 30),
            new CameraFormat(2592, 1944, "JPEG", 5));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the largest fast size
        Assert.Equal(new CameraFormat(3840, 2160, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that a format with an exact match of the request is chosen.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_ExactRequest_ReturnsExact()
    {
        // Arrange: a camera with three sizes, and a request for one of them
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "JPEG", 30),
            new CameraFormat(1280, 720, "JPEG", 30),
            new CameraFormat(640, 480, "YUYV", 30));

        // Act: choose 640x480
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 640, Height = 480 });

        // Assert: the exact size, in the pixel format the camera offers it in
        Assert.Equal(new CameraFormat(640, 480, "YUYV", 30), format);
    }

    /// <summary>
    ///     Test that a size that the camera does not offer gives the nearest size and never fails.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_AbsentSize_ReturnsNearest()
    {
        // Arrange: a camera without 900x700
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "JPEG", 30),
            new CameraFormat(1024, 768, "JPEG", 30),
            new CameraFormat(640, 480, "JPEG", 30));

        // Act: choose 900x700
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 900, Height = 700 });

        // Assert: 1024x768 is nearest (192 pixels away; 640x480 is 480 away)
        Assert.Equal(new CameraFormat(1024, 768, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that an unspecified dimension counts as a match.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_OnlyWidth_IgnoresHeight()
    {
        // Arrange: two sizes, where the one with the exact width has an unusual height
        var camera = WithFormats(
            new CameraFormat(1280, 960, "JPEG", 30),
            new CameraFormat(1000, 720, "JPEG", 30));

        // Act: choose by width only
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 1280 });

        // Assert: the exact width wins whatever the height
        Assert.Equal(new CameraFormat(1280, 960, "JPEG", 30), format);
    }

    /// <summary>
    ///     Test that a requested frame rate prefers a format that is not below it, then the closest.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_Fps_PrefersNotBelowThenClosest()
    {
        // Arrange: one size at 15, 24, and 60 fps
        var camera = WithFormats(
            new CameraFormat(1280, 720, "JPEG", 15),
            new CameraFormat(1280, 720, "JPEG", 24),
            new CameraFormat(1280, 720, "JPEG", 60));

        // Act: choose 20 fps and 30 fps
        var at20 = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 1280, Height = 720, FramesPerSecond = 20 });
        var at30 = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 1280, Height = 720, FramesPerSecond = 30 });

        // Assert: 24 is the closest at or above 20, and 60 is the only rate at or above 30
        Assert.Equal(24, at20.FramesPerSecond);
        Assert.Equal(60, at30.FramesPerSecond);
    }

    /// <summary>
    ///     Test that a requested frame rate that no format reaches opens the closest rate below it, and is not an error.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_AllRatesBelowRequest_ChoosesClosestBelow()
    {
        // Arrange: one size at 15, 24, and 30 fps, and a request for 60 fps that none reaches
        var camera = WithFormats(
            new CameraFormat(1280, 720, "JPEG", 15),
            new CameraFormat(1280, 720, "JPEG", 30),
            new CameraFormat(1280, 720, "JPEG", 24));

        // Act: choose 60 fps, with and without a size
        var withSize = CameraSelector.SelectFormat(camera, new CameraOpenOptions { Width = 1280, Height = 720, FramesPerSecond = 60 });
        var withoutSize = CameraSelector.SelectFormat(camera, new CameraOpenOptions { FramesPerSecond = 60 });

        // Assert: the highest rate that is offered, which is the closest to the request
        Assert.Equal(30, withSize.FramesPerSecond);
        Assert.Equal(30, withoutSize.FramesPerSecond);
    }

    /// <summary>
    ///     Test that a frame rate request alone keeps the default size policy: the highest resolution that reaches the rate.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_OnlyFps_KeepsDefaultSizePolicy()
    {
        // Arrange: full HD at 30 fps, VGA at 60 fps, and HD at 60 fps
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "JPEG", 30),
            new CameraFormat(1280, 720, "JPEG", 60),
            new CameraFormat(640, 480, "JPEG", 60));

        // Act: choose 60 fps
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions { FramesPerSecond = 60 });

        // Assert: the largest format that reaches 60 fps
        Assert.Equal(new CameraFormat(1280, 720, "JPEG", 60), format);
    }

    /// <summary>
    ///     Test that formats that cannot be converted to a picture are never chosen.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_UnusableFormatsPresent_AreSkipped()
    {
        // Arrange: a camera whose largest format is 16-bit RGB
        var camera = WithFormats(
            new CameraFormat(1920, 1080, "RGB16", 30),
            new CameraFormat(640, 480, "YUYV", 30));

        // Act: choose without a request
        var format = CameraSelector.SelectFormat(camera, new CameraOpenOptions());

        // Assert: the usable format is chosen
        Assert.Equal("YUYV", format.PixelFormat);
    }

    /// <summary>
    ///     Test that a camera with only unusable formats, or none, is an open error that names the camera.
    /// </summary>
    /// <param name="pixelFormat">The pixel format of the only format, or empty for none.</param>
    [Theory]
    [InlineData("RGB16")]
    [InlineData("RGB8")]
    [InlineData("")]
    public void CameraSelector_SelectFormat_NoUsableFormat_ThrowsOpenException(string pixelFormat)
    {
        // Arrange: a camera with only an unusable format, or with no format
        var camera = pixelFormat.Length == 0
            ? WithFormats()
            : WithFormats(new CameraFormat(640, 480, pixelFormat, 30));

        // Act / Assert: no format can be chosen, and the message names the camera
        var exception = Assert.Throws<CameraOpenException>(() => CameraSelector.SelectFormat(camera, new CameraOpenOptions()));
        Assert.Contains("'Cam'", exception.Message);
    }

    /// <summary>
    ///     Test that null arguments are rejected.
    /// </summary>
    [Fact]
    public void CameraSelector_SelectFormat_NullArguments_ThrowsArgumentNullException()
    {
        // Arrange: a camera

        // Act / Assert: null arguments are rejected
        Assert.Throws<ArgumentNullException>(() => CameraSelector.SelectFormat(null!, new CameraOpenOptions()));
        Assert.Throws<ArgumentNullException>(() => CameraSelector.SelectFormat(WithFormats(), null!));
    }
}
