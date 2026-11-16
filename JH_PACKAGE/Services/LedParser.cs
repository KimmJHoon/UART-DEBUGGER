using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using JH_PACKAGE.Models;

namespace JH_PACKAGE.Services;

/// <summary>
/// LED G-code 파서
/// </summary>
public class LedParser
{
    private static readonly Regex CommandRegex = new Regex(
        @"N(?<N>\d+)\s+M(?<M>\d+)(?:\s+(?<params>.+))?",
        RegexOptions.Compiled);

    public List<LedCommand> ParseFile(string filePath)
    {
        var commands = new List<LedCommand>();
        var lines = File.ReadAllLines(filePath);

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (trimmed.StartsWith("#") ||
                trimmed.StartsWith("extern") ||
                trimmed.StartsWith("const char") ||
                trimmed.Contains("__attribute__") ||
                trimmed == ";" ||
                trimmed == "#endif")
            {
                continue;
            }

            trimmed = trimmed.TrimEnd('\\').Trim();
            if (trimmed.StartsWith("\""))
                trimmed = trimmed.Substring(1);
            if (trimmed.EndsWith("\""))
                trimmed = trimmed.Substring(0, trimmed.Length - 1);

            trimmed = trimmed.Replace("\\n", "").Trim();

            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            var command = ParseLine(trimmed);
            if (command != null)
                commands.Add(command);
        }

        return commands;
    }

    public LedCommand? ParseLine(string line)
    {
        var match = CommandRegex.Match(line);
        if (!match.Success)
            return null;

        var command = new LedCommand
        {
            N = int.Parse(match.Groups["N"].Value),
            M = int.Parse(match.Groups["M"].Value)
        };

        var paramsStr = match.Groups["params"].Value.Trim();

        if (command.M == 0)
        {
            command.IsEnd = true;
            return command;
        }

        if (command.M != 421)
            return null;

        if (string.IsNullOrWhiteSpace(paramsStr))
            return null;

        if (paramsStr == "S")
        {
            command.IsStart = true;
            return command;
        }

        if (paramsStr.StartsWith("U"))
        {
            command.IsUpdate = true;
            var tokens = paramsStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0 && tokens[0].Length > 1)
            {
                try { command.U = int.Parse(tokens[0].Substring(1)); }
                catch { command.U = 1; }
            }
            return command;
        }

        var paramTokens = paramsStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in paramTokens)
        {
            if (token.Length < 2) continue;

            char key = token[0];
            string value = token.Substring(1);

            try
            {
                switch (key)
                {
                    case 'D': command.D = int.Parse(value); break;
                    case 'A': command.A = int.Parse(value); break;
                    case 'L': command.L = int.Parse(value); break;
                    case 'R': command.R = int.Parse(value); break;
                    case 'G': command.G = int.Parse(value); break;
                    case 'B': command.B = int.Parse(value); break;
                    case 'w': command.W = int.Parse(value); break;
                }
            }
            catch { }
        }

        return command;
    }
}
