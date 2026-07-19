using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptEditorInferenceService
{
    private static readonly string[] LoopKeywords = ["for", "while", "foreach"];

    public Dictionary<string, Type> InferVariableTypes(
        string source,
        int caret,
        ReflectionScriptAnalysisResult analysis,
        ReflectionScriptEditorExpressionTypeResolver expressionTypeResolver)
    {
        source ??= "";
        caret = Math.Clamp(caret, 0, source.Length);
        string sourceBeforeCaret = ReflectionScriptScriptAnalyzer.StripLineComments(source[..caret]);
        ReflectionScriptAnalysisResult sourceBeforeCaretAnalysis = ReflectionScriptScriptAnalyzer.Default.Analyze(sourceBeforeCaret);
        analysis ??= sourceBeforeCaretAnalysis;
        if (sourceBeforeCaretAnalysis.Success)
        {
            sourceBeforeCaret = sourceBeforeCaretAnalysis.ExecutableSource;
        }

        Dictionary<string, Type> inferredTypes = new(StringComparer.Ordinal);
        InferenceScope scope = new(analysis, expressionTypeResolver, inferredTypes, new HashSet<string>(StringComparer.Ordinal));
        foreach (string statement in SplitStatements(sourceBeforeCaret))
        {
            ApplyStatement(statement, scope);
        }

        foreach (string assignedName in FindAssignedNamesInsideCompletedLoops(sourceBeforeCaret))
        {
            inferredTypes.Remove(assignedName);
        }

        return inferredTypes;
    }

    public bool TryInferLocalFunctionCallType(
        string expression,
        ReflectionScriptEditorExpressionTypeContext context,
        ReflectionScriptEditorExpressionTypeResolver expressionTypeResolver,
        out Type type)
    {
        type = null;
        if (!TryParseSimpleCallExpression(expression, out string functionName, out string[] args))
        {
            return false;
        }

        ReflectionScriptLocalFunction function = context.Analysis?.LocalFunctions
            .FirstOrDefault(function => string.Equals(function.Name, functionName, StringComparison.Ordinal));
        if (function is null || function.TypedParameters.Length != args.Length)
        {
            return false;
        }

        Dictionary<string, Type> inferredTypes = new(context.InferredTypes, StringComparer.Ordinal);
        InferenceScope scope = new(context.Analysis, expressionTypeResolver, inferredTypes, context.LocalFunctionReturnStack);
        return TryInferLocalFunctionReturnType(function, args, scope, out type);
    }

    private static void ApplyStatement(string statement, InferenceScope scope)
    {
        if (TrySplitSimpleAssignment(statement, out string variableName, out string expression))
        {
            if (TryInferExpressionType(expression, scope, out Type type))
            {
                scope.InferredTypes[variableName] = type;
            }
            else
            {
                scope.InferredTypes.Remove(variableName);
            }

            return;
        }

        if (TryApplyIfInference(statement, scope)
            || TryApplyForeachScopeInference(statement, scope)
            || TryApplyLoopInference(statement, scope))
        {
            return;
        }

        foreach (string assignedName in FindAssignedVariableNames(statement))
        {
            scope.InferredTypes.Remove(assignedName);
        }
    }

    private static bool TryApplyIfInference(string statement, InferenceScope scope)
    {
        if (!TryParseIfBodies(statement, out string trueBody, out string falseBody))
        {
            return false;
        }

        Dictionary<string, Type> seed = new(scope.InferredTypes, StringComparer.Ordinal);
        Dictionary<string, Type> trueTypes = InferBlock(trueBody, scope, seed, out HashSet<string> trueAssignedNames);
        if (falseBody is null)
        {
            foreach (string name in trueAssignedNames)
            {
                scope.InferredTypes.Remove(name);
            }

            return true;
        }

        Dictionary<string, Type> falseTypes = InferBlock(falseBody, scope, seed, out HashSet<string> falseAssignedNames);
        HashSet<string> assignedNames = new(trueAssignedNames, StringComparer.Ordinal);
        assignedNames.UnionWith(falseAssignedNames);
        foreach (string name in assignedNames)
        {
            if (trueAssignedNames.Contains(name)
                && falseAssignedNames.Contains(name)
                && trueTypes.TryGetValue(name, out Type trueType)
                && falseTypes.TryGetValue(name, out Type falseType)
                && trueType == falseType)
            {
                scope.InferredTypes[name] = trueType;
            }
            else
            {
                scope.InferredTypes.Remove(name);
            }
        }

        return true;
    }

    private static bool TryApplyLoopInference(string statement, InferenceScope scope)
    {
        if (!TryParseLoopBody(statement, out string body))
        {
            return false;
        }

        Dictionary<string, Type> seed = new(scope.InferredTypes, StringComparer.Ordinal);
        Dictionary<string, Type> loopTypes = InferBlock(body, scope, seed, out HashSet<string> assignedNames);
        foreach (string name in assignedNames)
        {
            if (seed.TryGetValue(name, out Type seedType)
                && loopTypes.TryGetValue(name, out Type loopType)
                && seedType == loopType)
            {
                scope.InferredTypes[name] = seedType;
            }
            else
            {
                scope.InferredTypes.Remove(name);
            }
        }

        return true;
    }

    private static bool TryApplyForeachScopeInference(string statement, InferenceScope scope)
    {
        if (!TryParseOpenForeach(statement, out string variableName, out string enumerableExpression, out string partialBody))
        {
            return false;
        }

        if (TryInferExpressionType(enumerableExpression, scope, out Type enumerableType)
            && TryGetEnumerableElementType(enumerableType, out Type elementType))
        {
            scope.InferredTypes[variableName] = elementType;
        }
        else
        {
            scope.InferredTypes.Remove(variableName);
        }

        foreach (string bodyStatement in SplitStatements(partialBody))
        {
            ApplyStatement(bodyStatement, scope);
        }

        return true;
    }

    private static Dictionary<string, Type> InferBlock(
        string source,
        InferenceScope parentScope,
        Dictionary<string, Type> seed,
        out HashSet<string> assignedNames)
    {
        assignedNames = new HashSet<string>(StringComparer.Ordinal);
        InferenceScope blockScope = parentScope.WithTypes(seed);
        foreach (string statement in SplitStatements(source))
        {
            HashSet<string> before = new(blockScope.InferredTypes.Keys, StringComparer.Ordinal);
            ApplyStatement(statement, blockScope);
            foreach (string name in FindAssignedVariableNames(statement))
            {
                assignedNames.Add(name);
            }

            foreach (string name in before.Where(name => !blockScope.InferredTypes.ContainsKey(name)))
            {
                assignedNames.Add(name);
            }
        }

        return new Dictionary<string, Type>(blockScope.InferredTypes, StringComparer.Ordinal);
    }

    private static bool TryInferExpressionType(string expression, InferenceScope scope, out Type type)
    {
        ReflectionScriptEditorExpressionTypeContext context = new(scope.InferredTypes, scope.Analysis, scope.LocalFunctionReturnStack);
        return TryInferLocalFunctionCallTypeCore(expression, [], scope, out type)
            || scope.ExpressionTypeResolver(expression, context, out type);
    }

    private static bool TryInferLocalFunctionCallTypeCore(
        string expression,
        string[] args,
        InferenceScope scope,
        out Type type)
    {
        type = null;
        string functionName = null;
        if (args.Length == 0 && !TryParseSimpleCallExpression(expression, out functionName, out args))
        {
            return false;
        }

        functionName ??= expression[..expression.IndexOf('(')].Trim();
        ReflectionScriptLocalFunction function = scope.Analysis?.LocalFunctions
            .FirstOrDefault(function => string.Equals(function.Name, functionName, StringComparison.Ordinal));
        return function is not null
            && function.TypedParameters.Length == args.Length
            && TryInferLocalFunctionReturnType(function, args, scope, out type);
    }

    private static bool TryInferLocalFunctionReturnType(
        ReflectionScriptLocalFunction function,
        string[] args,
        InferenceScope parentScope,
        out Type type)
    {
        type = null;
        if (function is null || !parentScope.LocalFunctionReturnStack.Add(function.Name))
        {
            return false;
        }

        Dictionary<string, Type> functionTypes = new(parentScope.InferredTypes, StringComparer.Ordinal);
        for (int i = 0; i < function.TypedParameters.Length; i++)
        {
            ReflectionScriptLocalFunctionParameter parameter = function.TypedParameters[i];
            Type parameterType = parameter.Type;
            if (parameterType == typeof(object) && TryInferExpressionType(args[i], parentScope, out Type argumentType))
            {
                parameterType = argumentType;
            }

            functionTypes[parameter.Name] = parameterType ?? typeof(object);
        }

        try
        {
            return TryInferBlockReturnType(function.Body, parentScope.WithTypes(functionTypes), out type);
        }
        finally
        {
            parentScope.LocalFunctionReturnStack.Remove(function.Name);
        }
    }

    private static bool TryInferBlockReturnType(string source, InferenceScope scope, out Type type)
    {
        type = null;
        foreach (string statement in SplitStatements(source))
        {
            string trimmed = statement.Trim();
            if (TryInferDefiniteReturnType(trimmed, scope, out type))
            {
                return true;
            }

            ApplyStatement(trimmed, scope);
        }

        return false;
    }

    private static bool TryInferDefiniteReturnType(string statement, InferenceScope scope, out Type type)
    {
        type = null;
        if (statement.StartsWith("return ", StringComparison.Ordinal))
        {
            return TryInferExpressionType(statement["return ".Length..], scope, out type);
        }

        if (!TryParseIfBodies(statement, out string trueBody, out string falseBody) || falseBody is null)
        {
            return false;
        }

        Dictionary<string, Type> seed = new(scope.InferredTypes, StringComparer.Ordinal);
        if (!TryInferBlockReturnType(trueBody, scope.WithTypes(new Dictionary<string, Type>(seed, StringComparer.Ordinal)), out Type trueType)
            || !TryInferBlockReturnType(falseBody, scope.WithTypes(new Dictionary<string, Type>(seed, StringComparer.Ordinal)), out Type falseType)
            || trueType != falseType)
        {
            return false;
        }

        type = trueType;
        return type is not null;
    }

    private static bool TryGetEnumerableElementType(Type enumerableType, out Type elementType)
    {
        elementType = null;
        if (enumerableType is null)
        {
            return false;
        }

        if (enumerableType == typeof(string))
        {
            elementType = typeof(char);
            return true;
        }

        if (enumerableType.IsArray)
        {
            elementType = enumerableType.GetElementType();
            return elementType is not null;
        }

        Type genericEnumerable = enumerableType.IsGenericType && enumerableType.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? enumerableType
            : enumerableType.GetInterfaces().FirstOrDefault(candidate =>
                candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        if (genericEnumerable is not null)
        {
            elementType = genericEnumerable.GetGenericArguments()[0];
            return true;
        }

        if (typeof(IEnumerable).IsAssignableFrom(enumerableType))
        {
            elementType = typeof(object);
            return true;
        }

        return false;
    }

    private static bool TryParseIfBodies(string statement, out string trueBody, out string falseBody)
    {
        trueBody = null;
        falseBody = null;
        statement = statement?.Trim();
        if (string.IsNullOrWhiteSpace(statement) || !StartsWithKeyword(statement, "if"))
        {
            return false;
        }

        int trueOpen = FindTopLevelToken(statement, '{');
        if (trueOpen < 0)
        {
            return false;
        }

        int trueClose = FindMatchingToken(statement, trueOpen, '{', '}');
        if (trueClose < 0)
        {
            return false;
        }

        trueBody = statement[(trueOpen + 1)..trueClose];
        string tail = statement[(trueClose + 1)..].Trim();
        if (tail.Length == 0)
        {
            return true;
        }

        if (!StartsWithKeyword(tail, "else"))
        {
            return false;
        }

        int falseOpen = FindTopLevelToken(tail, '{');
        if (falseOpen < 0)
        {
            return true;
        }

        int falseClose = FindMatchingToken(tail, falseOpen, '{', '}');
        if (falseClose < 0)
        {
            return true;
        }

        falseBody = tail[(falseOpen + 1)..falseClose];
        return true;
    }

    private static bool TryParseLoopBody(string statement, out string body)
    {
        body = null;
        statement = statement?.Trim();
        if (string.IsNullOrWhiteSpace(statement)
            || !LoopKeywords.Any(keyword => StartsWithKeyword(statement, keyword)))
        {
            return false;
        }

        int open = FindTopLevelToken(statement, '{');
        if (open < 0)
        {
            return false;
        }

        int close = FindMatchingToken(statement, open, '{', '}');
        if (close < 0)
        {
            return false;
        }

        body = statement[(open + 1)..close];
        return true;
    }

    private static bool TryParseOpenForeach(
        string statement,
        out string variableName,
        out string enumerableExpression,
        out string body)
    {
        variableName = null;
        enumerableExpression = null;
        body = null;
        statement = statement?.Trim();
        if (string.IsNullOrWhiteSpace(statement) || !StartsWithKeyword(statement, "foreach"))
        {
            return false;
        }

        int open = FindTopLevelToken(statement, '{');
        if (open < 0)
        {
            return false;
        }

        int close = FindMatchingToken(statement, open, '{', '}');
        if (close >= 0)
        {
            return false;
        }

        string header = statement["foreach".Length..open].Trim();
        int inIndex = FindForeachInIndex(header);
        if (inIndex <= 0)
        {
            return false;
        }

        variableName = header[..inIndex].Trim();
        enumerableExpression = header[(inIndex + " in ".Length)..].Trim();
        if (!IsSimpleIdentifier(variableName) || string.IsNullOrWhiteSpace(enumerableExpression))
        {
            return false;
        }

        body = close >= 0
            ? statement[(open + 1)..close]
            : statement[(open + 1)..];
        return true;
    }

    private static int FindForeachInIndex(string header)
    {
        for (int i = 0; i <= header.Length - " in ".Length; i++)
        {
            if (string.Equals(header.Substring(i, " in ".Length), " in ", StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static IEnumerable<string> FindAssignedVariableNames(string text)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        bool inString = false;
        for (int i = 0; i < (text ?? "").Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (inString || c != '=')
            {
                continue;
            }

            if ((i > 0 && text[i - 1] is '=' or '<' or '>' or '!')
                || (i + 1 < text.Length && text[i + 1] == '='))
            {
                continue;
            }

            int end = i - 1;
            while (end >= 0 && char.IsWhiteSpace(text[end]))
            {
                end--;
            }

            int start = end;
            while (start >= 0 && IsIdentifierChar(text[start]))
            {
                start--;
            }

            string name = text[(start + 1)..(end + 1)];
            if (name.Length == 0 || !IsSimpleIdentifier(name))
            {
                continue;
            }

            if (start >= 0 && text[start] == '.')
            {
                continue;
            }

            names.Add(name);
        }

        return names;
    }

    private static IEnumerable<string> FindAssignedNamesInsideCompletedLoops(string source)
    {
        HashSet<string> names = new(StringComparer.Ordinal);
        for (int i = 0; i < (source ?? "").Length; i++)
        {
            if (!IsLoopKeywordAt(source, i))
            {
                continue;
            }

            int open = FindTopLevelToken(source[i..], '{');
            if (open < 0)
            {
                continue;
            }

            open += i;
            int close = FindMatchingToken(source, open, '{', '}');
            if (close < 0)
            {
                continue;
            }

            foreach (string name in FindAssignedVariableNames(source[(open + 1)..close]))
            {
                names.Add(name);
            }

            i = close;
        }

        return names;
    }

    private static bool IsLoopKeywordAt(string source, int index)
    {
        return LoopKeywords.Any(keyword => IsKeywordAt(source, index, keyword));
    }

    private static bool IsKeywordAt(string source, int index, string keyword)
    {
        if (index < 0
            || index + keyword.Length > source.Length
            || !string.Equals(source.Substring(index, keyword.Length), keyword, StringComparison.Ordinal))
        {
            return false;
        }

        return (index == 0 || !IsIdentifierChar(source[index - 1]))
            && (index + keyword.Length == source.Length || !IsIdentifierChar(source[index + keyword.Length]));
    }

    private static IEnumerable<string> SplitStatements(string source)
    {
        List<string> statements = new();
        System.Text.StringBuilder current = new();
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;

        foreach (char c in source ?? "")
        {
            if (c == '"')
            {
                current.Append(c);
                inString = !inString;
                continue;
            }

            if (!inString)
            {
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
                else if ((c == ';' || c == '\r' || c == '\n')
                    && braceLevel == 0
                    && parenthesisLevel == 0
                    && bracketLevel == 0)
                {
                    AddStatement();
                    continue;
                }
            }

            current.Append(c);
        }

        AddStatement();
        return statements;

        void AddStatement()
        {
            string statement = current.ToString().Trim();
            if (statement.Length > 0)
            {
                statements.Add(statement);
            }

            current.Clear();
        }
    }

    private static bool TrySplitSimpleAssignment(string statement, out string variableName, out string expression)
    {
        variableName = null;
        expression = null;
        int assignmentIndex = FindTopLevelAssignment(statement);
        if (assignmentIndex <= 0)
        {
            return false;
        }

        string left = statement[..assignmentIndex].Trim();
        if (!IsSimpleIdentifier(left))
        {
            return false;
        }

        variableName = left;
        expression = statement[(assignmentIndex + 1)..].Trim();
        return expression.Length > 0;
    }

    private static int FindTopLevelAssignment(string text)
    {
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < text.Length; i++)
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
            else if (c == '='
                && braceLevel == 0
                && parenthesisLevel == 0
                && bracketLevel == 0
                && (i == 0 || text[i - 1] is not '=' and not '<' and not '>' and not '!')
                && (i + 1 >= text.Length || text[i + 1] != '='))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool TryParseSimpleCallExpression(string expression, out string name, out string[] args)
    {
        name = null;
        args = [];
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression) || !expression.EndsWith(")", StringComparison.Ordinal))
        {
            return false;
        }

        int openIndex = expression.IndexOf('(');
        if (openIndex <= 0)
        {
            return false;
        }

        name = expression[..openIndex].Trim();
        if (!IsSimpleIdentifier(name))
        {
            return false;
        }

        args = SplitArguments(expression[(openIndex + 1)..^1]);
        return true;
    }

    private static string[] SplitArguments(string argsText)
    {
        return SplitTopLevel(argsText, ',');
    }

    private static string[] SplitTopLevel(string text, char separator)
    {
        List<string> parts = new();
        System.Text.StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;

        foreach (char c in text ?? "")
        {
            if (c == '"')
            {
                current.Append(c);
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

    private static int FindTopLevelToken(string text, char token)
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
                inString = !inString;
                continue;
            }

            if (inString)
            {
                continue;
            }

            if (c == token && parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0)
            {
                return i;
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

        return -1;
    }

    private static int FindMatchingToken(string text, int openIndex, char open, char close)
    {
        bool inString = false;
        int level = 0;
        for (int i = openIndex; i < text.Length; i++)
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

            if (c == open)
            {
                level++;
            }
            else if (c == close)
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

    private static bool StartsWithKeyword(string text, string keyword)
    {
        return text.StartsWith(keyword, StringComparison.Ordinal)
            && (text.Length == keyword.Length || !IsIdentifierChar(text[keyword.Length]));
    }

    private static bool IsSimpleIdentifier(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !IsIdentifierStart(text[0]))
        {
            return false;
        }

        for (int i = 1; i < text.Length; i++)
        {
            if (!IsIdentifierChar(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierChar(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private sealed class InferenceScope
    {
        public InferenceScope(
            ReflectionScriptAnalysisResult analysis,
            ReflectionScriptEditorExpressionTypeResolver expressionTypeResolver,
            Dictionary<string, Type> inferredTypes,
            HashSet<string> localFunctionReturnStack)
        {
            this.Analysis = analysis;
            this.ExpressionTypeResolver = expressionTypeResolver;
            this.InferredTypes = inferredTypes;
            this.LocalFunctionReturnStack = localFunctionReturnStack;
        }

        public ReflectionScriptAnalysisResult Analysis { get; }

        public ReflectionScriptEditorExpressionTypeResolver ExpressionTypeResolver { get; }

        public Dictionary<string, Type> InferredTypes { get; }

        public HashSet<string> LocalFunctionReturnStack { get; }

        public InferenceScope WithTypes(Dictionary<string, Type> inferredTypes)
        {
            return new InferenceScope(this.Analysis, this.ExpressionTypeResolver, inferredTypes, this.LocalFunctionReturnStack);
        }
    }
}

public sealed class ReflectionScriptEditorExpressionTypeContext
{
    public ReflectionScriptEditorExpressionTypeContext(
        IReadOnlyDictionary<string, Type> inferredTypes,
        ReflectionScriptAnalysisResult analysis,
        HashSet<string> localFunctionReturnStack)
    {
        this.InferredTypes = inferredTypes ?? new Dictionary<string, Type>(StringComparer.Ordinal);
        this.Analysis = analysis;
        this.LocalFunctionReturnStack = localFunctionReturnStack ?? new HashSet<string>(StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<string, Type> InferredTypes { get; }

    public ReflectionScriptAnalysisResult Analysis { get; }

    public HashSet<string> LocalFunctionReturnStack { get; }
}

public delegate bool ReflectionScriptEditorExpressionTypeResolver(
    string expression,
    ReflectionScriptEditorExpressionTypeContext context,
    out Type type);
