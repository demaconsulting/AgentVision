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
///     A video capture device found on the host, with the formats it supports.
/// </summary>
/// <remarks>
///     <para>
///         The description is a plain value so that applications can show and choose cameras without
///         referencing the capture library that discovered them. A computer can offer one physical camera
///         through several capture backends; each backend reports its own entry, and <see cref="Backend"/>
///         tells the entries apart.
///     </para>
///     <para>
///         Equality compares <see cref="Formats"/> by reference, so compare the lists element by element
///         when two descriptions must be compared by value. The documented invariants are enforced, also by a
///         <c>with</c> expression: an invalid value throws.
///     </para>
/// </remarks>
/// <param name="Id">
///     The stable identifier: the backend name, a colon, and the identity the backend gives the device,
///     for example <c>V4L2:/dev/video0</c>. Never empty.
/// </param>
/// <param name="Name">The device name that the backend reports, such as the friendly name of the camera.</param>
/// <param name="Description">The device description that the backend reports; may equal <paramref name="Name"/>.</param>
/// <param name="Backend">
///     The capture backend that reports the device: <c>DirectShow</c>, <c>MediaFoundation</c>,
///     <c>VideoForWindows</c>, or <c>V4L2</c>.
/// </param>
/// <param name="Formats">
///     The video formats the device supports and that can be captured. Empty when the device offers none that
///     can be captured. Never <see langword="null"/>.
/// </param>
/// <exception cref="ArgumentException">Thrown when the identifier or the backend is empty or white space.</exception>
/// <exception cref="ArgumentNullException">Thrown when the name, the description, or the formats are null.</exception>
public sealed record CameraInfo(
    string Id,
    string Name,
    string Description,
    string Backend,
    IReadOnlyList<CameraFormat> Formats)
{
    /// <summary>
    ///     The validated identifier.
    /// </summary>
    private readonly string _id = Named(Id, nameof(Id));

    /// <summary>
    ///     The validated name.
    /// </summary>
    private readonly string _name = Name ?? throw new ArgumentNullException(nameof(Name));

    /// <summary>
    ///     The validated description.
    /// </summary>
    private readonly string _description = Description ?? throw new ArgumentNullException(nameof(Description));

    /// <summary>
    ///     The validated backend.
    /// </summary>
    private readonly string _backend = Named(Backend, nameof(Backend));

    /// <summary>
    ///     The validated formats.
    /// </summary>
    private readonly IReadOnlyList<CameraFormat> _formats = Formats ?? throw new ArgumentNullException(nameof(Formats));

    /// <summary>
    ///     Gets the stable identifier; never empty.
    /// </summary>
    public string Id
    {
        get => _id;
        init => _id = Named(value, nameof(Id));
    }

    /// <summary>
    ///     Gets the device name that the backend reports; never null.
    /// </summary>
    public string Name
    {
        get => _name;
        init => _name = value ?? throw new ArgumentNullException(nameof(Name));
    }

    /// <summary>
    ///     Gets the device description that the backend reports; never null.
    /// </summary>
    public string Description
    {
        get => _description;
        init => _description = value ?? throw new ArgumentNullException(nameof(Description));
    }

    /// <summary>
    ///     Gets the capture backend that reports the device; never empty.
    /// </summary>
    public string Backend
    {
        get => _backend;
        init => _backend = Named(value, nameof(Backend));
    }

    /// <summary>
    ///     Gets the video formats the device supports and that can be captured; never null, empty when there are none.
    /// </summary>
    public IReadOnlyList<CameraFormat> Formats
    {
        get => _formats;
        init => _formats = value ?? throw new ArgumentNullException(nameof(Formats));
    }

    /// <summary>
    ///     Checks that a text is not empty.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="name">The name of the value, for the message.</param>
    /// <returns>The text.</returns>
    private static string Named(string value, string name)
    {
        if (value == null)
        {
            throw new ArgumentNullException(name);
        }

        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"The {name.ToLowerInvariant()} must not be empty.", name)
            : value;
    }
}
