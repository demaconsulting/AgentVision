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

namespace DemaConsulting.AgentVision.Core.Tests.Cameras;

/// <summary>
///     Unit tests for the CameraGrouper class: which backend entries are one physical camera, which entry is
///     preferred, which entries are hidden, and in which order the cameras are listed.
/// </summary>
public class CameraGrouperTests
{
    /// <summary>
    ///     The device path that both backends of the Integrated Webcam of a real machine report, without the interface
    ///     class and the closing part.
    /// </summary>
    private const string IntegratedDevice = @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000";

    /// <summary>
    ///     The interface class that DirectShow reports in the device path.
    /// </summary>
    private const string DirectShowClass = "{65e8773d-8f56-11d0-a3b9-00a0c9223196}";

    /// <summary>
    ///     The interface class that Media Foundation reports in the device path.
    /// </summary>
    private const string MediaFoundationClass = "{e5323777-f976-4f5b-9b55-b94699c46e44}";

    /// <summary>
    ///     Creates a backend entry for a test.
    /// </summary>
    /// <param name="backend">The backend that reports the entry.</param>
    /// <param name="identity">The identity after the backend name in the identifier.</param>
    /// <param name="name">The name of the device.</param>
    /// <returns>The backend entry, with no formats.</returns>
    private static CameraInfo Entry(string backend, string identity, string name) =>
        new($"{backend}:{identity}", name, name + " (" + backend + ")", backend, []);

    /// <summary>
    ///     Creates the DirectShow entry of a USB camera.
    /// </summary>
    /// <param name="device">The device path without interface class.</param>
    /// <param name="name">The name of the device.</param>
    /// <returns>The entry.</returns>
    private static CameraInfo DirectShow(string device, string name = "Integrated Webcam") =>
        Entry("DirectShow", $@"{device}#{DirectShowClass}\global", name);

    /// <summary>
    ///     Creates the Media Foundation entry of a USB camera.
    /// </summary>
    /// <param name="device">The device path without interface class.</param>
    /// <param name="name">The name of the device.</param>
    /// <returns>The entry.</returns>
    private static CameraInfo MediaFoundation(string device, string name = "Integrated Webcam") =>
        Entry("MediaFoundation", $@"{device}#{MediaFoundationClass}\global", name);

