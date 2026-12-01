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

namespace DemaConsulting.AgentVision.Core.Cameras;

/// <summary>
///     One frame that a camera delivered, as the bytes of a complete image file.
/// </summary>
/// <remarks>
///     <para>
///         The type is the unit that an <see cref="ICameraSource"/> hands to the library; consumers of the library see
///         it as <c>CameraFrame.EncodedData</c>. The bytes are a complete JPEG, PNG, or BMP file image, so a frame can
///         be written to disk as it is, sent over a network without being decoded, or decoded later with
///         <see cref="Imaging.CameraImage.Decode(System.ReadOnlyMemory{byte})"/>.
///     </para>
///     <para>
///         Which format arrives depends on the camera format (<see cref="CameraFormat.PixelFormat"/>): a camera that
///         streams JPEG or PNG delivers its frames as they come from the device, and every other pixel
///         format (such as <c>YUYV</c> or <c>NV12</c>) is converted to an uncompressed 24-bit BMP before it reaches
///         this type. A BMP is much larger than a JPEG of the same frame, which is one reason to prefer a compressed
///         camera format at high resolutions.
///     </para>
///     <para>
///         The array is owned by the receiver of the frame: a camera source never reuses or changes it after
///         it has delivered it, and the receiver must not change it either, because the same bytes can be shared by
///         several holders.
///     </para>
/// </remarks>
public sealed record EncodedFrame
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="EncodedFrame"/> class.
    /// </summary>
    /// <param name="data">The bytes of the image file. Never null and never empty.</param>
    /// <param name="timestamp">
    ///     The time the camera reports for the frame, measured from an arbitrary start. Use it to order or space
    ///     frames, not as a clock time.
    /// </param>
    /// <param name="frameIndex">The running number of the frame that the camera reports, starting at the first frame.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is empty: a frame is a complete image file.</exception>
    public EncodedFrame(byte[] data, TimeSpan timestamp, long frameIndex)
    {
        Data = data;
        Timestamp = timestamp;
        FrameIndex = frameIndex;
    }

    /// <summary>
    ///     Gets the bytes of the image file. Never null and never empty, also on a copy made with <c>with</c>.
    /// </summary>
    public byte[] Data
    {
        get;
        init
        {
            if (value is null)
            {
                throw new ArgumentNullException(nameof(Data), "A frame must contain image data.");
            }
            if (value.Length == 0)
            {
                throw new ArgumentException("A frame must contain image data; the data is empty.", nameof(Data));
            }

            field = value;
        }
    }

    /// <summary>
    ///     Gets the time the camera reports for the frame, measured from an arbitrary start. Use it to order or space
    ///     frames, not as a clock time.
    /// </summary>
    public TimeSpan Timestamp { get; init; }

    /// <summary>
    ///     Gets the running number of the frame that the camera reports, starting at the first frame.
    /// </summary>
    public long FrameIndex { get; init; }
}
