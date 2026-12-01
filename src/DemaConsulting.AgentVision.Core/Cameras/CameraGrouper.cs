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

namespace DemaConsulting.AgentVision.Core.Cameras;

/// <summary>
///     Turns the backend entries that the capture library reports into one description per physical camera.
/// </summary>
/// <remarks>
///     <para>
///         Windows reports one physical camera once for each capture backend (Media Foundation, DirectShow, and
///         Video for Windows). A person or an agent chooses cameras, not backends, so the grouper merges the entries
///         of one device into one <see cref="CameraInfo"/>: the entry of the preferred backend, with the other
///         entries as <see cref="CameraInfo.Alternatives"/>. The merge is decided by the device identity that both
///         backends put in their identifiers (see <see cref="DeviceKeyOf"/>); only an entry without such an identity
///         falls back to its name.
///     </para>
///     <para>
///         The grouping is a pure function of the entries it is given, and it does not depend on the order in which
///         they are given, so the same cameras always give the same list. The type is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CameraGrouper
{
    /// <summary>
    ///     The backend whose entries are never grouped and never listed: Video for Windows is a legacy backend that the
    ///     capture library cannot open, and its identity (a small number) says nothing about the device.
    /// </summary>
    private const string HiddenBackend = "VideoForWindows";

    /// <summary>
    ///     The text that starts the device path of a backend that identifies a device by its path.
    /// </summary>
    private const string DevicePathPrefix = @"\\?\";

    /// <summary>
    ///     The text that starts the device interface class in a device path, which differs between backends for the
    ///     same device (capture, or video camera).
    /// </summary>
    private const string InterfaceClassMarker = "#{";

    /// <summary>
    ///     The prefix of a key that is built from names, which cannot be mistaken for a device path.
    /// </summary>
    private const string NameKeyPrefix = "name:";

    /// <summary>
    ///     The backends in order of preference, best first; any backend that is not listed follows them.
    /// </summary>
    /// <remarks>
    ///     Media Foundation first because it is the current Windows backend and offers the most formats; DirectShow
    ///     next. This single list is the place to change when a backend proves unreliable for a class of devices.
    /// </remarks>
    private static readonly string[] BackendPreference = ["MediaFoundation", "DirectShow", "AVFoundation", "V4L2"];

    /// <summary>
    ///     Groups backend entries into physical cameras.
    /// </summary>
    /// <param name="entries">
    ///     The backend entries as the source reports them, each with its formats already in their final order. Must
    ///     not be null.
    /// </param>
    /// <returns>
    ///     One description per physical camera: the preferred entry with the others as its alternatives, ordered by
    ///     name (ignoring letter case) and then by group key (ordinal). Entries of the hidden backend are left out. The
    ///     list is empty when no visible entry exists.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entries"/> is null.</exception>
    /// <remarks>
    ///     Entries with a device identity form one camera when the identity is equal. An entry without an identity
    ///     (a virtual or simulated device, V4L2, AVFoundation) joins a camera of the same name (ignoring letter case)
    ///     only when that camera has no entry of the same backend yet, so two cameras of one backend that share a name
    ///     always stay two cameras. When several cameras qualify, the first in the processing order joins; the
    ///     processing order is the preference order, so the result does not depend on the order of
    ///     <paramref name="entries"/>.
    /// </remarks>
    public static IReadOnlyList<CameraInfo> Group(IReadOnlyList<CameraInfo> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        // Hide what can never be opened, and fix the processing order, so that nothing below depends on the order in
        // which the source reported the entries
        var visible = entries
            .Where(entry => !IsHidden(entry))
            .OrderBy(entry => BackendRank(entry.Backend))
            .ThenBy(entry => entry.Backend, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ToList();

        // First pass: entries with a device identity form one camera when the identity is equal
        var groups = new List<List<CameraInfo>>();
        var byDevice = new Dictionary<string, List<CameraInfo>>(StringComparer.Ordinal);
        var withoutIdentity = new List<CameraInfo>();
        foreach (var entry in visible)
        {
            var deviceKey = DeviceKeyOf(entry);
            if (deviceKey == null)
            {
                withoutIdentity.Add(entry);
            }
            else if (byDevice.TryGetValue(deviceKey, out var group))
            {
                group.Add(entry);
            }
            else
            {
                group = [entry];
                byDevice[deviceKey] = group;
                groups.Add(group);
            }
        }

        // Second pass: an entry without an identity joins the first camera of its name that has no entry of its
        // backend yet, and otherwise is a camera of its own
        foreach (var entry in withoutIdentity)
        {
            var target = groups.FirstOrDefault(group => group.Any(member =>
                string.Equals(member.Name, entry.Name, StringComparison.OrdinalIgnoreCase)) &&
                group.All(member => !string.Equals(member.Backend, entry.Backend, StringComparison.Ordinal)));
            if (target == null)
            {
                groups.Add([entry]);
            }
            else
            {
                target.Add(entry);
            }
        }

        // Build one description per group, with a key that is unique and does not depend on the preferred entry
        var usedKeys = new HashSet<string>(StringComparer.Ordinal);
        var cameras = new List<CameraInfo>();
        foreach (var group in groups)
        {
            var key = UniqueKey(KeyOf(group), usedKeys);
            cameras.Add(BuildCamera(group, key));
        }

        // Order by what the user sees (the name), then by the key, so that an index does not change when the
        // preferred backend does
        return cameras
            .OrderBy(camera => camera.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(camera => camera.GroupKey, StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    ///     Gets the device identity of a backend entry: the part of its device path that names the device and not the
    ///     backend's interface to it.
    /// </summary>
    /// <param name="entry">The backend entry.</param>
    /// <returns>
    ///     The identity in lower case, for example <c>\\?\usb#vid_0c45&amp;pid_674f&amp;mi_00#6&amp;1559a4f4&amp;0&amp;0000</c>,
    ///     or <see langword="null"/> when the entry has none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entry"/> is null.</exception>
    /// <remarks>
    ///     The identifier of an entry is the backend, a colon, and the backend's identity. DirectShow and Media
    ///     Foundation identify a device by its device path, <c>\\?\</c> followed by the USB device with its per-device
    ///     instance, then <c>#{interface class}</c>, then <c>\global</c>. Both backends give the same text before the
    ///     interface class, and only the class differs, so that text (without the class, letter case ignored) is the
    ///     identity: two cameras of one model differ in the instance part, and the two backends of one camera do not.
    ///     An identity that is not a device path, such as a V4L2 node or a number, gives no device identity.
    /// </remarks>
    public static string? DeviceKeyOf(CameraInfo entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        // The identity is what follows the backend name and the colon
        var colon = entry.Id.IndexOf(':');
        if (colon < 0)
        {
            return null;
        }

        // Only a device path has a device identity; the interface class closes with a brace after its marker
        var identity = entry.Id[(colon + 1)..];
        if (!identity.StartsWith(DevicePathPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var marker = identity.LastIndexOf(InterfaceClassMarker, StringComparison.Ordinal);
        if (marker <= DevicePathPrefix.Length || identity.IndexOf('}', marker) < 0)
        {
            return null;
        }

        return identity[..marker].ToLowerInvariant();
    }

    /// <summary>
    ///     Decides whether a backend entry is hidden from the list of cameras.
    /// </summary>
    /// <param name="entry">The backend entry.</param>
    /// <returns><see langword="true"/> when the entry is of a backend that can never be opened.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entry"/> is null.</exception>
    public static bool IsHidden(CameraInfo entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.Equals(entry.Backend, HiddenBackend, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Gets the rank of a backend in the order of preference.
    /// </summary>
    /// <param name="backend">The backend name.</param>
    /// <returns>
    ///     The zero-based rank, lower is preferred: Media Foundation, DirectShow, AVFoundation, V4L2, then every
    ///     other backend with the same rank.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="backend"/> is null.</exception>
    public static int BackendRank(string backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        var rank = Array.FindIndex(BackendPreference, name => string.Equals(name, backend, StringComparison.OrdinalIgnoreCase));
        return rank < 0 ? BackendPreference.Length : rank;
    }

    /// <summary>
    ///     Builds the key of a group from what its entries have in common.
    /// </summary>
    /// <param name="group">The entries of one physical camera, in preference order.</param>
    /// <returns>The device identity, or a key built from the smallest name and identity of the entries.</returns>
    /// <remarks>
    ///     Taking the smallest name and identity, not those of the preferred entry, keeps the key (and so the order of
    ///     the cameras) the same when the preference changes.
    /// </remarks>
    private static string KeyOf(List<CameraInfo> group)
    {
        // A camera with a device identity is known by it
        var deviceKey = group.Select(DeviceKeyOf).FirstOrDefault(key => key != null);
        if (deviceKey != null)
        {
            return deviceKey;
        }

        // Otherwise by its name and the identity that the backends gave it
        var name = group.Select(entry => entry.Name.ToLowerInvariant()).Min(StringComparer.Ordinal)!;
        var identity = group.Select(entry => IdentityOf(entry).ToLowerInvariant()).Min(StringComparer.Ordinal)!;
        return string.Create(CultureInfo.InvariantCulture, $"{NameKeyPrefix}{name}|{identity}");
    }

    /// <summary>
    ///     Gets the part of an identifier after the backend name.
    /// </summary>
    /// <param name="entry">The backend entry.</param>
    /// <returns>The identity, or the whole identifier when it has no backend prefix.</returns>
    private static string IdentityOf(CameraInfo entry)
    {
        var colon = entry.Id.IndexOf(':');
        return colon < 0 ? entry.Id : entry.Id[(colon + 1)..];
    }

    /// <summary>
    ///     Makes a key unique among the keys used so far.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="used">The keys used so far; the result is added.</param>
    /// <returns>The key, with a counter appended when two groups would share it.</returns>
    /// <remarks>Two entries that report the very same identifier are two cameras that must not share a session.</remarks>
    private static string UniqueKey(string key, HashSet<string> used)
    {
        var candidate = key;
        var counter = 1;
        while (!used.Add(candidate))
        {
            counter++;
            candidate = string.Create(CultureInfo.InvariantCulture, $"{key}#{counter}");
        }

        return candidate;
    }

    /// <summary>
    ///     Builds the description of one physical camera from its entries.
    /// </summary>
    /// <param name="group">The entries of one physical camera.</param>
    /// <param name="key">The key of the camera.</param>
    /// <returns>The preferred entry, with the other entries as alternatives; all carry the key.</returns>
    private static CameraInfo BuildCamera(List<CameraInfo> group, string key)
    {
        // Put the entries in preference order: the first one is the camera that the list shows
        var ordered = group
            .OrderBy(entry => BackendRank(entry.Backend))
            .ThenBy(entry => entry.Backend, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ToList();

        // The alternatives are never nested, so that a consumer can use any entry as it is
        var alternatives = ordered
            .Skip(1)
            .Select(entry => entry with { Alternatives = [], GroupKey = key })
            .ToList()
            .AsReadOnly();
        return ordered[0] with { Alternatives = alternatives, GroupKey = key };
    }
}
