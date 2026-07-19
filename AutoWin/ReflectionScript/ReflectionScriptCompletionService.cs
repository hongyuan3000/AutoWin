using System;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptCompletionService
{
    public const string ConstructorCompletionTargetPrefix = "constructor:";

    public ReflectionScriptCompletionRequest GetRequest(string source, int caret)
    {
        source ??= "";
        caret = Math.Clamp(caret, 0, source.Length);
        if (caret == 0)
        {
            return new ReflectionScriptCompletionRequest("", "", caret);
        }

        string beforeCaret = source[..caret];
        int openBraceIndex = beforeCaret.LastIndexOf('{');
        int closeBraceIndex = beforeCaret.LastIndexOf('}');
        if (openBraceIndex >= 0
            && openBraceIndex > closeBraceIndex
            && IsSameLine(beforeCaret, openBraceIndex, caret)
            && CouldBeTypeLiteralOpen(beforeCaret, openBraceIndex)
            && IsTypeCompletionPartial(beforeCaret[(openBraceIndex + 1)..]))
        {
            return new ReflectionScriptCompletionRequest("{", beforeCaret[(openBraceIndex + 1)..], openBraceIndex);
        }

        if (TryGetConstructorCompletionRequest(beforeCaret, out ReflectionScriptCompletionRequest constructorRequest))
        {
            return constructorRequest;
        }

        int dotIndex = FindCompletionDotIndex(beforeCaret);
        if (dotIndex < 0)
        {
            return GetIdentifierCompletionRequest(source, caret);
        }

        int targetStart = FindCompletionTargetStart(beforeCaret, dotIndex);
        string target = beforeCaret[targetStart..dotIndex].Trim();
        string partial = beforeCaret[(dotIndex + 1)..].Trim();
        return new ReflectionScriptCompletionRequest(target, partial, dotIndex + 1);
    }

    public ReflectionScriptSignatureRequest GetSignatureRequest(string source, int caret)
    {
        source ??= "";
        caret = Math.Clamp(caret, 0, source.Length);
        string beforeCaret = source[..caret];
        int openParenthesisIndex = FindLastUnclosedParenthesis(beforeCaret);
        if (openParenthesisIndex < 0)
        {
            return null;
        }

        string beforeParenthesis = beforeCaret[..openParenthesisIndex].TrimEnd();
        if (beforeParenthesis.Length == 0)
        {
            return null;
        }

        int calleeStart = FindCallExpressionStart(beforeParenthesis, beforeParenthesis.Length - 1);
        string callee = beforeParenthesis[calleeStart..].Trim();
        if (TryExpandNewTypeLiteralCallee(beforeParenthesis, calleeStart, callee, out string expandedCallee))
        {
            callee = expandedCallee;
        }

        if (callee.Length == 0)
        {
            return null;
        }

        string argsText = beforeCaret[(openParenthesisIndex + 1)..];
        int activeArgumentIndex = CountActiveArgumentIndex(argsText);
        if (TryGetConstructorCallTarget(callee, out string constructorTarget))
        {
            return new ReflectionScriptSignatureRequest(
                callee,
                constructorTarget,
                "",
                argsText,
                activeArgumentIndex,
                openParenthesisIndex);
        }

        int dotIndex = FindCompletionDotIndex(callee);
        if (dotIndex >= 0)
        {
            int targetStart = FindCompletionTargetStart(callee, dotIndex);
            return new ReflectionScriptSignatureRequest(
                callee,
                callee[targetStart..dotIndex].Trim(),
                callee[(dotIndex + 1)..].Trim(),
                argsText,
                activeArgumentIndex,
                openParenthesisIndex);
        }

        return new ReflectionScriptSignatureRequest(
            callee,
            "",
            callee,
            argsText,
            activeArgumentIndex,
            openParenthesisIndex);
    }

    private static ReflectionScriptCompletionRequest GetIdentifierCompletionRequest(string source, int caret)
    {
        int start = caret;
        while (start > 0 && IsIdentifierChar(source[start - 1]))
        {
            start--;
        }

        return new ReflectionScriptCompletionRequest("", source[start..caret], start);
    }

    private static bool TryGetConstructorCompletionRequest(string beforeCaret, out ReflectionScriptCompletionRequest request)
    {
        request = null;
        int openParenthesisIndex = FindLastUnclosedParenthesis(beforeCaret);
        if (openParenthesisIndex < 0)
        {
            return false;
        }

        string beforeParenthesis = beforeCaret[..openParenthesisIndex].TrimEnd();
        int closeBraceIndex = beforeParenthesis.Length - 1;
        if (closeBraceIndex < 0 || beforeParenthesis[closeBraceIndex] != '}')
        {
            return false;
        }

        int openBraceIndex = beforeParenthesis.LastIndexOf('{', closeBraceIndex);
        if (openBraceIndex < 0)
        {
            return false;
        }

        string beforeType = beforeParenthesis[..openBraceIndex].TrimEnd();
        if (!beforeType.EndsWith("new", StringComparison.Ordinal))
        {
            return false;
        }

        if (beforeType.Length > 3 && !char.IsWhiteSpace(beforeType[^4]))
        {
            return false;
        }

        string typeLiteral = beforeParenthesis[openBraceIndex..(closeBraceIndex + 1)];
        request = new ReflectionScriptCompletionRequest(
            ConstructorCompletionTargetPrefix + typeLiteral,
            beforeCaret[(openParenthesisIndex + 1)..],
            openParenthesisIndex + 1);
        return true;
    }

    private static bool TryGetConstructorCallTarget(string callee, out string target)
    {
        target = null;
        string trimmed = callee.Trim();
        if (!trimmed.StartsWith("new", StringComparison.Ordinal))
        {
            return false;
        }

        if (trimmed.Length > 3 && !char.IsWhiteSpace(trimmed[3]))
        {
            return false;
        }

        string typeLiteral = trimmed["new".Length..].Trim();
        if (!typeLiteral.StartsWith('{') || !typeLiteral.EndsWith('}'))
        {
            return false;
        }

        target = ConstructorCompletionTargetPrefix + typeLiteral;
        return true;
    }

    private static bool TryExpandNewTypeLiteralCallee(string beforeParenthesis, int calleeStart, string callee, out string expandedCallee)
    {
        expandedCallee = null;
        if (!callee.StartsWith('{') || calleeStart <= 0)
        {
            return false;
        }

        int position = calleeStart - 1;
        while (position >= 0 && char.IsWhiteSpace(beforeParenthesis[position]))
        {
            position--;
        }

        int wordEnd = position + 1;
        while (position >= 0 && IsIdentifierChar(beforeParenthesis[position]))
        {
            position--;
        }

        int wordStart = position + 1;
        if (wordStart < wordEnd && beforeParenthesis[wordStart..wordEnd] == "new")
        {
            expandedCallee = beforeParenthesis[wordStart..].Trim();
            return true;
        }

        return false;
    }

    private static int FindCallExpressionStart(string text, int endIndex)
    {
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;

        for (int i = endIndex; i >= 0; i--)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '}')
            {
                braceLevel++;
                continue;
            }

            if (c == '{')
            {
                braceLevel--;
                continue;
            }

            if (c == ')')
            {
                parenthesisLevel++;
                continue;
            }

            if (c == '(')
            {
                parenthesisLevel--;
                continue;
            }

            if (c == ']')
            {
                bracketLevel++;
                continue;
            }

            if (c == '[')
            {
                bracketLevel--;
                continue;
            }

            if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0 && IsExpressionBoundaryChar(c))
            {
                return i + 1;
            }
        }

        return 0;
    }

    private static int CountActiveArgumentIndex(string argsText)
    {
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        int index = 0;

        foreach (char c in argsText)
        {
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '{')
            {
                braceLevel++;
            }
            else if (c == '}')
            {
                braceLevel--;
            }
            else if (c == '(')
            {
                parenthesisLevel++;
            }
            else if (c == ')')
            {
                parenthesisLevel--;
            }
            else if (c == '[')
            {
                bracketLevel++;
            }
            else if (c == ']')
            {
                bracketLevel--;
            }
            else if (c == ',' && braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
            {
                index++;
            }
        }

        return index;
    }

    private static bool IsIdentifierChar(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static bool IsExpressionBoundaryChar(char c)
    {
        return char.IsWhiteSpace(c)
            || c == ';'
            || c == ','
            || c == '='
            || c == '+'
            || c == '-'
            || c == '*'
            || c == '/'
            || c == '<'
            || c == '>'
            || c == '!'
            || c == '&'
            || c == '|';
    }

    private static bool IsSameLine(string text, int startIndex, int endIndex)
    {
        for (int i = Math.Max(0, startIndex); i < endIndex && i < text.Length; i++)
        {
            if (text[i] == '\r' || text[i] == '\n')
            {
                return false;
            }
        }

        return true;
    }

    private static bool CouldBeTypeLiteralOpen(string text, int openBraceIndex)
    {
        int before = openBraceIndex - 1;
        while (before >= 0 && text[before] != '\r' && text[before] != '\n' && char.IsWhiteSpace(text[before]))
        {
            before--;
        }

        if (before < 0 || text[before] == '\r' || text[before] == '\n')
        {
            return true;
        }

        if ("(,=:[!+-*/".Contains(text[before], StringComparison.Ordinal))
        {
            return true;
        }

        if (!IsIdentifierChar(text[before]))
        {
            return false;
        }

        int wordEnd = before + 1;
        int wordStart = before;
        while (wordStart > 0 && IsIdentifierChar(text[wordStart - 1]))
        {
            wordStart--;
        }

        string word = text[wordStart..wordEnd];
        return word is "return" or "new" or "in";
    }

    private static bool IsTypeCompletionPartial(string text)
    {
        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c))
            {
                return false;
            }

            if (!char.IsLetterOrDigit(c) && c is not '.' and not '_' and not '+' and not '`' and not '<' and not '>' and not ',')
            {
                return false;
            }
        }

        return true;
    }

    private static int FindCompletionDotIndex(string text)
    {
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;

        for (int i = text.Length - 1; i >= 0; i--)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '}')
            {
                braceLevel++;
                continue;
            }

            if (c == '{')
            {
                braceLevel--;
                continue;
            }

            if (c == ')')
            {
                parenthesisLevel++;
                continue;
            }

            if (c == '(')
            {
                parenthesisLevel--;
                continue;
            }

            if (c == ']')
            {
                bracketLevel++;
                continue;
            }

            if (c == '[')
            {
                bracketLevel--;
                continue;
            }

            if (c == '.' && braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
            {
                return i;
            }

            if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0 && IsExpressionBoundaryChar(c))
            {
                return -1;
            }
        }

        return -1;
    }

    private static int FindLastUnclosedParenthesis(string text)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;

        for (int i = text.Length - 1; i >= 0; i--)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '}')
            {
                braceLevel++;
                continue;
            }

            if (c == '{')
            {
                braceLevel--;
                continue;
            }

            if (c == ')')
            {
                parenthesisLevel++;
                continue;
            }

            if (c == '(')
            {
                if (parenthesisLevel == 0 && braceLevel == 0)
                {
                    return i;
                }

                parenthesisLevel--;
            }
        }

        return -1;
    }

    private static int FindCompletionTargetStart(string text, int dotIndex)
    {
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;

        for (int i = dotIndex - 1; i >= 0; i--)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == '}')
            {
                braceLevel++;
                continue;
            }

            if (c == '{')
            {
                if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
                {
                    return i + 1;
                }

                braceLevel--;
                continue;
            }

            if (c == ')')
            {
                parenthesisLevel++;
                continue;
            }

            if (c == '(')
            {
                if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
                {
                    return i + 1;
                }

                parenthesisLevel--;
                continue;
            }

            if (c == ']')
            {
                bracketLevel++;
                continue;
            }

            if (c == '[')
            {
                if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0)
                {
                    return i + 1;
                }

                bracketLevel--;
                continue;
            }

            if (braceLevel == 0 && parenthesisLevel == 0 && bracketLevel == 0 && IsExpressionBoundaryChar(c))
            {
                return i + 1;
            }
        }

        return 0;
    }
}

public sealed record ReflectionScriptCompletionRequest(string Target, string Partial, int ReplaceStart);

public sealed record ReflectionScriptSignatureRequest(
    string CalleeExpression,
    string MemberTarget,
    string MemberName,
    string ArgsText,
    int ActiveArgumentIndex,
    int OpenParenthesisIndex);
