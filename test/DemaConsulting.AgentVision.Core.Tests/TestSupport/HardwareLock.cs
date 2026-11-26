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

using System.Diagnostics;

namespace DemaConsulting.AgentVision.Core.Tests.TestSupport;

/// <summary>
///     An exclusive lock on a file in the temporary folder, shared by all hardware test hosts of the user.
/// </summary>
/// <remarks>
///     <para>
///         One process at a time can open a camera, but the test hosts of the two target frameworks run at the same
///         time, and the hardware tests of the library and of the tool open the same cameras. Every hardware test holds
///         this lock for its whole run, so the hardware tests of all hosts run one after another.
///     </para>
///     <para>
///         The share mode <see cref="FileShare.None"/> is a mandatory lock on Windows and an advisory lock on Unix, so
///         either way a second process cannot hold the file at the same time. The operating system releases the lock
///         when the process ends, so a crashed test host cannot leave it behind. The file itself is never deleted,
///         because deleting it would race with a process that is about to open it.
///     </para>
/// </remarks>
internal sealed class HardwareLock : IDisposable
{
    /// <summary>
    ///     The time to wait for another test host before the test fails.
    /// </summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     The time to wait between two attempts to take the lock.
    /// </summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>
    ///     The open lock file; closing it releases the lock.
    /// </summary>
    private readonly FileStream _stream;

    /// <summary>
    ///     Initializes a new instance of the <see cref="HardwareLock"/> class and waits for the lock.
    /// </summary>
    /// <exception cref="TimeoutException">Another test host held the lock for longer than the wait limit.</exception>
    public HardwareLock()
    {
        var path = Path.Combine(Path.GetTempPath(), "agentvision-hardware-tests.lock");
        var started = Stopwatch.GetTimestamp();

        while (true)
        {
            try
            {
                _stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException) when (Stopwatch.GetElapsedTime(started) < WaitLimit)
            {
                // Another test host holds the lock; try again shortly
                Thread.Sleep(RetryDelay);
            }
            catch (IOException exception)
            {
                throw new TimeoutException(
                    $"Another test host held the hardware test lock file '{path}' for more than {WaitLimit.TotalMinutes:0} minutes.",
                    exception);
            }
        }
    }

    /// <summary>
    ///     Releases the lock.
    /// </summary>
    public void Dispose()
    {
        _stream.Dispose();
    }
}
