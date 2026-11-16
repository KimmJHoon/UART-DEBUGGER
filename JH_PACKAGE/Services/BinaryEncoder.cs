using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Services;

/// <summary>
/// LED 명령어 바이너리 인코더
/// L값 생략 + Delta 방식으로 최대 압축
/// </summary>
public class BinaryEncoder
{
    private const byte CMD_END = 0x00;
    private const byte CMD_START = 0x01;
    private const byte CMD_UPDATE = 0x02;
    private const byte CMD_MODE = 0x03;
    private const byte CMD_LINE = 0x10;
    private const byte CMD_PALETTE = 0x20;
    private const byte CMD_SET = 0x30;
    private const byte CMD_SET_P = 0x31;
    private const byte CMD_RLE = 0x40;
    private const byte CMD_RLE_P = 0x41;
    private const byte CMD_DELTA = 0x50;
    private const byte CMD_SAME = 0x51;
    private const byte CMD_DELTA_REPEAT = 0x52;

    /// <summary>
    /// 명령어 리스트를 바이너리로 인코딩하여 byte[]로 반환
    /// </summary>
    public byte[] EncodeToBytes(List<LedCommand> commands)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        // 헤더 작성
        writer.Write((byte)'L');
        writer.Write((byte)'E');
        writer.Write((byte)'D');
        writer.Write((byte)'B');
        writer.Write((byte)1); // Version
        writer.Write(commands.Count);

        // 색상 팔레트 구축
        var palette = BuildColorPalette(commands);

        // 팔레트 저장
        writer.Write((byte)palette.Count);
        for (int i = 0; i < palette.Count; i++)
        {
            writer.Write(CMD_PALETTE);
            writer.Write((byte)i);
            writer.Write((byte)palette[i].R);
            writer.Write((byte)palette[i].G);
            writer.Write((byte)palette[i].B);
            writer.Write((byte)palette[i].W);
        }

        int currentA = -1;
        int currentD = -1;
        LedCommand? previousCmd = null;
        int compressedCount = 0;

        for (int i = 0; i < commands.Count; i++)
        {
            var cmd = commands[i];

            if (cmd.IsStart)
            {
                writer.Write(CMD_START);
                compressedCount++;
                continue;
            }

            if (cmd.IsUpdate)
            {
                writer.Write(CMD_UPDATE);
                writer.Write((byte)cmd.U);
                compressedCount++;
                continue;
            }

            if (cmd.IsEnd)
            {
                writer.Write(CMD_END);
                compressedCount++;
                continue;
            }

            if (cmd.D != currentD)
            {
                writer.Write(CMD_MODE);
                writer.Write((byte)cmd.D);
                currentD = cmd.D;
                compressedCount++;
            }

            if (cmd.A != currentA)
            {
                writer.Write(CMD_LINE);
                writer.Write((byte)cmd.A);
                currentA = cmd.A;
                previousCmd = null;
                compressedCount++;
            }

            // SAME 압축
            int sameCount = CountSameColorSequence(commands, i);
            if (sameCount >= 2 && previousCmd != null && cmd.HasSameColor(previousCmd))
            {
                writer.Write(CMD_SAME);
                writer.Write((byte)sameCount);
                i += sameCount - 1;
                compressedCount++;
                continue;
            }

            // RLE 압축
            int rleCount = CountSameColorSequence(commands, i);
            if (rleCount >= 2)
            {
                int paletteIndex = FindPaletteIndex(palette, cmd.R, cmd.G, cmd.B, cmd.W);
                if (paletteIndex >= 0)
                {
                    writer.Write(CMD_RLE_P);
                    writer.Write((byte)rleCount);
                    writer.Write((byte)paletteIndex);
                }
                else
                {
                    writer.Write(CMD_RLE);
                    writer.Write((byte)rleCount);
                    writer.Write((byte)cmd.R);
                    writer.Write((byte)cmd.G);
                    writer.Write((byte)cmd.B);
                    writer.Write((byte)cmd.W);
                }
                i += rleCount - 1;
                previousCmd = cmd;
                compressedCount++;
                continue;
            }

            // Delta 반복 패턴
            int deltaRepeatCount = CountDeltaRepeatPattern(commands, i, previousCmd);
            if (deltaRepeatCount >= 2 && previousCmd != null)
            {
                var (dr, dg, db, dw) = cmd.GetColorDelta(previousCmd);
                writer.Write(CMD_DELTA_REPEAT);
                writer.Write((byte)deltaRepeatCount);
                writer.Write((sbyte)dr);
                writer.Write((sbyte)dg);
                writer.Write((sbyte)db);
                writer.Write((sbyte)dw);

                for (int j = 0; j < deltaRepeatCount; j++)
                    previousCmd = commands[i + j];
                i += deltaRepeatCount - 1;
                compressedCount++;
                continue;
            }

            // Delta 압축
            if (previousCmd != null && cmd.A == previousCmd.A)
            {
                var (dr, dg, db, dw) = cmd.GetColorDelta(previousCmd);
                if (Math.Abs(dr) <= 127 && Math.Abs(dg) <= 127 && Math.Abs(db) <= 127 && Math.Abs(dw) <= 127)
                {
                    writer.Write(CMD_DELTA);
                    writer.Write((sbyte)dr);
                    writer.Write((sbyte)dg);
                    writer.Write((sbyte)db);
                    writer.Write((sbyte)dw);
                    previousCmd = cmd;
                    compressedCount++;
                    continue;
                }
            }

            // SET 명령
            int setPaletteIndex = FindPaletteIndex(palette, cmd.R, cmd.G, cmd.B, cmd.W);
            if (setPaletteIndex >= 0)
            {
                writer.Write(CMD_SET_P);
                writer.Write((byte)setPaletteIndex);
            }
            else
            {
                writer.Write(CMD_SET);
                writer.Write((byte)cmd.R);
                writer.Write((byte)cmd.G);
                writer.Write((byte)cmd.B);
                writer.Write((byte)cmd.W);
            }
            previousCmd = cmd;
            compressedCount++;
        }

