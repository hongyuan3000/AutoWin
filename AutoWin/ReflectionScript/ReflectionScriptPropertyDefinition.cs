using System;
using System.Collections.Generic;
using System.Text;

namespace AutoWin.ReflectionScript;

[Serializable]
public sealed class ReflectionScriptPropertyDefinition
{
    public ReflectionScriptPropertyDefinition(ReflectionScriptPropertyAccessors accessors)
    {
        this.Accessors = accessors ?? throw new ArgumentNullException(nameof(accessors));
    }

    public ReflectionScriptPropertyAccessors Accessors { get; }

    public string Source => this.Accessors.ToSource();
}

[Serializable]
public sealed class ReflectionScriptPropertyAccessors
{
    public string LocalFunctionSource { get; init; } = "";

    public string GetBody { get; init; }

    public string SetValueName { get; init; } = "value";

    public string SetBody { get; init; }

    public bool HasGetter => this.GetBody is not null;

    public bool HasSetter => this.SetBody is not null;

    public string CreateGetterSource()
    {
        return JoinSource(this.LocalFunctionSource, this.GetBody);
    }

    public string CreateSetterSource()
    {
        return JoinSource(this.LocalFunctionSource, this.SetBody);
    }

    public string ToSource()
    {
        StringBuilder source = new();
        if (!string.IsNullOrWhiteSpace(this.LocalFunctionSource))
        {
            source.AppendLine(this.LocalFunctionSource.Trim());
            source.AppendLine();
        }

        if (this.HasGetter)
        {
            source.AppendLine("get {");
            source.AppendLine(this.GetBody ?? "");
            source.AppendLine("}");
        }

        if (this.HasSetter)
        {
            if (source.Length > 0)
            {
                source.AppendLine();
            }

            source.AppendLine("set " + (string.IsNullOrWhiteSpace(this.SetValueName) ? "value" : this.SetValueName.Trim()) + " {");
            source.AppendLine(this.SetBody ?? "");
            source.AppendLine("}");
        }

        return source.ToString().Trim();
    }

    private static string JoinSource(string localFunctionSource, string body)
    {
        return string.IsNullOrWhiteSpace(localFunctionSource)
            ? body ?? ""
            : localFunctionSource.Trim() + Environment.NewLine + Environment.NewLine + (body ?? "");
    }
}

public static class ReflectionScriptPropertyAccessorParser
{
    public static bool TryParseAccessorSource(string source, out ReflectionScriptPropertyAccessors accessors, out string errorMessage)
    {
        source = ReflectionScriptScriptAnalyzer.StripLineComments(source ?? "");
        return TryParseAccessorContent(source, requireAnyAccessor: false, out accessors, out errorMessage);
    }

    public static bool TryParsePropertyDefinitionExpression(
        string expression,
        out ReflectionScriptPropertyDefinition definition,
        out string errorMessage)
    {
        bool matched = TryParsePropertyDefinitionExpression(expression, out definition, out ReflectionScriptIssue issue);
        errorMessage = issue?.Message;
        return matched;
    }

    public static bool TryParsePropertyDefinitionExpression(
        string expression,
        out ReflectionScriptPropertyDefinition definition,
        out ReflectionScriptIssue issue)
    {
        definition = null;
        issue = null;
        expression = expression?.Trim() ?? "";
        if (!IsKeywordAt(expression, 0, "property"))
        {
            return false;
        }

        int position = SkipWhitespace(expression, "property".Length);
        if (position >= expression.Length || expression[position] != '{')
        {
            issue = CreatePropertyIssue("Property definition body is required.");
            return true;
        }

        int closeIndex = FindMatchingToken(expression, position, '{', '}');
        if (closeIndex < 0)
        {
            issue = CreatePropertyIssue("Property definition body is incomplete.");
            return true;
        }

        if (!string.IsNullOrWhiteSpace(expression[(closeIndex + 1)..]))
        {
            issue = CreatePropertyIssue("Unexpected text after property definition.");
            return true;
        }

        string body = ReflectionScriptScriptAnalyzer.StripLineComments(expression[(position + 1)..closeIndex]);
        if (!TryParseAccessorContent(body, requireAnyAccessor: true, out ReflectionScriptPropertyAccessors accessors, out string errorMessage))
        {
            issue = CreatePropertyIssue(errorMessage);
            return true;
        }

        definition = new ReflectionScriptPropertyDefinition(accessors);
        return true;
    }

