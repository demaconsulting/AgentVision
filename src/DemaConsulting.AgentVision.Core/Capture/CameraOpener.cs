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

namespace DemaConsulting.AgentVision.Core.Capture;

/// <summary>
///     Opens cameras: finds the camera and the format that a request means, starts the camera, and returns a
///     <see cref="CameraSession"/> that keeps it streaming.
/// </summary>
/// <remarks>
///     <para>
///         One opener can open any number of cameras, one session each, and the sessions are independent: closing
///         one never affects another. That is how an application keeps several cameras hot at the same time.
///     </para>
///     <para>
///         Opening is the slow step (the device has to start streaming), and it is done once per camera; the
///         returned session is then used for as many snapshots as needed. The opener keeps no state besides its
///         source, so it is as thread-safe as the source: concurrent <c>Open</c> calls for different cameras are
///         safe with the default source.
///     </para>
/// </remarks>
public sealed class CameraOpener
{
    /// <summary>
    ///     The source that lists and opens the cameras.
    /// </summary>
    private readonly ICameraSource _source;

    /// <summary>
    ///     The clock that the sessions measure time with.
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraOpener"/> class that opens the cameras of the host
    ///     with the default capture library.
    /// </summary>
    public CameraOpener()
        : this(new FlashCapCameraSource())
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraOpener"/> class that opens the cameras of the given
    ///     source.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <remarks>
    ///     The source is the seam for tests and for applications that bring their own cameras, such as a
    ///     simulated camera.
    /// </remarks>
    public CameraOpener(ICameraSource source)
        : this(source, TimeProvider.System)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraOpener"/> class whose sessions measure time with the given
    ///     clock.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <param name="timeProvider">The clock of the sessions. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <remarks>
    ///     The clock is the seam that lets a test advance time by hand instead of waiting for the warm-up or a stale
    ///     frame; the public constructors use the system clock.
    /// </remarks>
    internal CameraOpener(ICameraSource source, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _source = source;
        _timeProvider = timeProvider;
    }

    /// <summary>
    ///     Opens the camera that a selector names.
    /// </summary>
    /// <param name="camera">
    ///     The index of the camera in the list that <see cref="CameraEnumerator.Enumerate"/> returns (a number), the
    ///     identifier of one of its backend entries,
    ///     or its name (letter case does not matter). A purely numeric value is always an index. A name that two
    ///     different cameras share is ambiguous (see the remarks).
    /// </param>
    /// <param name="options">The format request, warm-up, and timeouts; <see langword="null"/> for the defaults.</param>
    /// <returns>
    ///     A session that is streaming. The caller owns it and must dispose it to release the camera. The first
    ///     snapshot may wait for the warm-up to end.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="camera"/> is empty, or is a name that several cameras share (use the index).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is invalid; the message names the option.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches; the message lists the available cameras.</exception>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the camera offers no usable format, or cannot be opened or started (for example when another
    ///     application holds it).
    /// </exception>
    /// <remarks>
    ///     <para>
    ///         The camera list is read again on every call, so a camera that was attached after the application
    ///         started can be opened.
    ///     </para>
    ///     <para>
    ///         <b>One camera, several backends.</b> Windows reports one physical camera through several capture
    ///         backends, and <see cref="CameraEnumerator.Enumerate"/> merges them into one camera: the entry of the
    ///         preferred backend (Media Foundation, then DirectShow), with the others as
    ///         <see cref="CameraInfo.Alternatives"/>. An index or a name selects that camera and opens its preferred
    ///         entry, falling back to the next backend when that one cannot be opened (see
    ///         <see cref="Open(CameraInfo, CameraOpenOptions?)"/>); the identifier of one backend entry selects exactly
    ///         that entry and never falls back. A name that two different
    ///         cameras share is ambiguous and rejected; use the index. The Video for Windows entry (often named
    ///         <c>Default</c>) is not listed, because it cannot be opened.
    ///     </para>
    /// </remarks>
    public CameraSession Open(string camera, CameraOpenOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(camera);

        // Check the options first: a bad request must fail before the machine is asked anything
        var effective = options ?? new CameraOpenOptions();
        effective.Validate(nameof(options));

        // Use the same list and order that the listing shows, so an index means the same camera
        var cameras = new CameraEnumerator(_source).Enumerate();
        return Open(CameraSelector.SelectCamera(cameras, camera), effective);
    }

    /// <summary>
    ///     Opens a camera that was described by the enumeration.
    /// </summary>
    /// <param name="camera">The camera to open, as <see cref="CameraEnumerator"/> described it.</param>
    /// <param name="options">The format request, warm-up, and timeouts; <see langword="null"/> for the defaults.</param>
    /// <returns>
    ///     A session that is streaming. The caller owns it and must dispose it to release the camera.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is invalid; the message names the option.</exception>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the camera offers no usable format, or cannot be opened or started. The message names the
    ///     camera; when the capture library failed, its exception is the inner exception. When the camera has
    ///     <see cref="CameraInfo.Alternatives"/> and every backend failed, the message names every backend with its
    ///     reason and the inner exception is an <see cref="AggregateException"/> of the failures.
    /// </exception>
    /// <remarks>
    ///     <para>
    ///         <b>Backend fallback.</b> A camera that several backends report is tried through its preferred entry
    ///         first. When that entry cannot be opened (the backend fails, times out, or offers no usable format),
    ///         the next entry of <see cref="CameraInfo.Alternatives"/> is tried, in preference order, and the
    ///         session reports the entry that actually opened as <see cref="CameraSession.Camera"/>. A camera
    ///         without alternatives, such as the entry that the identifier of one backend selects, never falls back:
    ///         its failure is reported as it is.
    ///     </para>
    ///     <para>
    ///         When this method throws, no camera is left open: a device that could not be started is not leaked.
    ///     </para>
    /// </remarks>
    public CameraSession Open(CameraInfo camera, CameraOpenOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(camera);
        var effective = options ?? new CameraOpenOptions();
        effective.Validate(nameof(options));

        return OpenFirstWorkingEntry(camera, effective, confirmFirstFrame: false);
    }

