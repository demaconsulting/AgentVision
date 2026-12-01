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

namespace DemaConsulting.AgentVision.Core.Daemon;

/// <summary>
///     A camera that the registry holds open, with what a caller needs to describe it.
/// </summary>
/// <param name="Session">The open camera. The registry owns it: callers must not dispose it.</param>
/// <param name="Index">The index of the camera in the registry's latest camera list, or <see langword="null"/>.</param>
/// <param name="AlreadyOpen"><see langword="true"/> when the camera was already open, so no options were applied.</param>
internal sealed record OpenedCamera(CameraSession Session, int? Index, bool AlreadyOpen);

/// <summary>
///     A camera that the registry closed.
/// </summary>
/// <param name="Camera">The camera that was closed.</param>
/// <param name="Format">The format that it streamed in.</param>
/// <param name="Index">The index of the camera in the registry's latest camera list, or <see langword="null"/>.</param>
internal sealed record ClosedCamera(CameraInfo Camera, CameraFormat Format, int? Index);

/// <summary>
///     The state of one open camera at the moment of the status call.
/// </summary>
/// <param name="Camera">The camera.</param>
/// <param name="Format">The format that it streams in.</param>
/// <param name="Index">The index of the camera in the registry's latest camera list, or <see langword="null"/>.</param>
/// <param name="OpenedAt">When the camera started streaming.</param>
/// <param name="FramesReceived">How many frames the camera has delivered.</param>
/// <param name="LastFrameAge">How old the latest served frame is, or <see langword="null"/> before the first one.</param>
/// <param name="State"><c>starting</c>, <c>streaming</c>, or <c>stale</c>.</param>
internal sealed record CameraStatusEntry(
    CameraInfo Camera,
    CameraFormat Format,
    int? Index,
    DateTimeOffset OpenedAt,
    long FramesReceived,
    TimeSpan? LastFrameAge,
    string State);

/// <summary>
///     Holds the open ("hot") cameras of the daemon: one session per physical camera, opened once and kept until it
///     is closed.
/// </summary>
/// <remarks>
///     <para>
///         The registry exists so that the daemon's request handling is free of concurrency details. It
///         guarantees that many simultaneous requests for one camera open it exactly once (the others wait for
///         the open that is running), that different cameras open independently and in parallel, that closing a
///         camera never disturbs another, and that a session that failed is removed so that the next request opens
///         the camera afresh. A camera is one physical camera, however many backends report it: the index, the
///         name, and the identifier of any of its backend entries all reach the same session, and a request that
///         names the identifier of another backend entry than the one it is open through fails instead of opening
///         the camera a second time.
///     </para>
///     <para>
///         A hot request must not enumerate devices (that can take hundreds of milliseconds), so the registry keeps
///         the camera list of the last enumeration. The list is read again on first use, when a selector matches
///         nothing, before a camera that is not open is opened (so a newly attached camera is seen and an index
///         stays the one the listing shows), and after a session failed. Because only that list decides what an
///         index means for a camera that is already open, an index can be stale after cameras were attached or
///         removed without any camera being opened; a name or an identifier never is.
///     </para>
///     <para>
///         Every member is thread-safe. A session handed out by <see cref="GetOrOpen"/> remains owned by the
///         registry; the caller only uses it.
///     </para>
/// </remarks>
internal sealed class CameraRegistry : IDisposable
{
    /// <summary>
    ///     The state of a camera that has not delivered a frame after the warm-up yet.
    /// </summary>
    public const string StartingState = "starting";

    /// <summary>
    ///     The state of a camera that delivers frames.
    /// </summary>
    public const string StreamingState = "streaming";

    /// <summary>
    ///     The state of a camera whose latest frame is older than the stale-frame timeout.
    /// </summary>
    public const string StaleState = "stale";

    /// <summary>
    ///     The source that lists and opens the cameras.
    /// </summary>
    private readonly ICameraSource _source;

    /// <summary>
    ///     The clock that the opened sessions measure time with.
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    ///     Protects <see cref="_entries"/>, <see cref="_cameras"/>, and <see cref="_closed"/>. Never held while a
    ///     camera is opened or closed.
    /// </summary>
    private readonly object _gate = new();

