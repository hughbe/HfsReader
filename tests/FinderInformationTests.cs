using System.Buffers.Binary;

namespace HfsReader.Tests;

public class FinderInformationTests
{
    // The Finder stores locations as QuickDraw Points (the vertical coordinate, then the horizontal) and windows as
    // Rects (top, left, bottom, right), all signed.

    [Fact]
    public void FileInformation_ParentLocation_IsAPointVerticalFirst()
    {
        var data = new byte[HfsFileInformation.Size];
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(10), -20);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(12), 300);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(14), -2);

        var information = new HfsFileInformation(data);
        Assert.Equal(300, information.ParentLocationX);
        Assert.Equal(-20, information.ParentLocationY);
        Assert.Equal(-2, information.FileIconWindow);
    }

    [Fact]
    public void FolderInformation_WindowAndLocation_AreSigned()
    {
        var data = new byte[HfsFolderInformation.Size];
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(0), -10);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(2), -30);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(4), 200);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(6), 400);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(10), -5);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(12), 64);

        var information = new HfsFolderInformation(data);
        Assert.Equal(-10, information.WindowTop);
        Assert.Equal(-30, information.WindowLeft);
        Assert.Equal(200, information.WindowBottom);
        Assert.Equal(400, information.WindowRight);
        Assert.Equal(64, information.ParentLocationX);
        Assert.Equal(-5, information.ParentLocationY);
    }

    [Fact]
    public void ExtendedFolderInformation_ScrollPosition_IsAPointVerticalFirst()
    {
        var data = new byte[HfsExtendedFolderInformation.Size];
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(0), -7);
        BinaryPrimitives.WriteInt16BigEndian(data.AsSpan(2), 90);

        var information = new HfsExtendedFolderInformation(data);
        Assert.Equal(90, information.ScrollPositionX);
        Assert.Equal(-7, information.ScrollPositionY);
    }
}
