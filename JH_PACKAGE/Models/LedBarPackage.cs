using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace JH_PACKAGE.Models;

/// <summary>
/// LEDBAR Flash 이미지 생성 - DTC가 통째로 Flash에 write하는 완성된 이미지
/// </summary>
public class LedBarPackage
{
    private const uint METADATA_MAGIC = 0x4D44454C; // "LEDM" in little-endian
    private const uint METADATA_SIZE = 1024;
    private const uint DATA_START = 0x400;
    public const uint FLASH_BASE = 0x08100000;
    public const uint FLASH_L_SIZE = 1024 * 1024; // 1MB

    public static byte[] CreatePackage(Dictionary<string, byte[]> files)
    {
        var sortedFiles = files.OrderBy(f => f.Key).ToList();

        var fileInfos = new List<(string name, uint offset, uint size)>();
        uint currentOffset = DATA_START;

        foreach (var file in sortedFiles)
        {
            fileInfos.Add((file.Key, currentOffset, (uint)file.Value.Length));
            uint alignedSize = (uint)((file.Value.Length + 3) & ~3);
            currentOffset += alignedSize;
        }

        uint totalSize = currentOffset;

        byte[] metadata = new byte[METADATA_SIZE];
        using (var metaMs = new MemoryStream(metadata))
        using (var metaWriter = new BinaryWriter(metaMs))
        {
            metaWriter.Write(METADATA_MAGIC);
            metaWriter.Write((uint)sortedFiles.Count);

            for (int i = 0; i < fileInfos.Count && i < 20; i++)
            {
                var info = fileInfos[i];

                var nameBytes = new byte[32];
                var encodedName = Encoding.UTF8.GetBytes(info.name);
                Array.Copy(encodedName, nameBytes, Math.Min(encodedName.Length, 31));
                metaWriter.Write(nameBytes);

                metaWriter.Write(info.offset);
                metaWriter.Write(info.size);
            }

            int remaining = (int)(METADATA_SIZE - metaMs.Position);
            if (remaining > 0)
            {
                metaWriter.Write(new byte[remaining]);
            }
        }

        byte[] flashImage = new byte[totalSize];
        Array.Copy(metadata, 0, flashImage, 0, METADATA_SIZE);

        for (int i = 0; i < sortedFiles.Count; i++)
        {
            var fileData = sortedFiles[i].Value;
            var offset = fileInfos[i].offset;
            Array.Copy(fileData, 0, flashImage, offset, fileData.Length);
        }

        return flashImage;
    }

    public static bool ValidatePackage(byte[] flashImage)
    {
        if (flashImage.Length < METADATA_SIZE)
            return false;

        using var ms = new MemoryStream(flashImage);
        using var reader = new BinaryReader(ms);

        var magic = reader.ReadUInt32();
        return magic == METADATA_MAGIC;
    }

    public static string GetPackageInfo(byte[] flashImage)
    {
        using var ms = new MemoryStream(flashImage);
        using var reader = new BinaryReader(ms);

        var magic = reader.ReadUInt32();
        var fileCount = reader.ReadUInt32();

        var sb = new StringBuilder();
        sb.AppendLine($"LEDBAR Flash Image Info:");
        sb.AppendLine($"  Magic: 0x{magic:X8} (LEDM)");
        sb.AppendLine($"  File Count: {fileCount}");
        sb.AppendLine($"  Total Image Size: {flashImage.Length} bytes ({flashImage.Length / 1024.0:F2} KB)");
        sb.AppendLine();

        for (int i = 0; i < fileCount && i < 20; i++)
        {
            var nameBytes = reader.ReadBytes(32);
            var fileName = Encoding.UTF8.GetString(nameBytes).TrimEnd('\0');
            var offset = reader.ReadUInt32();
            var size = reader.ReadUInt32();

            sb.AppendLine($"  File {i + 1}: {fileName}");
            sb.AppendLine($"    Offset in Image: 0x{offset:X8}");
            sb.AppendLine($"    Size: {size} bytes ({size / 1024.0:F2} KB)");
            sb.AppendLine($"    Flash Address: 0x{FLASH_BASE + offset:X8}");
        }

        return sb.ToString();
    }
}
