using System;

namespace AutoWin.ReflectionScript;

public readonly record struct ReflectionScriptSourcePosition(int Line, int Column)
{
    public override string ToString()
    {
        return "Line " + this.Line + ", Column " + this.Column;
    }
}

public static class ReflectionScriptSourceLocation
{
    public static ReflectionScriptSourcePosition FromIndex(string source, int index)
    {
        source ??= "";
        index = Math.Clamp(index, 0, source.Length);
        int line = 1;
        int column = 1;
        for (int i = 0; i < index; i++)
        {
            if (source[i] == '\r')
            {
                line++;
                column = 1;
                if (i + 1 < index && source[i + 1] == '\n')
                {
                    i++;
                }
            }
            else if (source[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return new ReflectionScriptSourcePosition(line, column);
    }

    public static string Format(string source, int index)
    {
        return FromIndex(source, index).ToString();
    }

    public static string FormatMessage(string location, string message)
    {
        return string.IsNullOrWhiteSpace(location)
            ? message ?? ""
            : location + ": " + (message ?? "");
    }
}
