using System.Buffers.Binary;
using System.Diagnostics;

namespace HfsReader;

/// <summary>
/// Represents folder information for an HFS folder.
/// </summary>
public struct HfsFolderInformation
{
    /// <summary>
    /// The size of the folder information structure in bytes.
    /// </summary>
    public const int Size = 16;

    /// <summary>
    /// Gets the top coordinate of the folder's window.
    /// </summary>
    public short WindowTop { get; }

    /// <summary>
    /// Gets the left coordinate of the folder's window.
    /// </summary>
    public short WindowLeft { get; }

    /// <summary>
    /// Gets the bottom coordinate of the folder's window.
    /// </summary>
    public short WindowBottom { get; }

    /// <summary>
    /// Gets the right coordinate of the folder's window.
    /// </summary>
    public short WindowRight { get; }

    /// <summary>
    /// Gets the Finder flags.
    /// </summary>
    public HfsFinderFlags FinderFlags { get; }

    /// <summary>
    /// Gets the horizontal coordinate of the folder's icon in its parent's window.
    /// </summary>
    public short ParentLocationX { get; }

    /// <summary>
    /// Gets the vertical coordinate of the folder's icon in its parent's window.
    /// </summary>
    public short ParentLocationY { get; }

    /// <summary>
    /// Gets the folder view (manner in which folders are displayed).
    /// </summary>
    public ushort FolderView { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsFolderInformation"/> struct from the given data.
    /// </summary>
    /// <param name="data">The span containing the folder information data.</param>
    /// <exception cref="ArgumentException">Thrown when the data length is not equal to the expected size.</exception>
    public HfsFolderInformation(Span<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Folder information data must be exactly {Size} bytes long.", nameof(data));
        }

        int offset = 0;

        // Window boundaries
        // The position and dimension of the folder’s window
        // Contains top, left, bottom, right-coordinate values
        WindowTop = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        WindowLeft = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        WindowBottom = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        WindowRight = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        // Finder flags
        // See section: Finder flags
        FinderFlags = (HfsFinderFlags)BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
        offset += 2;

        // Location within the parent
        // A QuickDraw Point: the vertical coordinate, then the horizontal, both signed
        // If set to {0, 0}, the Finder will place the item automatically
        ParentLocationY = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        ParentLocationX = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        // Folder view
        // The manner in which folders are displayed.
        FolderView = BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
        offset += 2;

        Debug.Assert(offset == data.Length, "Did not read the expected number of bytes for HfsFolderInformation.");
    }
}
