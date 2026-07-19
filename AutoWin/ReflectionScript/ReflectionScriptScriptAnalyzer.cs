using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptScriptAnalyzer
{
    public static ReflectionScriptScriptAnalyzer Default { get; } = new();

    public ReflectionScriptAnalysisResult Analyze(string source, ReflectionScriptAnalysisOptions options = null)
    {
        options ??= new ReflectionScriptAnalysisOptions();
        string originalSource = source ?? "";
        string analysisSource = options.StripLineComments
            ? StripLineComments(originalSource)
            : originalSource;

        List<ReflectionScriptIssue> issues = new();
        List<ReflectionScriptLocalFunction> functions = new();
        StringBuilder bodyBuilder = new();
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        int lastEmitIndex = 0;
        int i = 0;

        while (i < analysisSource.Length)
        {
            char c = analysisSource[i];
            if (c == '"')
            {
                if (inString && i + 1 < analysisSource.Length && analysisSource[i + 1] == '"')
                {
                    i += 2;
                    continue;
                }

                inString = !inString;
                i++;
                continue;
            }

            if (inString)
            {
                i++;
                continue;
            }

            if (braceLevel == 0
                && parenthesisLevel == 0
                && bracketLevel == 0
                && IsKeywordAt(analysisSource, i, "function"))
            {
                if (!TryExtractLocalFunction(analysisSource, i, out ReflectionScriptLocalFunction function, out int functionEnd, out ReflectionScriptIssue issue))
                {
                    issues.Add(issue);
                    return CreateResult(originalSource, analysisSource, analysisSource, functions, issues, options);
                }

                if (functions.Any(existing => string.Equals(existing.Name, function.Name, StringComparison.Ordinal)))
                {
                    issues.Add(new ReflectionScriptIssue(
                        ReflectionScriptIssueSeverity.Error,
                        "Duplicate local function: " + function.Name,
                        Location: ReflectionScriptSourceLocation.Format(analysisSource, i),
                        Code: "RS_DUPLICATE_FUNCTION",
                        Kind: ReflectionScriptResult.KindParse,
                        MemberName: function.Name));
                    return CreateResult(originalSource, analysisSource, analysisSource, functions, issues, options);
                }

                functions.Add(function);
                bodyBuilder.Append(analysisSource, lastEmitIndex, i - lastEmitIndex);
                lastEmitIndex = functionEnd;
                i = functionEnd;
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

            i++;
        }

        bodyBuilder.Append(analysisSource, lastEmitIndex, analysisSource.Length - lastEmitIndex);
        string executableSource = bodyBuilder.ToString().Trim();
        AddBareCallWarnings(executableSource, functions, issues, analysisSource);
        return CreateResult(originalSource, analysisSource, executableSource, functions, issues, options);
    }

    public static string StripLineComments(string source)
    {
        StringBuilder result = new();
        bool inString = false;

        for (int i = 0; i < (source ?? "").Length; i++)
        {
            char c = source[i];
            if (c == '"')
            {
                result.Append(c);
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    result.Append(source[i + 1]);
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (!inString && c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n' && source[i] != '\r')
                {
                    i++;
                }

                if (i < source.Length)
                {
                    result.Append(source[i]);
                    if (source[i] == '\r' && i + 1 < source.Length && source[i + 1] == '\n')
                    {
                        result.Append(source[i + 1]);
                        i++;
                    }
                }

                continue;
            }

            result.Append(c);
        }

        return result.ToString();
    }

    private static ReflectionScriptAnalysisResult CreateResult(
        string originalSource,
        string sourceWithoutLineComments,
        string executableSource,
        List<ReflectionScriptLocalFunction> functions,
        List<ReflectionScriptIssue> issues,
        ReflectionScriptAnalysisOptions options)
    {
        return new ReflectionScriptAnalysisResult(
            originalSource,
            sourceWithoutLineComments,
            executableSource,
            functions.ToArray(),
            issues.ToArray(),
            FindDependencyCandidates(sourceWithoutLineComments, options.KnownSameHostExtensionMemberNames).ToArray());
    }

    private static bool TryExtractLocalFunction(
        string source,
        int functionIndex,
        out ReflectionScriptLocalFunction function,
        out int functionEnd,
        out ReflectionScriptIssue issue)
    {
        function = null;
        functionEnd = functionIndex;
        issue = null;

        int position = SkipWhitespace(source, functionIndex + "function".Length);
        int nameStart = position;
        if (position >= source.Length || !IsIdentifierStart(source[position]))
        {
            issue = CreateIssue(source, position, "Function name is required.", "RS_FUNCTION_NAME_REQUIRED");
            return false;
        }

        position++;
        while (position < source.Length && IsIdentifierPart(source[position]))
        {
            position++;
        }

        string name = source[nameStart..position];
        position = SkipWhitespace(source, position);
        if (position >= source.Length || source[position] != '(')
        {
            issue = CreateIssue(source, position, "Function parameter list is required: " + name, "RS_FUNCTION_PARAMETERS_REQUIRED");
            return false;
        }

        int parameterEnd = FindMatchingToken(source, position, '(', ')');
        if (parameterEnd < 0)
        {
            issue = CreateIssue(source, position, "Function parameter list is incomplete: " + name, "RS_FUNCTION_PARAMETERS_INCOMPLETE");
            return false;
        }

        if (!TryParseLocalFunctionParameters(name, source, position + 1, parameterEnd, out ReflectionScriptLocalFunctionParameter[] parameters, out issue))
        {
            return false;
        }

        position = SkipWhitespace(source, parameterEnd + 1);
        if (position >= source.Length || source[position] != '{')
        {
            issue = CreateIssue(source, position, "Function body is required: " + name, "RS_FUNCTION_BODY_REQUIRED");
            return false;
        }

        int bodyEnd = FindMatchingToken(source, position, '{', '}');
        if (bodyEnd < 0)
        {
            issue = CreateIssue(source, position, "Function body is incomplete: " + name, "RS_FUNCTION_BODY_INCOMPLETE");
            return false;
        }

        function = new ReflectionScriptLocalFunction(name, parameters, source[(position + 1)..bodyEnd], position + 1, bodyEnd);
        functionEnd = bodyEnd + 1;
        return true;
    }

    private static bool TryParseLocalFunctionParameters(
        string functionName,
        string source,
        int parametersStart,
        int parametersEnd,
        out ReflectionScriptLocalFunctionParameter[] parameters,
        out ReflectionScriptIssue issue)
    {
        parameters = [];
        issue = null;
        string parametersText = source[parametersStart..parametersEnd];
        if (string.IsNullOrWhiteSpace(parametersText))
        {
            return true;
        }

        (string Text, int Start)[] parts = SplitTopLevelWithPositions(parametersText, ',', parametersStart);
        List<ReflectionScriptLocalFunctionParameter> parsedParameters = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        for (int i = 0; i < parts.Length; i++)
        {
            string parameter = parts[i].Text.Trim();
            int parameterStart = parts[i].Start + CountLeadingWhitespace(parts[i].Text);
            int typeSeparator = FindTopLevelSeparator(parameter, ':');
            string parameterName = typeSeparator >= 0 ? parameter[..typeSeparator].Trim() : parameter;
            string typeName = typeSeparator >= 0 ? parameter[(typeSeparator + 1)..].Trim() : "";
            if (!IsValidVariableName(parameterName))
            {
                issue = new ReflectionScriptIssue(
                    ReflectionScriptIssueSeverity.Error,
                    "Invalid parameter name '" + parameter + "' in function: " + functionName,
                    Location: ReflectionScriptSourceLocation.Format(source, parameterStart),
                    Code: "RS_INVALID_FUNCTION_PARAMETER",
                    Kind: ReflectionScriptResult.KindParse,
                    MemberName: functionName);
                return false;
            }

            if (!names.Add(parameterName))
            {
                issue = new ReflectionScriptIssue(
                    ReflectionScriptIssueSeverity.Error,
                    "Duplicate parameter '" + parameterName + "' in function: " + functionName,
                    Location: ReflectionScriptSourceLocation.Format(source, parameterStart),
                    Code: "RS_DUPLICATE_FUNCTION_PARAMETER",
                    Kind: ReflectionScriptResult.KindParse,
                    MemberName: parameterName);
                return false;
            }

            Type parameterType = typeof(object);
            if (!string.IsNullOrWhiteSpace(typeName)
                && !ReflectionScriptTypeCatalog.TryResolveTypeName(UnwrapTypeLiteral(typeName), out parameterType))
            {
                issue = new ReflectionScriptIssue(
                    ReflectionScriptIssueSeverity.Error,
                    "Parameter type not found for '" + parameterName + "' in function " + functionName + ": " + typeName,
                    Location: ReflectionScriptSourceLocation.Format(source, parameterStart + Math.Max(typeSeparator + 1, 0)),
                    Code: "RS_FUNCTION_PARAMETER_TYPE_NOT_FOUND",
                    Kind: ReflectionScriptResult.KindType,
                    MemberName: typeName);
                return false;
            }

            parsedParameters.Add(new ReflectionScriptLocalFunctionParameter(parameterName, parameterType ?? typeof(object)));
        }

        parameters = parsedParameters.ToArray();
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

    private static string UnwrapTypeLiteral(string typeName)
    {
        typeName = typeName?.Trim() ?? "";
        return typeName.StartsWith('{') && typeName.EndsWith('}') && typeName.Length > 2
            ? typeName[1..^1].Trim()
            : typeName;
    }

    private static IEnumerable<string> FindDependencyCandidates(string source, IEnumerable<string> knownNames)
    {
        if (string.IsNullOrWhiteSpace(source) || knownNames is null)
        {
            return [];
        }

        HashSet<string> dependencies = new(StringComparer.Ordinal);
        foreach (string name in knownNames.Where(name => IsValidVariableName(name)).Distinct(StringComparer.Ordinal))
        {
            if (ContainsHostMemberReference(source, name))
            {
                dependencies.Add(name);
            }
        }

        return dependencies.OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
    }

    private static void AddBareCallWarnings(
        string executableSource,
        IReadOnlyList<ReflectionScriptLocalFunction> functions,
        List<ReflectionScriptIssue> issues,
        string diagnosticSource)
    {
        HashSet<string> localFunctionNames = new(functions.Select(function => function.Name), StringComparer.Ordinal);
        HashSet<string> warnedNames = new(StringComparer.Ordinal);

        foreach (string functionName in FindBareCallCandidates(executableSource))
        {
            AddWarning(functionName, executableSource.IndexOf(functionName + "(", StringComparison.Ordinal));
        }

        foreach (ReflectionScriptLocalFunction function in functions)
        {
            foreach (string functionName in FindBareCallCandidates(function.Body))
            {
                AddWarning(functionName, function.BodyStart + function.Body.IndexOf(functionName + "(", StringComparison.Ordinal));
            }
        }

        void AddWarning(string functionName, int index)
        {
            if (localFunctionNames.Contains(functionName) || IsIgnoredBareCallName(functionName) || !warnedNames.Add(functionName))
            {
                return;
            }

            issues.Add(new ReflectionScriptIssue(
                ReflectionScriptIssueSeverity.Warning,
                "Possible unresolved local function call: " + functionName + "(...)",
                Location: index >= 0 ? ReflectionScriptSourceLocation.Format(diagnosticSource, index) : null,
                Code: "RS_UNRESOLVED_BARE_CALL"));
        }
    }

    private static IEnumerable<string> FindBareCallCandidates(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            yield break;
        }

        bool inString = false;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < source.Length; i++)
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

            if (c == '{')
            {
                braceLevel++;
                continue;
            }

            if (c == '}')
            {
                braceLevel--;
                continue;
            }

            if (c == '[')
            {
                bracketLevel++;
                continue;
            }

            if (c == ']')
            {
                bracketLevel--;
                continue;
            }

            if (braceLevel > 0 || bracketLevel > 0 || !IsIdentifierStart(c))
            {
                continue;
            }

            int start = i;
            i++;
            while (i < source.Length && IsIdentifierPart(source[i]))
            {
                i++;
            }

            string name = source[start..i];
            int position = SkipWhitespace(source, i);
            if (position >= source.Length || source[position] != '(')
            {
                i--;
                continue;
            }

            if (HasBareCallPrefix(source, start))
            {
                yield return name;
            }

            i = position;
        }
    }

    private static bool HasBareCallPrefix(string source, int identifierStart)
    {
        int before = identifierStart - 1;
        if (before < 0)
        {
            return true;
        }

        char c = source[before];
        if (char.IsWhiteSpace(c))
        {
            return true;
        }

        return c != '.' && c != '}' && c != ']' && !IsIdentifierPart(c);
    }

    private static bool IsIgnoredBareCallName(string name)
    {
        return name is "if" or "foreach" or "while" or "for" or "try" or "catch" or "finally" or "function" or "return" or "throw" or "new" or "method" or "sleep" or "print" or "cast" or "emOptions";
    }

    private static bool ContainsHostMemberReference(string source, string memberName)
    {
        string pattern = "host." + memberName;
        bool inString = false;
        for (int i = 0; i <= source.Length - pattern.Length; i++)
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

            if (!source.AsSpan(i, pattern.Length).Equals(pattern, StringComparison.Ordinal))
            {
                continue;
            }

            int before = i - 1;
            int after = i + pattern.Length;
            bool boundaryBefore = before < 0 || !IsIdentifierPart(source[before]);
            bool boundaryAfter = after >= source.Length || !IsIdentifierPart(source[after]);
            if (boundaryBefore && boundaryAfter)
            {
                return true;
            }
        }

        return false;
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

    private static string[] SplitTopLevel(string text, char separator)
    {
        List<string> parts = new();
        StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                current.Append(c);
                if (inString && i + 1 < text.Length && text[i + 1] == '"')
                {
                    current.Append(text[i + 1]);
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (!inString)
            {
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
                    AddPart();
                    continue;
                }
            }

            current.Append(c);
        }

        AddPart();
        return parts.ToArray();

        void AddPart()
        {
            string part = current.ToString().Trim();
            if (part.Length > 0)
            {
                parts.Add(part);
            }

            current.Clear();
        }
    }

    private static (string Text, int Start)[] SplitTopLevelWithPositions(string text, char separator, int baseIndex)
    {
        List<(string Text, int Start)> parts = new();
        StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        int partStart = baseIndex;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                current.Append(c);
                if (inString && i + 1 < text.Length && text[i + 1] == '"')
                {
                    current.Append(text[i + 1]);
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (!inString)
            {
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
                    AddPart();
                    partStart = baseIndex + i + 1;
                    continue;
                }
            }

            current.Append(c);
        }

        AddPart();
        return parts.ToArray();

        void AddPart()
        {
            string part = current.ToString();
            if (!string.IsNullOrWhiteSpace(part))
            {
                parts.Add((part, partStart));
            }

            current.Clear();
        }
    }

    private static ReflectionScriptIssue CreateIssue(string source, int index, string message, string code)
    {
        return new ReflectionScriptIssue(
            ReflectionScriptIssueSeverity.Error,
            message,
            Location: ReflectionScriptSourceLocation.Format(source, index),
            Code: code,
            Kind: ReflectionScriptResult.KindParse);
    }

    private static int CountLeadingWhitespace(string text)
    {
        int count = 0;
        while (count < (text?.Length ?? 0) && char.IsWhiteSpace(text[count]))
        {
            count++;
        }

        return count;
    }

    private static int SkipWhitespace(string text, int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        return position;
    }

    private static bool IsValidVariableName(string variableName)
    {
        return !string.IsNullOrWhiteSpace(variableName)
            && IsIdentifierStart(variableName[0])
            && variableName.Skip(1).All(IsIdentifierPart);
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }
}

