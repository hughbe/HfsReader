using MacTypes;

namespace HfsReader;

/// <summary>
/// Represents a comparison key for HfsCatalogKey.
/// </summary>
/// <remarks>
/// Names compare byte by byte as Mac OS Roman, not in the case-insensitive order HFS sorts its catalog in. The two
/// orders agree for the empty name, which is what <see cref="HfsVolume"/> searches with to find the first record of a
/// folder.
/// </remarks>
/// <param name="ParentIdentifier">The parent identifier of the key.</param>
/// <param name="Name">The name associated with the key.</param>
public readonly record struct HfsCatalogKeyComparison(uint ParentIdentifier, Str31 Name)
{
}
