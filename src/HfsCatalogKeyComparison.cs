using MacTypes;

namespace HfsReader;

/// <summary>
/// Represents a comparison key for HfsCatalogKey.
/// </summary>
/// <remarks>
/// Names compare in HFS catalog order (<see cref="HfsNameComparer"/>), so a lookup by name ignores case.
/// </remarks>
/// <param name="ParentIdentifier">The parent identifier of the key.</param>
/// <param name="Name">The name associated with the key.</param>
public readonly record struct HfsCatalogKeyComparison(uint ParentIdentifier, Str31 Name)
{
}
