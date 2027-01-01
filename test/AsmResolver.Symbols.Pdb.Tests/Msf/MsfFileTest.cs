using System;
using System.IO;
using System.Linq;
using AsmResolver.IO;
using AsmResolver.Symbols.Pdb.Msf;
using Xunit;

namespace AsmResolver.Symbols.Pdb.Tests.Msf;

public class MsfFileTest
{
    [Fact]
    public void RoundTrip()
    {
        var file = MsfFile.FromBytes(Properties.Resources.SimpleDllPdb);

        using var stream = new MemoryStream();
        file.Write(stream);

        var newFile = MsfFile.FromBytes(stream.ToArray());

        Assert.Equal(file.BlockSize, newFile.BlockSize);
        Assert.Equal(file.Streams.Count, newFile.Streams.Count);
        Assert.All(Enumerable.Range(0, file.Streams.Count), i =>
        {
            Assert.Equal(file.Streams[i].CreateReader().ReadToEnd(), newFile.Streams[i].CreateReader().ReadToEnd());;
        });
    }

    [Theory]
    [InlineData(16 * 1024 * 1024 + 4096)]
    [InlineData(32 * 1024 * 1024)]
    [InlineData(32 * 1024 * 1024 + 4096)]
    public void WriteLargeFilePlacesFreeBlockMapsAndRoundTrips(int streamSize)
    {
        byte[] contents = new byte[streamSize];
        Array.Fill(contents, (byte) 0xAA);

        var file = new MsfFile(4096);
        file.Streams.Add(new MsfStream(contents));

        using var output = new MemoryStream();
        file.Write(output);
        byte[] data = output.ToArray();

        AssertWrittenFileLayout(data);
        AssertStreamRoundTrip(data, contents);
    }

    [Fact]
    public void WriteFileWithDirectoryMapOnFreeBlockMapBoundaryRoundTrips()
    {
        // 4090 data blocks fill the first interval such that the directory map would otherwise start on an FPM block.
        byte[] contents = new byte[4090 * 4096];
        Array.Fill(contents, (byte) 0xBB);

        var file = new MsfFile(4096);
        file.Streams.Add(new MsfStream(contents));

        using var output = new MemoryStream();
        file.Write(output);
        byte[] data = output.ToArray();

        AssertWrittenFileLayout(data);
        AssertStreamRoundTrip(data, contents);
    }

    [Fact]
    public void WriteFileWithSmallBlockSizeSkipsFreeBlockMapIntervals()
    {
        const uint blockSize = 1024;
        byte[] contents = new byte[2 * 1024 * 1024];
        Array.Fill(contents, (byte) 0xCC);

        var file = new MsfFile(blockSize);
        file.Streams.Add(new MsfStream(contents));

        using var output = new MemoryStream();
        file.Write(output);
        byte[] data = output.ToArray();

        AssertWrittenFileLayout(data);
        AssertStreamRoundTrip(data, contents);
    }

    private static void AssertStreamRoundTrip(byte[] data, byte[] expectedContents)
    {
        var newFile = MsfFile.FromBytes(data);
        byte[] result = newFile.Streams[0].CreateReader().ReadToEnd();
        Assert.Equal(expectedContents, result);
    }

    private static void AssertWrittenFileLayout(byte[] data)
    {
        var reader = new BinaryStreamReader(data);
        var superBlock = MsfSuperBlock.FromReader(ref reader);

        Assert.Equal(data.Length, (int) (superBlock.BlockCount * superBlock.BlockSize));
        Assert.False(IsFreeBlockMapBlock(superBlock, (int) superBlock.DirectoryMapIndex));

        var newFile = MsfFile.FromBytes(data);
        int[] streamBlocks = newFile.Streams[0].OriginalBlockIndices.ToArray();
        Assert.All(streamBlocks, index => Assert.False(IsFreeBlockMapBlock(superBlock, index)));

        int[] directoryMapBlocks = ReadDirectoryMapBlocks(data, superBlock);
        Assert.All(directoryMapBlocks, index => Assert.False(IsFreeBlockMapBlock(superBlock, index)));

        for (int blockIndex = 0; blockIndex < superBlock.BlockCount; blockIndex++)
        {
            bool reserved = blockIndex == 0 || IsFreeBlockMapBlock(superBlock, blockIndex);
            bool usedByStream = streamBlocks.Contains(blockIndex)
                || directoryMapBlocks.Contains(blockIndex)
                || blockIndex == superBlock.DirectoryMapIndex;

            if (reserved || usedByStream)
                Assert.False(IsBlockFree(data, superBlock, blockIndex), $"Block {blockIndex} should be marked used.");
        }

        // The first FPM describes BlockSize * 8 blocks, so a used block past the first BlockSize indices must still
        // be recorded in that map when the file is large enough to contain such a block.
        if (superBlock.BlockCount > superBlock.BlockSize)
        {
            int usedBlockPastFirstInterval = streamBlocks
                .Concat(directoryMapBlocks)
                .Append((int) superBlock.DirectoryMapIndex)
                .First(index => index >= superBlock.BlockSize);
            Assert.False(IsBlockFree(data, superBlock, usedBlockPastFirstInterval));
        }

        // FPM pages themselves must occupy the reserved slots at the start of every interval.
        for (int blockIndex = (int) superBlock.FreeBlockMapIndex;
             blockIndex < superBlock.BlockCount;
             blockIndex += (int) superBlock.BlockSize)
        {
            Assert.True(IsFreeBlockMapBlock(superBlock, blockIndex));
            Assert.False(streamBlocks.Contains(blockIndex));
            Assert.False(directoryMapBlocks.Contains(blockIndex));
            Assert.NotEqual(blockIndex, (int) superBlock.DirectoryMapIndex);
        }
    }

    private static int[] ReadDirectoryMapBlocks(byte[] data, MsfSuperBlock superBlock)
    {
        int directoryBlockCount =
            (int) ((superBlock.DirectoryByteCount + superBlock.BlockSize - 1) / superBlock.BlockSize);
        int mapOffset = (int) (superBlock.DirectoryMapIndex * superBlock.BlockSize);
        int[] indices = new int[directoryBlockCount];
        for (int i = 0; i < directoryBlockCount; i++)
            indices[i] = BitConverter.ToInt32(data, mapOffset + i * sizeof(int));
        return indices;
    }

    private static bool IsFreeBlockMapBlock(MsfSuperBlock superBlock, int blockIndex)
    {
        int remainder = blockIndex % (int) superBlock.BlockSize;
        int alternateFreeBlockMapIndex = 3 - (int) superBlock.FreeBlockMapIndex;
        return remainder == superBlock.FreeBlockMapIndex || remainder == alternateFreeBlockMapIndex;
    }

    private static bool IsBlockFree(byte[] data, MsfSuperBlock superBlock, int blockIndex)
    {
        int bitsPerMap = (int) superBlock.BlockSize * 8;
        int mapIndex = blockIndex / bitsPerMap;
        int offset = blockIndex % bitsPerMap;
        int freeBlockMapBlockIndex = (int) superBlock.FreeBlockMapIndex + mapIndex * (int) superBlock.BlockSize;
        int byteIndex = freeBlockMapBlockIndex * (int) superBlock.BlockSize + offset / 8;
        return (data[byteIndex] & (1 << (offset % 8))) != 0;
    }
}
