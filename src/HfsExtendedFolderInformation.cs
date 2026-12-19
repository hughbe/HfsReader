using System.Buffers.Binary;
using System.Diagnostics;

namespace HfsReader;

/// <summary>
/// Represents extended folder information for an HFS folder.
/// </summary>
public struct HfsExtendedFolderInformation
{
    /// <summary>
    /// The size of the extended folder information structure in bytes.
    /// </summary>
    public const int Size = 16;

    /// <summary>
    /// Gets the horizontal scroll position for icon views.
    /// </summary>
    public short ScrollPositionX { get; }

    /// <summary>
    /// Gets the vertical scroll position for icon views.
    /// </summary>
    public short ScrollPositionY { get; }

    /// <summary>
    /// Gets the open directory identifier chain or date added.
    /// </summary>
    public uint OpenDirectoryIdentifierChainOrDateAdded { get; }

    /// <summary>
    /// Gets the extended Finder script code flags.
    /// </summary>
    public byte ExtendedFinderScriptCodeFlags { get; }

    /// <summary>
    /// Gets the extended Finder flags.
    /// </summary>
    public byte ExtendedFinderFlags { get; }

    /// <summary>
    /// Gets the comment identifier assigned by the Finder.
    /// </summary>
    public short Comment { get; }

    /// <summary>
    /// Gets the put-away folder identifier (CNID).
    /// </summary>
    public uint PutAwayFolderIdentifier { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsExtendedFolderInformation"/> struct from the given data.
    /// </summary>
    /// <param name="data">The span containing the extended folder information data.</param>
    /// <exception cref="ArgumentException">Thrown when the data length is not equal to the required size.</exception>
    public HfsExtendedFolderInformation(Span<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Extended folder information data must be exactly {Size} bytes long.", nameof(data));
        }

        int offset = 0;

        // Scroll position
        // The scroll position for icon views
        // A QuickDraw Point: the vertical coordinate, then the horizontal, both signed
        ScrollPositionY = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        ScrollPositionX = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        // If kHfsHasDateAddedMask is not set
        // Open directory identifier chain
        // Signed 32-bit integer
        // Chain of directory identifiers for open folders.
        // Added date and time
        // Contains a POSIX timestamp in UTC
        OpenDirectoryIdentifierChainOrDateAdded = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        offset += 4;

        // Extended finder script code flags
        // These flags are used if the script code flag is set.
        ExtendedFinderScriptCodeFlags = data[offset];
        offset += 1;

        // Extended Finder flags
        // See section: Extended finder flags
        ExtendedFinderFlags = data[offset];
        offset += 1;

        // Comment
        // Signed 16-bit integer
        // If the high-bit is clear, an identifier, assigned by the Finder, for the
        // comment that is displayed in the information window when the user selects
        // a folder and chooses the Get Info command from the File menu.
        Comment = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
        offset += 2;

        // Put away folder identifier
        // Contains a CNID
        PutAwayFolderIdentifier = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        offset += 4;

        Debug.Assert(offset == data.Length, "Did not read the expected number of bytes for HfsExtendedFolderInformation.");
    }
}
