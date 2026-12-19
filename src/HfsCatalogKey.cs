using System.Buffers.Binary;
using System.Diagnostics;
using MacTypes;

namespace HfsReader;

/// <summary>
/// Represents a catalog key in the HFS catalog B-tree.
/// </summary>
public readonly struct HfsCatalogKey : IBTKey<HfsCatalogKey, HfsCatalogKeyComparison>
{
    /// <summary>
    /// Gets the size of the key data.
    /// </summary>
    public byte KeySize { get; }

    /// <summary>
    /// Gets the reserved byte in the key.
    /// </summary>
    public byte Reserved { get; }

    /// <summary>
    /// Gets the parent identifier (CNID) for this key.
    /// </summary>
    public uint ParentIdentifier { get; }

    /// <summary>
    /// Gets the name associated with this key.
    /// </summary>
    public Str31 Name { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsCatalogKey"/> struct from the given data.
    /// </summary>
    /// <param name="data">The span containing the key data.</param>
    /// <param name="bytesRead">Outputs the number of bytes read from the data span.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is empty.</exception>
    /// <exception cref="InvalidDataException">Thrown when the key size is not 0 or 6 to 37, or is more than the bytes
    /// after it in <paramref name="data"/>.</exception>
    public HfsCatalogKey(ReadOnlySpan<byte> data, out int bytesRead)
    {
        if (data.Length < 1)
        {
            throw new ArgumentException("Catalog index key data must be at least 1 byte long.", nameof(data));
        }

        int offset = 0;

        // The key data size
        // Contains the number of bytes after this one: 0 for an empty record, otherwise 6 to 37
        KeySize = data[offset];
        offset += 1;

        if (KeySize is (> 0 and < 6) or > 37)
        {
            throw new InvalidDataException($"Invalid HfsCatalogKey size of {KeySize}.");
        }

        if (1 + KeySize > data.Length)
        {
            throw new InvalidDataException($"HfsCatalogKey size of {KeySize} exceeds available data length of {data.Length - 1}.");
        }

        if (KeySize > 0)
        {

            // Unknown (Reserved)
            Reserved = data[offset];
            offset += 1;

            // The parent identifier
            // Contains a CNID
            ParentIdentifier = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
            offset += 4;

            // Number of characters in the name string
            // The end-of-string character is not included
            // Name string
            // Contains an ASCII string with end-of-string character
            // Contains the name of the file or directory
            var nameLength = data[offset];
            offset += 1;

            // Clamp to the bytes the key holds (at most 31) to read a corrupt length
            var actualNameLength = Math.Min(nameLength, KeySize - 6);
            Name = Str31.FromBytes(data.Slice(offset, actualNameLength));
            offset += actualNameLength;
        }

        bytesRead = 1 + KeySize;
        Debug.Assert(offset <= bytesRead, "Offset after reading HfsCatalogKey should match bytesRead.");
    }

    /// <inheritdoc/>
    public static HfsCatalogKey Create(ReadOnlySpan<byte> data, out int bytesRead) => new(data, out bytesRead);

    /// <inheritdoc/>
    public int CompareTo(HfsCatalogKeyComparison other)
    {
        int parentComparison = ParentIdentifier.CompareTo(other.ParentIdentifier);
        if (parentComparison != 0)
        {
            return parentComparison;
        }

        return HfsNameComparer.Instance.Compare(Name, other.Name);
    }

    /// <inheritdoc/>
    public bool IsParent(HfsCatalogKeyComparison other)
    {
        return other.Name.IsEmpty && ParentIdentifier == other.ParentIdentifier;
    }

    /// <inheritdoc/>
    public override string ToString()
        => $"HfsCatalogKey(ParentIdentifier={ParentIdentifier}, Name='{Name}')";
}
