using MacTypes;

namespace HfsReader;

/// <summary>
/// Represents a node in the HFS file system hierarchy (file or directory).
/// </summary>
public abstract class HfsNode
{
    /// <summary>
    /// Gets the identifier of the parent node.
    /// </summary>
    public uint ParentIdentifier { get; }

    /// <summary>
    /// Gets the name of the node: up to 31 bytes of Mac OS Roman text. Reading, comparing and hashing it don't
    /// allocate; <see cref="Str31.ToString()"/> or the conversion to <see cref="string"/> decodes it.
    /// </summary>
    public Str31 Name { get; }

    /// <summary>
    /// Gets the unique identifier for this node.
    /// </summary>
    public abstract uint Identifier { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsNode"/> class.
    /// </summary>
    /// <param name="parentIdentifier">The identifier of the parent node.</param>
    /// <param name="name">The name of the node.</param>
    public HfsNode(uint parentIdentifier, Str31 name)
    {
        ParentIdentifier = parentIdentifier;
        Name = name;
    }
}
