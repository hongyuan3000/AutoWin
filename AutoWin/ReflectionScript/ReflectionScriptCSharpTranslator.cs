using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoWin.ReflectionScript;

internal sealed class ReflectionScriptCSharpTranslationOptions
{
    public Type ReturnType { get; init; } = typeof(object);

    public string[] ParameterNames { get; init; } = [];
}

internal sealed class ReflectionScriptCSharpTranslationResult
{
    public bool Success { get; init; }

    public string Body { get; init; } = "";

    public string Expression { get; init; } = "";

    public string ErrorMessage { get; init; } = "";
}

internal sealed class ReflectionScriptCSharpTranslator
{
    public ReflectionScriptCSharpTranslationResult TranslateBody(
        string source,
        ReflectionScriptCSharpTranslationOptions options = null)
    {
        options ??= new ReflectionScriptCSharpTranslationOptions();
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(source ?? "");
        if (analysis.Issues.Any(issue => issue.Severity == ReflectionScriptIssueSeverity.Error))
        {
            return Fail(analysis.ErrorMessage ?? "ReflectionScript analysis failed.");
        }

        if (analysis.LocalFunctions.Count > 0)
        {
            return Fail("Local functions are not translated to C# yet.");
        }

        if (ContainsUnsupportedRuntimeSurface(analysis.ExecutableSource))
        {
            return Fail("Script uses host helper/runtime surfaces that are not native C# translated yet.");
        }

        HashSet<string> declaredVariables = new(options.ParameterNames ?? [], StringComparer.Ordinal);
        StringBuilder body = new();
        string translationError;
        foreach (string line in TranslateStatements(
            ReflectionScriptScriptAnalyzer.StripLineComments(analysis.ExecutableSource),
            options.ReturnType,
            declaredVariables,
            0,
            out translationError))
        {
            body.AppendLine(line);
        }

        return string.IsNullOrWhiteSpace(translationError)
            ? new ReflectionScriptCSharpTranslationResult { Success = true, Body = body.ToString().TrimEnd() }
            : Fail(translationError);
    }

    public ReflectionScriptCSharpTranslationResult TranslateReturnExpression(string source)
    {
        ReflectionScriptAnalysisResult analysis = ReflectionScriptScriptAnalyzer.Default.Analyze(source ?? "");
        if (analysis.Issues.Any(issue => issue.Severity == ReflectionScriptIssueSeverity.Error)
            || analysis.LocalFunctions.Count > 0
            || ContainsUnsupportedRuntimeSurface(analysis.ExecutableSource))
        {
            return Fail("Source is not a directly translatable return expression.");
        }

        string executable = analysis.ExecutableSource.Trim();
        Match match = Regex.Match(executable, @"^return\s+(.+?)\s*;?\s*$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return Fail("Source is not a single return statement.");
        }

        if (!TryTranslateExpression(match.Groups[1].Value.Trim(), out string expression, out string errorMessage))
        {
            return Fail(errorMessage);
        }

        return new ReflectionScriptCSharpTranslationResult
        {
            Success = true,
            Expression = expression
        };
    }

    private static IEnumerable<string> TranslateStatements(
        string source,
        Type returnType,
        HashSet<string> declaredVariables,
        int indentLevel,
        out string errorMessage)
    {
        errorMessage = "";
        List<string> lines = [];
        foreach (string statement in SplitStatements(source))
        {
            string localError = "";
            lines.AddRange(TranslateStatement(statement.Trim(), returnType, declaredVariables, indentLevel, out localError));
            if (!string.IsNullOrWhiteSpace(localError))
            {
                errorMessage = localError;
                return [];
            }
        }

        return lines;
    }