        writer.Flush();
        return stream.ToArray();
    }

    private class ColorInfo
    {
        public int R, G, B, W;

        public override bool Equals(object? obj)
        {
            if (obj is ColorInfo other)
                return R == other.R && G == other.G && B == other.B && W == other.W;
            return false;
        }

        public override int GetHashCode() => HashCode.Combine(R, G, B, W);
    }

    private List<ColorInfo> BuildColorPalette(List<LedCommand> commands)
    {
        var colorCounts = new Dictionary<ColorInfo, int>();

        foreach (var cmd in commands)
        {
            if (cmd.IsStart || cmd.IsUpdate || cmd.IsEnd) continue;

            var color = new ColorInfo { R = cmd.R, G = cmd.G, B = cmd.B, W = cmd.W };
            if (colorCounts.ContainsKey(color))
                colorCounts[color]++;
            else
                colorCounts[color] = 1;
        }

        return colorCounts
            .OrderByDescending(kv => kv.Value)
            .Take(16)
            .Where(kv => kv.Value >= 5)
            .Select(kv => kv.Key)
            .ToList();
    }

    private int FindPaletteIndex(List<ColorInfo> palette, int r, int g, int b, int w)
    {
        for (int i = 0; i < palette.Count; i++)
        {
            if (palette[i].R == r && palette[i].G == g && palette[i].B == b && palette[i].W == w)
                return i;
        }
        return -1;
    }

    private int CountSameColorSequence(List<LedCommand> commands, int startIndex)
    {
        if (startIndex >= commands.Count) return 0;

        var baseCmd = commands[startIndex];
        int count = 1;

        for (int i = startIndex + 1; i < commands.Count; i++)
        {
            var cmd = commands[i];
            if (cmd.A == baseCmd.A && cmd.L == baseCmd.L + count && cmd.HasSameColor(baseCmd))
                count++;
            else
                break;
        }

        return count;
    }

    private int CountDeltaRepeatPattern(List<LedCommand> commands, int startIndex, LedCommand? previousCmd)
    {
        if (startIndex >= commands.Count || previousCmd == null) return 0;

        var firstCmd = commands[startIndex];
        if (firstCmd.A != previousCmd.A) return 0;

        var (firstDr, firstDg, firstDb, firstDw) = firstCmd.GetColorDelta(previousCmd);

        int count = 1;
        var prevCmd = firstCmd;

        for (int i = startIndex + 1; i < commands.Count; i++)
        {
            var cmd = commands[i];
            if (cmd.A == prevCmd.A && cmd.L == prevCmd.L + 1)
            {
                var (dr, dg, db, dw) = cmd.GetColorDelta(prevCmd);
                if (dr == firstDr && dg == firstDg && db == firstDb && dw == firstDw)
                {
                    count++;
                    prevCmd = cmd;
                }
                else break;
            }
            else break;
        }

        return count;
    }
}
