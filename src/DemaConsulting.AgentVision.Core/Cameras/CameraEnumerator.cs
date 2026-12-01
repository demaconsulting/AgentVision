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
using DemaConsulting.AgentVision.Core.Capture;

namespace DemaConsulting.AgentVision.Core.Cameras;

/// <summary>
///     Lists the cameras of the host in a deterministic order, with the formats each one supports.
/// </summary>
/// <remarks>
///     <para>
///         The enumerator owns the policy of the camera list and leaves discovery to an
///         <see cref="ICameraSource"/>: it takes a private copy of what the source reports, orders the
///         formats and removes duplicate formats, and merges the backend entries of one physical camera into
///         one camera (see the camera grouper). Applications therefore see the same
///         list for the same cameras whichever source reported them, and can refer to a camera by its
///         position in the list, by its name, or by the stable <see cref="CameraInfo.Id"/> of a backend entry.
///     </para>
///     <para>
///         The enumerator holds no state besides its source, so it is as thread-safe as the source.
///     </para>
/// </remarks>
public sealed class CameraEnumerator
{
    /// <summary>
    ///     The source that reports the cameras.
    /// </summary>
    private readonly ICameraSource _source;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraEnumerator"/> class that discovers the cameras
    ///     of the host with the default capture library.
    /// </summary>
    public CameraEnumerator()
        : this(new FlashCapCameraSource())
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraEnumerator"/> class that lists the cameras of
    ///     the given source.
    /// </summary>
    /// <param name="source">The source that reports the cameras. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public CameraEnumerator(ICameraSource source)
    {
        // A missing source could only fail later, far from the mistake, so it is rejected here
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
    }

    /// <summary>
    ///     Lists the cameras that are available now, one entry per physical camera.
    /// </summary>
    /// <returns>
    ///     One <see cref="CameraInfo"/> per physical camera, ordered by name (ignoring letter case) and then by a
    ///     stable key of the device (ordinal; see the camera grouper). A camera that several backends report
    ///     is one entry: the entry of the preferred backend (Media Foundation, then DirectShow, then AVFoundation, then
    ///     V4L2), with the others in <see cref="CameraInfo.Alternatives"/>. Entries of the Video for Windows backend are
    ///     left out, because that backend cannot be opened; <see cref="EnumerateBackends"/> still lists them. Each
    ///     camera's formats are ordered from the largest frame size and then the highest frame rate down (then by pixel
    ///     format name, ordinal, and the wider frame first), without duplicates. The list is empty, not an error, when
    ///     no camera is available, and it is independent of the source's own list. A camera's position in the list is
    ///     its index.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the source returns <see langword="null"/> instead of a list.
    /// </exception>
    /// <remarks>
    ///     Exceptions of the source propagate unchanged. The source is asked again on every call, because
    ///     cameras can be attached and removed between calls.
    /// </remarks>
    public IReadOnlyList<CameraInfo> Enumerate() => CameraGrouper.Group(ReadEntries());

    /// <summary>
    ///     Lists the cameras and the raw backend entries from one snapshot of the source.
    /// </summary>
    /// <returns>
    ///     The result of <see cref="Enumerate"/> and of <see cref="EnumerateBackends"/>, both made from the same single
    ///     read of the source, so every backend entry that belongs to a listed camera is in the raw list, and the
    ///     camera indexes describe exactly these entries.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the source returns <see langword="null"/> instead of a list.
    /// </exception>
    /// <remarks>
    ///     Calling <see cref="Enumerate"/> and <see cref="EnumerateBackends"/> one after the other asks the source
    ///     twice, and a camera that is attached or removed in between makes the two lists disagree; use this method
    ///     when both are shown together.
    /// </remarks>
    public CameraEnumeration EnumerateAll()
    {
        var entries = ReadEntries();
        return new CameraEnumeration(CameraGrouper.Group(entries), OrderBackends(entries));
    }