public sealed class ReflectionScriptAnalysisOptions
{
    public bool StripLineComments { get; set; } = true;

    public IEnumerable<string> KnownSameHostExtensionMemberNames { get; set; } = [];
}

public sealed record ReflectionScriptAnalysisResult(
    string OriginalSource,
    string SourceWithoutLineComments,
    string ExecutableSource,
    IReadOnlyList<ReflectionScriptLocalFunction> LocalFunctions,
    IReadOnlyList<ReflectionScriptIssue> Issues,
    IReadOnlyList<string> DependencyCandidates)
{
    public bool Success => this.Issues.All(issue => issue.Severity != ReflectionScriptIssueSeverity.Error);

    public ReflectionScriptIssue ErrorIssue => this.Issues.FirstOrDefault(issue => issue.Severity == ReflectionScriptIssueSeverity.Error);

    public string ErrorMessage => this.ErrorIssue?.DisplayMessage;

    public string ErrorText => this.ErrorIssue?.Message;

    public string ErrorLocation => this.ErrorIssue?.Location;

    public string ErrorKind => this.ErrorIssue?.Kind;

    public string ErrorCode => this.ErrorIssue?.Code;

    public string ErrorMember => this.ErrorIssue?.MemberName;
}

public sealed record ReflectionScriptLocalFunction(
    string Name,
    ReflectionScriptLocalFunctionParameter[] TypedParameters,
    string Body,
    int BodyStart = -1,
    int BodyEnd = -1)
{
    public string[] Parameters => this.TypedParameters.Select(parameter => parameter.Name).ToArray();
}

public sealed record ReflectionScriptLocalFunctionParameter(string Name, Type Type);