    private static IEnumerable<string> TranslateStatement(
        string statement,
        Type returnType,
        HashSet<string> declaredVariables,
        int indentLevel,
        out string errorMessage)
    {
        errorMessage = "";
        List<string> lines = [];
        if (string.IsNullOrWhiteSpace(statement))
        {
            return lines;
        }

        string indent = Indent(indentLevel);
        if (statement == "break" || statement == "continue")
        {
            lines.Add(indent + statement + ";");
            return lines;
        }

        if (statement == "return")
        {
            lines.Add(indent + "return;");
            return lines;
        }

        if (statement.StartsWith("return ", StringComparison.Ordinal))
        {
            string expressionText = statement["return ".Length..].Trim().TrimEnd(';');
            if (!TryTranslateExpression(expressionText, out string expression, out errorMessage))
            {
                return [];
            }

            if (returnType == typeof(void))
            {
                lines.Add(indent + "_ = " + expression + ";");
                lines.Add(indent + "return;");
            }
            else
            {
                lines.Add(indent + "return " + expression + ";");
            }

            return lines;
        }

        if (statement.StartsWith("throw ", StringComparison.Ordinal))
        {
            if (!TryTranslateExpression(statement["throw ".Length..].Trim().TrimEnd(';'), out string expression, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "throw new global::System.InvalidOperationException(global::System.Convert.ToString(" + expression + ", global::System.Globalization.CultureInfo.InvariantCulture));");
            return lines;
        }

        if (TryParseIfStatement(statement, out string condition, out string trueBody, out string falseBody))
        {
            if (!TryTranslateExpression(TrimOptionalParentheses(condition), out string csharpCondition, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "if (" + csharpCondition + ")");
            lines.Add(indent + "{");
            lines.AddRange(TranslateStatements(trueBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            if (!string.IsNullOrWhiteSpace(falseBody))
            {
                lines.Add(indent + "else");
                lines.Add(indent + "{");
                lines.AddRange(TranslateStatements(falseBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    return [];
                }

                lines.Add(indent + "}");
            }

            return lines;
        }

        if (TryParseWhileStatement(statement, out condition, out string whileBody))
        {
            if (!TryTranslateExpression(TrimOptionalParentheses(condition), out string csharpCondition, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "while (" + csharpCondition + ")");
            lines.Add(indent + "{");
            lines.AddRange(TranslateStatements(whileBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            return lines;
        }

        if (TryParseDoWhileStatement(statement, out string doBody, out condition))
        {
            if (!TryTranslateExpression(TrimOptionalParentheses(condition), out string csharpCondition, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "do");
            lines.Add(indent + "{");
            lines.AddRange(TranslateStatements(doBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            lines.Add(indent + "while (" + csharpCondition + ");");
            return lines;
        }

        if (TryParseForStatement(statement, out string initializer, out condition, out string updater, out string forBody))
        {
            string forInitializer = TranslateForClause(initializer, declaredVariables, allowDeclaration: true, out errorMessage);
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            string forCondition = "";
            if (!string.IsNullOrWhiteSpace(condition)
                && !TryTranslateExpression(condition, out forCondition, out errorMessage))
            {
                return [];
            }

            string forUpdater = TranslateForClause(updater, declaredVariables, allowDeclaration: false, out errorMessage);
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "for (" + forInitializer + "; " + forCondition + "; " + forUpdater + ")");
            lines.Add(indent + "{");
            lines.AddRange(TranslateStatements(forBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            return lines;
        }

        if (TryParseForeachStatement(statement, out string variableName, out string enumerableExpression, out string foreachBody))
        {
            if (!TryTranslateExpression(enumerableExpression, out string enumerable, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "foreach (var " + SanitizeIdentifier(variableName) + " in " + enumerable + ")");
            lines.Add(indent + "{");
            HashSet<string> nestedVariables = new(declaredVariables, StringComparer.Ordinal)
            {
                SanitizeIdentifier(variableName)
            };
            lines.AddRange(TranslateStatements(foreachBody, returnType, nestedVariables, indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            return lines;
        }

        if (TryParseSwitchStatement(statement, out string switchExpression, out ReflectionScriptCSharpSwitchCase[] switchCases))
        {
            if (!TryTranslateExpression(TrimOptionalParentheses(switchExpression), out string csharpSwitchExpression, out errorMessage))
            {
                return [];
            }

            lines.Add(indent + "switch (" + csharpSwitchExpression + ")");
            lines.Add(indent + "{");
            foreach (ReflectionScriptCSharpSwitchCase switchCase in switchCases)
            {
                if (switchCase.IsDefault)
                {
                    lines.Add(Indent(indentLevel + 1) + "default:");
                }
                else
                {
                    if (!TryTranslateExpression(switchCase.LabelExpression, out string csharpLabel, out errorMessage))
                    {
                        return [];
                    }

                    lines.Add(Indent(indentLevel + 1) + "case " + csharpLabel + ":");
                }

                lines.Add(Indent(indentLevel + 1) + "{");
                lines.AddRange(TranslateStatements(
                    switchCase.Body,
                    returnType,
                    new HashSet<string>(declaredVariables, StringComparer.Ordinal),
                    indentLevel + 2,
                    out errorMessage));
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    return [];
                }

                lines.Add(Indent(indentLevel + 2) + "break;");
                lines.Add(Indent(indentLevel + 1) + "}");
            }

            lines.Add(indent + "}");
            return lines;
        }

        if (statement.StartsWith("switch", StringComparison.Ordinal))
        {
            errorMessage = "Could not parse switch statement.";
            return [];
        }

        if (TryParseTryStatement(statement, out string tryBody, out string catchVariableName, out string catchBody, out string finallyBody))
        {
            lines.Add(indent + "try");
            lines.Add(indent + "{");
            lines.AddRange(TranslateStatements(tryBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
            if (!string.IsNullOrWhiteSpace(errorMessage))
            {
                return [];
            }

            lines.Add(indent + "}");
            if (!string.IsNullOrWhiteSpace(catchBody))
            {
                lines.Add(indent + "catch (global::System.Exception __autoWinCaughtException)");
                lines.Add(indent + "{");
                HashSet<string> catchVariables = new(declaredVariables, StringComparer.Ordinal);
                if (!string.IsNullOrWhiteSpace(catchVariableName))
                {
                    string catchVariable = SanitizeIdentifier(catchVariableName);
                    catchVariables.Add(catchVariable);
                    lines.Add(Indent(indentLevel + 1) + "var " + catchVariable + " = __autoWinCaughtException.Message;");
                }

                lines.AddRange(TranslateStatements(catchBody, returnType, catchVariables, indentLevel + 1, out errorMessage));
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    return [];
                }

                lines.Add(indent + "}");
            }

            if (!string.IsNullOrWhiteSpace(finallyBody))
            {
                lines.Add(indent + "finally");
                lines.Add(indent + "{");
                lines.AddRange(TranslateStatements(finallyBody, returnType, new HashSet<string>(declaredVariables, StringComparer.Ordinal), indentLevel + 1, out errorMessage));
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    return [];
                }

                lines.Add(indent + "}");
            }

            return lines;
        }

        if (statement.StartsWith("try", StringComparison.Ordinal))
        {
            errorMessage = "Could not parse try/catch/finally statement.";
            return [];
        }

        lines.Add(indent + TranslateSimpleStatement(statement.TrimEnd(';'), declaredVariables, out errorMessage) + ";");
        return string.IsNullOrWhiteSpace(errorMessage) ? lines : [];
    }

    private static string TranslateSimpleStatement(
        string statement,
        HashSet<string> declaredVariables,
        out string errorMessage)
    {
        errorMessage = "";
        if (TryFindAssignment(statement, out string left, out string right))
        {
            if (!TryTranslateExpression(left, out string csharpLeft, out errorMessage)
                || !TryTranslateExpression(right, out string csharpRight, out errorMessage))
            {
                return "";
            }

            string declarationPrefix = "";
            string candidate = SanitizeIdentifier(left.Trim());
            if (IsBareIdentifier(left.Trim())
                && !declaredVariables.Contains(candidate))
            {
                declarationPrefix = "var ";
                declaredVariables.Add(candidate);
            }

            return declarationPrefix + csharpLeft + " = " + csharpRight;
        }

        if (!TryTranslateExpression(statement, out string expression, out errorMessage))
        {
            return "";
        }

        return expression;
    }

    private static string TranslateForClause(
        string clause,
        HashSet<string> declaredVariables,
        bool allowDeclaration,
        out string errorMessage)
    {
        errorMessage = "";
        clause = clause?.Trim() ?? "";
        if (clause.Length == 0)
        {
            return "";
        }

        if (TryFindAssignment(clause, out string left, out string right))
        {
            if (!TryTranslateExpression(left, out string csharpLeft, out errorMessage)
                || !TryTranslateExpression(right, out string csharpRight, out errorMessage))
            {
                return "";
            }

            string declarationPrefix = "";
            string candidate = SanitizeIdentifier(left.Trim());
            if (allowDeclaration && IsBareIdentifier(left.Trim()) && !declaredVariables.Contains(candidate))
            {
                declarationPrefix = "var ";
                declaredVariables.Add(candidate);
            }

            return declarationPrefix + csharpLeft + " = " + csharpRight;
        }

        return TryTranslateExpression(clause, out string expression, out errorMessage) ? expression : "";
    }

    private static bool TryTranslateExpression(string expression, out string translated, out string errorMessage)
    {
        translated = "";
        errorMessage = "";
        expression = (expression ?? "").Trim();
        if (expression.Length == 0)
        {
            errorMessage = "Expression is empty.";
            return false;
        }

        if (ContainsUnsupportedRuntimeSurface(expression))
        {
            errorMessage = "Expression uses a host helper/runtime surface that is not native C# translated yet.";
            return false;
        }

        StringBuilder result = new();
        bool inString = false;
        for (int i = 0; i < expression.Length;)
        {
            char c = expression[i];
            if (c == '"')
            {
                result.Append(c);
                if (inString && i + 1 < expression.Length && expression[i + 1] == '"')
                {
                    result.Append("\\\"");
                    i += 2;
                    continue;
                }

                inString = !inString;
                i++;
                continue;
            }

            if (inString)
            {
                result.Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                int close = FindMatchingToken(expression, i, '{', '}');
                if (close < 0 || !ReflectionScriptTypeCatalog.TryResolveTypeName(expression[i..(close + 1)], out Type type))
                {
                    string literal = close >= 0 ? expression[i..(close + 1)] : expression[i..];
                    errorMessage = "Could not translate type literal '" + literal + "' in expression '" + expression + "'.";
                    return false;
                }

                result.Append(FormatTypeName(type));
                i = close + 1;
                continue;
            }

            if (c == '[' && IsArrayLiteralStart(expression, i))
            {
                int close = FindMatchingToken(expression, i, '[', ']');
                if (close < 0)
                {
                    errorMessage = "Array literal is incomplete.";
                    return false;
                }

                string argsText = expression[(i + 1)..close];
                List<string> items = [];
                foreach (string part in SplitTopLevel(argsText, ','))
                {
                    if (string.IsNullOrWhiteSpace(part))
                    {
                        continue;
                    }

                    if (!TryTranslateExpression(part, out string item, out errorMessage))
                    {
                        return false;
                    }

                    items.Add(item);
                }

                result.Append("new[] { " + string.Join(", ", items) + " }");
                i = close + 1;
                continue;
            }

            if (IsIdentifierStart(c))
            {
                int start = i;
                i++;
                while (i < expression.Length && IsIdentifierPart(expression[i]))
                {
                    i++;
                }

                string token = expression[start..i];
                if (string.Equals(token, "new", StringComparison.Ordinal))
                {
                    if (!TryTranslateConstructor(expression, ref i, out string constructorExpression, out errorMessage))
                    {
                        return false;
                    }

                    result.Append(constructorExpression);
                    continue;
                }

                if (string.Equals(token, "cast", StringComparison.Ordinal))
                {
                    if (!TryTranslateCast(expression, ref i, out string castExpression, out errorMessage))
                    {
                        return false;
                    }

                    result.Append(castExpression);
                    continue;
                }

                string replacement = token switch
                {
                    "and" => "&&",
                    "or" => "||",
                    "not" => "!",
                    "this" or "base" or "null" or "true" or "false" => token,
                    "host" when i < expression.Length && expression[i] == '.' => "this",
                    _ => SanitizeIdentifier(token)
                };
                result.Append(replacement);
                continue;
            }

            result.Append(c);
            i++;
        }

        translated = result.ToString();
        return true;
    }

    private static bool TryTranslateConstructor(
        string expression,
        ref int position,
        out string constructorExpression,
        out string errorMessage)
    {
        constructorExpression = "";
        errorMessage = "";
        int saved = position;
        position = SkipWhitespace(expression, position);
        if (position >= expression.Length || expression[position] != '{')
        {
            position = saved;
            constructorExpression = "new";
            return true;
        }

        int typeEnd = FindMatchingToken(expression, position, '{', '}');
        if (typeEnd < 0 || !ReflectionScriptTypeCatalog.TryResolveTypeName(expression[position..(typeEnd + 1)], out Type type))
        {
            errorMessage = "Could not translate constructor type literal.";
            return false;
        }

        position = SkipWhitespace(expression, typeEnd + 1);
        if (position >= expression.Length || expression[position] != '(')
        {
            errorMessage = "Constructor arguments are required.";
            return false;
        }

        int argsEnd = FindMatchingToken(expression, position, '(', ')');
        if (argsEnd < 0)
        {
            errorMessage = "Constructor arguments are incomplete.";
            return false;
        }

        if (!TryTranslateCallArguments(expression[(position + 1)..argsEnd], out string args, out errorMessage))
        {
            return false;
        }

        constructorExpression = "new " + FormatTypeName(type) + "(" + args + ")";
        position = argsEnd + 1;
        return true;
    }

    private static bool TryTranslateCast(
        string expression,
        ref int position,
        out string castExpression,
        out string errorMessage)
    {
        castExpression = "";
        errorMessage = "";
        int saved = position;
        position = SkipWhitespace(expression, position);
        if (position >= expression.Length || expression[position] != '(')
        {
            position = saved;
            castExpression = "cast";
            return true;
        }

        int argsEnd = FindMatchingToken(expression, position, '(', ')');
        if (argsEnd < 0)
        {
            errorMessage = "cast arguments are incomplete.";
            return false;
        }

        string[] parts = SplitTopLevel(expression[(position + 1)..argsEnd], ',').ToArray();
        if (parts.Length != 2 || !ReflectionScriptTypeCatalog.TryResolveTypeName(parts[0], out Type type))
        {
            errorMessage = "cast requires a type literal and one value.";
            return false;
        }

        if (!TryTranslateExpression(parts[1], out string valueExpression, out errorMessage))
        {
            return false;
        }

        castExpression = type == typeof(string)
            ? "global::System.Convert.ToString(" + valueExpression + ", global::System.Globalization.CultureInfo.InvariantCulture)"
            : "((" + FormatTypeName(type) + ")(" + valueExpression + "))";
        position = argsEnd + 1;
        return true;
    }

    private static bool TryTranslateCallArguments(string argsText, out string args, out string errorMessage)
    {
        errorMessage = "";
        List<string> translated = [];
        foreach (string part in SplitTopLevel(argsText, ','))
        {
            if (string.IsNullOrWhiteSpace(part))
            {
                continue;
            }

            if (!TryTranslateExpression(part, out string expression, out errorMessage))
            {
                args = "";
                return false;
            }

            translated.Add(expression);
        }

        args = string.Join(", ", translated);
        return true;
    }

    private static bool TryParseIfStatement(string statement, out string condition, out string trueBody, out string falseBody)
    {
        condition = trueBody = falseBody = "";
        if (!statement.StartsWith("if ", StringComparison.Ordinal) && !statement.StartsWith("if(", StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryParseKeywordBlock(statement, "if", out condition, out trueBody, out string tail))
        {
            return false;
        }

        tail = tail.Trim();
        if (tail.Length == 0)
        {
            return true;
        }

        if (!tail.StartsWith("else", StringComparison.Ordinal))
        {
            return false;
        }

        tail = tail["else".Length..].Trim();
        if (tail.StartsWith("if ", StringComparison.Ordinal) || tail.StartsWith("if(", StringComparison.Ordinal))
        {
            falseBody = tail;
            return true;
        }

        if (!tail.StartsWith('{'))
        {
            return false;
        }

        int bodyEnd = FindMatchingToken(tail, 0, '{', '}');
        if (bodyEnd < 0)
        {
            return false;
        }

        falseBody = tail[1..bodyEnd];
        return string.IsNullOrWhiteSpace(tail[(bodyEnd + 1)..]);
    }

    private static bool TryParseWhileStatement(string statement, out string condition, out string body)
    {
        body = condition = "";
        return statement.StartsWith("while", StringComparison.Ordinal)
            && TryParseKeywordBlock(statement, "while", out condition, out body, out string tail)
            && string.IsNullOrWhiteSpace(tail);
    }

    private static bool TryParseDoWhileStatement(string statement, out string body, out string condition)
    {
        body = condition = "";
        if (!statement.StartsWith("do", StringComparison.Ordinal))
        {
            return false;
        }

        int position = SkipWhitespace(statement, "do".Length);
        if (position >= statement.Length || statement[position] != '{')
        {
            return false;
        }

        int bodyEnd = FindMatchingToken(statement, position, '{', '}');
        if (bodyEnd < 0)
        {
            return false;
        }

        string tail = statement[(bodyEnd + 1)..].Trim().TrimEnd(';').Trim();
        if (!StartsWithKeyword(tail, 0, "while"))
        {
            return false;
        }

        body = statement[(position + 1)..bodyEnd];
        condition = TrimOptionalParentheses(tail["while".Length..].Trim());
        return condition.Length > 0;
    }

    private static bool TryParseForStatement(string statement, out string initializer, out string condition, out string updater, out string body)
    {
        initializer = condition = updater = body = "";
        if (!statement.StartsWith("for", StringComparison.Ordinal)
            || !TryParseKeywordBlock(statement, "for", out string header, out body, out string tail)
            || !string.IsNullOrWhiteSpace(tail))
        {
            return false;
        }

        string[] parts = SplitTopLevel(TrimOptionalParentheses(header), ';').ToArray();
        if (parts.Length != 3)
        {
            return false;
        }

        initializer = parts[0].Trim();
        condition = parts[1].Trim();
        updater = parts[2].Trim();
        return true;
    }

    private static bool TryParseForeachStatement(string statement, out string variableName, out string enumerableExpression, out string body)
    {
        variableName = enumerableExpression = body = "";
        if (!statement.StartsWith("foreach", StringComparison.Ordinal)
            || !TryParseKeywordBlock(statement, "foreach", out string header, out body, out string tail)
            || !string.IsNullOrWhiteSpace(tail))
        {
            return false;
        }

        header = TrimOptionalParentheses(header);
        int inIndex = FindTopLevelKeyword(header, "in");
        if (inIndex < 0)
        {
            return false;
        }

        variableName = header[..inIndex].Trim();
        enumerableExpression = header[(inIndex + "in".Length)..].Trim();
        return IsBareIdentifier(variableName) && enumerableExpression.Length > 0;
    }

    private static bool TryParseTryStatement(
        string statement,
        out string tryBody,
        out string catchVariableName,
        out string catchBody,
        out string finallyBody)
    {
        tryBody = catchVariableName = catchBody = finallyBody = "";
        if (!statement.StartsWith("try", StringComparison.Ordinal))
        {
            return false;
        }

        int position = SkipWhitespace(statement, "try".Length);
        if (position >= statement.Length || statement[position] != '{')
        {
            return false;
        }

        int tryEnd = FindMatchingToken(statement, position, '{', '}');
        if (tryEnd < 0)
        {
            return false;
        }

        tryBody = statement[(position + 1)..tryEnd];
        string tail = statement[(tryEnd + 1)..].Trim();
        if (tail.Length == 0)
        {
            return false;
        }

        if (tail.StartsWith("catch", StringComparison.Ordinal))
        {
            int catchHeaderStart = "catch".Length;
            int catchOpen = FindTopLevelChar(tail, '{', catchHeaderStart);
            if (catchOpen < 0)
            {
                return false;
            }

            string catchHeader = TrimOptionalParentheses(tail[catchHeaderStart..catchOpen].Trim());
            if (!string.IsNullOrWhiteSpace(catchHeader))
            {
                catchVariableName = catchHeader.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
                if (!IsBareIdentifier(catchVariableName))
                {
                    return false;
                }
            }

            int catchEnd = FindMatchingToken(tail, catchOpen, '{', '}');
            if (catchEnd < 0)
            {
                return false;
            }

            catchBody = tail[(catchOpen + 1)..catchEnd];
            tail = tail[(catchEnd + 1)..].Trim();
        }

        if (tail.StartsWith("finally", StringComparison.Ordinal))
        {
            int finallyPosition = SkipWhitespace(tail, "finally".Length);
            if (finallyPosition >= tail.Length || tail[finallyPosition] != '{')
            {
                return false;
            }

            int finallyEnd = FindMatchingToken(tail, finallyPosition, '{', '}');
            if (finallyEnd < 0)
            {
                return false;
            }

            finallyBody = tail[(finallyPosition + 1)..finallyEnd];
            tail = tail[(finallyEnd + 1)..].Trim();
        }

        return tail.Length == 0
            && (!string.IsNullOrWhiteSpace(catchBody) || !string.IsNullOrWhiteSpace(finallyBody));
    }

    private static bool TryParseSwitchStatement(
        string statement,
        out string expression,
        out ReflectionScriptCSharpSwitchCase[] cases)
    {
        expression = "";
        cases = [];
        if (!statement.StartsWith("switch", StringComparison.Ordinal)
            || !TryParseKeywordBlock(statement, "switch", out expression, out string body, out string tail)
            || !string.IsNullOrWhiteSpace(tail)
            || string.IsNullOrWhiteSpace(expression))
        {
            return false;
        }

        List<ReflectionScriptCSharpSwitchCase> parsedCases = [];
        int position = 0;
        bool sawDefault = false;
        while (true)
        {
            position = SkipWhitespace(body, position);
            if (position >= body.Length)
            {
                break;
            }

            bool isDefault = false;
            string labelExpression = "";
            if (StartsWithKeyword(body, position, "case"))
            {
                position = SkipWhitespace(body, position + "case".Length);
                int openBrace = FindTopLevelChar(body, '{', position);
                if (openBrace < 0)
                {
                    return false;
                }

                labelExpression = body[position..openBrace].Trim();
                if (labelExpression.Length == 0)
                {
                    return false;
                }

                position = openBrace;
            }
            else if (StartsWithKeyword(body, position, "default"))
            {
                if (sawDefault)
                {
                    return false;
                }

                isDefault = true;
                sawDefault = true;
                position = SkipWhitespace(body, position + "default".Length);
                if (position >= body.Length || body[position] != '{')
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            int caseEnd = FindMatchingToken(body, position, '{', '}');
            if (caseEnd < 0)
            {
                return false;
            }

            parsedCases.Add(new ReflectionScriptCSharpSwitchCase(isDefault, labelExpression, body[(position + 1)..caseEnd]));
            position = caseEnd + 1;
        }

        cases = parsedCases.ToArray();
        return cases.Length > 0;
    }

    private static bool TryParseKeywordBlock(string statement, string keyword, out string header, out string body, out string tail)
    {
        header = body = tail = "";
        int position = SkipWhitespace(statement, keyword.Length);
        int openBrace = FindTopLevelChar(statement, '{', position);
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingToken(statement, openBrace, '{', '}');
        if (closeBrace < 0)
        {
            return false;
        }

        header = statement[position..openBrace].Trim();
        body = statement[(openBrace + 1)..closeBrace];
        tail = statement[(closeBrace + 1)..];
        return true;
    }

    private static bool StartsWithKeyword(string text, int position, string keyword)
    {
        if (position < 0 || position + keyword.Length > text.Length)
        {
            return false;
        }

        if (!string.Equals(text.Substring(position, keyword.Length), keyword, StringComparison.Ordinal))
        {
            return false;
        }

        int before = position - 1;
        int after = position + keyword.Length;
        return (before < 0 || !IsIdentifierPart(text[before]))
            && (after >= text.Length || !IsIdentifierPart(text[after]));
    }

    private static List<string> SplitStatements(string source)
    {
        List<string> statements = [];
        StringBuilder current = new();
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < (source ?? "").Length; i++)
        {
            char c = source[i];
            current.Append(c);
            if (c == '"')
            {
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    current.Append(source[i + 1]);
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

            if (c == '{') braceLevel++;
            else if (c == '}') braceLevel--;
            else if (c == '(') parenthesisLevel++;
            else if (c == ')') parenthesisLevel--;
            else if (c == '[') bracketLevel++;
            else if (c == ']') bracketLevel--;

            if (c == ';'
                && braceLevel == 0
                && parenthesisLevel == 0
                && bracketLevel == 0
                && IsOpenForHeader(current.ToString()))
            {
                continue;
            }

            if ((c == ';' || c == '\n' || c == '\r')
                && braceLevel == 0
                && parenthesisLevel == 0
                && bracketLevel == 0)
            {
                if ((c == '\n' || c == '\r')
                    && IsOpenForDoWhileTail(current.ToString())
                    && NextNonWhitespaceStartsWith(source, i + 1, "while"))
                {
                    continue;
                }

                AddStatement(statements, current.ToString());
                current.Clear();
                if (c == '\r' && i + 1 < source.Length && source[i + 1] == '\n')
                {
                    i++;
                }
            }
        }

        AddStatement(statements, current.ToString());
        return statements;
    }

    private static bool IsOpenForHeader(string text)
    {
        string trimmed = (text ?? "").TrimStart();
        if (!trimmed.StartsWith("for ", StringComparison.Ordinal)
            && !trimmed.StartsWith("for(", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(trimmed, '{');
        if (openBrace >= 0)
        {
            return false;
        }

        return true;
    }

    private static bool IsOpenForDoWhileTail(string text)
    {
        string trimmed = (text ?? "").TrimStart();
        return trimmed.StartsWith("do", StringComparison.Ordinal)
            && trimmed.TrimEnd().EndsWith('}');
    }

    private static bool NextNonWhitespaceStartsWith(string text, int index, string value)
    {
        while (index < (text?.Length ?? 0) && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index + value.Length <= (text?.Length ?? 0)
            && string.Equals(text.Substring(index, value.Length), value, StringComparison.Ordinal);
    }

    private static void AddStatement(List<string> statements, string text)
    {
        text = text?.Trim().TrimEnd(';') ?? "";
        if (text.Length > 0)
        {
            statements.Add(text);
        }
    }

    private static bool TryFindAssignment(string statement, out string left, out string right)
    {
        left = right = "";
        for (int i = 0; i < statement.Length; i++)
        {
            char c = statement[i];
            if (c != '=')
            {
                continue;
            }

            char before = i > 0 ? statement[i - 1] : '\0';
            char after = i + 1 < statement.Length ? statement[i + 1] : '\0';
            if (before is '=' or '!' or '<' or '>' || after == '=')
            {
                continue;
            }

            left = statement[..i].Trim();
            right = statement[(i + 1)..].Trim();
            return left.Length > 0 && right.Length > 0;
        }

        return false;
    }

    private static bool ContainsUnsupportedRuntimeSurface(string source)
    {
        string text = source ?? "";
        return text.Contains("host.em", StringComparison.Ordinal)
            || text.Contains("host.app", StringComparison.Ordinal)
            || text.Contains("host.policy", StringComparison.Ordinal)
            || text.Contains("host.emReceptor", StringComparison.Ordinal)
            || Regex.IsMatch(text, @"\b(root|results|policy|otherHost)\b", RegexOptions.CultureInvariant)
            || Regex.IsMatch(text, @"\b(print|sleep|emOptions|method|property)\s*\(", RegexOptions.CultureInvariant);
    }

    private static string TrimOptionalParentheses(string text)
    {
        text = text?.Trim() ?? "";
        if (text.StartsWith('(') && text.EndsWith(')') && FindMatchingToken(text, 0, '(', ')') == text.Length - 1)
        {
            return text[1..^1].Trim();
        }

        return text;
    }

    private static bool IsBareIdentifier(string text)
    {
        text = text?.Trim() ?? "";
        return text.Length > 0 && IsIdentifierStart(text[0]) && text.Skip(1).All(IsIdentifierPart);
    }

    private static bool IsArrayLiteralStart(string expression, int index)
    {
        for (int i = index - 1; i >= 0; i--)
        {
            if (char.IsWhiteSpace(expression[i]))
            {
                continue;
            }

            return expression[i] is '(' or ',' or '=' or ':' or '?' or '{';
        }

        return true;
    }

    private static string Indent(int level)
    {
        return new string(' ', level * 4);
    }

    private static int SkipWhitespace(string text, int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        return position;
    }

    private static int FindTopLevelChar(string text, char value, int start = 0)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        for (int i = start; i < text.Length; i++)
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

            if (c == '(') parenthesisLevel++;
            else if (c == ')') parenthesisLevel--;
            else if (c == '[') bracketLevel++;
            else if (c == ']') bracketLevel--;
            else if (c == value && parenthesisLevel == 0 && bracketLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindTopLevelKeyword(string text, string keyword)
    {
        for (int i = 0; i <= text.Length - keyword.Length; i++)
        {
            if (text.AsSpan(i, keyword.Length).Equals(keyword, StringComparison.Ordinal)
                && (i == 0 || !IsIdentifierPart(text[i - 1]))
                && (i + keyword.Length >= text.Length || !IsIdentifierPart(text[i + keyword.Length])))
            {
                return i;
            }
        }

        return -1;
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

    private static IEnumerable<string> SplitTopLevel(string text, char separator)
    {
        StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < (text ?? "").Length; i++)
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
                if (c == '(') parenthesisLevel++;
                else if (c == ')') parenthesisLevel--;
                else if (c == '{') braceLevel++;
                else if (c == '}') braceLevel--;
                else if (c == '[') bracketLevel++;
                else if (c == ']') bracketLevel--;
                else if (c == separator && parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0)
                {
                    yield return current.ToString();
                    current.Clear();
                    continue;
                }
            }

            current.Append(c);
        }

        yield return current.ToString();
    }

    private static string SanitizeIdentifier(string value)
    {
        string text = string.IsNullOrWhiteSpace(value) ? "value" : value.Trim();
        StringBuilder builder = new();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            builder.Append(IsIdentifierPart(c) ? c : '_');
        }

        if (builder.Length == 0 || !IsIdentifierStart(builder[0]))
        {
            builder.Insert(0, '_');
        }

        string identifier = builder.ToString();
        return IsCSharpKeyword(identifier) ? "@" + identifier : identifier;
    }

    private static string FormatTypeName(Type type)
    {
        type ??= typeof(object);
        Type nullableUnderlying = Nullable.GetUnderlyingType(type);
        if (nullableUnderlying is not null)
        {
            return FormatTypeName(nullableUnderlying) + "?";
        }

        if (type.IsArray)
        {
            return FormatTypeName(type.GetElementType()) + "[]";
        }

        if (type == typeof(void)) return "void";
        if (type == typeof(object)) return "object";
        if (type == typeof(string)) return "string";
        if (type == typeof(bool)) return "bool";
        if (type == typeof(byte)) return "byte";
        if (type == typeof(sbyte)) return "sbyte";
        if (type == typeof(short)) return "short";
        if (type == typeof(ushort)) return "ushort";
        if (type == typeof(int)) return "int";
        if (type == typeof(uint)) return "uint";
        if (type == typeof(long)) return "long";
        if (type == typeof(ulong)) return "ulong";
        if (type == typeof(float)) return "float";
        if (type == typeof(double)) return "double";
        if (type == typeof(decimal)) return "decimal";
        if (type == typeof(char)) return "char";

        if (type.IsGenericType)
        {
            string genericName = (type.GetGenericTypeDefinition().FullName ?? type.Name).Replace('+', '.');
            int tickIndex = genericName.IndexOf('`');
            if (tickIndex >= 0)
            {
                genericName = genericName[..tickIndex];
            }

            return "global::" + genericName + "<" + string.Join(", ", type.GetGenericArguments().Select(FormatTypeName)) + ">";
        }

        return "global::" + (type.FullName ?? type.Name).Replace('+', '.');
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static bool IsCSharpKeyword(string identifier)
    {
        return identifier is "abstract" or "as" or "base" or "bool" or "break" or "byte" or "case"
            or "catch" or "char" or "checked" or "class" or "const" or "continue" or "decimal"
            or "default" or "delegate" or "do" or "double" or "else" or "enum" or "event"
            or "explicit" or "extern" or "false" or "finally" or "fixed" or "float" or "for"
            or "foreach" or "goto" or "if" or "implicit" or "in" or "int" or "interface"
            or "internal" or "is" or "lock" or "long" or "namespace" or "new" or "null"
            or "object" or "operator" or "out" or "override" or "params" or "private"
            or "protected" or "public" or "readonly" or "ref" or "return" or "sbyte"
            or "sealed" or "short" or "sizeof" or "stackalloc" or "static" or "string"
            or "struct" or "switch" or "this" or "throw" or "true" or "try" or "typeof"
            or "uint" or "ulong" or "unchecked" or "unsafe" or "ushort" or "using"
            or "virtual" or "void" or "volatile" or "while";
    }

    private static ReflectionScriptCSharpTranslationResult Fail(string message)
    {
        return new ReflectionScriptCSharpTranslationResult
        {
            Success = false,
            ErrorMessage = message ?? ""
        };
    }

    private sealed record ReflectionScriptCSharpSwitchCase(bool IsDefault, string LabelExpression, string Body);
}