    /// <summary>
    ///     Lists every backend entry that the source reports, without grouping or hiding.
    /// </summary>
    /// <returns>
    ///     One <see cref="CameraInfo"/> per entry, ordered by backend and then by identifier (both ordinal), each with
    ///     its formats in the order of <see cref="Enumerate"/>. No entry has alternatives. The list is empty, not an
    ///     error, when the source reports nothing.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the source returns <see langword="null"/> instead of a list.
    /// </exception>
    /// <remarks>
    ///     This is the diagnostic view: it shows what each capture backend reports, including the entries that the
    ///     normal list hides, so that a user can see why a camera is listed as it is and select an exact entry by its
    ///     identifier. The index of a camera in <see cref="Enumerate"/> has no meaning here.
    /// </remarks>
    public IReadOnlyList<CameraInfo> EnumerateBackends() => OrderBackends(ReadEntries());

    /// <summary>
    ///     Orders raw backend entries by backend and then by identifier (both ordinal).
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>A new read-only list in order.</returns>
    private static IReadOnlyList<CameraInfo> OrderBackends(IEnumerable<CameraInfo> entries) =>
        entries
            .OrderBy(entry => entry.Backend, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ToList()
            .AsReadOnly();

    /// <summary>
    ///     Finds the camera that a selector names.
    /// </summary>
    /// <param name="selector">
    ///     A non-negative integer (the index in <see cref="Enumerate"/>), a camera name (letter case does not matter),
    ///     or the exact identifier of a backend entry of a camera (the preferred entry or one of its alternatives; an
    ///     entry that the list hides, such as a Video for Windows entry, is not found).
    /// </param>
    /// <returns>
    ///     The camera of that index or name, or exactly the backend entry of that identifier (without alternatives, so
    ///     that only that backend is used).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="selector"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the selector is empty or white space, or when it is a name that several cameras share (the
    ///     message lists their indexes and identifiers).
    /// </exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches; the message lists the cameras.</exception>
    /// <remarks>
    ///     The rules are those of the tool's <c>--camera</c> option: a number is an index and is never retried as a
    ///     name, an exact identifier wins over a name, and a name that two cameras share is an error. The source is asked
    ///     for the cameras on every call.
    /// </remarks>
    public CameraInfo Find(string selector) => CameraSelector.SelectCamera(Enumerate(), selector);

    /// <summary>
    ///     Finds the camera at an index of the list.
    /// </summary>
    /// <param name="index">The zero-based index in <see cref="Enumerate"/>.</param>
    /// <returns>The camera at that index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is negative.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when the list has no camera at that index.</exception>
    /// <remarks>The source is asked for the cameras on every call.</remarks>
    public CameraInfo Find(int index)
    {
        // A negative index is a mistake of the caller, not a camera that is missing
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return Find(index.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    ///     Reads the entries of the source and gives every one its formats in their final order.
    /// </summary>
    /// <returns>A private copy of the entries, in the order that the source reported them.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the source returns <see langword="null"/> instead of a list.
    /// </exception>
    private List<CameraInfo> ReadEntries()
    {
        // Ask the source for the cameras of this moment; a null list breaks the source contract
        var reported = _source.GetCameras()
                       ?? throw new InvalidOperationException("The camera source returned no list.");

        // Copy every entry so that later changes made by the source or the caller cannot alter the
        // result, and put each entry's formats in their documented order
        return reported
            .Select(camera => camera with { Formats = OrderFormats(camera.Formats), Alternatives = [] })
            .ToList();
    }

    /// <summary>
    ///     Orders formats from the largest frame size and the highest frame rate down and removes duplicates.
    /// </summary>
    /// <param name="formats">The formats a camera reported.</param>
    /// <returns>A new read-only list of the distinct formats in order.</returns>
    /// <remarks>
    ///     Largest first puts the formats an application most often wants at the top. The pixel format name
    ///     and then the width (the larger first; with the same area and rate it fixes the height too) are the final
    ///     keys, so that two different formats always have one fixed order and none depends on the source.
    /// </remarks>
    private static IReadOnlyList<CameraFormat> OrderFormats(IReadOnlyList<CameraFormat> formats) =>
        formats
            .Distinct()
            .OrderByDescending(format => (long)format.Width * format.Height)
            .ThenByDescending(format => format.FramesPerSecond)
            .ThenBy(format => format.PixelFormat, StringComparer.Ordinal)
            .ThenByDescending(format => format.Width)
            .ToList()
            .AsReadOnly();
}
