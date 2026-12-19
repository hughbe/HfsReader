using System.Buffers.Binary;
using System.Text;

namespace HfsReader;

/// <summary>
/// Represents a B-tree structure used in HFS for catalog and extents files.
/// </summary>
public class HfsBTree<TKey, TComparison>
    where TKey : IBTKey<TKey, TComparison>
{
    private readonly Stream _stream;
    private readonly int _streamStartOffset;
    private readonly HfsExtentRecord _extents;
    private readonly int _extentsStartBlock;
    private readonly int _allocationBlockSize;
    private readonly int _nodeSize;

    /// <summary>
    /// Gets the header record of the B-tree.
    /// </summary>
    public BTHeaderRec Header { get; }

    /// <summary>
    /// Gets the root node of the B-tree.
    /// </summary>
    public BTNode RootNode => GetNode(Header.RootNodeNumber);

    private readonly byte[] _blockBuffer;
    /// <summary>
    /// Gets the buffer holding the node that <see cref="GetNode(uint)"/> or <see cref="RootNode"/> read last.
    /// </summary>
    /// <remarks>
    /// Reading another node with <see cref="GetNode(uint)"/> overwrites the buffer. To read a node's records while
    /// reading other nodes, such as when walking the tree, read each node into a buffer of its own with
    /// <see cref="GetNode(uint, Span{byte})"/>.
    /// </remarks>
    public Span<byte> BlockBuffer => _blockBuffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="HfsBTree{TKey, TComparison}"/> class.
    /// </summary>
    /// <param name="stream">The stream containing the B-tree data.</param>
    /// <param name="streamStartOffset">The start offset of the stream.</param>
    /// <param name="extents">The extents describing the B-tree's location.</param>
    /// <param name="extentsStartBlock">The starting block of the extents.</param>
    /// <param name="allocationBlockSize">The size of an allocation block.</param>
    public HfsBTree(Stream stream, int streamStartOffset, HfsExtentRecord extents, int extentsStartBlock, uint allocationBlockSize)
    {
        _stream = stream;
        _streamStartOffset = streamStartOffset;
        _extents = extents; 
        _extentsStartBlock = extentsStartBlock;
        _allocationBlockSize = (int)allocationBlockSize;

        // First, read the header node with a temporary 512-byte buffer (minimum node size)
        // The header node is always at index 0 (beginning of the file).
        Span<byte> tempBuffer = stackalloc byte[512];
        
        var headerOffset = GetHeaderOffset();
        _stream.Seek(headerOffset, SeekOrigin.Begin);
        if (_stream.Read(tempBuffer) != tempBuffer.Length)
        {
            throw new InvalidDataException("Unable to read B-tree header node.");
        }
        
        var headerNode = new BTNode(0, tempBuffer);

        if (headerNode.Descriptor.Kind != BTNodeKind.Header
            || headerNode.Descriptor.Level != 0
            || headerNode.Descriptor.PreviousNodeNumber != 0)
        {
            throw new InvalidDataException("Expected B-tree header node.");
        }

        if (headerNode.Descriptor.RecordCount < 3)
        {
            throw new InvalidDataException($"B-tree header needs at least 3 records, found {headerNode.Descriptor.RecordCount}.");
        }

        var headerRecordOffset = headerNode.RecordOffsets[0];
        if (headerRecordOffset.Size < BTHeaderRec.Size)
        {
            throw new InvalidDataException($"B-tree header record should be {BTHeaderRec.Size} bytes, found {headerRecordOffset.Size} bytes.");
        }

        Header = new BTHeaderRec(tempBuffer.Slice(headerRecordOffset.Offset, headerRecordOffset.Size));
        
        // Now update the node size from the header
        _nodeSize = Header.NodeSize;
        _blockBuffer = new byte[_nodeSize];
    }
    
    /// <summary>
    /// Gets the offset of the B-tree file within the stream.
    /// </summary>
    private int GetHeaderOffset()
    {
        // The B-tree file starts at the first extent
        var extent = _extents[0];
        return _streamStartOffset + (_extentsStartBlock * 512) + (extent.StartBlock * _allocationBlockSize);
    }

    /// <summary>
    /// Reads the node at the specified index in the B-tree into <see cref="BlockBuffer"/>.
    /// </summary>
    /// <param name="nodeIndex">The index of the node to retrieve.</param>
    /// <returns>The <see cref="BTNode"/> at the specified index. Its records are in <see cref="BlockBuffer"/> until
    /// the next node is read.</returns>
    public BTNode GetNode(uint nodeIndex) => GetNode(nodeIndex, _blockBuffer);

    /// <summary>
    /// Reads the node at the specified index in the B-tree into the given buffer.
    /// </summary>
    /// <param name="nodeIndex">The index of the node to retrieve.</param>
    /// <param name="destination">The buffer to read the node into, at least <see cref="BTHeaderRec.NodeSize"/>
    /// bytes. The node's records are read from it.</param>
    /// <returns>The <see cref="BTNode"/> at the specified index.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> is shorter than a node.</exception>
    public BTNode GetNode(uint nodeIndex, Span<byte> destination)
    {
        if (destination.Length < _nodeSize)
        {
            throw new ArgumentException($"The buffer must be at least {_nodeSize} bytes, the size of a node.", nameof(destination));
        }

        destination = destination[.._nodeSize];
        var offset = GetNodeFileOffset(nodeIndex);
        _stream.Seek(offset, SeekOrigin.Begin);

        if (_stream.Read(destination) != destination.Length)
        {
            throw new InvalidDataException("Unable to read B-tree node.");
        }

        return new BTNode(nodeIndex, destination);
    }

    /// <summary>
    /// Find the first leaf node that contains entries for the given parent identifier.
    /// According to the HFS spec, catalog entries are sorted first by parent ID, then by name.
    /// </summary>
    public BTNode? FindFirstMatchingLeafNode(TComparison comparison)
    {
        BTNode currentNode = RootNode;

        while (currentNode.Descriptor.Kind != BTNodeKind.Leaf)
        {
            if (currentNode.Descriptor.Kind == BTNodeKind.Index)
            {
                uint? nextNodeIndex = null;
                for (int i = 0; i < currentNode.Descriptor.RecordCount; i++)
                {
                    var recordOffset = currentNode.RecordOffsets[i];
                    var indexKey = TKey.Create(BlockBuffer.Slice(recordOffset.Offset, recordOffset.Size), out int bytesRead);

                    var index = BinaryPrimitives.ReadUInt32BigEndian(BlockBuffer[(recordOffset.Offset + bytesRead)..]);

                    if (indexKey.CompareTo(comparison) > 0)
                    {
                        // If the current index key is greater than the target parent ID and file name,
                        // stop.
                        // But, this isn't true if we have reached the first matching parent
                        // ID but the name is empty (we want the first entry for that parent
                        // ID).
                        if (nextNodeIndex == null && indexKey.IsParent(comparison))
                        {
                            nextNodeIndex = index;
                        }

                        break;
                    }
                    else
                    {
                        nextNodeIndex = index;
                    }
                }

                if (nextNodeIndex != null)
                {
                    currentNode = GetNode(nextNodeIndex.Value);
                }
                else
                {
                    return null;
                }
            }
        }

        return currentNode;
    }

    private int GetNodeFileOffset(uint nodeIndex)
    {
        // Calculate the byte offset of the node within the catalog file.
        // Each node is _nodeSize bytes (typically 512 for Hfs).
        int nodeByteOffset = (int)(nodeIndex * _nodeSize);
        
        // Find which extent and allocation block contains this byte offset.
        int currentByteOffset = 0;
        
        for (int i = 0; i < 3; i++)
        {
            var currentExtent = _extents[i];
            if (currentExtent.BlockCount == 0)
            {
                break;
            }
            
            int extentBytes = currentExtent.BlockCount * _allocationBlockSize;
            
            if (nodeByteOffset < currentByteOffset + extentBytes)
            {
                // The node is in this extent
                int offsetWithinExtent = nodeByteOffset - currentByteOffset;
                int absoluteOffset = _streamStartOffset + 
                    (_extentsStartBlock * 512) + 
                    (currentExtent.StartBlock * _allocationBlockSize) + 
                    offsetWithinExtent;
                return absoluteOffset;
            }
            
            currentByteOffset += extentBytes;
        }

        throw new InvalidDataException($"Catalog node index {nodeIndex} is out of range of the catalog file extents.");
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var sb = new StringBuilder();
        DumpNodeStructure(Header.RootNodeNumber, 0, sb);
        return sb.ToString();
    }

    // Each node is read into a buffer of its own, so reading its children leaves its records in place.
    private void DumpNodeStructure(uint nodeIndex, int level, StringBuilder sb)
    {
        var buffer = new byte[_nodeSize];
        var node = GetNode(nodeIndex, buffer);

        sb.AppendLine($"{new string(' ', level * 2)}Node {node.NodeIndex} (Level {node.Descriptor.Level}, Type {node.Descriptor.Kind}, Records {node.Descriptor.RecordCount})");
        
        if (node.Descriptor.Kind == BTNodeKind.Index)
        {
            for (int i = 0; i < node.Descriptor.RecordCount; i++)
            {
                var recordOffset = node.RecordOffsets[i];
                var indexKey = TKey.Create(buffer.AsSpan(recordOffset.Offset, recordOffset.Size), out int bytesRead);
                var childNodeIndex = BinaryPrimitives.ReadUInt32BigEndian(buffer.AsSpan(recordOffset.Offset + bytesRead));

                sb.AppendLine($"{new string(' ', (level + 1) * 2)}Index Key: {indexKey}, Child Node: {childNodeIndex}");

                DumpNodeStructure(childNodeIndex, level + 2, sb);
            }
        }
        else if (node.Descriptor.Kind == BTNodeKind.Leaf)
        {
            for (int i = 0; i < node.Descriptor.RecordCount; i++)
            {
                var recordOffset = node.RecordOffsets[i];
                var leafKey = TKey.Create(buffer.AsSpan(recordOffset.Offset, recordOffset.Size), out _);

                sb.AppendLine($"{new string(' ', (level + 1) * 2)}Leaf Key: {leafKey}");
            }
        }
    }
}