    /// <summary>
    ///     Test that the DirectShow and the Media Foundation entry of the real webcam of a machine are one camera.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_DirectShowAndMediaFoundationOfOneDevice_FormOneCamera()
    {
        // Arrange: the three entries that a real machine reports for its integrated webcam
        CameraInfo[] entries =
        [
            Entry(
                "DirectShow",
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{65e8773d-8f56-11d0-a3b9-00a0c9223196}\global",
                "Integrated Webcam"),
            Entry(
                "MediaFoundation",
                @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global",
                "Integrated Webcam"),
            Entry("VideoForWindows", "0", "Default")
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: one camera, with the other backend as its alternative and the legacy entry left out
        var camera = Assert.Single(cameras);
        Assert.Equal("Integrated Webcam", camera.Name);
        Assert.Equal("MediaFoundation", camera.Backend);
        var alternative = Assert.Single(camera.Alternatives);
        Assert.Equal("DirectShow", alternative.Backend);
        Assert.Equal(camera.GroupKey, alternative.GroupKey);
    }

    /// <summary>
    ///     Test that two cameras of one model stay two cameras, because the per-device instance differs.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_TwoCamerasOfOneModel_StayTwoCameras()
    {
        // Arrange: two USB cameras of the same model and the same name, each reported by both backends
        const string first = @"\\?\usb#vid_0c45&pid_674f&mi_00#6&1559a4f4&0&0000";
        const string second = @"\\?\usb#vid_0c45&pid_674f&mi_00#6&2aa7c1d3&0&0000";
        CameraInfo[] entries =
        [
            DirectShow(first),
            MediaFoundation(first),
            DirectShow(second),
            MediaFoundation(second)
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: two cameras, each with its own two backends
        Assert.Equal(2, cameras.Count);
        Assert.All(cameras, camera => Assert.Single(camera.Alternatives));
        Assert.NotEqual(cameras[0].GroupKey, cameras[1].GroupKey);
        Assert.Contains("6&1559a4f4", cameras[0].Id + cameras[0].Alternatives[0].Id);
        Assert.Contains("6&2aa7c1d3", cameras[1].Id + cameras[1].Alternatives[0].Id);
    }

    /// <summary>
    ///     Test that the preferred backend of a device is Media Foundation whichever order the entries are reported in.
    /// </summary>
    /// <param name="mediaFoundationFirst">Whether the source reports the Media Foundation entry first.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CameraGrouper_Group_OneDevice_PrefersMediaFoundationOverDirectShow(bool mediaFoundationFirst)
    {
        // Arrange: the two entries of one device in either order
        CameraInfo[] entries = [MediaFoundation(IntegratedDevice), DirectShow(IntegratedDevice)];
        if (!mediaFoundationFirst)
        {
            Array.Reverse(entries);
        }

        // Act: group the entries
        var camera = Assert.Single(CameraGrouper.Group(entries));

        // Assert: Media Foundation is the camera that is listed, and DirectShow is the alternative
        Assert.Equal("MediaFoundation", camera.Backend);
        Assert.Equal("DirectShow", Assert.Single(camera.Alternatives).Backend);
    }

    /// <summary>
    ///     Test that the preference order covers the other backends: AVFoundation, then V4L2, then any other backend.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_BackendRanks_FollowThePreferenceOrder()
    {
        // Arrange / Act: the rank of every backend that the policy names, and of one it does not know
        var ranks = new[] { "MediaFoundation", "DirectShow", "AVFoundation", "V4L2", "Other" }
            .Select(CameraGrouper.BackendRank)
            .ToList();

        // Assert: the ranks rise in the order of preference, and an unknown backend comes last
        Assert.Equal(ranks.OrderBy(rank => rank), ranks);
        Assert.Equal(ranks.Distinct().Count(), ranks.Count);
    }

    /// <summary>
    ///     Test that a Video for Windows entry is hidden and never part of a camera.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_VideoForWindowsEntry_IsHidden()
    {
        // Arrange: a Video for Windows entry that has the name of a real camera, next to that camera
        CameraInfo[] entries =
        [
            Entry("VideoForWindows", "0", "Integrated Webcam"),
            DirectShow(IntegratedDevice)
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: only the DirectShow camera is listed, with no alternative, and the entry reports itself as hidden
        var camera = Assert.Single(cameras);
        Assert.Equal("DirectShow", camera.Backend);
        Assert.Empty(camera.Alternatives);
        Assert.True(CameraGrouper.IsHidden(entries[0]));
        Assert.False(CameraGrouper.IsHidden(entries[1]));
    }

    /// <summary>
    ///     Test that entries without a device identity of one name on different backends are one camera.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_NoDeviceIdentity_GroupsByNameAcrossBackends()
    {
        // Arrange: a virtual camera that two backends report without a device path, with names in other letter case
        CameraInfo[] entries =
        [
            Entry("DirectShow", "virtual-0", "Virtual Camera"),
            Entry("MediaFoundation", "virtual-0", "VIRTUAL camera")
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: one camera of the preferred backend, with the other backend as its alternative
        var camera = Assert.Single(cameras);
        Assert.Equal("MediaFoundation", camera.Backend);
        Assert.Equal("DirectShow", Assert.Single(camera.Alternatives).Backend);
    }

    /// <summary>
    ///     Test that two entries of one backend with one name and no device identity are never merged, even when
    ///     another backend reports that name too.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_SameNameSameBackendWithoutIdentity_StaysSeparate()
    {
        // Arrange: two DirectShow cameras of one name and one Media Foundation entry of that name, none with a path
        CameraInfo[] entries =
        [
            Entry("DirectShow", "twin-a", "Twin"),
            Entry("DirectShow", "twin-b", "Twin"),
            Entry("MediaFoundation", "twin-a", "Twin")
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: two cameras; the Media Foundation entry joined exactly one of them, and both DirectShow entries are
        // in different cameras
        Assert.Equal(2, cameras.Count);
        Assert.Equal(1, cameras.Count(camera => camera.Alternatives.Count == 1));
        Assert.Equal(
            ["DirectShow:twin-a", "DirectShow:twin-b"],
            cameras
                .SelectMany(camera => camera.Alternatives.Prepend(camera))
                .Where(entry => entry.Backend == "DirectShow")
                .Select(entry => entry.Id)
                .Order(StringComparer.Ordinal));
        Assert.NotEqual(cameras[0].GroupKey, cameras[1].GroupKey);
    }

    /// <summary>
    ///     Test that V4L2 nodes are never merged into one camera, whether or not they share a name.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_V4l2Entries_AreNotGrouped()
    {
        // Arrange: three V4L2 nodes, two of which have the same name
        CameraInfo[] entries =
        [
            Entry("V4L2", "/dev/video0", "UVC Camera"),
            Entry("V4L2", "/dev/video1", "UVC Camera"),
            Entry("V4L2", "/dev/video2", "Other Camera")
        ];

        // Act: group the entries
        var cameras = CameraGrouper.Group(entries);

        // Assert: three cameras, none with an alternative
        Assert.Equal(3, cameras.Count);
        Assert.All(cameras, camera => Assert.Empty(camera.Alternatives));
    }

    /// <summary>
    ///     Test that the interface class and the letter case do not change the device key, and that identifiers that
    ///     are not device paths have none.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_InterfaceGuidAndCase_DoNotChangeTheDeviceKey()
    {
        // Arrange: the same device with both interface classes, and in upper case
        var directShow = DirectShow(IntegratedDevice);
        var mediaFoundation = MediaFoundation(IntegratedDevice);
        var upperCase = Entry("DirectShow", $@"{IntegratedDevice.ToUpperInvariant()}#{DirectShowClass}\GLOBAL", "X");

        // Act: derive the keys, and the keys of identities that are not device paths
        var keys = new[] { directShow, mediaFoundation, upperCase }.Select(CameraGrouper.DeviceKeyOf).ToList();

        // Assert: one and the same lower-case key for the device, and none for the others
        Assert.Equal(IntegratedDevice, keys[0]);
        Assert.Equal(keys[0], keys[1]);
        Assert.Equal(keys[0], keys[2]);
        Assert.Null(CameraGrouper.DeviceKeyOf(Entry("V4L2", "/dev/video0", "Cam")));
        Assert.Null(CameraGrouper.DeviceKeyOf(Entry("VideoForWindows", "0", "Default")));
        Assert.Null(CameraGrouper.DeviceKeyOf(Entry("DirectShow", @"\\?\usb#no-interface-class", "Cam")));
        Assert.Null(CameraGrouper.DeviceKeyOf(Entry("DirectShow", @"\\?\#{65e8773d}", "Cam")));
        Assert.Null(CameraGrouper.DeviceKeyOf(new CameraInfo("no-colon", "Cam", "Cam", "Fake", [])));
    }

    /// <summary>
    ///     Test that cameras are ordered by name and then by key whichever order and whichever preferred backend the
    ///     entries come with.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_Order_NameThenKeyIndependentOfPreference()
    {
        // Arrange: four cameras: two share a name and differ in the instance of their device path, and one camera is
        // reported by one backend only
        const string beta1 = @"\\?\usb#vid_1&pid_1&mi_00#6&aaaa&0&0000";
        const string beta2 = @"\\?\usb#vid_1&pid_1&mi_00#6&bbbb&0&0000";
        const string alpha = @"\\?\usb#vid_2&pid_2&mi_00#6&cccc&0&0000";
        List<CameraInfo> entries =
        [
            DirectShow(beta2, "Beta"),
            MediaFoundation(beta2, "Beta"),
            DirectShow(beta1, "beta"),
            DirectShow(alpha, "alpha"),
            Entry("V4L2", "/dev/video0", "Zulu")
        ];

        // Act: group the entries as given, reversed, and without the Media Foundation entries
        var forward = CameraGrouper.Group(entries);
        var reversed = CameraGrouper.Group(entries.AsEnumerable().Reverse().ToList());
        var withoutMediaFoundation = CameraGrouper.Group(entries.Where(entry => entry.Backend != "MediaFoundation").ToList());

        // Assert: name decides first (ignoring case), the key decides between the two Betas, and the order is the same
        // whichever backend is preferred
        Assert.Equal(["alpha", "beta", "Beta", "Zulu"], forward.Select(camera => camera.Name));
        Assert.Equal(forward.Select(camera => camera.GroupKey), reversed.Select(camera => camera.GroupKey));
        Assert.Equal(forward.Select(camera => camera.GroupKey), withoutMediaFoundation.Select(camera => camera.GroupKey));
        Assert.Equal(beta1, forward[1].GroupKey);
        Assert.Equal(beta2, forward[2].GroupKey);
    }

    /// <summary>
    ///     Test that alternatives are never nested.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_AlternativesAreNotNested()
    {
        // Arrange: one device reported by four backends, three of which are visible
        CameraInfo[] entries =
        [
            MediaFoundation(IntegratedDevice),
            DirectShow(IntegratedDevice),
            Entry("Other", $@"{IntegratedDevice}#{DirectShowClass}\global", "Integrated Webcam"),
            Entry("VideoForWindows", "0", "Integrated Webcam")
        ];

        // Act: group the entries
        var camera = Assert.Single(CameraGrouper.Group(entries));

        // Assert: the other two visible entries are alternatives in preference order, each without alternatives
        Assert.Equal(["DirectShow", "Other"], camera.Alternatives.Select(alternative => alternative.Backend));
        Assert.All(camera.Alternatives, alternative => Assert.Empty(alternative.Alternatives));
    }

    /// <summary>
    ///     Test that a null list of entries is rejected.
    /// </summary>
    [Fact]
    public void CameraGrouper_Group_NullEntries_ThrowsArgumentNullException()
    {
        // Arrange: no setup; null is the input under test

        // Act / Assert: a null list throws and names the parameter
        var exception = Assert.Throws<ArgumentNullException>(() => CameraGrouper.Group(null!));
        Assert.Equal("entries", exception.ParamName);
    }
}
