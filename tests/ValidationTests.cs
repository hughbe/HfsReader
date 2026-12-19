using System.Buffers.Binary;
using MacTypes;

namespace HfsReader.Tests;

public class ValidationTests
{
    #region HfsDisk

    [Fact]
    public void HfsDisk_NullStream_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("stream", () => new HfsDisk(null!));
    }

    [Fact]
    public void HfsDisk_NonSeekableStream_ThrowsArgumentException()
    {
        using var stream = new NonSeekableStream();
        Assert.Throws<ArgumentException>("stream", () => new HfsDisk(stream));
    }

    [Fact]
    public void HfsDisk_NonReadableStream_ThrowsArgumentException()
    {
        using var stream = new NonReadableStream();
        Assert.Throws<ArgumentException>("stream", () => new HfsDisk(stream));
    }

    #endregion

    #region HfsMasterDirectoryBlock

    [Fact]
    public void HfsMasterDirectoryBlock_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[511];
        Assert.Throws<ArgumentException>("data", () => new HfsMasterDirectoryBlock(data));
    }

    [Fact]
    public void HfsMasterDirectoryBlock_InvalidSignature_ThrowsInvalidDataException()
    {
        var data = new byte[512];
        // Set an invalid signature (0x0000)
        data[0] = 0x00;
        data[1] = 0x00;
        Assert.Throws<InvalidDataException>(() => new HfsMasterDirectoryBlock(data));
    }

    [Fact]
    public void HfsMasterDirectoryBlock_MfsSignature_ThrowsInvalidDataException()
    {
        var data = new byte[512];
        // Set MFS signature (0xD2D7)
        data[0] = 0xD2;
        data[1] = 0xD7;
        var ex = Assert.Throws<InvalidDataException>(() => new HfsMasterDirectoryBlock(data));
        Assert.Contains("Macintosh File System (MFS)", ex.Message);
    }

    [Fact]
    public void HfsMasterDirectoryBlock_ZeroAllocationBlockSize_ThrowsInvalidDataException()
    {
        var data = CreateValidMdbData();
        // Set AllocationBlockSize to 0 (offset 20, 4 bytes big-endian)
        data[20] = 0;
        data[21] = 0;
        data[22] = 0;
        data[23] = 0;
        Assert.Throws<InvalidDataException>(() => new HfsMasterDirectoryBlock(data));
    }

    [Fact]
    public void HfsMasterDirectoryBlock_NonMultipleOf512AllocationBlockSize_ThrowsInvalidDataException()
    {
        var data = CreateValidMdbData();
        // Set AllocationBlockSize to 513 (not a multiple of 512)
        data[20] = 0;
        data[21] = 0;
        data[22] = 0x02;
        data[23] = 0x01; // 513 big-endian
        Assert.Throws<InvalidDataException>(() => new HfsMasterDirectoryBlock(data));
    }

    [Fact]
    public void HfsMasterDirectoryBlock_ValidAllocationBlockSize_DoesNotThrow()
    {
        var data = CreateValidMdbData();
        var mdb = new HfsMasterDirectoryBlock(data);
        Assert.Equal(512u, mdb.AllocationBlockSize);
    }

    [Fact]
    public void HfsMasterDirectoryBlock_VolumeLabel_KeepsLengthByteAndNul()
    {
        var data = CreateValidMdbData();
        // The volume label at offset 36: length 4, then "Ma", a NUL and ™ (Mac OS Roman 0xAA), then a byte after the text.
        byte[] label = [4, .. "Ma"u8, 0x00, 0xAA, (byte)'!'];
        label.CopyTo(data, VolumeLabelOffset);

        var mdb = new HfsMasterDirectoryBlock(data);

        Assert.Equal(4, mdb.VolumeLabel.Length);
        Assert.Equal("Ma\0™", mdb.VolumeLabel.ToString());
        Assert.True(mdb.VolumeLabel.Equals("Ma\0™"));
        Assert.Equal(label, mdb.VolumeLabel.AsReadOnlySpan()[..label.Length].ToArray());
    }

    [Fact]
    public void HfsMasterDirectoryBlock_FullLengthVolumeLabel_ReadsAll27Bytes()
    {
        var data = CreateValidMdbData();
        data[VolumeLabelOffset] = Str27.Capacity;
        "ABCDEFGHIJKLMNOPQRSTUVWXYZ0"u8.CopyTo(data.AsSpan(VolumeLabelOffset + 1));
        // The backup date follows the label's 28 bytes.
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(VolumeLabelOffset + Str27.Size), 1);

        var mdb = new HfsMasterDirectoryBlock(data);

        Assert.Equal("ABCDEFGHIJKLMNOPQRSTUVWXYZ0", mdb.VolumeLabel);
        Assert.Equal(1u, mdb.BackupDateTime.Value);
    }

    [Fact]
    public void HfsMasterDirectoryBlock_VolumeLabelTooLong_ThrowsInvalidDataException()
    {
        var data = CreateValidMdbData();
        data[VolumeLabelOffset] = Str27.Capacity + 1;
        Assert.Throws<InvalidDataException>(() => new HfsMasterDirectoryBlock(data));
    }

    [Fact]
    public void HfsMasterDirectoryBlock_Dates_AreUnspecifiedLocalTime()
    {
        var data = CreateValidMdbData();
        // Creation date at offset 2 and modification date at offset 6: seconds since 1904-01-01 00:00:00.
        var created = new DateTime(1991, 5, 13, 10, 0, 0, DateTimeKind.Unspecified);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(2), (uint)(created - new DateTime(1904, 1, 1)).TotalSeconds);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(6), uint.MaxValue);

        var mdb = new HfsMasterDirectoryBlock(data);

        DateTime creationDate = mdb.CreationDate;
        Assert.Equal(created, creationDate);
        Assert.Equal(DateTimeKind.Unspecified, creationDate.Kind);
        Assert.Equal("1991-05-13T10:00:00", mdb.CreationDate.ToString());
        Assert.Equal(new DateTime(2040, 2, 6, 6, 28, 15), mdb.ModificationDate.ToDateTime());
        Assert.Equal(MacTimestamp.MaxValue, mdb.ModificationDate);
    }

    #endregion

    #region HfsBootBlockHeader

    [Fact]
    public void HfsBootBlockHeader_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsBootBlockHeader.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsBootBlockHeader(data));
    }

    [Fact]
    public void HfsBootBlockHeader_InvalidSignature_ThrowsInvalidDataException()
    {
        var data = new byte[HfsBootBlockHeader.Size];
        // Invalid signature (not 0x4C4B)
        data[0] = 0x00;
        data[1] = 0x00;
        Assert.Throws<InvalidDataException>(() => new HfsBootBlockHeader(data));
    }

    [Fact]
    public void HfsBootBlockHeader_ExactSizeData_DoesNotThrow()
    {
        var data = new byte[HfsBootBlockHeader.Size];
        // Set valid signature 'LK' (0x4C4B)
        data[0] = 0x4C;
        data[1] = 0x4B;
        var header = new HfsBootBlockHeader(data);
        Assert.Equal(0x4C4Bu, header.Signature);
    }

    [Fact]
    public void HfsBootBlockHeader_FileNames_ReadAsStr15()
    {
        var data = new byte[HfsBootBlockHeader.Size];
        data[0] = 0x4C;
        data[1] = 0x4B;
        // The system file name at offset 10: a Pascal string "Cafés", with é as Mac OS Roman byte 0x8E.
        byte[] system = [5, .. "Caf"u8, 0x8E, (byte)'s'];
        system.CopyTo(data, 10);
        // The scrap file name, the last of the seven, at offset 106: all 15 bytes.
        data[106] = Str15.Capacity;
        "Clipboard File!"u8.CopyTo(data.AsSpan(107));

        var header = new HfsBootBlockHeader(data);

        Assert.Equal("Cafés", header.SystemFilename.ToString());
        Span<char> chars = stackalloc char[Str15.Capacity];
        Assert.True(header.SystemFilename.TryFormat(chars, out int written));
        Assert.Equal("Cafés", chars[..written].ToString());
        Assert.True(header.SystemFilename.Equals("Cafés"));
        Assert.Equal(system, header.SystemFilename.AsReadOnlySpan()[..system.Length].ToArray());
        Assert.True(header.ShellFilename.IsEmpty);
        Assert.Equal("Clipboard File!", header.ScrapFilename);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(106)]
    public void HfsBootBlockHeader_FileNameTooLong_ThrowsInvalidDataException(int offset)
    {
        var data = new byte[HfsBootBlockHeader.Size];
        data[0] = 0x4C;
        data[1] = 0x4B;
        data[offset] = Str15.Capacity + 1;
        Assert.Throws<InvalidDataException>(() => new HfsBootBlockHeader(data));
    }

    #endregion

    #region BTNodeDescriptor

    [Fact]
    public void BTNodeDescriptor_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[BTNodeDescriptor.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new BTNodeDescriptor(data));
    }

    [Fact]
    public void BTNodeDescriptor_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[BTNodeDescriptor.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new BTNodeDescriptor(data));
    }

    #endregion

    #region BTHeaderRec

    [Fact]
    public void BTHeaderRec_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[BTHeaderRec.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new BTHeaderRec(data));
    }

    [Fact]
    public void BTHeaderRec_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[BTHeaderRec.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new BTHeaderRec(data));
    }

    #endregion

    #region HfsFileRecord

    [Fact]
    public void HfsFileRecord_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsFileRecord.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFileRecord(data));
    }

    [Fact]
    public void HfsFileRecord_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsFileRecord.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFileRecord(data));
    }

    #endregion

    #region HfsFolderRecord

    [Fact]
    public void HfsFolderRecord_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsFolderRecord.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFolderRecord(data));
    }

    [Fact]
    public void HfsFolderRecord_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsFolderRecord.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFolderRecord(data));
    }

    [Fact]
    public void HfsFolderRecord_InvalidRecordType_ThrowsInvalidDataException()
    {
        var data = new byte[HfsFolderRecord.Size];
        // Set record type to File (0x0200) instead of Folder (0x0100)
        data[0] = 0x02;
        data[1] = 0x00;
        Assert.Throws<InvalidDataException>(() => new HfsFolderRecord(data));
    }

    #endregion

    #region HfsExtentRecord

    [Fact]
    public void HfsExtentRecord_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentRecord.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentRecord(data));
    }

    [Fact]
    public void HfsExtentRecord_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentRecord.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentRecord(data));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(100)]
    public void HfsExtentRecord_IndexerOutOfRange_ThrowsIndexOutOfRangeException(int index)
    {
        var data = new byte[HfsExtentRecord.Size];
        var record = new HfsExtentRecord(data);
        Assert.Throws<IndexOutOfRangeException>(() => record[index]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void HfsExtentRecord_ValidIndex_DoesNotThrow(int index)
    {
        var data = new byte[HfsExtentRecord.Size];
        var record = new HfsExtentRecord(data);
        var _ = record[index]; // Should not throw
    }

    #endregion

    #region HfsExtentDescriptor

    [Fact]
    public void HfsExtentDescriptor_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentDescriptor.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentDescriptor(data));
    }

    [Fact]
    public void HfsExtentDescriptor_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentDescriptor.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentDescriptor(data));
    }

    #endregion

    #region HfsExtentsKey

    [Fact]
    public void HfsExtentsKey_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentsKey.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentsKey(data));
    }

    [Fact]
    public void HfsExtentsKey_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentsKey.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtentsKey(data));
    }

    [Fact]
    public void HfsExtentsKey_InvalidKeyLength_ThrowsArgumentException()
    {
        var data = new byte[HfsExtentsKey.Size];
        // Key length byte should be 7; set it to something else
        data[0] = 6;
        Assert.Throws<ArgumentException>("data", () => new HfsExtentsKey(data));
    }

    [Fact]
    public void HfsExtentsKey_ValidKeyLength_DoesNotThrow()
    {
        var data = new byte[HfsExtentsKey.Size];
        data[0] = 7; // Valid key length
        var key = new HfsExtentsKey(data);
        Assert.Equal(7, key.KeyLength);
    }

    #endregion

    #region HfsCatalogKey

    [Fact]
    public void HfsCatalogKey_EmptyData_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>("data", () =>
        {
            ReadOnlySpan<byte> data = [];
            _ = new HfsCatalogKey(data, out _);
        });
    }

    [Fact]
    public void HfsCatalogKey_KeySizeTooSmall_ThrowsInvalidDataException()
    {
        // KeySize of 5 is below the minimum of 6
        var data = new byte[] { 5 };
        Assert.Throws<InvalidDataException>(() => new HfsCatalogKey(data, out _));
    }

    [Fact]
    public void HfsCatalogKey_KeySizeTooLarge_ThrowsInvalidDataException()
    {
        // KeySize of 38 exceeds the maximum of 37
        var data = new byte[] { 38 };
        Assert.Throws<InvalidDataException>(() => new HfsCatalogKey(data, out _));
    }

    [Fact]
    public void HfsCatalogKey_KeySizeExceedsData_ThrowsInvalidDataException()
    {
        // KeySize of 10 but only 7 bytes of data available (1 byte key size + 6 bytes)
        var data = new byte[] { 10, 0, 0, 0, 0, 0, 0 };
        Assert.Throws<InvalidDataException>(() => new HfsCatalogKey(data, out _));
    }

    [Fact]
    public void HfsCatalogKey_DataOneByteShortOfKeySize_ThrowsInvalidDataException()
    {
        // KeySize of 10 needs 11 bytes with the size byte, but only 10 are given.
        var data = CreateCatalogKeyData(2, "Disk"u8)[..^1];
        Assert.Throws<InvalidDataException>(() => new HfsCatalogKey(data, out _));
    }

    [Fact]
    public void HfsCatalogKey_KeySizeAbove127_ThrowsInvalidDataException()
    {
        var data = new byte[256];
        data[0] = 0x80;
        Assert.Throws<InvalidDataException>(() => new HfsCatalogKey(data, out _));
    }

    [Fact]
    public void HfsCatalogKey_ZeroKeySize_DoesNotThrow()
    {
        // KeySize of 0 means empty key - should not throw
        var data = new byte[] { 0 };
        var key = new HfsCatalogKey(data, out int bytesRead);
        Assert.Equal(0, key.KeySize);
        Assert.Equal(1, bytesRead);
    }

    [Fact]
    public void HfsCatalogKey_ValidMinimalKey_DoesNotThrow()
    {
        // KeySize of 6: 1 reserved + 4 parent ID + 1 name length (0)
        var data = new byte[8]; // 1 key size + 7 bytes of key data
        data[0] = 6; // key size
        // Reserved, ParentID, NameLength all zero
        var key = new HfsCatalogKey(data, out int bytesRead);
        Assert.Equal(6, key.KeySize);
        Assert.Equal(7, bytesRead); // 1 + KeySize
    }

    [Fact]
    public void HfsCatalogKey_MacRomanName_DecodesTheSameEverywhere()
    {
        // "AppleScript™", with the trade mark sign as Mac OS Roman byte 0xAA.
        byte[] name = [.. "AppleScript"u8, 0xAA];
        var key = new HfsCatalogKey(CreateCatalogKeyData(2, name), out _);

        Assert.Equal(2u, key.ParentIdentifier);
        Assert.Equal("AppleScript™", key.Name.ToString());
        Span<char> chars = stackalloc char[Str31.Capacity];
        Assert.True(key.Name.TryFormat(chars, out int written));
        Assert.Equal("AppleScript™", chars[..written].ToString());
        Assert.True(key.Name.Equals("AppleScript™"));
        Assert.False(key.Name.Equals("AppleScript\u00AA"));
        Assert.True(key.Name.Equals(name.AsSpan()));
    }

    [Fact]
    public void HfsCatalogKey_NameWithNul_KeepsTheNul()
    {
        var key = new HfsCatalogKey(CreateCatalogKeyData(2, [(byte)'I', 0x00, (byte)'c']), out _);

        Assert.Equal(3, key.Name.Length);
        Assert.Equal("I\0c", key.Name.ToString());
        Assert.Equal(3, key.Name.AsReadOnlySpan()[0]);
    }

    [Fact]
    public void HfsCatalogKey_NameLengthMoreThanKey_ClampsToKey()
    {
        // The key holds 4 bytes of name, but the name's length byte says 40.
        var data = CreateCatalogKeyData(2, "Disk"u8);
        data[6] = 40;

        var key = new HfsCatalogKey(data, out int bytesRead);

        Assert.Equal("Disk", key.Name);
        Assert.Equal(4, key.Name.AsReadOnlySpan()[0]);
        Assert.Equal(data.Length, bytesRead);
    }

    [Fact]
    public void HfsCatalogKey_FullLengthName_Reads31Bytes()
    {
        var name = "ABCDEFGHIJKLMNOPQRSTUVWXYZ01234"u8;
        var key = new HfsCatalogKey(CreateCatalogKeyData(2, name), out _);

        Assert.Equal(37, key.KeySize);
        Assert.Equal(Str31.Capacity, key.Name.Length);
        Assert.True(key.Name.Equals(name));
    }

    [Fact]
    public void HfsCatalogKey_CompareTo_OrdersByParentThenNameBytes()
    {
        var key = new HfsCatalogKey(CreateCatalogKeyData(2, "b"u8), out _);

        Assert.Equal(0, key.CompareTo(new HfsCatalogKeyComparison(2, Str31.FromString("b"))));
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(2, Str31.FromString("a"))) > 0);
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(2, Str31.FromString("c"))) < 0);
        // Byte order puts "B" (0x42) before "b" (0x62); HFS's own order would not.
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(2, Str31.FromString("B"))) > 0);
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(2, default)) > 0);
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(3, default)) < 0);
        Assert.True(key.CompareTo(new HfsCatalogKeyComparison(1, Str31.FromString("z"))) > 0);
    }

    [Fact]
    public void HfsCatalogKey_IsParent_MatchesAnEmptyNameWithTheSameParent()
    {
        var key = new HfsCatalogKey(CreateCatalogKeyData(2, "b"u8), out _);

        Assert.True(key.IsParent(new HfsCatalogKeyComparison(2, default)));
        Assert.False(key.IsParent(new HfsCatalogKeyComparison(2, Str31.FromString("b"))));
        Assert.False(key.IsParent(new HfsCatalogKeyComparison(3, default)));
    }

    #endregion

    #region HfsThreadRecord

    [Fact]
    public void HfsThreadRecord_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsThreadRecord.MinSize - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsThreadRecord(data));
    }

    [Fact]
    public void HfsThreadRecord_InvalidRecordType_ThrowsArgumentException()
    {
        var data = new byte[HfsThreadRecord.MinSize];
        // Set type to File (0x0200) instead of FileThread or FolderThread
        data[0] = 0x02;
        data[1] = 0x00;
        Assert.Throws<ArgumentException>("data", () => new HfsThreadRecord(data));
    }

    [Fact]
    public void HfsThreadRecord_ValidFolderThread_DoesNotThrow()
    {
        var data = new byte[HfsThreadRecord.MinSize];
        // FolderThread = 0x0300
        data[0] = 0x03;
        data[1] = 0x00;
        // NameLength = 0 (at offset 14)
        data[14] = 0;
        var record = new HfsThreadRecord(data);
        Assert.Equal(HfsCatalogDataRecordType.FolderThread, record.Type);
    }

    [Fact]
    public void HfsThreadRecord_ValidFileThread_DoesNotThrow()
    {
        var data = new byte[HfsThreadRecord.MinSize];
        // FileThread = 0x0400
        data[0] = 0x04;
        data[1] = 0x00;
        // NameLength = 0
        data[14] = 0;
        var record = new HfsThreadRecord(data);
        Assert.Equal(HfsCatalogDataRecordType.FileThread, record.Type);
    }

    [Fact]
    public void HfsThreadRecord_Name_ReadsAsStr31()
    {
        // A folder thread record as HFS stores it: 14 bytes, then a 32-byte Str31.
        var data = new byte[HfsThreadRecord.MinSize - 1 + Str31.Size];
        data[0] = 0x03;
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(10), 1);
        byte[] name = [6, .. "Syst"u8, 0x00, 0xA5];
        name.CopyTo(data, 14);

        var record = new HfsThreadRecord(data);

        Assert.Equal(1u, record.ParentIdentifier);
        Assert.Equal("Syst\0•", record.Name.ToString());
        Assert.Equal(name, record.Name.AsReadOnlySpan()[..name.Length].ToArray());
    }

    [Fact]
    public void HfsThreadRecord_NameTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsThreadRecord.MinSize - 1 + Str31.Size + 1];
        data[0] = 0x03;
        data[14] = Str31.Capacity + 1;
        Assert.Throws<ArgumentException>("data", () => new HfsThreadRecord(data));
    }

    [Fact]
    public void HfsThreadRecord_NameLongerThanData_ThrowsArgumentException()
    {
        var data = new byte[HfsThreadRecord.MinSize + 2];
        data[0] = 0x03;
        data[14] = 5;
        Assert.Throws<ArgumentException>("data", () => new HfsThreadRecord(data));
    }

    #endregion

    #region HfsFileInformation

    [Fact]
    public void HfsFileInformation_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsFileInformation.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFileInformation(data));
    }

    [Fact]
    public void HfsFileInformation_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsFileInformation.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFileInformation(data));
    }

    #endregion

    #region HfsFolderInformation

    [Fact]
    public void HfsFolderInformation_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsFolderInformation.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFolderInformation(data));
    }

    [Fact]
    public void HfsFolderInformation_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsFolderInformation.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFolderInformation(data));
    }

    #endregion

    #region HfsExtendedFileInformation

    [Fact]
    public void HfsExtendedFileInformation_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsExtendedFileInformation.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtendedFileInformation(data));
    }

    [Fact]
    public void HfsExtendedFileInformation_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsExtendedFileInformation.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtendedFileInformation(data));
    }

    #endregion

    #region HfsExtendedFolderInformation

    [Fact]
    public void HfsExtendedFolderInformation_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsExtendedFolderInformation.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtendedFolderInformation(data));
    }

    [Fact]
    public void HfsExtendedFolderInformation_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsExtendedFolderInformation.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsExtendedFolderInformation(data));
    }

    #endregion

    #region HfsFinderInformation

    [Fact]
    public void HfsFinderInformation_DataTooShort_ThrowsArgumentException()
    {
        var data = new byte[HfsFinderInformation.Size - 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFinderInformation(data));
    }

    [Fact]
    public void HfsFinderInformation_DataTooLong_ThrowsArgumentException()
    {
        var data = new byte[HfsFinderInformation.Size + 1];
        Assert.Throws<ArgumentException>("data", () => new HfsFinderInformation(data));
    }

    #endregion

    #region HfsVolume Public Method Validation

    [Fact]
    public void HfsVolume_ContentsOfDirectory_NullDirectory_ThrowsArgumentNullException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];

        Assert.Throws<ArgumentNullException>("directory", () => volume.ContentsOfDirectory(null!));
    }

    [Fact]
    public void HfsVolume_GetFileData_NullFile_ThrowsArgumentNullException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];

        Assert.Throws<ArgumentNullException>("file", () => volume.GetFileData(null!, HfsForkType.DataFork));
    }

    [Fact]
    public void HfsVolume_GetFileData_NullOutputStream_ThrowsArgumentNullException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];
        var file = volume.RootContents()
            .SelectMany(n => n is HfsDirectory d ? volume.ContentsOfDirectory(d) : [n])
            .OfType<HfsFile>()
            .First();

        Assert.Throws<ArgumentNullException>("outputStream", () => volume.GetFileData(file, null!, HfsForkType.DataFork));
    }

    [Fact]
    public void HfsVolume_GetFileData_InvalidForkType_ThrowsArgumentOutOfRangeException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];
        var file = volume.RootContents()
            .SelectMany(n => n is HfsDirectory d ? volume.ContentsOfDirectory(d) : [n])
            .OfType<HfsFile>()
            .First();

        Assert.Throws<ArgumentOutOfRangeException>("forkType", () => volume.GetFileData(file, new MemoryStream(), (HfsForkType)99));
    }

    [Fact]
    public void HfsVolume_GetDataForkData_NullFile_ThrowsArgumentNullException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];

        Assert.Throws<ArgumentNullException>("file", () => volume.GetDataForkData(null!));
    }

    [Fact]
    public void HfsVolume_GetResourceForkData_NullFile_ThrowsArgumentNullException()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "dropstuff_40.dsk"));
        var disk = new HfsDisk(stream);
        var volume = disk.Volumes[0];

        Assert.Throws<ArgumentNullException>("file", () => volume.GetResourceForkData(null!));
    }

    #endregion

    #region Helpers

    private const int VolumeLabelOffset = 36;

    /// <summary>
    /// Creates a catalog key: its size, a reserved byte, the parent identifier, then the name as a Pascal string.
    /// </summary>
    private static byte[] CreateCatalogKeyData(uint parentIdentifier, ReadOnlySpan<byte> name)
    {
        var data = new byte[7 + name.Length];
        data[0] = (byte)(6 + name.Length);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(2), parentIdentifier);
        data[6] = (byte)name.Length;
        name.CopyTo(data.AsSpan(7));
        return data;
    }

    /// <summary>
    /// Creates a minimal valid MDB byte array with the correct signature and allocation block size.
    /// </summary>
    private static byte[] CreateValidMdbData()
    {
        var data = new byte[512];
        // Signature 'BD' (0x4244)
        data[0] = 0x42;
        data[1] = 0x44;
        // AllocationBlockSize at offset 20 = 512 (0x00000200)
        data[20] = 0x00;
        data[21] = 0x00;
        data[22] = 0x02;
        data[23] = 0x00;
        return data;
    }

    /// <summary>
    /// A stream wrapper that does not support seeking.
    /// </summary>
    private sealed class NonSeekableStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 0;
        public override long Position { get => 0; set { } }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => 0;
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    /// A stream wrapper that does not support reading.
    /// </summary>
    private sealed class NonReadableStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => true;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set { } }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => 0;
        public override void SetLength(long value) { }
        public override void Write(byte[] buffer, int offset, int count) { }
    }

    #endregion
}
