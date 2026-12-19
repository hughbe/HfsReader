using System.Buffers.Binary;
using System.Diagnostics;
using MacTypes;

namespace HfsReader;

/// <summary>
/// Represents an HFS thread record (file or folder thread) in the catalog.
/// </summary>
public struct HfsThreadRecord
{
    /// <summary>
    /// The minimum size of a thread record in bytes.
    /// </summary>
    public const int MinSize = 15;
    
    /// <summary>
    /// Gets the catalog data record type.
    /// </summary>
    public HfsCatalogDataRecordType Type { get; }
    
    /// <summary>
    /// Gets the first reserved field.
    /// </summary>
    public uint Reserved1 { get; }
    
    /// <summary>
    /// Gets the second reserved field.
    /// </summary>
    public uint Reserved2 { get; }

    /// <summary>
    /// Gets the parent identifier (CNID).
    /// </summary>
    public uint ParentIdentifier { get; }

    /// <summary>
    /// Gets the name of the associated file or directory.
    /// </summary>
    public Str31 Name { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsThreadRecord"/> struct from the given data.
    /// </summary>
    /// <param name="data">The span containing the thread record data.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is shorter than <see cref="MinSize"/>,
    /// is not a thread record, or its name's length byte is more than 31 or counts more bytes than it holds.</exception>
    public HfsThreadRecord(Span<byte> data)
    {
        if (data.Length < MinSize)
        {
            throw new ArgumentException($"Thread record data must be at least {MinSize} bytes long.", nameof(data));
        }

        int offset = 0;

        // The record type
        Type = (HfsCatalogDataRecordType)BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
        offset += 2;
        if (Type != HfsCatalogDataRecordType.FileThread && Type != HfsCatalogDataRecordType.FolderThread)
        {
            throw new ArgumentException($"Expected a thread record type, but found {Type}.", nameof(data));
        }

        // Unknown (Reserved)
        // Array of 32-bit integer values
        Reserved1 = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        offset += 4;

        Reserved2 = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        offset += 4;

        // The parent identifier
        // Contains a CNID
        ParentIdentifier = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
        offset += 4;

        // The name of the associated file or directory
        // A Pascal string in Mac OS Roman: a length byte of at most 31, then the text
        Name = new Str31(data[offset..]);
        offset += 1 + Name.Length;

        Debug.Assert(offset <= data.Length);
    }
}