    private static bool TryParseAccessorContent(
        string source,
        bool requireAnyAccessor,
        out ReflectionScriptPropertyAccessors accessors,
        out string errorMessage)
    {
        accessors = null;
        errorMessage = null;
        string getBody = null;
        string setBody = null;
        string setValueName = "value";
        List<string> localFunctions = new();
        int i = 0;
        bool sawAccessorKeyword = false;

        while (i < source.Length)
        {
            i = SkipWhitespace(source, i);
            if (i >= source.Length)
            {
                break;
            }

            if (IsKeywordAt(source, i, "function"))
            {
                if (!TryExtractTopLevelBlock(source, i, "function", out string functionText, out int functionEnd, out errorMessage))
                {
                    return false;
                }

                localFunctions.Add(functionText.Trim());
                i = functionEnd;
                continue;
            }

            if (IsKeywordAt(source, i, "get"))
            {
                sawAccessorKeyword = true;
                if (getBody is not null)
                {
                    errorMessage = "Duplicate property getter.";
                    return false;
                }

                int bodyStart = SkipWhitespace(source, i + "get".Length);
                if (bodyStart >= source.Length || source[bodyStart] != '{')
                {
                    errorMessage = "Property getter body is required.";
                    return false;
                }

                int bodyEnd = FindMatchingToken(source, bodyStart, '{', '}');
                if (bodyEnd < 0)
                {
                    errorMessage = "Property getter body is incomplete.";
                    return false;
                }

                getBody = source[(bodyStart + 1)..bodyEnd].Trim();
                i = bodyEnd + 1;
                continue;
            }

            if (IsKeywordAt(source, i, "set"))
            {
                sawAccessorKeyword = true;
                if (setBody is not null)
                {
                    errorMessage = "Duplicate property setter.";
                    return false;
                }

                int position = SkipWhitespace(source, i + "set".Length);
                if (position < source.Length && IsIdentifierStart(source[position]))
                {
                    int nameStart = position;
                    position++;
                    while (position < source.Length && IsIdentifierPart(source[position]))
                    {
                        position++;
                    }

                    setValueName = source[nameStart..position];
                    position = SkipWhitespace(source, position);
                }

                if (position >= source.Length || source[position] != '{')
                {
                    errorMessage = "Property setter body is required.";
                    return false;
                }

                int bodyEnd = FindMatchingToken(source, position, '{', '}');
                if (bodyEnd < 0)
                {
                    errorMessage = "Property setter body is incomplete.";
                    return false;
                }

                setBody = source[(position + 1)..bodyEnd].Trim();
                i = bodyEnd + 1;
                continue;
            }

            if (sawAccessorKeyword || requireAnyAccessor)
            {
                errorMessage = "Only function declarations, get blocks, set blocks, and comments are allowed in a property accessor script.";
                return false;
            }

            if (ContainsTopLevelAccessorKeyword(source, i))
            {
                errorMessage = "Only function declarations, get blocks, set blocks, and comments are allowed in a property accessor script.";
                return false;
            }

            return false;
        }

        if (getBody is null && setBody is null)
        {
            if (requireAnyAccessor)
            {
                errorMessage = "Property definition requires a get or set block.";
            }

            return false;
        }

        accessors = new ReflectionScriptPropertyAccessors
        {
            LocalFunctionSource = string.Join(Environment.NewLine + Environment.NewLine, localFunctions),
            GetBody = getBody,
            SetValueName = string.IsNullOrWhiteSpace(setValueName) ? "value" : setValueName,
            SetBody = setBody
        };
        return true;
    }

    private static bool ContainsTopLevelAccessorKeyword(string source, int start)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = Math.Max(0, start); i < source.Length; i++)
        {
            char c = source[i];
            if (c == '"')
            {
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (parenthesisLevel == 0
                && braceLevel == 0
                && bracketLevel == 0
                && (IsKeywordAt(source, i, "get") || IsKeywordAt(source, i, "set")))
            {
                return true;
            }

            if (c == '(')
            {
                parenthesisLevel++;
            }
            else if (c == ')')
            {
                parenthesisLevel--;
            }
            else if (c == '{')
            {
                braceLevel++;
            }
            else if (c == '}')
            {
                braceLevel--;
            }
            else if (c == '[')
            {
                bracketLevel++;
            }
            else if (c == ']')
            {
                bracketLevel--;
            }
        }

        return false;
    }

    private static bool TryExtractTopLevelBlock(
        string source,
        int start,
        string keyword,
        out string text,
        out int end,
        out string errorMessage)
    {
        text = null;
        end = start;
        errorMessage = null;
        int parameterOpen = source.IndexOf('(', start + keyword.Length);
        if (parameterOpen < 0)
        {
            errorMessage = keyword + " parameter list is required.";
            return false;
        }

        int parameterClose = FindMatchingToken(source, parameterOpen, '(', ')');
        if (parameterClose < 0)
        {
            errorMessage = keyword + " parameter list is incomplete.";
            return false;
        }

        int openIndex = SkipWhitespace(source, parameterClose + 1);
        if (openIndex >= source.Length || source[openIndex] != '{')
        {
            errorMessage = keyword + " body is required.";
            return false;
        }

        int closeIndex = FindMatchingToken(source, openIndex, '{', '}');
        if (closeIndex < 0)
        {
            errorMessage = keyword + " body is incomplete.";
            return false;
        }

        text = source[start..(closeIndex + 1)];
        end = closeIndex + 1;
        return true;
    }

    private static bool IsKeywordAt(string text, int index, string keyword)
    {
        if (index < 0 || index + keyword.Length > text.Length)
        {
            return false;
        }

        if (!text.AsSpan(index, keyword.Length).Equals(keyword, StringComparison.Ordinal))
        {
            return false;
        }

        bool hasIdentifierBefore = index > 0 && IsIdentifierPart(text[index - 1]);
        bool hasIdentifierAfter = index + keyword.Length < text.Length && IsIdentifierPart(text[index + keyword.Length]);
        return !hasIdentifierBefore && !hasIdentifierAfter;
    }

    private static int FindMatchingToken(string text, int openIndex, char openToken, char closeToken)
    {
        bool inString = false;
        int level = 0;
        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                if (inString && i + 1 < text.Length && text[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == openToken)
            {
                level++;
            }
            else if (c == closeToken)
            {
                level--;
                if (level == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static int SkipWhitespace(string text, int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static ReflectionScriptIssue CreatePropertyIssue(string message)
    {
        return new ReflectionScriptIssue(
            ReflectionScriptIssueSeverity.Error,
            message ?? "Property definition error.",
            Code: ReflectionScriptResult.CodePropertyDefinitionError,
            Kind: ReflectionScriptResult.KindParse);
    }
}