    /// <summary>
    ///     One entry per physical camera that was ever opened, by group key (see <see cref="CameraInfo"/>), so that
    ///     every backend entry of one camera shares the entry. Entries are never removed: there are as many
    ///     as cameras.
    /// </summary>
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>
    ///     The camera list of the latest enumeration, or <see langword="null"/> when it must be read again.
    /// </summary>
    private IReadOnlyList<CameraInfo>? _cameras;

    /// <summary>
    ///     Whether the registry was shut down; after that no camera is opened.
    /// </summary>
    private bool _closed;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraRegistry"/> class with no camera open.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public CameraRegistry(ICameraSource source)
        : this(source, TimeProvider.System)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="CameraRegistry"/> class whose sessions measure time with the given
    ///     clock.
    /// </summary>
    /// <param name="source">The source that lists and opens the cameras. Must not be null.</param>
    /// <param name="timeProvider">The clock of the sessions. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <remarks>The clock is the seam that lets a test advance time by hand; the public constructor uses the system clock.</remarks>
    internal CameraRegistry(ICameraSource source, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _source = source;
        _timeProvider = timeProvider;
    }

    /// <summary>
    ///     Returns the open session of a camera, opening the camera first when it is not open.
    /// </summary>
    /// <param name="selector">The index, identifier, or name of the camera.</param>
    /// <param name="options">The options for a camera that has to be opened; ignored for a camera that is already open.</param>
    /// <returns>The open camera and whether it was open before.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the selector is empty or names a name that several cameras share.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is invalid.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches.</exception>
    /// <exception cref="CameraOpenException">Thrown when the camera cannot be opened.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the registry was shut down.</exception>
    /// <remarks>
    ///     A camera that is already open is found without enumerating devices. Otherwise requests for the same camera
    ///     take turns on that camera's own gate: the first opens it, the others find it open. Other cameras are not
    ///     blocked, because the gate belongs to one camera and the registry's own lock is never held during an open.
    /// </remarks>
    public OpenedCamera GetOrOpen(string selector, CameraOpenOptions options)
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(options);
        ThrowIfClosed();

        // Fast path: the camera that the selector names (from the cached list) is already open
        var (camera, index, refreshed) = Resolve(selector, forceRefresh: false);
        if (TryGetHot(camera.GroupKeyOrId) is { } hot)
        {
            return new OpenedCamera(EnsureSameBackend(camera, hot, index), index, AlreadyOpen: true);
        }

        // Cold path: read the list again, because the camera may have been attached or the order may have changed
        // (unless the lookup above has just read it)
        if (!refreshed)
        {
            (camera, index, _) = Resolve(selector, forceRefresh: true);
        }

