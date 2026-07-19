using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

[Serializable]
public sealed class ReflectionScriptMethodDefinition
{
    public ReflectionScriptMethodDefinition((string, Type)[] parameters, string source)
    {
        this.Parameters = parameters ?? [];
        this.Source = source ?? "";
    }

    public (string, Type)[] Parameters { get; }

    public string Source { get; }
}

public static class ReflectionScriptMethodDefinitionParser
{
    public static bool TryParseMethodDefinitionExpression(
        string expression,
        out ReflectionScriptMethodDefinition definition,
        out string errorMessage)
    {
        bool matched = TryParseMethodDefinitionExpression(expression, out definition, out ReflectionScriptIssue issue);
        errorMessage = issue?.Message;
        return matched;
    }

    public static bool TryParseMethodDefinitionExpression(
        string expression,
        out ReflectionScriptMethodDefinition definition,
        out ReflectionScriptIssue issue)
    {
        definition = null;
        issue = null;
        expression = expression?.Trim() ?? "";
        if (!IsKeywordAt(expression, 0, "method"))
        {
            return false;
        }

        int position = SkipWhitespace(expression, "method".Length);
        if (position >= expression.Length || expression[position] != '(')
        {
            issue = CreateMethodIssue("Method definition parameter list is required.");
            return true;
        }

        int parameterEnd = FindMatchingToken(expression, position, '(', ')');
        if (parameterEnd < 0)
        {
            issue = CreateMethodIssue("Method definition parameter list is incomplete.");
            return true;
        }

        if (!TryParseParameters(expression[(position + 1)..parameterEnd], out (string, Type)[] parameters, out issue))
        {
            return true;
        }

        int bodyStart = SkipWhitespace(expression, parameterEnd + 1);
        if (bodyStart >= expression.Length || expression[bodyStart] != '{')
        {
            issue = CreateMethodIssue("Method definition body is required.");
            return true;
        }

        int bodyEnd = FindMatchingToken(expression, bodyStart, '{', '}');
        if (bodyEnd < 0)
        {
            issue = CreateMethodIssue("Method definition body is incomplete.");
            return true;
        }

        if (!string.IsNullOrWhiteSpace(expression[(bodyEnd + 1)..]))
        {
            issue = CreateMethodIssue("Unexpected text after method definition.");
            return true;
        }

        definition = new ReflectionScriptMethodDefinition(parameters, expression[(bodyStart + 1)..bodyEnd].Trim());
        return true;
    }

    private static bool TryParseParameters(
        string text,
        out (string, Type)[] parameters,
        out ReflectionScriptIssue issue)
    {
        parameters = [];
        issue = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string[] parts = SplitTopLevel(text, ',');
        List<(string, Type)> parsed = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (string part in parts)
        {
            string parameter = part.Trim();
            int typeSeparator = FindTopLevelSeparator(parameter, ':');
            string name = typeSeparator >= 0 ? parameter[..typeSeparator].Trim() : parameter;
            string typeName = typeSeparator >= 0 ? parameter[(typeSeparator + 1)..].Trim() : "";
            if (!IsValidIdentifier(name))
            {
                issue = CreateMethodIssue(
                    "Invalid method parameter name: " + parameter,
                    code: "RS_INVALID_METHOD_PARAMETER",
                    memberName: name);
                return false;
            }

            if (!names.Add(name))
            {
                issue = CreateMethodIssue(
                    "Duplicate method parameter: " + name,
                    code: "RS_DUPLICATE_METHOD_PARAMETER",
                    memberName: name);
                return false;
            }

            Type type = typeof(object);
            if (!string.IsNullOrWhiteSpace(typeName)
                && !ReflectionScriptTypeCatalog.TryResolveTypeName(UnwrapTypeLiteral(typeName), out type))
            {
                issue = CreateMethodIssue(
                    "Method parameter type not found for '" + name + "': " + typeName,
                    code: ReflectionScriptResult.CodeTypeNotFound,
                    kind: ReflectionScriptResult.KindType,
                    memberName: UnwrapTypeLiteral(typeName));
                return false;
            }

            parsed.Add((name, type ?? typeof(object)));
        }

        parameters = parsed.ToArray();
        return true;
    }

    private static int FindTopLevelSeparator(string text, char separator)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < text.Length; i++)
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
            else if (c == separator && parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static string[] SplitTopLevel(string text, char separator)
    {
        List<string> parts = new();
        int start = 0;
        while (start <= text.Length)
        {
            int index = FindTopLevelSeparator(text[start..], separator);
            if (index < 0)
            {
                AddPart(text[start..]);
                break;
            }

            AddPart(text.Substring(start, index));
            start += index + 1;
        }

        return parts.ToArray();

        void AddPart(string part)
        {
            if (!string.IsNullOrWhiteSpace(part))
            {
                parts.Add(part);
            }
        }
    }

    private static string UnwrapTypeLiteral(string typeName)
    {
        typeName = typeName?.Trim() ?? "";
        return typeName.StartsWith('{') && typeName.EndsWith('}') && typeName.Length > 2
            ? typeName[1..^1].Trim()
            : typeName;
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

    private static bool IsValidIdentifier(string value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && IsIdentifierStart(value[0])
            && value.Skip(1).All(IsIdentifierPart);
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static ReflectionScriptIssue CreateMethodIssue(
        string message,
        string code = null,
        string kind = null,
        string memberName = null)
    {
        return new ReflectionScriptIssue(
            ReflectionScriptIssueSeverity.Error,
            message ?? "Method definition error.",
            Code: code ?? ReflectionScriptResult.CodeMethodDefinitionError,
            Kind: kind ?? ReflectionScriptResult.KindParse,
            MemberName: memberName);
    }
}