    /// <summary>
    ///     Opens a camera that was described by the enumeration and, when the camera has other backends to fall back
    ///     to, makes sure that the backend that opened also delivers a frame.
    /// </summary>
    /// <param name="camera">The camera to open, as <see cref="CameraEnumerator"/> described it.</param>
    /// <param name="options">The format request, warm-up, and timeouts; <see langword="null"/> for the defaults.</param>
    /// <returns>
    ///     A session that is streaming. For a camera with alternatives, the first frame has already arrived, so the
    ///     first snapshot of the session returns at once. The caller owns the session and must dispose it.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="camera"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is invalid; the message names the option.</exception>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the camera cannot be opened, or (for a camera with alternatives) when no backend both opened and
    ///     delivered a frame; see <see cref="Open(CameraInfo, CameraOpenOptions?)"/>.
    /// </exception>
    /// <remarks>
    ///     <para>
    ///         A backend can open a device and then never deliver a frame (it fails or times out waiting for one).
    ///         That is the case this method covers: the session is waited on for its first frame, and when that fails
    ///         (<see cref="CameraTimeoutException"/> or <see cref="CameraDisconnectedException"/>), the session is
    ///         disposed and the next backend is tried.
    ///     </para>
    ///     <para>
    ///         A camera without alternatives has nowhere to fall back to, so this method does not wait for a frame
    ///         and behaves exactly like <see cref="Open(CameraInfo, CameraOpenOptions?)"/>; the first snapshot reports
    ///         the failure. Used by the one-shot snapshot and by the background daemon when it opens a camera.
    ///     </para>
    /// </remarks>
    internal CameraSession OpenWithFirstFrame(CameraInfo camera, CameraOpenOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(camera);
        var effective = options ?? new CameraOpenOptions();
        effective.Validate(nameof(options));

        return OpenFirstWorkingEntry(camera, effective, confirmFirstFrame: true);
    }

    /// <summary>
    ///     Tries the backend entries of a camera in preference order and returns the first one that works.
    /// </summary>
    /// <param name="camera">The camera; its alternatives are the entries to fall back to.</param>
    /// <param name="options">The validated options.</param>
    /// <param name="confirmFirstFrame">Whether an entry only counts as working when it also delivers a frame.</param>
    /// <returns>The session of the first entry that works.</returns>
    /// <exception cref="CameraOpenException">Thrown when no entry works.</exception>
    private CameraSession OpenFirstWorkingEntry(CameraInfo camera, CameraOpenOptions options, bool confirmFirstFrame)
    {
        // A camera with one entry has nowhere to fall back to: its failure is reported in the source's own words
        if (camera.Alternatives.Count == 0)
        {
            return OpenEntry(camera, options);
        }

        // The preferred entry first, then the others in preference order; the alternatives were grouped under the
        // same key, so the session of an alternative still belongs to the same physical camera
        var failures = new List<(CameraInfo Entry, CameraException Failure)>();
        foreach (var entry in new[] { camera }.Concat(camera.Alternatives))
        {
            CameraSession? session = null;
            try
            {
                session = OpenEntry(entry, options);
                if (confirmFirstFrame)
                {
                    // Waits for the warm-up and the first frame, so an entry that opens but never streams is caught here
                    session.Snapshot();
                }

                return session;
            }
            catch (CameraException ex)
            {
                // This backend does not work; release whatever opened and try the next one
                session?.Dispose();
                failures.Add((entry, ex));
            }
        }

        var attempts = failures.Select(failure => $"{failure.Entry.Backend} ({failure.Failure.Message.TrimEnd('.', ' ')})").ToList();
        throw new CameraOpenException(
            $"Camera '{camera.Name}' could not be opened through {JoinWithOr(attempts)}.",
            new AggregateException(failures.Select(failure => (Exception)failure.Failure)));
    }

    /// <summary>
    ///     Opens exactly one backend entry of a camera.
    /// </summary>
    /// <param name="camera">The entry to open.</param>
    /// <param name="options">The validated options.</param>
    /// <returns>The session of the entry.</returns>
    /// <exception cref="CameraOpenException">Thrown when the entry offers no usable format or cannot be opened or started.</exception>
    private CameraSession OpenEntry(CameraInfo camera, CameraOpenOptions options)
    {
        // Decide the format first: a camera with nothing usable fails here, before it is touched
        var format = CameraSelector.SelectFormat(camera, options);

        // The session exists before the device starts so that it can receive the very first frame
        var session = new CameraSession(camera, format, options, _timeProvider);
        try
        {
            var device = _source.Open(camera, format, session.OnFrameArrived, session.OnFaulted)
                         ?? throw new InvalidOperationException("The camera source returned no device handle.");
            session.Start(device);
            return session;
        }
        catch (CameraException)
        {
            // The source already described the failure in the library's own words
            session.Dispose();
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Anything else from a source is a failure to open; say which camera and keep the cause
            session.Dispose();
            throw new CameraOpenException(
                $"Camera '{camera.Name}' could not be opened: {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Joins words into a list that ends with "or".
    /// </summary>
    /// <param name="items">The items; at least one.</param>
    /// <returns>The items separated by commas, with "or" before the last one.</returns>
    private static string JoinWithOr(IReadOnlyList<string> items) => items.Count switch
    {
        1 => items[0],
        2 => $"{items[0]} or {items[1]}",
        _ => string.Join(", ", items.Take(items.Count - 1)) + ", or " + items[^1]
    };
}