        var entry = GetEntry(camera.GroupKeyOrId);
        lock (entry.Gate)
        {
            // Another request may have opened the camera while this one waited for the gate
            ThrowIfClosed();
            if (entry.Session is { IsClosed: false } existing)
            {
                return new OpenedCamera(EnsureSameBackend(camera, existing, index), index, AlreadyOpen: true);
            }

            options.Validate(nameof(options));

            // A camera that several backends report falls back to the next backend when the preferred one does not
            // open or delivers no frame; the entry that works is the one that stays hot
            var session = new CameraOpener(_source, _timeProvider).OpenWithFirstFrame(camera, options);
            entry.Options = options;
            entry.Session = session;
            return new OpenedCamera(session, index, AlreadyOpen: false);
        }
    }

    /// <summary>
    ///     Closes one open camera.
    /// </summary>
    /// <param name="selector">The index, identifier, or name of the camera.</param>
    /// <returns>The camera that was closed, or <see langword="null"/> when the selector names a camera that is not open.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="selector"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the selector is empty or names a name that several cameras share.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches.</exception>
    /// <remarks>
    ///     When the camera is being opened, the call waits for the open to finish and then closes it, so the result
    ///     is deterministic. The camera is stopped when the call returns.
    /// </remarks>
    public ClosedCamera? Close(string selector)
    {
        ArgumentNullException.ThrowIfNull(selector);

        // A closed registry has nothing open; the selector is still checked so that mistakes are reported alike
        var (camera, index, _) = Resolve(selector, forceRefresh: false);
        Entry? entry;
        lock (_gate)
        {
            _entries.TryGetValue(camera.GroupKeyOrId, out entry);
        }

        return entry == null ? null : CloseEntry(entry, index);
    }

    /// <summary>
    ///     Closes every open camera.
    /// </summary>
    /// <returns>The cameras that were closed, ordered by index; empty when none was open.</returns>
    /// <remarks>
    ///     Idempotent: closing when nothing is open returns an empty list. Cameras that are opened afterwards are
    ///     not affected, which is the difference from <see cref="Dispose"/>.
    /// </remarks>
    public IReadOnlyList<ClosedCamera> CloseAll()
    {
        List<Entry> entries;
        lock (_gate)
        {
            entries = _entries.Values.ToList();
        }

        return CloseEntries(entries);
    }

    /// <summary>
    ///     Removes and disposes a session that failed, so that the next request opens the camera again.
    /// </summary>
    /// <param name="session">The session that failed.</param>
    /// <remarks>
    ///     Only the given session is removed: when another request already replaced it, the new session stays.
    ///     The camera list is read again at the next opportunity, because a failed camera often means that the
    ///     set of devices changed.
    /// </remarks>
    public void Evict(CameraSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        Entry? entry;
        lock (_gate)
        {
            entry = _entries.Values.FirstOrDefault(candidate => ReferenceEquals(candidate.Session, session));
            _cameras = null;
        }

        if (entry != null)
        {
            lock (entry.Gate)
            {
                if (ReferenceEquals(entry.Session, session))
                {
                    entry.Session = null;
                }
            }
        }

        // Disposing is idempotent, so a session that was not found (already closed) is harmless here
        session.Dispose();
    }

    /// <summary>
    ///     Describes every open camera.
    /// </summary>
    /// <returns>One entry per open camera, ordered by index and then identifier; empty when none is open.</returns>
    /// <remarks>
    ///     The call never waits for a camera that is being opened and never enumerates devices; the index is the one
    ///     of the latest camera list.
    /// </remarks>
    public IReadOnlyList<CameraStatusEntry> GetStatus()
    {
        List<Entry> entries;
        IReadOnlyList<CameraInfo>? list;
        lock (_gate)
        {
            entries = _entries.Values.ToList();
            list = _cameras;
        }

        var result = new List<CameraStatusEntry>();
        foreach (var entry in entries)
        {
            var session = Volatile.Read(ref entry.Session);
            var options = entry.Options;
            if (session == null || session.IsClosed || options == null)
            {
                continue;
            }

            // The state follows what the session shows: no frame yet, a recent frame, or a silent camera
            var age = session.LastFrameAge;
            var state = StreamingState;
            if (age == null)
            {
                state = StartingState;
            }
            else if (age > options.StaleFrameTimeout)
            {
                state = StaleState;
            }
            result.Add(new CameraStatusEntry(
                session.Camera,
                session.Format,
                IndexOf(list, session.Camera),
                session.OpenedAt,
                session.FramesReceived,
                age,
                state));
        }

        return result
            .OrderBy(status => status.Index ?? int.MaxValue)
            .ThenBy(status => status.Camera.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///     Gets the sessions of every camera that is open and has delivered a frame.
    /// </summary>
    /// <returns>One entry per such camera, ordered by index and then identifier; empty when none is open.</returns>
    /// <remarks>
    ///     Used by the snap of all cameras. The call never waits for a camera that is being opened and never
    ///     enumerates devices; the index is the one of the latest camera list.
    /// </remarks>
    public IReadOnlyList<OpenedCamera> GetOpenSessions()
    {
        List<Entry> entries;
        IReadOnlyList<CameraInfo>? list;
        lock (_gate)
        {
            entries = _entries.Values.ToList();
            list = _cameras;
        }

        return entries
            .Select(entry => Volatile.Read(ref entry.Session))
            .Where(session => session is { IsClosed: false, IsReady: true })
            .Select(session => new OpenedCamera(session!, IndexOf(list, session!.Camera), AlreadyOpen: true))
            .OrderBy(opened => opened.Index ?? int.MaxValue)
            .ThenBy(opened => opened.Session.Camera.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///     Closes every camera and refuses to open another one.
    /// </summary>
    /// <remarks>
    ///     Idempotent. This is the shutdown of the daemon: a request that arrives while the daemon stops cannot
    ///     open a camera that would never be closed. See <see cref="Shutdown"/>.
    /// </remarks>
    public void Dispose() => Shutdown();

    /// <summary>
    ///     Closes every camera and refuses to open another one, and reports what was closed.
    /// </summary>
    /// <returns>The cameras that were closed, ordered by index; empty when none was open.</returns>
    /// <remarks>
    ///     Idempotent: the second call closes nothing. The refusal is set before the cameras are closed, so a
    ///     request that races with the shutdown cannot open a camera behind it.
    /// </remarks>
    public IReadOnlyList<ClosedCamera> Shutdown()
    {
        List<Entry> entries;
        lock (_gate)
        {
            _closed = true;
            entries = _entries.Values.ToList();
        }

        return CloseEntries(entries);
    }

    /// <summary>
    ///     Finds the camera that a selector names, using the cached list unless told or forced to read it again.
    /// </summary>
    /// <param name="selector">The index, identifier, or name.</param>
    /// <param name="forceRefresh">Whether to read the camera list again before selecting.</param>
    /// <returns>The camera, its index in the list that was used, and whether the list was read from the source.</returns>
    /// <exception cref="ArgumentException">Thrown when the selector is empty or ambiguous.</exception>
    /// <exception cref="CameraNotFoundException">Thrown when no camera matches, also after reading the list again.</exception>
    private (CameraInfo Camera, int? Index, bool Refreshed) Resolve(string selector, bool forceRefresh)
    {
        // Use the cached list when there is one; a miss on a cached list may only mean that it is old
        var list = forceRefresh ? null : Volatile.Read(ref _cameras);
        if (list != null)
        {
            try
            {
                var (cached, cachedIndex) = Select(list, selector);
                return (cached, cachedIndex, false);
            }
            catch (CameraNotFoundException)
            {
                // Fall through and read the list again
            }
        }

        var (camera, index) = Select(Refresh(), selector);
        return (camera, index, true);
    }

    /// <summary>
    ///     Selects a camera from a list.
    /// </summary>
    /// <param name="list">The camera list.</param>
    /// <param name="selector">The index, identifier, or name.</param>
    /// <returns>The camera and its index in the list.</returns>
    private static (CameraInfo Camera, int? Index) Select(IReadOnlyList<CameraInfo> list, string selector)
    {
        var camera = CameraSelector.SelectCamera(list, selector);
        return (camera, IndexOf(list, camera));
    }

    /// <summary>
    ///     Reads the camera list from the source and keeps it.
    /// </summary>
    /// <returns>The new list.</returns>
    private IReadOnlyList<CameraInfo> Refresh()
    {
        var list = new CameraEnumerator(_source).Enumerate();
        lock (_gate)
        {
            _cameras = list;
        }

        return list;
    }

    /// <summary>
    ///     Finds the index of a camera in a list.
    /// </summary>
    /// <param name="list">The list, or <see langword="null"/> when none is known.</param>
    /// <param name="camera">The camera, as any of its backend entries.</param>
    /// <returns>The index, or <see langword="null"/> when the camera is not in the list.</returns>
    /// <remarks>
    ///     Cameras are compared by their group key, so a camera is found whichever of its backend entries the value
    ///     describes.
    /// </remarks>
    private static int? IndexOf(IReadOnlyList<CameraInfo>? list, CameraInfo camera)
    {
        if (list == null)
        {
            return null;
        }

        for (var index = 0; index < list.Count; index++)
        {
            if (string.Equals(list[index].GroupKeyOrId, camera.GroupKeyOrId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    ///     Checks that a request that names one exact backend entry does not meet a camera that is open through
    ///     another backend.
    /// </summary>
    /// <param name="requested">The camera that the selector named; an exact backend entry has no alternatives.</param>
    /// <param name="hot">The open session of that camera.</param>
    /// <param name="index">The index of the camera, or <see langword="null"/>.</param>
    /// <returns>The open session.</returns>
    /// <exception cref="CameraOpenException">
    ///     Thrown when the request names a backend entry that is not the one the camera is open through.
    /// </exception>
    /// <remarks>
    ///     A request by index or name accepts the camera as it is open, whichever backend it opened through, because it
    ///     does not care. A request by the identifier of a backend entry does, and one physical camera must never be
    ///     opened twice, so it fails and says how to proceed. A camera with no other backend entry always matches.
    /// </remarks>
    private static CameraSession EnsureSameBackend(CameraInfo requested, CameraSession hot, int? index)
    {
        if (requested.Alternatives.Count == 0 && !string.Equals(hot.Camera.Id, requested.Id, StringComparison.Ordinal))
        {
            var label = index == null ? $"'{requested.Name}'" : $"{index} ('{requested.Name}')";
            throw new CameraOpenException(
                $"Camera {label} is open through {hot.Camera.Backend}, not through {requested.Backend}. " +
                "Close it first, or select it by index or name.");
        }

        return hot;
    }

    /// <summary>
    ///     Gets the open session of a camera, if there is one.
    /// </summary>
    /// <param name="id">The group key of the camera.</param>
    /// <returns>The session, or <see langword="null"/> when the camera is not open.</returns>
    private CameraSession? TryGetHot(string id)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(id, out var entry))
            {
                var session = Volatile.Read(ref entry.Session);
                return session is { IsClosed: false } ? session : null;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the entry of a camera, creating it when the camera was never opened.
    /// </summary>
    /// <param name="id">The group key of the camera.</param>
    /// <returns>The entry.</returns>
    private Entry GetEntry(string id)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var entry))
            {
                entry = new Entry();
                _entries[id] = entry;
            }

            return entry;
        }
    }

    /// <summary>
    ///     Closes several entries and describes the cameras that were open.
    /// </summary>
    /// <param name="entries">The entries to close.</param>
    /// <returns>The cameras that were closed, ordered by index and then identifier.</returns>
    private List<ClosedCamera> CloseEntries(List<Entry> entries)
    {
        IReadOnlyList<CameraInfo>? list;
        lock (_gate)
        {
            list = _cameras;
        }

        var closed = new List<ClosedCamera>();
        foreach (var entry in entries)
        {
            if (CloseEntry(entry, null, list) is { } camera)
            {
                closed.Add(camera);
            }
        }

        return closed
            .OrderBy(camera => camera.Index ?? int.MaxValue)
            .ThenBy(camera => camera.Camera.Id, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    ///     Closes the session of one entry, when it has one.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="index">The index to report, or <see langword="null"/> to look it up in <paramref name="list"/>.</param>
    /// <param name="list">The camera list that gives the index; the latest one when <see langword="null"/>.</param>
    /// <returns>The camera that was closed, or <see langword="null"/> when the entry had no open session.</returns>
    private ClosedCamera? CloseEntry(Entry entry, int? index, IReadOnlyList<CameraInfo>? list = null)
    {
        CameraSession? session;
        lock (entry.Gate)
        {
            session = entry.Session;
            entry.Session = null;
        }

        if (session == null)
        {
            return null;
        }

        // Stop the camera outside the gate of the entry: stopping can take a moment and must not block a
        // request that only wants to know whether the camera is open
        var result = new ClosedCamera(
            session.Camera,
            session.Format,
            index ?? IndexOf(list ?? Volatile.Read(ref _cameras), session.Camera));
        session.Dispose();
        return result;
    }

    /// <summary>
    ///     Fails when the registry was shut down.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the registry was shut down.</exception>
    private void ThrowIfClosed()
    {
        bool closed;
        lock (_gate)
        {
            closed = _closed;
        }

        ObjectDisposedException.ThrowIf(closed, this);
    }

    /// <summary>
    ///     The slot of one camera: its gate and its session.
    /// </summary>
    private sealed class Entry
    {
        /// <summary>
        ///     The gate that serializes opening and closing this camera.
        /// </summary>
        public readonly object Gate = new();

        /// <summary>
        ///     The options the session was opened with; written with the session, under the gate.
        /// </summary>
        public CameraOpenOptions? Options;

        /// <summary>
        ///     The open session, or <see langword="null"/> when the camera is not open. Written under the gate and
        ///     read with volatile reads.
        /// </summary>
        public CameraSession? Session;
    }
}
