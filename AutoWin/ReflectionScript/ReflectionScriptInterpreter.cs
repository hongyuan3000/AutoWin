using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptInterpreter : IReflectionScriptExecutor
{
    private const string LocalFunctionScopeVariableKey = " ReflectionScript.LocalFunctionScope";
    private const string ExecutionBudgetStateVariableKey = " ReflectionScript.ExecutionBudgetState";
    private const string ThrownErrorPrefix = "Thrown error: ";

    private readonly ReflectionScriptMemberResolver resolver;
    private readonly ReflectionScriptScriptAnalyzer analyzer;

    public ReflectionScriptInterpreter(ReflectionScriptMemberResolver resolver = null, ReflectionScriptScriptAnalyzer analyzer = null)
    {
        this.resolver = resolver ?? new ReflectionScriptMemberResolver();
        this.analyzer = analyzer ?? ReflectionScriptScriptAnalyzer.Default;
    }

    public ReflectionScriptResult Execute(ReflectionScriptExecutionRequest request)
    {
        if (request is null)
        {
            return ReflectionScriptResult.RuntimeError("Execution request is required.");
        }

        try
        {
            string source = request.Source?.Trim() ?? "";
            if (source.Length == 0)
            {
                return ReflectionScriptResult.FromValue(null);
            }

            ReflectionScriptAnalysisResult analysis = this.analyzer.Analyze(source);
            if (!analysis.Success)
            {
                return ReflectionScriptResult.FromError(
                    analysis.ErrorText ?? analysis.ErrorMessage,
                    analysis.ErrorLocation,
                    analysis.ErrorKind ?? ReflectionScriptResult.KindParse,
                    analysis.ErrorCode ?? ReflectionScriptResult.CodeParseError,
                    analysis.ErrorMember);
            }

            source = analysis.ExecutableSource.Trim();
            if (source.Length == 0)
            {
                return ReflectionScriptResult.FromValue(null);
            }

            Dictionary<string, ReflectionScriptLocalFunction> functions = analysis.LocalFunctions
                .ToDictionary(function => function.Name, StringComparer.Ordinal);
            ReflectionScriptContext context = request.Context ?? new ReflectionScriptContext(request.Host, request.AccessPolicy);
            using ExecutionBudgetFrame budgetFrame = PushExecutionBudgetScope(context, request.ExecutionBudget);
            using LocalFunctionScopeFrame scopeFrame = PushLocalFunctionScope(context, functions);
            StatementExecutionResult executionResult = ExecuteStatements(context, source);
            if (executionResult.Flow == StatementFlow.Break)
            {
                return ReflectionScriptResult.ControlFlowError("break can only be used inside foreach or while.");
            }

            if (executionResult.Flow == StatementFlow.Continue)
            {
                return ReflectionScriptResult.ControlFlowError("continue can only be used inside foreach or while.");
            }

            return executionResult.Result;
        }
        catch (ActionTerminationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ReflectionScriptResult.RuntimeError(ex.Message);
        }
    }

    private StatementExecutionResult ExecuteStatements(ReflectionScriptContext context, string source)
    {
        source = ReflectionScriptScriptAnalyzer.StripLineComments(source);
        object lastValue = null;
        foreach (StatementText statementText in SplitStatements(source))
        {
            string statement = statementText.Text;
            try
            {
                ActionInterruptionService.SetExecutionLocation(statementText.Location);
                ReflectionScriptResult budgetResult = ConsumeExecutionBudget(context);
                if (!budgetResult.Success)
                {
                    return StatementExecutionResult.Stop(AddStatementLocation(budgetResult, statementText.Location));
                }

                if (statement.StartsWith("function ", StringComparison.Ordinal))
                {
                    return StatementExecutionResult.Stop(ReflectionScriptResult.UnsupportedStatement(
                        "Function declarations are only supported at the top level.",
                        statementText.Location));
                }

                if (statement.StartsWith("return ", StringComparison.Ordinal))
                {
                    return StatementExecutionResult.Return(AddStatementLocation(
                        EvaluateExpression(context, statement["return ".Length..].Trim()),
                        statementText.Location));
                }

                if (statement.StartsWith("throw ", StringComparison.Ordinal))
                {
                    ReflectionScriptResult throwValue = EvaluateExpression(context, statement["throw ".Length..].Trim());
                    return !throwValue.Success
                        ? StatementExecutionResult.Stop(AddStatementLocation(throwValue, statementText.Location))
                        : StatementExecutionResult.Stop(ReflectionScriptResult.ThrownError(
                            Convert.ToString(throwValue.ReturnValue, CultureInfo.InvariantCulture),
                            statementText.Location));
                }

                if (statement == "break")
                {
                    return StatementExecutionResult.Break();
                }

                if (statement == "continue")
                {
                    return StatementExecutionResult.Continue();
                }

                if (TryParseTryStatement(statement, out string tryBody, out string catchVariableName, out string catchBody, out string finallyBody))
                {
                    StatementExecutionResult tryResult = ExecuteTryStatement(context, tryBody, catchVariableName, catchBody, finallyBody);
                    if (tryResult.ShouldBubble)
                    {
                        return tryResult;
                    }

                    if (!tryResult.Result.Success)
                    {
                        return tryResult;
                    }

                    lastValue = tryResult.Result.ReturnValue;
                    continue;
                }

                if (TryParseSwitchStatement(statement, out string switchExpression, out ReflectionScriptSwitchCase[] switchCases))
                {
                    StatementExecutionResult switchResult = ExecuteSwitchStatement(context, switchExpression, switchCases, statementText.Location);
                    if (switchResult.Flow == StatementFlow.Break)
                    {
                        continue;
                    }

                    if (switchResult.ShouldBubble)
                    {
                        return switchResult;
                    }

                    if (!switchResult.Result.Success)
                    {
                        return switchResult;
                    }

                    lastValue = switchResult.Result.ReturnValue;
                    continue;
                }

                if (TryParseIfStatement(statement, out string condition, out string trueBody, out string falseBody))
                {
                    ReflectionScriptResult conditionResult = EvaluateExpression(context, condition);
                    if (!conditionResult.Success)
                    {
                        return StatementExecutionResult.Stop(AddStatementLocation(conditionResult, statementText.Location));
                    }

                    if (Convert.ToBoolean(conditionResult.ReturnValue, CultureInfo.InvariantCulture))
                    {
                        StatementExecutionResult bodyResult = ExecuteStatements(context, trueBody);
                        if (bodyResult.ShouldBubble)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                    }
                    else if (!string.IsNullOrWhiteSpace(falseBody))
                    {
                        StatementExecutionResult bodyResult = ExecuteStatements(context, falseBody);
                        if (bodyResult.ShouldBubble)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                    }

                    continue;
                }

                if (TryParseWhileStatement(statement, out condition, out string whileBody))
                {
                    while (true)
                    {
                        ReflectionScriptResult whileBudgetResult = ConsumeExecutionBudget(context);
                        if (!whileBudgetResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(whileBudgetResult, statementText.Location));
                        }

                        ReflectionScriptResult conditionResult = EvaluateExpression(context, condition);
                        if (!conditionResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(conditionResult, statementText.Location));
                        }

                        if (!Convert.ToBoolean(conditionResult.ReturnValue, CultureInfo.InvariantCulture))
                        {
                            break;
                        }

                        StatementExecutionResult bodyResult = ExecuteStatements(context, whileBody);
                        if (bodyResult.Flow == StatementFlow.Break)
                        {
                            break;
                        }

                        if (bodyResult.Flow == StatementFlow.Continue)
                        {
                            continue;
                        }

                        if (bodyResult.DidReturn)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                    }

                    continue;
                }

                if (TryParseDoWhileStatement(statement, out string doBody, out condition))
                {
                    while (true)
                    {
                        ReflectionScriptResult doBudgetResult = ConsumeExecutionBudget(context);
                        if (!doBudgetResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(doBudgetResult, statementText.Location));
                        }

                        StatementExecutionResult bodyResult = ExecuteStatements(context, doBody);
                        if (bodyResult.Flow == StatementFlow.Break)
                        {
                            break;
                        }

                        if (bodyResult.DidReturn)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                        ReflectionScriptResult conditionResult = EvaluateExpression(context, condition);
                        if (!conditionResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(conditionResult, statementText.Location));
                        }

                        if (!Convert.ToBoolean(conditionResult.ReturnValue, CultureInfo.InvariantCulture))
                        {
                            break;
                        }
                    }

                    continue;
                }

                if (TryParseForStatement(statement, out string initializer, out condition, out string updater, out string forBody))
                {
                    if (!string.IsNullOrWhiteSpace(initializer))
                    {
                        ReflectionScriptResult initializerResult = ExecuteSimpleStatement(context, initializer);
                        if (!initializerResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(initializerResult, statementText.Location));
                        }

                    }

                    while (true)
                    {
                        ReflectionScriptResult forBudgetResult = ConsumeExecutionBudget(context);
                        if (!forBudgetResult.Success)
                        {
                            return StatementExecutionResult.Stop(AddStatementLocation(forBudgetResult, statementText.Location));
                        }

                        if (!string.IsNullOrWhiteSpace(condition))
                        {
                            ReflectionScriptResult conditionResult = EvaluateExpression(context, condition);
                            if (!conditionResult.Success)
                            {
                                return StatementExecutionResult.Stop(AddStatementLocation(conditionResult, statementText.Location));
                            }

                            if (!Convert.ToBoolean(conditionResult.ReturnValue, CultureInfo.InvariantCulture))
                            {
                                break;
                            }
                        }

                        StatementExecutionResult bodyResult = ExecuteStatements(context, forBody);
                        if (bodyResult.Flow == StatementFlow.Break)
                        {
                            break;
                        }

                        if (bodyResult.DidReturn)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                        if (!string.IsNullOrWhiteSpace(updater))
                        {
                            ReflectionScriptResult updaterResult = ExecuteSimpleStatement(context, updater);
                            if (!updaterResult.Success)
                            {
                                return StatementExecutionResult.Stop(AddStatementLocation(updaterResult, statementText.Location));
                            }

                        }

                        if (bodyResult.Flow == StatementFlow.Continue)
                        {
                            continue;
                        }
                    }

                    continue;
                }

                if (TryParseForeachStatement(statement, out string variableName, out string enumerableExpression, out string body))
                {
                    ReflectionScriptResult enumerableResult = EvaluateExpression(context, enumerableExpression);
                    if (!enumerableResult.Success)
                    {
                        return StatementExecutionResult.Stop(AddStatementLocation(enumerableResult, statementText.Location));
                    }

                if (enumerableResult.ReturnValue is not System.Collections.IEnumerable enumerable)
                {
                    return StatementExecutionResult.Stop(ReflectionScriptResult.NotEnumerable(
                        enumerableExpression,
                        statementText.Location));
                }

                    foreach (object item in enumerable)
                    {
                        context.Variables[variableName] = item;
                        StatementExecutionResult bodyResult = ExecuteStatements(context, body);
                        if (bodyResult.Flow == StatementFlow.Break)
                        {
                            break;
                        }

                        if (bodyResult.Flow == StatementFlow.Continue)
                        {
                            continue;
                        }

                        if (bodyResult.DidReturn)
                        {
                            return bodyResult;
                        }

                        if (!bodyResult.Result.Success)
                        {
                            return bodyResult;
                        }

                    }

                    continue;
                }

                ReflectionScriptResult simpleResult = ExecuteSimpleStatement(context, statement);
                if (!simpleResult.Success)
                {
                    return StatementExecutionResult.Stop(AddStatementLocation(simpleResult, statementText.Location));
                }

                lastValue = simpleResult.ReturnValue;
            }
            catch (Exception ex)
            {
                return StatementExecutionResult.Stop(ReflectionScriptResult.RuntimeError(
                    GetInnermostMessage(ex),
                    statementText.Location));
            }
        }

        return StatementExecutionResult.Stop(ReflectionScriptResult.FromValue(lastValue));
    }

    private static ReflectionScriptResult AddStatementLocation(ReflectionScriptResult result, string location)
    {
        return result?.WithErrorLocation(location);
    }

    private ReflectionScriptResult ExecuteSimpleStatement(ReflectionScriptContext context, string statement)
    {
        int assignmentIndex = FindAssignmentIndex(statement);
        if (assignmentIndex >= 0)
        {
            string target = statement[..assignmentIndex].Trim();
            string expression = statement[(assignmentIndex + 1)..].Trim();
            ReflectionScriptResult valueResult = EvaluateExpression(context, expression);
            if (!valueResult.Success)
            {
                return valueResult;
            }

            ReflectionScriptResult setResult = SetValue(context, target, valueResult.ReturnValue);
            if (!setResult.Success)
            {
                return setResult;
            }

            return setResult;
        }

        ReflectionScriptResult expressionResult = EvaluateExpression(context, statement);
        if (!expressionResult.Success)
        {
            return expressionResult;
        }

        return expressionResult;
    }

    private StatementExecutionResult ExecuteSwitchStatement(
        ReflectionScriptContext context,
        string expression,
        ReflectionScriptSwitchCase[] switchCases,
        string location)
    {
        ReflectionScriptResult switchValue = EvaluateExpression(context, expression);
        if (!switchValue.Success)
        {
            return StatementExecutionResult.Stop(AddStatementLocation(switchValue, location));
        }

        ReflectionScriptSwitchCase defaultCase = null;
        foreach (ReflectionScriptSwitchCase switchCase in switchCases ?? [])
        {
            if (switchCase.IsDefault)
            {
                defaultCase = switchCase;
                continue;
            }

            ReflectionScriptResult caseValue = EvaluateExpression(context, switchCase.LabelExpression);
            if (!caseValue.Success)
            {
                return StatementExecutionResult.Stop(AddStatementLocation(caseValue, location));
            }

            if (CompareValues(switchValue.ReturnValue, "==", caseValue.ReturnValue))
            {
                return ExecuteStatements(context, switchCase.Body);
            }
        }

        return defaultCase is null
            ? StatementExecutionResult.Stop(ReflectionScriptResult.FromValue(null))
            : ExecuteStatements(context, defaultCase.Body);
    }

    private StatementExecutionResult ExecuteTryStatement(
        ReflectionScriptContext context,
        string tryBody,
        string catchVariableName,
        string catchBody,
        string finallyBody)
    {
        StatementExecutionResult result = ExecuteStatements(context, tryBody);
        if (!result.Result.Success)
        {
            result = catchBody is null
                ? StatementExecutionResult.Stop(result.Result)
                : ExecuteCatchStatement(context, catchVariableName, catchBody, result.Result);
        }

        if (finallyBody is not null)
        {
            StatementExecutionResult finallyResult = ExecuteStatements(context, finallyBody);
            if (finallyResult.ShouldBubble || !finallyResult.Result.Success)
            {
                return finallyResult;
            }
        }

        return result;
    }

    private StatementExecutionResult ExecuteCatchStatement(
        ReflectionScriptContext context,
        string catchVariableName,
        string catchBody,
        ReflectionScriptResult errorResult)
    {
        catchVariableName = string.IsNullOrWhiteSpace(catchVariableName)
            ? "error"
            : catchVariableName.Trim();

        bool hadPrevious = context.Variables.TryGetValue(catchVariableName, out object previous);
        context.Variables[catchVariableName] = ReflectionScriptError.FromResult(errorResult, context.Host);
        try
        {
            return ExecuteStatements(context, catchBody);
        }
        finally
        {
            if (hadPrevious)
            {
                context.Variables[catchVariableName] = previous;
            }
            else
            {
                context.Variables.Remove(catchVariableName);
            }
        }
    }

    private static LocalFunctionScopeFrame PushLocalFunctionScope(ReflectionScriptContext context, Dictionary<string, ReflectionScriptLocalFunction> functions)
    {
        bool hadPrevious = context.Variables.TryGetValue(LocalFunctionScopeVariableKey, out object previous);
        if (functions.Count == 0)
        {
            context.Variables.Remove(LocalFunctionScopeVariableKey);
        }
        else
        {
            context.Variables[LocalFunctionScopeVariableKey] = new LocalFunctionScope(functions);
        }

        return new LocalFunctionScopeFrame(context, hadPrevious, previous);
    }

    private static bool TryGetLocalFunctionScope(ReflectionScriptContext context, out LocalFunctionScope scope)
    {
        if (context.Variables.TryGetValue(LocalFunctionScopeVariableKey, out object value)
            && value is LocalFunctionScope localFunctionScope)
        {
            scope = localFunctionScope;
            return true;
        }

        scope = null;
        return false;
    }

    private static ExecutionBudgetFrame PushExecutionBudgetScope(ReflectionScriptContext context, ReflectionScriptExecutionBudget budget)
    {
        bool hadPreviousState = context.Variables.TryGetValue(ExecutionBudgetStateVariableKey, out object previousState);
        ReflectionScriptExecutionBudget previousBudget = context.ExecutionBudget;
        context.ExecutionBudget = budget ?? previousBudget ?? ReflectionScriptExecutionBudget.Default;
        context.Variables[ExecutionBudgetStateVariableKey] = new ExecutionBudgetState(DateTime.UtcNow);
        IDisposable capsLockScope = ActionInterruptionService.BeginCapsLockSuspensionScope(context.ExecutionBudget.CapsLockSuspension);
        return new ExecutionBudgetFrame(context, previousBudget, hadPreviousState, previousState, capsLockScope);
    }

    private static ReflectionScriptResult ConsumeExecutionBudget(ReflectionScriptContext context)
    {
        ReflectionScriptExecutionBudget budget = context.ExecutionBudget ?? ReflectionScriptExecutionBudget.Default;
        if (!context.Variables.TryGetValue(ExecutionBudgetStateVariableKey, out object stateValue)
            || stateValue is not ExecutionBudgetState state)
        {
            return ReflectionScriptResult.FromValue(null);
        }

        state.InstructionCount++;
        ActionInterruptionService.ThrowIfCapsLockSuspensionRequested();

        if (budget.MaxInstructionCount is int maxInstructionCount && state.InstructionCount > maxInstructionCount)
        {
            return ReflectionScriptResult.BudgetExceeded("Execution instruction budget exceeded: " + maxInstructionCount);
        }

        if (budget.MaxRunTime is TimeSpan maxRunTime && DateTime.UtcNow - state.StartedUtc > maxRunTime)
        {
            return ReflectionScriptResult.BudgetExceeded("Execution time budget exceeded: " + maxRunTime.TotalMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms");
        }

        return ReflectionScriptResult.FromValue(null);
    }

    private ReflectionScriptResult EvaluateArrayLiteral(ReflectionScriptContext context, string argsText)
    {
        if (string.IsNullOrWhiteSpace(argsText))
        {
            return ReflectionScriptResult.FromValue(Array.Empty<object>());
        }

        string[] parts = SplitArguments(argsText);
        object[] values = new object[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            ReflectionScriptResult result = EvaluateExpression(context, parts[i].Trim());
            if (!result.Success)
            {
                return result;
            }

            values[i] = result.ReturnValue;
        }

        return ReflectionScriptResult.FromValue(values);
    }

    private bool TryEvaluateArrayLiteralPath(ReflectionScriptContext context, string expression, out ReflectionScriptResult result)
    {
        result = null;
        expression = expression.Trim();
        if (!expression.StartsWith('['))
        {
            return false;
        }

        int closeIndex = FindMatchingToken(expression, 0, '[', ']');
        if (closeIndex < 0)
        {
            result = ReflectionScriptResult.ExpressionError("Array literal is incomplete.");
            return true;
        }

        ReflectionScriptResult arrayResult = EvaluateArrayLiteral(context, expression[1..closeIndex]);
        if (!arrayResult.Success)
        {
            result = arrayResult;
            return true;
        }

        object value = arrayResult.ReturnValue;
        string tail = expression[(closeIndex + 1)..].Trim();
        while (tail.Length > 0)
        {
            if (tail[0] == '[')
            {
                int indexClose = FindMatchingToken(tail, 0, '[', ']');
                if (indexClose < 0)
                {
                    result = ReflectionScriptResult.IndexerError("Indexer is incomplete.");
                    return true;
                }

                ReflectionScriptResult argsResult = EvaluateArguments(context, tail[1..indexClose], out object[] args);
                if (!argsResult.Success)
                {
                    result = argsResult;
                    return true;
                }

                ReflectionScriptResult indexResult = ResolveIndexValue(value, args);
                if (!indexResult.Success)
                {
                    result = indexResult;
                    return true;
                }

                value = indexResult.ReturnValue;
                tail = tail[(indexClose + 1)..].Trim();
                continue;
            }

            if (tail[0] != '.')
            {
                return false;
            }

            string memberPath = tail[1..].Trim();
            if (memberPath.Length == 0)
            {
                result = ReflectionScriptResult.ExpressionError("Member path is required after '.'.");
                return true;
            }

            foreach (string part in SplitMemberAccess(memberPath))
            {
                ReflectionScriptResolveResult current = ResolveMemberOrCall(context, value, part);
                if (!current.Success)
                {
                    result = ReflectionScriptResult.FromResolveError(current);
                    return true;
                }

                value = current.Value;
            }

            tail = string.Empty;
        }

        result = ReflectionScriptResult.FromValue(value);
        return true;
    }

    private ReflectionScriptResult EvaluateExpression(ReflectionScriptContext context, string expression)
    {
        expression = expression?.Trim();
        if (string.IsNullOrWhiteSpace(expression))
        {
            return ReflectionScriptResult.ExpressionError("Return expression is required.");
        }

        if (IsWrappedInOuterParentheses(expression))
        {
            return EvaluateExpression(context, expression[1..^1]);
        }

        if (TryReadLiteral(expression, out object literal))
        {
            return ReflectionScriptResult.FromValue(literal);
        }

        if (TryEvaluateArrayLiteralPath(context, expression, out ReflectionScriptResult arrayLiteralResult))
        {
            return arrayLiteralResult;
        }

        if (TryEvaluateConstructorExpression(context, expression, out ReflectionScriptResult constructorResult))
        {
            return constructorResult;
        }

        if (TryEvaluatePropertyDefinitionExpression(expression, out ReflectionScriptResult propertyDefinitionResult))
        {
            return propertyDefinitionResult;
        }

        if (TryEvaluateMethodDefinitionExpression(expression, out ReflectionScriptResult methodDefinitionResult))
        {
            return methodDefinitionResult;
        }

        if (TryEvaluateLogical(context, expression, [" or ", "||"], requireAll: false, out ReflectionScriptResult logicalOrResult))
        {
            return logicalOrResult;
        }

        if (TryEvaluateLogical(context, expression, [" and ", "&&"], requireAll: true, out ReflectionScriptResult logicalAndResult))
        {
            return logicalAndResult;
        }

        if (TryEvaluateBooleanNegation(context, expression, out ReflectionScriptResult booleanNegationResult))
        {
            return booleanNegationResult;
        }

        if (TryParseComparison(expression, out string leftExpression, out string op, out string rightExpression))
        {
            ReflectionScriptResult left = EvaluateExpression(context, leftExpression);
            if (!left.Success)
            {
                return left;
            }

            ReflectionScriptResult right = EvaluateExpression(context, rightExpression);
            if (!right.Success)
            {
                return right;
            }

            return ReflectionScriptResult.FromValue(CompareValues(left.ReturnValue, op, right.ReturnValue));
        }

        if (TryEvaluateBinaryExpression(context, expression, ['+', '-'], out ReflectionScriptResult additiveResult))
        {
            return additiveResult;
        }

        if (TryEvaluateBinaryExpression(context, expression, ['*', '/'], out ReflectionScriptResult multiplicativeResult))
        {
            return multiplicativeResult;
        }

        if (TryEvaluateUnarySign(context, expression, out ReflectionScriptResult unaryResult))
        {
            return unaryResult;
        }

        if (TryEvaluateTypeLiteralPath(context, expression, out ReflectionScriptResult typeLiteralPathResult))
        {
            return typeLiteralPathResult;
        }

        string[] parts = SplitMemberAccess(expression);
        if (parts.Length == 0)
        {
            return ReflectionScriptResult.ExpressionError("Expression is required.");
        }

        ReflectionScriptResolveResult current = ResolveExpressionRootOrIndexed(context, parts[0]);
        if (!current.Success)
        {
            return ReflectionScriptResult.FromResolveError(current);
        }

        object value = current.Value;
        for (int i = 1; i < parts.Length; i++)
        {
            current = ResolveMemberOrCall(context, value, parts[i]);
            if (!current.Success)
            {
                return ReflectionScriptResult.FromResolveError(current);
            }

            value = current.Value;
        }

        return ReflectionScriptResult.FromValue(value);
    }

    private bool TryEvaluateBooleanNegation(ReflectionScriptContext context, string expression, out ReflectionScriptResult result)
    {
        result = null;
        string operandExpression;
        if (expression.StartsWith("not ", StringComparison.Ordinal))
        {
            operandExpression = expression["not ".Length..].Trim();
        }
        else if (expression.StartsWith("!", StringComparison.Ordinal) && !expression.StartsWith("!=", StringComparison.Ordinal))
        {
            operandExpression = expression[1..].Trim();
        }
        else
        {
            return false;
        }

        if (operandExpression.Length == 0)
        {
            result = ReflectionScriptResult.ExpressionError("Boolean negation requires an expression.");
            return true;
        }

        ReflectionScriptResult operand = EvaluateExpression(context, operandExpression);
        if (!operand.Success)
        {
            result = operand;
            return true;
        }

        try
        {
            result = ReflectionScriptResult.FromValue(!Convert.ToBoolean(operand.ReturnValue, CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException)
        {
            result = ReflectionScriptResult.ExpressionError("Boolean negation requires a boolean-compatible expression.");
            return true;
        }
    }

    private bool TryEvaluateUnarySign(ReflectionScriptContext context, string expression, out ReflectionScriptResult result)
    {
        result = null;
        if (expression.Length < 2 || expression[0] is not ('+' or '-'))
        {
            return false;
        }

        string operandExpression = expression[1..].Trim();
        if (operandExpression.Length == 0)
        {
            result = ReflectionScriptResult.ExpressionError("Operator requires an expression: " + expression[0]);
            return true;
        }

        ReflectionScriptResult operand = EvaluateExpression(context, operandExpression);
        if (!operand.Success)
        {
            result = operand;
            return true;
        }

        if (!IsNumeric(operand.ReturnValue))
        {
            result = ReflectionScriptResult.ArithmeticError("Arithmetic operator requires numeric operands: " + expression[0]);
            return true;
        }

        result = expression[0] == '+'
            ? ReflectionScriptResult.FromValue(operand.ReturnValue)
            : ReflectionScriptResult.FromValue(SubtractValues(0L, operand.ReturnValue));
        return true;
    }

    private bool TryEvaluateBinaryExpression(ReflectionScriptContext context, string expression, char[] operators, out ReflectionScriptResult result)
    {
        result = null;
        int index = FindTopLevelBinaryOperator(expression, operators);
        if (index < 0)
        {
            return false;
        }

        string leftExpression = expression[..index].Trim();
        string rightExpression = expression[(index + 1)..].Trim();
        if (leftExpression.Length == 0 || rightExpression.Length == 0)
        {
            result = ReflectionScriptResult.ExpressionError("Operator requires left and right expressions: " + expression[index]);
            return true;
        }

        ReflectionScriptResult left = EvaluateExpression(context, leftExpression);
        if (!left.Success)
        {
            result = left;
            return true;
        }

        ReflectionScriptResult right = EvaluateExpression(context, rightExpression);
        if (!right.Success)
        {
            result = right;
            return true;
        }

        result = ApplyBinaryOperator(left.ReturnValue, expression[index], right.ReturnValue);
        return true;
    }

    private bool TryEvaluateTypeLiteralPath(ReflectionScriptContext context, string expression, out ReflectionScriptResult result)
    {
        result = null;
        if (!expression.StartsWith('{'))
        {
            return false;
        }

        int closeIndex = expression.IndexOf('}');
        if (closeIndex < 0 || closeIndex + 1 >= expression.Length || expression[closeIndex + 1] != '.')
        {
            return false;
        }

        ReflectionScriptResolveResult current = ResolveExpressionRootOrIndexed(context, expression[..(closeIndex + 1)]);
        if (!current.Success)
        {
            result = ReflectionScriptResult.FromResolveError(current);
            return true;
        }

        object value = current.Value;
        string[] parts = SplitMemberAccess(expression[(closeIndex + 2)..]);
        foreach (string part in parts)
        {
            current = ResolveMemberOrCall(context, value, part);
            if (!current.Success)
            {
                result = ReflectionScriptResult.FromResolveError(current);
                return true;
            }

            value = current.Value;
        }

        result = ReflectionScriptResult.FromValue(value);
        return true;
    }

    private bool TryEvaluateConstructorExpression(ReflectionScriptContext context, string expression, out ReflectionScriptResult result)
    {
        result = null;
        if (!TryParseConstructorExpression(expression, out Type type, out string argsText, out string memberPath))
        {
            return false;
        }

        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            result = argsResult;
            return true;
        }

        ReflectionScriptResult createResult = InvokeConstructor(context, type, args);
        if (!createResult.Success)
        {
            result = createResult;
            return true;
        }

        object value = createResult.ReturnValue;
        if (!string.IsNullOrWhiteSpace(memberPath))
        {
            foreach (string part in SplitMemberAccess(memberPath))
            {
                ReflectionScriptResolveResult current = ResolveMemberOrCall(context, value, part);
                if (!current.Success)
                {
                    result = ReflectionScriptResult.FromResolveError(current);
                    return true;
                }

                value = current.Value;
            }
        }

        result = ReflectionScriptResult.FromValue(value);
        return true;
    }

    private static bool TryEvaluatePropertyDefinitionExpression(string expression, out ReflectionScriptResult result)
    {
        result = null;
        if (!ReflectionScriptPropertyAccessorParser.TryParsePropertyDefinitionExpression(
            expression,
            out ReflectionScriptPropertyDefinition definition,
            out ReflectionScriptIssue issue))
        {
            return false;
        }

        result = issue is null
            ? ReflectionScriptResult.FromValue(definition)
            : ReflectionScriptResult.FromIssue(issue);
        return true;
    }

    private static bool TryEvaluateMethodDefinitionExpression(string expression, out ReflectionScriptResult result)
    {
        result = null;
        if (!ReflectionScriptMethodDefinitionParser.TryParseMethodDefinitionExpression(
            expression,
            out ReflectionScriptMethodDefinition definition,
            out ReflectionScriptIssue issue))
        {
            return false;
        }

        result = issue is null
            ? ReflectionScriptResult.FromValue(definition)
            : ReflectionScriptResult.FromIssue(issue);
        return true;
    }

    private bool TryEvaluateLogical(
        ReflectionScriptContext context,
        string expression,
        string[] operators,
        bool requireAll,
        out ReflectionScriptResult result)
    {
        foreach (string op in operators)
        {
            string[] terms = SplitTopLevel(expression, op);
            if (terms.Length <= 1)
            {
                continue;
            }

            foreach (string term in terms)
            {
                ReflectionScriptResult termResult = EvaluateExpression(context, term.Trim());
                if (!termResult.Success)
                {
                    result = termResult;
                    return true;
                }

                bool value = Convert.ToBoolean(termResult.ReturnValue, CultureInfo.InvariantCulture);
                if (requireAll && !value)
                {
                    result = ReflectionScriptResult.FromValue(false);
                    return true;
                }

                if (!requireAll && value)
                {
                    result = ReflectionScriptResult.FromValue(true);
                    return true;
                }
            }

            result = ReflectionScriptResult.FromValue(requireAll);
            return true;
        }

        result = null;
        return false;
    }

    private ReflectionScriptResolveResult ResolveMemberOrCall(ReflectionScriptContext context, object target, string part)
    {
        if (TryParseIndexedPart(part, out string basePart, out string[] indexExpressions))
        {
            ReflectionScriptResolveResult current = ResolveMemberOrCall(context, target, basePart);
            if (!current.Success)
            {
                return current;
            }

            object value = current.Value;
            foreach (string indexExpression in indexExpressions)
            {
                ReflectionScriptResult indexArgsResult = EvaluateArguments(context, indexExpression, out object[] indexArgs);
                if (!indexArgsResult.Success)
                {
                    return ResolveError(indexArgsResult.ErrorMessage);
                }

                ReflectionScriptResult indexResult = ResolveIndexValue(value, indexArgs);
                if (!indexResult.Success)
                {
                    return ResolveError(indexResult.ErrorMessage);
                }

                value = indexResult.ReturnValue;
            }

            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.ClrMember, value);
        }

        if (!TryParseCall(part, out string methodName, out string argsText))
        {
            return ResolveMember(context, target, part);
        }

        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return ResolveError(argsResult.ErrorMessage);
        }

        ReflectionScriptResult invokeResult = InvokeMember(context, target, methodName, args);
        if (!invokeResult.Success)
        {
            return ResolveError(invokeResult.ErrorMessage);
        }

        return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.DataDynMember, invokeResult.ReturnValue);
    }

    private ReflectionScriptResult SetValue(ReflectionScriptContext context, string path, object value)
    {
        string[] parts = SplitMemberAccess(path);
        if (parts.Length == 1)
        {
            if (TryParseIndexedPart(parts[0], out string rootPart, out string[] indexExpressions))
            {
                ReflectionScriptResolveResult root = ResolveExpressionRootOrIndexed(context, rootPart);
                if (!root.Success)
                {
                    return ReflectionScriptResult.FromResolveError(root);
                }

                return SetIndexedValue(context, root.Value, indexExpressions, value);
            }

            context.Variables[parts[0]] = value;
            return ReflectionScriptResult.FromValue(value);
        }

        if (parts.Length < 2)
        {
            return ReflectionScriptResult.ExpressionError("Assignment target must include a member path: " + path);
        }

        ReflectionScriptResolveResult current = ResolveExpressionRootOrIndexed(context, parts[0]);
        if (!current.Success)
        {
            return ReflectionScriptResult.FromResolveError(current);
        }

        object target = current.Value;
        for (int i = 1; i < parts.Length - 1; i++)
        {
            current = ResolveMemberOrCall(context, target, parts[i]);
            if (!current.Success)
            {
                return ReflectionScriptResult.FromResolveError(current);
            }

            target = current.Value;
        }

        string memberName = parts[^1];
        if (TryParseIndexedPart(memberName, out string setBasePart, out string[] setIndexExpressions))
        {
            current = ResolveMemberOrCall(context, target, setBasePart);
            if (!current.Success)
            {
                return ReflectionScriptResult.FromResolveError(current);
            }

            return SetIndexedValue(context, current.Value, setIndexExpressions, value);
        }

        if (target is DynHost targetHost)
        {
            return this.resolver.SetHostMember(targetHost, memberName, value, context.AccessPolicy);
        }

        if (ReferenceEquals(target, context.This))
        {
            return this.resolver.SetThisMember(context, memberName, value);
        }

        if (target is Type staticType)
        {
            return SetStaticMember(context, staticType, memberName, value);
        }

        return SetClrMember(context, target, memberName, value);
    }

    private ReflectionScriptResult InvokeMember(ReflectionScriptContext context, object target, string memberName, object[] args)
    {
        if (target is Type type)
        {
            ReflectionScriptResult staticResult = InvokeStaticMember(context, type, memberName, args);
            return IsMemberNotFound(staticResult)
                ? InvokeClrMember(context, target, memberName, args)
                : staticResult;
        }

        if (target is ReflectionScriptExtensionMemberInspector inspector)
        {
            return InvokeExtensionMemberInspectorMember(inspector, memberName, args);
        }

        if (target is ReflectionScriptPolicyHelper policyHelper)
        {
            return InvokePolicyHelperMember(policyHelper, memberName, args);
        }

        if (target is DynHost targetHost)
        {
            return this.resolver.InvokeHostMember(targetHost, memberName, args, context.AccessPolicy);
        }

        if (ReferenceEquals(target, context.This))
        {
            return this.resolver.InvokeThisMember(context, memberName, args);
        }

        return InvokeClrMember(context, target, memberName, args);
    }

    private ReflectionScriptResolveResult ResolveMember(ReflectionScriptContext context, object target, string memberName)
    {
        if (target is Type type)
        {
            ReflectionScriptResolveResult staticResult = ResolveStaticMember(context, type, memberName);
            return staticResult.Success || staticResult.Kind == ReflectionScriptResolveKind.AccessDenied
                ? staticResult
                : ResolveClrMember(context, target, memberName);
        }

        if (target is ReflectionScriptExtensionMemberInspector inspector)
        {
            return ResolveExtensionMemberInspectorMember(inspector, memberName);
        }

        if (target is ReflectionScriptPolicyHelper policyHelper)
        {
            return ResolvePolicyHelperMember(policyHelper, memberName);
        }

        if (target is DynHost targetHost)
        {
            if (memberName == "em")
            {
                if (!context.AccessPolicy.CanUseForeignHelper(targetHost, ReflectionScriptForeignHelperAccess.EmInspect))
                {
                    return ReflectionScriptResolveResult.AccessDenied("host.em");
                }

                return ReflectionScriptResolveResult.FromValue(
                    ReflectionScriptResolveKind.Literal,
                    new ReflectionScriptExtensionMemberInspector(targetHost, context.AccessPolicy));
            }

            if (memberName == "emReceptor")
            {
                if (!context.AccessPolicy.CanUseForeignHelper(targetHost, ReflectionScriptForeignHelperAccess.ReceptorInspect))
                {
                    return ReflectionScriptResolveResult.AccessDenied("host.emReceptor");
                }

                return ReflectionScriptResolveResult.FromValue(
                    ReflectionScriptResolveKind.Literal,
                    new ReflectionScriptExtensionMemberReceptor(targetHost, context.AccessPolicy));
            }

            if (memberName == "app")
            {
                if (!context.AccessPolicy.CanUseForeignHelper(targetHost, ReflectionScriptForeignHelperAccess.AppExplain))
                {
                    return ReflectionScriptResolveResult.AccessDenied("host.app");
                }

                return ReflectionScriptResolveResult.FromValue(
                    ReflectionScriptResolveKind.Literal,
                    new ReflectionScriptAppLauncher(targetHost, context.AccessPolicy));
            }

            if (memberName == "results")
            {
                if (!context.AccessPolicy.CanUseForeignHelper(targetHost, ReflectionScriptForeignHelperAccess.ResultsRead))
                {
                    return ReflectionScriptResolveResult.AccessDenied("host.results");
                }

                return ReflectionScriptResolveResult.FromValue(
                    ReflectionScriptResolveKind.Literal,
                    new ReflectionScriptRunResultClipboard(targetHost, context.AccessPolicy));
            }

            if (memberName == "policy")
            {
                if (!CanResolvePolicyHelper(targetHost, context.AccessPolicy))
                {
                    return ReflectionScriptResolveResult.AccessDenied("host.policy");
                }

                return ReflectionScriptResolveResult.FromValue(
                    ReflectionScriptResolveKind.Literal,
                    new ReflectionScriptPolicyHelper(targetHost, context));
            }

            return this.resolver.ResolveHostMember(targetHost, memberName, context.AccessPolicy);
        }

        if (ReferenceEquals(target, context.This))
        {
            return this.resolver.ResolveThisMember(context, memberName);
        }

        if (target is null)
        {
            return ReflectionScriptResolveResult.MissingOnNull(memberName);
        }

        return ResolveClrMember(context, target, memberName);
    }

    private static ReflectionScriptResolveResult ResolveExtensionMemberInspectorMember(
        ReflectionScriptExtensionMemberInspector inspector,
        string memberName)
    {
        if (!inspector.AccessPolicy.CanUseForeignHelper(inspector.Host, ReflectionScriptForeignHelperAccess.EmInspect))
        {
            return ReflectionScriptResolveResult.AccessDenied("host.em." + memberName);
        }

        return memberName switch
        {
            "Names" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, inspector.Names),
            "All" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, inspector.All),
            "Count" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, inspector.Count),
            _ => ReflectionScriptResolveResult.Missing(memberName)
        };
    }

    private static ReflectionScriptResolveResult ResolvePolicyHelperMember(
        ReflectionScriptPolicyHelper policy,
        string memberName)
    {
        if (!policy.CanUse(ReflectionScriptForeignHelperAccess.PolicyInspect))
        {
            return ReflectionScriptResolveResult.AccessDenied("host.policy." + memberName);
        }

        return memberName switch
        {
            "IsForeignHost" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, policy.IsForeignHost),
            "RequireSafeReflectionScriptForForeignExtensionMembers" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, policy.RequireSafeReflectionScriptForForeignExtensionMembers),
            "ForeignHelperAccess" => ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, policy.ForeignHelperAccess),
            _ => ReflectionScriptResolveResult.Missing(memberName)
        };
    }

    internal static bool CanResolvePolicyHelper(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        accessPolicy ??= new ReflectionScriptAccessPolicy();
        return accessPolicy.CanUseForeignHelper(host, ReflectionScriptForeignHelperAccess.PolicyInspect)
            || accessPolicy.CanUseForeignHelper(host, ReflectionScriptForeignHelperAccess.PolicyApply);
    }

    private static ReflectionScriptResult InvokeExtensionMemberInspectorMember(
        ReflectionScriptExtensionMemberInspector inspector,
        string memberName,
        object[] args)
    {
        args ??= [];
        if (TryGetExtensionMemberInspectorHelperAccess(memberName, out ReflectionScriptForeignHelperAccess requiredAccess)
            && !inspector.AccessPolicy.CanUseForeignHelper(inspector.Host, requiredAccess))
        {
            return ReflectionScriptResult.AccessDenied("host.em." + memberName);
        }

        return memberName switch
        {
            "Has" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.Has(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "GetMeta" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.GetMeta(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "GetClone" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.GetClone(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "PreviewClone" when args.Length == 1 && (args[0] is null || args[0] is DynMember) => ReflectionScriptResult.FromValue(inspector.PreviewClone(args[0] as DynMember)),
            "PreviewClones" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.PreviewClones(args[0])),
            "PreviewWithDependencies" when args.Length == 2 && args[0] is DynHost => ReflectionScriptResult.FromValue(inspector.PreviewWithDependencies((DynHost)args[0], Convert.ToString(args[1], CultureInfo.InvariantCulture))),
            "CheckSafety" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.CheckSafety(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "CheckCloneSafety" when args.Length == 1 && (args[0] is null || args[0] is DynMember) => ReflectionScriptResult.FromValue(inspector.CheckCloneSafety(args[0] as DynMember)),
            "CheckClonesSafety" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.CheckClonesSafety(args[0])),
            "CheckWithDependencies" when args.Length == 2 && args[0] is DynHost => ReflectionScriptResult.FromValue(inspector.CheckWithDependencies((DynHost)args[0], Convert.ToString(args[1], CultureInfo.InvariantCulture))),
            "ListImportableFrom" when args.Length == 1 && args[0] is DynHost => ReflectionScriptResult.FromValue(inspector.ListImportableFrom((DynHost)args[0])),
            "GetPreviewReport" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.GetPreviewReport(args[0])),
            "GetSafetyReport" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.GetSafetyReport(args[0])),
            "ImportClone" when args.Length == 1 && (args[0] is null || args[0] is DynMember) => ReflectionScriptResult.FromValue(inspector.ImportClone(args[0] as DynMember)),
            "ImportClones" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.ImportClones(args[0])),
            "ImportWithDependencies" when args.Length == 2 && args[0] is DynHost => ReflectionScriptResult.FromValue(inspector.ImportWithDependencies((DynHost)args[0], Convert.ToString(args[1], CultureInfo.InvariantCulture))),
            "ListMeta" when args.Length == 0 => ReflectionScriptResult.FromValue(inspector.ListMeta()),
            "GetAllMeta" when args.Length == 0 => ReflectionScriptResult.FromValue(inspector.ListMeta()),
            "GetValue" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.GetValue(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "SetValue" when args.Length == 2 => ReflectionScriptResult.FromValue(inspector.SetValue(Convert.ToString(args[0], CultureInfo.InvariantCulture), args[1])),
            "AddProperty" when args.Length == 2 && args[1] is ReflectionScriptPropertyDefinition => ReflectionScriptResult.FromValue(inspector.AddProperty(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptPropertyDefinition)args[1])),
            "AddProperty" when args.Length == 3 && args[1] is ReflectionScriptPropertyDefinition && args[2] is ReflectionScriptExtensionMemberDefinitionOptions => ReflectionScriptResult.FromValue(inspector.AddProperty(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptPropertyDefinition)args[1], (ReflectionScriptExtensionMemberDefinitionOptions)args[2])),
            "AddProperty" when args.Length == 3 && args[1] is ReflectionScriptPropertyDefinition => ReflectionScriptResult.FromValue(inspector.AddProperty(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptPropertyDefinition)args[1], args[2])),
            "AddProperty" when args.Length == 4 && args[1] is ReflectionScriptPropertyDefinition && args[3] is ReflectionScriptExtensionMemberDefinitionOptions => ReflectionScriptResult.FromValue(inspector.AddProperty(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptPropertyDefinition)args[1], args[2], (ReflectionScriptExtensionMemberDefinitionOptions)args[3])),
            "AddMethod" when args.Length == 2 && args[1] is ReflectionScriptMethodDefinition => ReflectionScriptResult.FromValue(inspector.AddMethod(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptMethodDefinition)args[1])),
            "AddMethod" when args.Length == 3 && args[1] is ReflectionScriptMethodDefinition && args[2] is ReflectionScriptExtensionMemberDefinitionOptions => ReflectionScriptResult.FromValue(inspector.AddMethod(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptMethodDefinition)args[1], (ReflectionScriptExtensionMemberDefinitionOptions)args[2])),
            "AddMethod" when args.Length == 3 && args[1] is ReflectionScriptMethodDefinition => ReflectionScriptResult.FromValue(inspector.AddMethod(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptMethodDefinition)args[1], args[2])),
            "AddMethod" when args.Length == 4 && args[1] is ReflectionScriptMethodDefinition && args[3] is ReflectionScriptExtensionMemberDefinitionOptions => ReflectionScriptResult.FromValue(inspector.AddMethod(Convert.ToString(args[0], CultureInfo.InvariantCulture), (ReflectionScriptMethodDefinition)args[1], args[2], (ReflectionScriptExtensionMemberDefinitionOptions)args[3])),
            "IsReflectionScript" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.IsReflectionScript(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "IsStoredProperty" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.IsStoredProperty(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "IsStoredValueSerializable" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.IsStoredValueSerializable(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "WasStoredValueSkippedOnSerialization" when args.Length == 1 => ReflectionScriptResult.FromValue(inspector.WasStoredValueSkippedOnSerialization(Convert.ToString(args[0], CultureInfo.InvariantCulture))),
            "Has" or "GetMeta" or "GetClone" or "PreviewClone" or "PreviewClones" or "PreviewWithDependencies"
                or "CheckSafety" or "CheckCloneSafety" or "CheckClonesSafety" or "CheckWithDependencies"
                or "ListImportableFrom" or "GetPreviewReport" or "GetSafetyReport" or "ImportClone" or "ImportClones" or "ImportWithDependencies" or "ListMeta" or "GetAllMeta" or "GetValue" or "SetValue" or "AddProperty" or "AddMethod" or "IsReflectionScript" or "IsStoredProperty" or "IsStoredValueSerializable" or "WasStoredValueSkippedOnSerialization" => ReflectionScriptResult.InvalidHostEmCall(memberName),
            _ => ReflectionScriptResult.MemberNotFound(memberName)
        };
    }

    private static bool TryGetExtensionMemberInspectorHelperAccess(
        string memberName,
        out ReflectionScriptForeignHelperAccess access)
    {
        access = memberName switch
        {
            "Has" or "GetMeta" or "GetClone" or "PreviewClone" or "PreviewClones" or "PreviewWithDependencies"
                or "CheckSafety" or "CheckCloneSafety" or "CheckClonesSafety" or "CheckWithDependencies"
                or "ListImportableFrom" or "GetPreviewReport" or "GetSafetyReport" or "ListMeta" or "GetAllMeta" or "GetValue"
                or "IsReflectionScript" or "IsStoredProperty" or "IsStoredValueSerializable" or "WasStoredValueSkippedOnSerialization"
                => ReflectionScriptForeignHelperAccess.EmInspect,
            "SetValue" => ReflectionScriptForeignHelperAccess.EmWrite,
            "AddProperty" or "AddMethod" => ReflectionScriptForeignHelperAccess.EmCreate,
            "ImportClone" or "ImportClones" or "ImportWithDependencies" => ReflectionScriptForeignHelperAccess.EmImport,
            _ => ReflectionScriptForeignHelperAccess.None
        };
        return access != ReflectionScriptForeignHelperAccess.None;
    }

    private static ReflectionScriptResult InvokePolicyHelperMember(
        ReflectionScriptPolicyHelper policy,
        string memberName,
        object[] args)
    {
        args ??= [];
        return memberName switch
        {
            "ApplyForeignEmExchangeStrict" when args.Length == 0 => ReflectionScriptResult.FromValue(policy.ApplyForeignEmExchangeStrict()),
            "ApplyForeignEmExchangeStrict" => ReflectionScriptResult.ArgumentError("host.policy.ApplyForeignEmExchangeStrict expects no arguments."),
            _ => ReflectionScriptResult.MemberNotFound(memberName)
        };
    }

    private static bool IsMemberNotFound(ReflectionScriptResult result)
    {
        return !result.Success
            && string.Equals(result.ErrorCode, ReflectionScriptResult.CodeMemberNotFound, StringComparison.Ordinal);
    }

    private ReflectionScriptResolveResult ResolveExpressionRoot(ReflectionScriptContext context, string root)
    {
        if (TryParseTypeLiteral(root, out Type type))
        {
            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, type);
        }

        if (TryParseCall(root, out string functionName, out string argsText)
            && TryGetLocalFunctionScope(context, out LocalFunctionScope scope)
            && scope.Functions.ContainsKey(functionName))
        {
            ReflectionScriptResult result = InvokeLocalFunction(context, scope, functionName, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result.ErrorMessage);
        }

        if (TryParseCall(root, out functionName, out argsText)
            && (string.Equals(functionName, "sleep", StringComparison.OrdinalIgnoreCase)
                || string.Equals(functionName, "wait", StringComparison.OrdinalIgnoreCase)))
        {
            ReflectionScriptResult result = InvokeSleep(context, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result.ErrorMessage);
        }

        if (TryParseCall(root, out functionName, out argsText)
            && string.Equals(functionName, "print", StringComparison.Ordinal))
        {
            ReflectionScriptResult result = InvokePrint(context, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result.ErrorMessage);
        }

        if (TryParseCall(root, out functionName, out argsText)
            && string.Equals(functionName, "cast", StringComparison.Ordinal))
        {
            ReflectionScriptResult result = InvokeCast(context, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result.ErrorMessage);
        }

        if (TryParseCall(root, out functionName, out argsText)
            && string.Equals(functionName, "emOptions", StringComparison.Ordinal))
        {
            ReflectionScriptResult result = InvokeEmOptions(context, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result.ErrorMessage);
        }

        if (TryParseCall(root, out functionName, out argsText)
            && context.GlobalFunctions.TryGetValue(functionName, out ReflectionScriptGlobalFunction globalFunction))
        {
            ReflectionScriptResult result = InvokeGlobalFunction(context, globalFunction, argsText);
            return result.Success
                ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, result.ReturnValue)
                : ResolveError(result);
        }

        return this.resolver.ResolveSymbol(context, root);
    }

    private ReflectionScriptResult InvokeGlobalFunction(
        ReflectionScriptContext context,
        ReflectionScriptGlobalFunction function,
        string argsText)
    {
        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        if (args.Length != function.Parameters.Count)
        {
            return ReflectionScriptResult.FunctionArgumentError(
                function.Name,
                "Global function " + function.Name + " expects " + function.Parameters.Count
                    + " argument(s), but got " + args.Length + ".");
        }

        object[] convertedArgs = new object[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            ReflectionScriptGlobalFunctionParameter parameter = function.Parameters[i];
            if (!TryCastValue(args[i], parameter.Type, out convertedArgs[i], out string errorMessage))
            {
                return ReflectionScriptResult.FunctionArgumentError(
                    function.Name,
                    "Cannot bind argument " + (i + 1) + " ('" + parameter.Name + "') for global function "
                        + function.Name + ": " + errorMessage);
            }
        }

        try
        {
            return ReflectionScriptResult.FromValue(function.Invoke(convertedArgs));
        }
        catch (ActionTerminationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ReflectionScriptResult.InvocationError(
                function.Name,
                "Global function " + function.Name + " failed: " + GetInnermostMessage(ex));
        }
    }

    private ReflectionScriptResult InvokeSleep(ReflectionScriptContext context, string argsText)
    {
        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        if (args.Length != 1)
        {
            return ReflectionScriptResult.ArgumentError("sleep expects one argument: milliseconds.");
        }

        int milliseconds = Convert.ToInt32(args[0], CultureInfo.InvariantCulture);
        if (milliseconds < 0)
        {
            return ReflectionScriptResult.ArgumentError("sleep milliseconds must be 0 or greater.");
        }

        AW.Sleep(milliseconds);
        return ReflectionScriptResult.FromValue(null);
    }

    private ReflectionScriptResult InvokePrint(ReflectionScriptContext context, string argsText)
    {
        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        context.PrintOutput.Add(string.Join(" ", args.Select(FormatPrintValue)));
        return ReflectionScriptResult.FromValue(null);
    }

    private ReflectionScriptResult InvokeCast(ReflectionScriptContext context, string argsText)
    {
        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        if (args.Length != 2)
        {
            return ReflectionScriptResult.ArgumentError("cast expects two arguments: targetType, value.");
        }

        if (args[0] is not Type targetType)
        {
            return ReflectionScriptResult.ArgumentError("cast first argument must be a type literal such as {int}.");
        }

        return TryCastValue(args[1], targetType, out object convertedValue, out string errorMessage)
            ? ReflectionScriptResult.FromValue(convertedValue)
            : ReflectionScriptResult.ConversionError(errorMessage);
    }

    private ReflectionScriptResult InvokeEmOptions(ReflectionScriptContext context, string argsText)
    {
        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        if (args.Length != 0)
        {
            return ReflectionScriptResult.ArgumentError("emOptions expects no arguments.");
        }

        return ReflectionScriptResult.FromValue(new ReflectionScriptExtensionMemberDefinitionOptions());
    }

    private static string FormatPrintValue(object value)
    {
        return value is null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private ReflectionScriptResolveResult ResolveExpressionRootOrIndexed(ReflectionScriptContext context, string root)
    {
        if (TryParseIndexedArrayLiteralRoot(root, out string arrayArgsText, out string[] arrayIndexExpressions))
        {
            ReflectionScriptResult arrayResult = EvaluateArrayLiteral(context, arrayArgsText);
            if (!arrayResult.Success)
            {
                return ResolveError(arrayResult.ErrorMessage);
            }

            object arrayValue = arrayResult.ReturnValue;
            foreach (string indexExpression in arrayIndexExpressions)
            {
                ReflectionScriptResult argsResult = EvaluateArguments(context, indexExpression, out object[] args);
                if (!argsResult.Success)
                {
                    return ResolveError(argsResult.ErrorMessage);
                }

                ReflectionScriptResult indexResult = ResolveIndexValue(arrayValue, args);
                if (!indexResult.Success)
                {
                    return ResolveError(indexResult.ErrorMessage);
                }

                arrayValue = indexResult.ReturnValue;
            }

            return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.ClrMember, arrayValue);
        }

        if (!TryParseIndexedPart(root, out string basePart, out string[] indexExpressions))
        {
            return ResolveExpressionRoot(context, root);
        }

        ReflectionScriptResolveResult current = TryReadLiteral(basePart, out object literal)
            ? ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.Literal, literal)
            : ResolveExpressionRoot(context, basePart);
        if (!current.Success)
        {
            return current;
        }

        object value = current.Value;
        foreach (string indexExpression in indexExpressions)
        {
            ReflectionScriptResult argsResult = EvaluateArguments(context, indexExpression, out object[] args);
            if (!argsResult.Success)
            {
                return ResolveError(argsResult.ErrorMessage);
            }

            ReflectionScriptResult indexResult = ResolveIndexValue(value, args);
            if (!indexResult.Success)
            {
                return ResolveError(indexResult.ErrorMessage);
            }

            value = indexResult.ReturnValue;
        }

        return ReflectionScriptResolveResult.FromValue(ReflectionScriptResolveKind.ClrMember, value);
    }

    private ReflectionScriptResult InvokeLocalFunction(
        ReflectionScriptContext context,
        LocalFunctionScope scope,
        string functionName,
        string argsText)
    {
        if (!scope.Functions.TryGetValue(functionName, out ReflectionScriptLocalFunction function))
        {
            return ReflectionScriptResult.FunctionNotFound(functionName);
        }

        ReflectionScriptResult argsResult = EvaluateArguments(context, argsText, out object[] args);
        if (!argsResult.Success)
        {
            return argsResult;
        }

        if (args.Length != function.Parameters.Length)
        {
            return ReflectionScriptResult.FunctionArgumentError(
                functionName,
                "Function " + functionName + " expects " + function.Parameters.Length + " argument(s), but got " + args.Length + ".");
        }

        if (!scope.CallStack.Add(functionName))
        {
            return ReflectionScriptResult.RecursiveFunction(functionName);
        }

        try
        {
            ReflectionScriptContext functionContext = new(context.Host, context.AccessPolicy)
            {
                ExecutionBudget = context.ExecutionBudget
            };

            foreach (KeyValuePair<string, object> variable in context.Variables)
            {
                if (variable.Key == LocalFunctionScopeVariableKey)
                {
                    continue;
                }

                functionContext.Variables[variable.Key] = variable.Value;
            }

            foreach (KeyValuePair<string, ReflectionScriptGlobalFunction> functionEntry in context.GlobalFunctions)
            {
                functionContext.GlobalFunctions[functionEntry.Key] = functionEntry.Value;
            }

            functionContext.Variables[LocalFunctionScopeVariableKey] = scope;
            for (int i = 0; i < function.Parameters.Length; i++)
            {
                functionContext.Variables[function.Parameters[i]] = args[i];
            }

            StatementExecutionResult result = ExecuteStatements(functionContext, function.Body);
            context.PrintOutput.AddRange(functionContext.PrintOutput);
            if (result.Flow == StatementFlow.Break)
            {
                return ReflectionScriptResult.ControlFlowError("break can only be used inside foreach or while.");
            }

            if (result.Flow == StatementFlow.Continue)
            {
                return ReflectionScriptResult.ControlFlowError("continue can only be used inside foreach or while.");
            }

            return result.Result;
        }
        finally
        {
            scope.CallStack.Remove(functionName);
        }
    }

    private static ReflectionScriptResolveResult ResolveClrMember(ReflectionScriptContext context, object target, string memberName)
    {
        Type type = target.GetType();
        System.Reflection.PropertyInfo property = type.GetProperty(memberName);
        if (property is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, property, ReflectionScriptAccessCapability.Read))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.ClrMember,
                property.GetValue(target));
        }

        System.Reflection.FieldInfo field = type.GetField(memberName);
        if (field is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, field, ReflectionScriptAccessCapability.Read))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.ClrMember,
                field.GetValue(target));
        }

        return ReflectionScriptResolveResult.Missing(memberName);
    }

    private static ReflectionScriptResult SetClrMember(ReflectionScriptContext context, object target, string memberName, object value)
    {
        if (target is null)
        {
            return ReflectionScriptResult.MemberNotFound(
                memberName,
                errorMessage: "Member not found: " + memberName + " (target value is null)");
        }

        Type type = target.GetType();
        System.Reflection.PropertyInfo property = type.GetProperty(memberName);
        if (property is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, property, ReflectionScriptAccessCapability.Write))
            {
                return ReflectionScriptResult.AccessDenied(memberName);
            }

            if (!property.CanWrite)
            {
                return ReflectionScriptResult.MemberNotWritable(memberName);
            }

            if (!TryCastValue(value, property.PropertyType, out object convertedValue, out string errorMessage))
            {
                return ReflectionScriptResult.ConversionError(errorMessage);
            }

            try
            {
                property.SetValue(target, convertedValue);
                return ReflectionScriptResult.FromValue(convertedValue);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
            {
                return ReflectionScriptResult.MemberSetError(
                    memberName,
                    "Cannot set member " + memberName + ": " + GetInnermostMessage(ex));
            }
        }

        System.Reflection.FieldInfo field = type.GetField(memberName);
        if (field is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, field, ReflectionScriptAccessCapability.Write))
            {
                return ReflectionScriptResult.AccessDenied(memberName);
            }

            if (!TryCastValue(value, field.FieldType, out object convertedValue, out string errorMessage))
            {
                return ReflectionScriptResult.ConversionError(errorMessage);
            }

            try
            {
                field.SetValue(target, convertedValue);
                return ReflectionScriptResult.FromValue(convertedValue);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
            {
                return ReflectionScriptResult.MemberSetError(
                    memberName,
                    "Cannot set member " + memberName + ": " + GetInnermostMessage(ex));
            }
        }

        return ReflectionScriptResult.MemberNotFound(memberName);
    }

    private ReflectionScriptResult SetIndexedValue(ReflectionScriptContext context, object target, string[] indexExpressions, object value)
    {
        if (indexExpressions.Length == 0)
        {
            return ReflectionScriptResult.IndexerError("Indexer target is required.");
        }

        object current = target;
        for (int i = 0; i < indexExpressions.Length - 1; i++)
        {
            ReflectionScriptResult argsResult = EvaluateArguments(context, indexExpressions[i], out object[] args);
            if (!argsResult.Success)
            {
                return argsResult;
            }

            ReflectionScriptResult indexResult = ResolveIndexValue(current, args);
            if (!indexResult.Success)
            {
                return indexResult;
            }

            current = indexResult.ReturnValue;
        }

        ReflectionScriptResult finalArgsResult = EvaluateArguments(context, indexExpressions[^1], out object[] finalArgs);
        if (!finalArgsResult.Success)
        {
            return finalArgsResult;
        }

        return SetIndexValue(current, finalArgs, value);
    }

    private static ReflectionScriptResult ResolveIndexValue(object target, object[] args)
    {
        if (target is null)
        {
            return ReflectionScriptResult.IndexerError("Indexed target is null.");
        }

        args ??= [];
        if (target is string text && args.Length == 1)
        {
            if (!TryConvertSingleIndex(args[0], out int index, out ReflectionScriptResult error))
            {
                return error;
            }

            return index >= 0 && index < text.Length
                ? ReflectionScriptResult.FromValue(text[index])
                : ReflectionScriptResult.IndexerError("Indexer out of range: index " + index + " for length " + text.Length + ".");
        }

        if (target is Array array)
        {
            if (!TryConvertArrayIndices(args, array.Rank, out int[] indices, out ReflectionScriptResult error))
            {
                return error;
            }

            try
            {
                return ReflectionScriptResult.FromValue(array.GetValue(indices));
            }
            catch (IndexOutOfRangeException)
            {
                return ReflectionScriptResult.IndexerError("Indexer out of range: " + string.Join(", ", indices) + ".");
            }
        }

        if (target is System.Collections.IDictionary dictionary && args.Length == 1)
        {
            return ReflectionScriptResult.FromValue(dictionary[args[0]]);
        }

        if (target is System.Collections.IList list && args.Length == 1)
        {
            if (!TryConvertSingleIndex(args[0], out int index, out ReflectionScriptResult error))
            {
                return error;
            }

            return index >= 0 && index < list.Count
                ? ReflectionScriptResult.FromValue(list[index])
                : ReflectionScriptResult.IndexerError("Indexer out of range: index " + index + " for count " + list.Count + ".");
        }

        Type type = target.GetType();
        System.Reflection.PropertyInfo[] indexers = type.GetProperties()
            .Where(property => property.GetIndexParameters().Length > 0)
            .ToArray();
        if (!TryBindIndexer(indexers, args, out System.Reflection.PropertyInfo indexer, out object[] boundArgs, out string errorMessage))
        {
            return ReflectionScriptResult.IndexerError(errorMessage ?? "Indexer not found.");
        }

        try
        {
            return ReflectionScriptResult.FromValue(indexer.GetValue(target, boundArgs));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return ReflectionScriptResult.IndexerError("Cannot get indexer: " + GetInnermostMessage(ex));
        }
    }

    private static ReflectionScriptResult SetIndexValue(object target, object[] args, object value)
    {
        if (target is null)
        {
            return ReflectionScriptResult.IndexerError("Indexed target is null.");
        }

        args ??= [];
        if (target is string)
        {
            return ReflectionScriptResult.MemberNotWritable(
                "",
                errorMessage: "Indexer is read-only.");
        }

        if (target is Array array)
        {
            if (!TryConvertArrayIndices(args, array.Rank, out int[] indices, out ReflectionScriptResult error))
            {
                return error;
            }

            Type elementType = array.GetType().GetElementType() ?? typeof(object);
            if (!TryCastValue(value, elementType, out object convertedArrayValue, out string arrayError))
            {
                return ReflectionScriptResult.ConversionError(arrayError);
            }

            try
            {
                array.SetValue(convertedArrayValue, indices);
                return ReflectionScriptResult.FromValue(convertedArrayValue);
            }
            catch (IndexOutOfRangeException)
            {
                return ReflectionScriptResult.IndexerError("Indexer out of range: " + string.Join(", ", indices) + ".");
            }
        }

        if (target is System.Collections.IDictionary dictionary && args.Length == 1)
        {
            object key = args[0];
            object setValue = value;
            if (TryGetGenericDictionaryTypes(target.GetType(), out Type keyType, out Type valueType))
            {
                if (!TryCastValue(key, keyType, out key, out string keyError))
                {
                    return ReflectionScriptResult.ConversionError(keyError);
                }

                if (!TryCastValue(value, valueType, out setValue, out string valueError))
                {
                    return ReflectionScriptResult.ConversionError(valueError);
                }
            }

            dictionary[key] = setValue;
            return ReflectionScriptResult.FromValue(setValue);
        }

        if (target is System.Collections.IList list && args.Length == 1)
        {
            if (!TryConvertSingleIndex(args[0], out int index, out ReflectionScriptResult error))
            {
                return error;
            }

            if (index < 0 || index >= list.Count)
            {
                return ReflectionScriptResult.IndexerError("Indexer out of range: index " + index + " for count " + list.Count + ".");
            }

            object setValue = value;
            if (TryGetGenericListElementType(target.GetType(), out Type elementType)
                && !TryCastValue(value, elementType, out setValue, out string listError))
            {
                return ReflectionScriptResult.ConversionError(listError);
            }

            list[index] = setValue;
            return ReflectionScriptResult.FromValue(setValue);
        }

        Type type = target.GetType();
        System.Reflection.PropertyInfo[] indexers = type.GetProperties()
            .Where(property => property.GetIndexParameters().Length > 0 && property.CanWrite)
            .ToArray();
        if (!TryBindIndexer(indexers, args, out System.Reflection.PropertyInfo indexer, out object[] boundArgs, out string errorMessage))
        {
            return ReflectionScriptResult.IndexerError(errorMessage ?? "Indexer not found.");
        }

        if (!TryCastValue(value, indexer.PropertyType, out object convertedIndexerValue, out string indexerError))
        {
            return ReflectionScriptResult.ConversionError(indexerError);
        }

        try
        {
            indexer.SetValue(target, convertedIndexerValue, boundArgs);
            return ReflectionScriptResult.FromValue(convertedIndexerValue);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return ReflectionScriptResult.IndexerError("Cannot set indexer: " + GetInnermostMessage(ex));
        }
    }

    private static bool TryConvertSingleIndex(object value, out int index, out ReflectionScriptResult error)
    {
        index = 0;
        error = null;
        try
        {
            index = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            error = ReflectionScriptResult.IndexerError("Indexer argument must be an integer: " + FormatCastValue(value) + ".");
            return false;
        }
    }

    private static bool TryConvertArrayIndices(object[] args, int rank, out int[] indices, out ReflectionScriptResult error)
    {
        args ??= [];
        indices = [];
        error = null;
        if (args.Length != rank)
        {
            error = ReflectionScriptResult.IndexerError("Indexer expects " + rank + " argument(s), but got " + args.Length + ".");
            return false;
        }

        indices = new int[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            if (!TryConvertSingleIndex(args[i], out indices[i], out error))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryBindIndexer(
        IEnumerable<System.Reflection.PropertyInfo> candidates,
        object[] args,
        out System.Reflection.PropertyInfo property,
        out object[] boundArgs,
        out string errorMessage)
    {
        property = null;
        boundArgs = [];
        errorMessage = null;

        List<BoundIndexer> matches = new();
        foreach (System.Reflection.PropertyInfo candidate in candidates)
        {
            if (TryBindParameters(candidate.GetIndexParameters(), args, out object[] convertedArgs, out int score))
            {
                matches.Add(new BoundIndexer(candidate, convertedArgs, score));
            }
        }

        if (matches.Count == 0)
        {
            return false;
        }

        int bestScore = matches.Min(match => match.Score);
        List<BoundIndexer> bestMatches = matches.Where(match => match.Score == bestScore).ToList();
        if (bestMatches.Count > 1)
        {
            errorMessage = "Ambiguous indexer.";
            return false;
        }

        BoundIndexer best = bestMatches[0];
        property = best.Property;
        boundArgs = best.Args;
        return true;
    }

    private static bool TryGetGenericDictionaryTypes(Type type, out Type keyType, out Type valueType)
    {
        keyType = null;
        valueType = null;
        Type dictionaryInterface = type.GetInterfaces()
            .Concat([type])
            .FirstOrDefault(candidate =>
                candidate.IsGenericType
                && candidate.GetGenericTypeDefinition() == typeof(IDictionary<,>));
        if (dictionaryInterface is null)
        {
            return false;
        }

        Type[] args = dictionaryInterface.GetGenericArguments();
        keyType = args[0];
        valueType = args[1];
        return true;
    }

    private static bool TryGetGenericListElementType(Type type, out Type elementType)
    {
        elementType = null;
        Type listInterface = type.GetInterfaces()
            .Concat([type])
            .FirstOrDefault(candidate =>
                candidate.IsGenericType
                && candidate.GetGenericTypeDefinition() == typeof(IList<>));
        if (listInterface is null)
        {
            return false;
        }

        elementType = listInterface.GetGenericArguments()[0];
        return true;
    }

    private static ReflectionScriptResult InvokeClrMember(ReflectionScriptContext context, object target, string memberName, object[] args)
    {
        if (target is null)
        {
            return ReflectionScriptResult.MemberNotFound(
                memberName,
                errorMessage: "Member not found: " + memberName + " (target value is null)");
        }

        args ??= [];
        Type type = target.GetType();
        System.Reflection.MethodInfo[] methods = type.GetMethods()
            .Where(m => m.Name == memberName)
            .ToArray();
        if (!TryBindOverload(memberName, methods, args, out System.Reflection.MethodBase method, out object[] boundArgs, out string errorMessage))
        {
            return errorMessage is null
                ? ReflectionScriptResult.MemberNotFound(memberName)
                : ReflectionScriptResult.ArgumentError(errorMessage);
        }

        if (!context.AccessPolicy.CanAccessClrMember(context.Host, method, ReflectionScriptAccessCapability.Execute))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        try
        {
            return ReflectionScriptResult.FromValue(method.Invoke(target, boundArgs));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return ReflectionScriptResult.InvocationError(
                memberName,
                "Cannot invoke member " + memberName + ": " + GetInnermostMessage(ex));
        }
    }

    private static ReflectionScriptResolveResult ResolveStaticMember(ReflectionScriptContext context, Type type, string memberName)
    {
        System.Reflection.PropertyInfo property = type.GetProperty(memberName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (property is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, property, ReflectionScriptAccessCapability.StaticRead))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.ClrMember,
                property.GetValue(null));
        }

        System.Reflection.FieldInfo field = type.GetField(memberName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (field is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, field, ReflectionScriptAccessCapability.StaticRead))
            {
                return ReflectionScriptResolveResult.AccessDenied(memberName);
            }

            return ReflectionScriptResolveResult.FromValue(
                ReflectionScriptResolveKind.ClrMember,
                field.GetValue(null));
        }

        return ReflectionScriptResolveResult.Missing(memberName);
    }

    private static ReflectionScriptResult SetStaticMember(ReflectionScriptContext context, Type type, string memberName, object value)
    {
        const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;

        System.Reflection.PropertyInfo property = type.GetProperty(memberName, Flags);
        if (property is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, property, ReflectionScriptAccessCapability.StaticWrite))
            {
                return ReflectionScriptResult.AccessDenied(memberName);
            }

            if (!property.CanWrite)
            {
                return ReflectionScriptResult.MemberNotWritable(memberName);
            }

            if (!Attribute.IsDefined(property, typeof(ReflectionScriptWritableStaticDynAttribute), inherit: true))
            {
                return ReflectionScriptResult.MemberNotWritable(
                    memberName,
                    errorMessage: "Static member is not writable by ReflectionScript: " + memberName);
            }

            if (!TryCastValue(value, property.PropertyType, out object convertedValue, out string errorMessage))
            {
                return ReflectionScriptResult.ConversionError(errorMessage);
            }

            try
            {
                property.SetValue(null, convertedValue);
                return ReflectionScriptResult.FromValue(convertedValue);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
            {
                return ReflectionScriptResult.MemberSetError(
                    memberName,
                    "Cannot set static member " + memberName + ": " + GetInnermostMessage(ex));
            }
        }

        System.Reflection.FieldInfo field = type.GetField(memberName, Flags);
        if (field is not null)
        {
            if (!context.AccessPolicy.CanAccessClrMember(context.Host, field, ReflectionScriptAccessCapability.StaticWrite))
            {
                return ReflectionScriptResult.AccessDenied(memberName);
            }

            if (field.IsInitOnly)
            {
                return ReflectionScriptResult.MemberNotWritable(memberName);
            }

            if (!Attribute.IsDefined(field, typeof(ReflectionScriptWritableStaticDynAttribute), inherit: true))
            {
                return ReflectionScriptResult.MemberNotWritable(
                    memberName,
                    errorMessage: "Static member is not writable by ReflectionScript: " + memberName);
            }

            if (!TryCastValue(value, field.FieldType, out object convertedValue, out string errorMessage))
            {
                return ReflectionScriptResult.ConversionError(errorMessage);
            }

            try
            {
                field.SetValue(null, convertedValue);
                return ReflectionScriptResult.FromValue(convertedValue);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
            {
                return ReflectionScriptResult.MemberSetError(
                    memberName,
                    "Cannot set static member " + memberName + ": " + GetInnermostMessage(ex));
            }
        }

        return ReflectionScriptResult.MemberNotFound(memberName);
    }

    private static ReflectionScriptResult InvokeStaticMember(ReflectionScriptContext context, Type type, string memberName, object[] args)
    {
        args ??= [];
        System.Reflection.MethodInfo[] methods = type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(m => m.Name == memberName)
            .ToArray();
        if (!TryBindOverload(memberName, methods, args, out System.Reflection.MethodBase method, out object[] boundArgs, out string errorMessage))
        {
            return errorMessage is null
                ? ReflectionScriptResult.MemberNotFound(memberName)
                : ReflectionScriptResult.ArgumentError(errorMessage);
        }

        if (!context.AccessPolicy.CanAccessClrMember(context.Host, method, ReflectionScriptAccessCapability.StaticExecute))
        {
            return ReflectionScriptResult.AccessDenied(memberName);
        }

        try
        {
            return ReflectionScriptResult.FromValue(method.Invoke(null, boundArgs));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return ReflectionScriptResult.InvocationError(
                memberName,
                "Cannot invoke static member " + memberName + ": " + GetInnermostMessage(ex));
        }
    }

    private static ReflectionScriptResult InvokeConstructor(ReflectionScriptContext context, Type type, object[] args)
    {
        args ??= [];
        if (!TryBindOverload(type.FullName, type.GetConstructors(), args, out System.Reflection.MethodBase constructor, out object[] boundArgs, out string errorMessage))
        {
            return errorMessage is null
                ? ReflectionScriptResult.ConstructorNotFound(type.FullName)
                : ReflectionScriptResult.ArgumentError(errorMessage);
        }

        if (!context.AccessPolicy.CanAccessClrMember(context.Host, constructor, ReflectionScriptAccessCapability.Construct))
        {
            return ReflectionScriptResult.AccessDenied(type.FullName);
        }

        try
        {
            return ReflectionScriptResult.FromValue(((System.Reflection.ConstructorInfo)constructor).Invoke(boundArgs));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Reflection.TargetInvocationException)
        {
            return ReflectionScriptResult.ConstructorError(
                type.FullName,
                "Cannot construct " + type.FullName + ": " + GetInnermostMessage(ex));
        }
    }

    private static bool TryBindOverload(
        string memberName,
        IEnumerable<System.Reflection.MethodBase> candidates,
        object[] args,
        out System.Reflection.MethodBase method,
        out object[] boundArgs,
        out string errorMessage)
    {
        method = null;
        boundArgs = [];
        errorMessage = null;
        args ??= [];
        System.Reflection.MethodBase[] candidateArray = candidates?.ToArray() ?? [];
        if (candidateArray.Length == 0)
        {
            return false;
        }

        List<BoundOverload> matches = new();
        foreach (System.Reflection.MethodBase candidate in candidateArray)
        {
            if (TryBindCandidate(candidate, args, out object[] convertedArgs, out int score))
            {
                matches.Add(new BoundOverload(candidate, convertedArgs, score));
            }
        }

        if (matches.Count == 0)
        {
            errorMessage = ReflectionScriptDynMemberFormatter.FormatClrOverloadMismatch(
                memberName,
                candidateArray,
                args,
                FormatTypeName);
            return false;
        }

        int bestScore = matches.Min(match => match.Score);
        List<BoundOverload> bestMatches = matches.Where(match => match.Score == bestScore).ToList();
        if (bestMatches.Count > 1)
        {
            string overloadName = bestMatches[0].Method.Name == ".ctor"
                ? bestMatches[0].Method.DeclaringType?.FullName ?? "constructor"
                : bestMatches[0].Method.Name;
            errorMessage = "Ambiguous overload: " + overloadName
                + ". Actual arguments: " + ReflectionScriptDynMemberFormatter.FormatActualArguments(args, FormatTypeName)
                + ". Candidate signatures: " + string.Join("; ", bestMatches
                    .Select(match => ReflectionScriptDynMemberFormatter.FormatSignature(match.Method, FormatTypeName))
                    .Distinct(StringComparer.Ordinal));
            return false;
        }

        BoundOverload best = bestMatches[0];
        method = best.Method;
        boundArgs = best.Args;
        return true;
    }

    private static bool TryBindCandidate(System.Reflection.MethodBase candidate, object[] args, out object[] convertedArgs, out int score)
    {
        return TryBindParameters(candidate.GetParameters(), args, out convertedArgs, out score);
    }

    private static bool TryBindParameters(System.Reflection.ParameterInfo[] parameters, object[] args, out object[] convertedArgs, out int score)
    {
        convertedArgs = [];
        score = 0;
        args ??= [];
        bool hasParamsArray = parameters.Length > 0 && IsParamsParameter(parameters[^1]);
        int requiredCount = parameters.Count(parameter => !parameter.IsOptional && !IsParamsParameter(parameter));
        if (args.Length < requiredCount)
        {
            return false;
        }

        if (!hasParamsArray && args.Length > parameters.Length)
        {
            return false;
        }

        convertedArgs = new object[parameters.Length];
        int argIndex = 0;
        for (int i = 0; i < parameters.Length; i++)
        {
            System.Reflection.ParameterInfo parameter = parameters[i];
            if (IsParamsParameter(parameter))
            {
                Type elementType = parameter.ParameterType.GetElementType();
                if (elementType is null)
                {
                    convertedArgs = [];
                    return false;
                }

                if (args.Length == parameters.Length
                    && TryConvertArgument(args[argIndex], parameter.ParameterType, out object convertedParamsValue, out int paramsArgumentScore))
                {
                    convertedArgs[i] = convertedParamsValue;
                    score += paramsArgumentScore;
                    argIndex++;
                    continue;
                }

                int remainingCount = args.Length - argIndex;
                Array paramsArray = Array.CreateInstance(elementType, remainingCount);
                for (int j = 0; j < remainingCount; j++)
                {
                    if (!TryConvertArgument(args[argIndex + j], elementType, out object convertedParamValue, out int paramScore))
                    {
                        convertedArgs = [];
                        return false;
                    }

                    paramsArray.SetValue(convertedParamValue, j);
                    score += paramScore + 1;
                }

                convertedArgs[i] = paramsArray;
                argIndex = args.Length;
                continue;
            }

            if (argIndex < args.Length)
            {
                if (!TryConvertArgument(args[argIndex], parameter.ParameterType, out convertedArgs[i], out int argumentScore))
                {
                    convertedArgs = [];
                    return false;
                }

                score += argumentScore;
                argIndex++;
                continue;
            }

            if (parameter.IsOptional)
            {
                convertedArgs[i] = GetOptionalDefaultValue(parameter);
                score += 3;
                continue;
            }

            convertedArgs = [];
            return false;
        }

        return argIndex == args.Length;
    }

    private static bool IsParamsParameter(System.Reflection.ParameterInfo parameter)
    {
        return parameter.GetCustomAttributes(typeof(ParamArrayAttribute), inherit: false).Length > 0;
    }

    private static object GetOptionalDefaultValue(System.Reflection.ParameterInfo parameter)
    {
        if (parameter.DefaultValue is not DBNull)
        {
            return parameter.DefaultValue;
        }

        Type parameterType = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return parameterType.IsValueType ? Activator.CreateInstance(parameterType) : null;
    }

    private static bool TryConvertArgument(object value, Type targetType, out object convertedValue, out int score)
    {
        convertedValue = value;
        score = 0;

        Type conversionType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is null)
        {
            if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null)
            {
                score = 1;
                return true;
            }

            return false;
        }

        Type valueType = value.GetType();
        if (valueType == conversionType)
        {
            return true;
        }

        if (targetType.IsAssignableFrom(valueType))
        {
            score = 1;
            return true;
        }

        if (conversionType.IsArray && TryConvertArrayArgument(value, conversionType, out convertedValue, out score))
        {
            return true;
        }

        if (conversionType.IsEnum && TryCastValue(value, conversionType, out convertedValue, out _))
        {
            score = 2;
            return true;
        }

        if (CanConvertNumeric(valueType, conversionType))
        {
            convertedValue = CastNumericValue(value, conversionType);
            score = 2;
            return true;
        }

        return false;
    }

    private static string FormatTypeName(Type type)
    {
        return type?.Name ?? "object";
    }

    internal static bool TryCastValue(object value, Type targetType, out object convertedValue, out string errorMessage)
    {
        convertedValue = value;
        errorMessage = null;
        if (targetType is null)
        {
            errorMessage = "cast target type is required.";
            return false;
        }

        Type conversionType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is null)
        {
            if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null)
            {
                convertedValue = null;
                return true;
            }

            errorMessage = "Cannot cast null to non-nullable value type: " + targetType.Name;
            return false;
        }

        Type valueType = value.GetType();
        if (valueType == conversionType || targetType.IsAssignableFrom(valueType))
        {
            convertedValue = value;
            return true;
        }

        try
        {
            if (conversionType.IsEnum)
            {
                convertedValue = value is string text
                    ? Enum.Parse(conversionType, text, ignoreCase: false)
                    : Enum.ToObject(conversionType, CastNumericToIntegral(value, Enum.GetUnderlyingType(conversionType)));
                return true;
            }

            if (conversionType == typeof(Guid) && value is string guidText)
            {
                convertedValue = Guid.Parse(guidText);
                return true;
            }

            if (conversionType.IsArray && TryCastArrayArgument(value, conversionType, out convertedValue, out errorMessage))
            {
                return true;
            }

            if (IsNumericType(valueType) && IsNumericType(conversionType))
            {
                convertedValue = CastNumericValue(value, conversionType);
                return true;
            }

            convertedValue = Convert.ChangeType(value, conversionType, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            errorMessage = "Cannot cast " + FormatCastValue(value) + " (" + valueType.Name + ") to " + FormatCastType(targetType) + ": " + ex.Message;
            convertedValue = null;
            return false;
        }
    }

    private static bool TryCastArrayArgument(object value, Type targetArrayType, out object convertedValue, out string errorMessage)
    {
        convertedValue = value;
        errorMessage = null;
        if (value is not Array sourceArray || sourceArray.Rank != 1 || targetArrayType.GetArrayRank() != 1)
        {
            return false;
        }

        Type elementType = targetArrayType.GetElementType();
        if (elementType is null)
        {
            errorMessage = "Array element type is required.";
            return false;
        }

        Array convertedArray = Array.CreateInstance(elementType, sourceArray.Length);
        for (int i = 0; i < sourceArray.Length; i++)
        {
            if (!TryCastValue(sourceArray.GetValue(i), elementType, out object convertedElement, out errorMessage))
            {
                return false;
            }

            convertedArray.SetValue(convertedElement, i);
        }

        convertedValue = convertedArray;
        return true;
    }

    private static string FormatCastValue(object value)
    {
        return value is null ? "null"
            : value is string text ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    private static string FormatCastType(Type type)
    {
        return type?.FullName ?? "(unknown)";
    }

    private static string GetInnermostMessage(Exception exception)
    {
        while (exception.InnerException is not null)
        {
            exception = exception.InnerException;
        }

        return exception.Message;
    }

    private static object CastNumericValue(object value, Type targetType)
    {
        targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (IsIntegralType(targetType))
        {
            return CastNumericToIntegral(value, targetType);
        }

        if (targetType == typeof(decimal))
        {
            return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(float))
        {
            return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(double))
        {
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    private static object CastNumericToIntegral(object value, Type targetType)
    {
        targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        decimal truncated = decimal.Truncate(Convert.ToDecimal(value, CultureInfo.InvariantCulture));
        return targetType == typeof(byte) ? Convert.ToByte(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(sbyte) ? Convert.ToSByte(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(short) ? Convert.ToInt16(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(ushort) ? Convert.ToUInt16(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(int) ? Convert.ToInt32(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(uint) ? Convert.ToUInt32(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(long) ? Convert.ToInt64(truncated, CultureInfo.InvariantCulture)
            : targetType == typeof(ulong) ? Convert.ToUInt64(truncated, CultureInfo.InvariantCulture)
            : Convert.ChangeType(truncated, targetType, CultureInfo.InvariantCulture);
    }

    private static bool TryConvertArrayArgument(object value, Type targetArrayType, out object convertedValue, out int score)
    {
        convertedValue = value;
        score = 0;
        if (value is not Array sourceArray || sourceArray.Rank != 1 || targetArrayType.GetArrayRank() != 1)
        {
            return false;
        }

        Type elementType = targetArrayType.GetElementType();
        if (elementType is null)
        {
            return false;
        }

        Array convertedArray = Array.CreateInstance(elementType, sourceArray.Length);
        for (int i = 0; i < sourceArray.Length; i++)
        {
            if (!TryConvertArgument(sourceArray.GetValue(i), elementType, out object convertedElement, out int elementScore))
            {
                return false;
            }

            convertedArray.SetValue(convertedElement, i);
            score += elementScore;
        }

        convertedValue = convertedArray;
        score += 2;
        return true;
    }

    private static bool CanConvertNumeric(Type sourceType, Type targetType)
    {
        sourceType = Nullable.GetUnderlyingType(sourceType) ?? sourceType;
        targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (!IsNumericType(sourceType) || !IsNumericType(targetType))
        {
            return false;
        }

        if (sourceType == targetType)
        {
            return true;
        }

        TypeCode sourceCode = Type.GetTypeCode(sourceType);
        TypeCode targetCode = Type.GetTypeCode(targetType);
        return sourceCode switch
        {
            TypeCode.Byte => targetCode is TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int16 => targetCode is TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int32 => targetCode is TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int64 => targetCode is TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Single => targetCode is TypeCode.Double,
            _ => false
        };
    }

    private static bool IsNumericType(Type type)
    {
        return Type.GetTypeCode(type) is TypeCode.Byte
            or TypeCode.SByte
            or TypeCode.Int16
            or TypeCode.UInt16
            or TypeCode.Int32
            or TypeCode.UInt32
            or TypeCode.Int64
            or TypeCode.UInt64
            or TypeCode.Single
            or TypeCode.Double
            or TypeCode.Decimal;
    }

    private static bool IsIntegralType(Type type)
    {
        return Type.GetTypeCode(Nullable.GetUnderlyingType(type) ?? type) is TypeCode.Byte
            or TypeCode.SByte
            or TypeCode.Int16
            or TypeCode.UInt16
            or TypeCode.Int32
            or TypeCode.UInt32
            or TypeCode.Int64
            or TypeCode.UInt64;
    }

    private sealed record BoundOverload(System.Reflection.MethodBase Method, object[] Args, int Score);

    private sealed record BoundIndexer(System.Reflection.PropertyInfo Property, object[] Args, int Score);

    private static StatementText[] SplitStatements(string source)
    {
        List<StatementText> statements = new();
        StringBuilder current = new();
        bool inString = false;
        int braceLevel = 0;
        int parenthesisLevel = 0;
        int currentStartIndex = 0;

        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c == '"')
            {
                current.Append(c);
                if (inString && i + 1 < source.Length && source[i + 1] == '"')
                {
                    current.Append(source[i + 1]);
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
                    current.Append(c);
                    if (braceLevel == 0 && parenthesisLevel == 0)
                    {
                        if (!NextNonWhitespaceStartsWith(source, i + 1, ".") &&
                            !NextNonWhitespaceStartsWith(source, i + 1, "(") &&
                            !NextNonWhitespaceStartsWith(source, i + 1, "else") &&
                            !(CurrentStatementStartsWithDo() && NextNonWhitespaceStartsWith(source, i + 1, "while")) &&
                            !NextNonWhitespaceStartsWith(source, i + 1, "catch") &&
                            !NextNonWhitespaceStartsWith(source, i + 1, "finally"))
                        {
                            AddStatement();
                        }
                    }

                    continue;
                }
                else if ((c == ';' || c == '\n' || c == '\r') && braceLevel == 0 && parenthesisLevel == 0)
                {
                    if (CurrentStatementEndsWithElse()
                        || CurrentStatementIsForHeader()
                        || (CurrentStatementNeedsOpeningBrace() && NextNonWhitespaceStartsWith(source, i + 1, "{"))
                        || (CurrentStatementEndsWithClosingBrace() && NextNonWhitespaceStartsWith(source, i + 1, "else"))
                        || (CurrentStatementEndsWithClosingBrace() && NextNonWhitespaceStartsWith(source, i + 1, "catch"))
                        || (CurrentStatementEndsWithClosingBrace() && NextNonWhitespaceStartsWith(source, i + 1, "finally")))
                    {
                        current.Append(c);
                        if (c == '\r' && i + 1 < source.Length && source[i + 1] == '\n')
                        {
                            current.Append(source[i + 1]);
                            i++;
                        }

                        continue;
                    }

                    AddStatement();
                    if (c == '\r' && i + 1 < source.Length && source[i + 1] == '\n')
                    {
                        i++;
                    }

                    currentStartIndex = i + 1;
                    continue;
                }
            }

            current.Append(c);
        }

        AddStatement();
        return statements.ToArray();

        void AddStatement()
        {
            string rawStatement = current.ToString();
            int leadingWhitespace = CountLeadingWhitespace(rawStatement);
            string statement = rawStatement.Trim();
            if (statement.Length > 0)
            {
                statements.Add(new StatementText(
                    statement,
                    ReflectionScriptSourceLocation.Format(source, currentStartIndex + leadingWhitespace)));
            }

            current.Clear();
            currentStartIndex = Math.Min(source.Length, currentStartIndex + rawStatement.Length);
        }

        bool CurrentStatementEndsWithElse()
        {
            return current.ToString().TrimEnd().EndsWith("else", StringComparison.Ordinal);
        }

        bool CurrentStatementNeedsOpeningBrace()
        {
            string statement = current.ToString().Trim();
            return statement.StartsWith("if ", StringComparison.Ordinal)
                || statement.StartsWith("foreach ", StringComparison.Ordinal)
                || statement.StartsWith("while ", StringComparison.Ordinal)
                || statement.StartsWith("for ", StringComparison.Ordinal)
                || statement.StartsWith("switch ", StringComparison.Ordinal)
                || statement == "for"
                || statement == "do"
                || statement == "try"
                || statement.StartsWith("catch ", StringComparison.Ordinal)
                || statement == "catch"
                || statement == "finally";
        }

        bool CurrentStatementStartsWithDo()
        {
            return current.ToString().TrimStart().StartsWith("do", StringComparison.Ordinal);
        }

        bool CurrentStatementIsForHeader()
        {
            string statement = current.ToString().Trim();
            return (statement.StartsWith("for ", StringComparison.Ordinal) || statement == "for")
                && !statement.Contains('{')
                && CountTopLevelSemicolons(statement) < 2;
        }

        bool CurrentStatementEndsWithClosingBrace()
        {
            return current.ToString().TrimEnd().EndsWith('}');
        }
    }

    private sealed record StatementText(string Text, string Location);

    private sealed record ReflectionScriptSwitchCase(bool IsDefault, string LabelExpression, string Body);

    private static int CountLeadingWhitespace(string text)
    {
        int count = 0;
        while (count < (text?.Length ?? 0) && char.IsWhiteSpace(text[count]))
        {
            count++;
        }

        return count;
    }

    private static int CountTopLevelSemicolons(string text)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        int braceLevel = 0;
        int count = 0;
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
            else if (c == '[')
            {
                bracketLevel++;
            }
            else if (c == ']')
            {
                bracketLevel--;
            }
            else if (c == '{')
            {
                braceLevel++;
            }
            else if (c == '}')
            {
                braceLevel--;
            }
            else if (c == ';' && parenthesisLevel == 0 && bracketLevel == 0 && braceLevel == 0)
            {
                count++;
            }
        }

        return count;
    }

    private static bool NextNonWhitespaceStartsWith(string text, int startIndex, string value)
    {
        for (int i = startIndex; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                continue;
            }

            return text.AsSpan(i).StartsWith(value, StringComparison.Ordinal);
        }

        return false;
    }

    private static int FindAssignmentIndex(string statement)
    {
        bool inString = false;
        int bracketLevel = 0;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        for (int i = 0; i < statement.Length; i++)
        {
            char c = statement[i];
            if (c == '"')
            {
                if (inString && i + 1 < statement.Length && statement[i + 1] == '"')
                {
                    i++;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (!inString)
            {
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

                if (c == '(')
                {
                    parenthesisLevel++;
                    continue;
                }

                if (c == ')')
                {
                    parenthesisLevel--;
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
            }

            if (!inString && bracketLevel == 0 && parenthesisLevel == 0 && braceLevel == 0 && c == '=')
            {
                if ((i > 0 && IsComparisonNeighbor(statement[i - 1]))
                    || (i + 1 < statement.Length && IsComparisonNeighbor(statement[i + 1])))
                {
                    continue;
                }

                return i;
            }
        }

        return -1;
    }

    private static bool IsComparisonNeighbor(char c)
    {
        return c is '=' or '!' or '<' or '>';
    }

    private static bool TryParseIfStatement(string statement, out string condition, out string trueBody, out string falseBody)
    {
        condition = null;
        trueBody = null;
        falseBody = null;
        if (!statement.StartsWith("if ", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0)
        {
            return false;
        }

        condition = statement[3..openBrace].Trim();
        condition = StripOuterParentheses(condition);
        trueBody = statement[(openBrace + 1)..closeBrace];

        string remainder = statement[(closeBrace + 1)..].Trim();
        if (remainder.Length > 0)
        {
            if (!remainder.StartsWith("else", StringComparison.Ordinal))
            {
                return false;
            }

            string elseText = remainder["else".Length..].Trim();
            if (!elseText.StartsWith('{') || !elseText.EndsWith('}'))
            {
                return false;
            }

            int elseCloseBrace = FindMatchingBrace(elseText, 0);
            if (elseCloseBrace != elseText.Length - 1)
            {
                return false;
            }

            falseBody = elseText[1..^1];
        }

        return condition.Length > 0;
    }

    private static bool TryParseTryStatement(
        string statement,
        out string tryBody,
        out string catchVariableName,
        out string catchBody,
        out string finallyBody)
    {
        tryBody = null;
        catchVariableName = null;
        catchBody = null;
        finallyBody = null;
        if (!statement.StartsWith("try", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0 || statement[..openBrace].Trim() != "try")
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0)
        {
            return false;
        }

        tryBody = statement[(openBrace + 1)..closeBrace];
        string remainder = statement[(closeBrace + 1)..].Trim();
        if (remainder.Length == 0)
        {
            return false;
        }

        if (StartsWithKeyword(remainder, "catch"))
        {
            if (!TryParseCatchPart(remainder, out catchVariableName, out catchBody, out int catchEnd))
            {
                return false;
            }

            remainder = remainder[catchEnd..].Trim();
        }

        if (StartsWithKeyword(remainder, "finally"))
        {
            if (!TryParseFinallyPart(remainder, out finallyBody, out int finallyEnd))
            {
                return false;
            }

            remainder = remainder[finallyEnd..].Trim();
        }

        return remainder.Length == 0
            && (catchBody is not null || finallyBody is not null);
    }

    private static bool TryParseSwitchStatement(
        string statement,
        out string expression,
        out ReflectionScriptSwitchCase[] cases)
    {
        expression = null;
        cases = [];
        if (!statement.StartsWith("switch ", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0 || closeBrace != statement.Length - 1)
        {
            return false;
        }

        expression = StripOuterParentheses(statement["switch ".Length..openBrace].Trim());
        if (expression.Length == 0)
        {
            return false;
        }

        string body = statement[(openBrace + 1)..closeBrace];
        List<ReflectionScriptSwitchCase> parsedCases = [];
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
            string labelExpression = null;
            if (StartsWithKeywordAt(body, position, "case"))
            {
                position = SkipWhitespace(body, position + "case".Length);
                int caseOpenBrace = FindTopLevelChar(body, '{', position);
                if (caseOpenBrace < 0)
                {
                    return false;
                }

                labelExpression = body[position..caseOpenBrace].Trim();
                if (labelExpression.Length == 0)
                {
                    return false;
                }

                position = caseOpenBrace;
            }
            else if (StartsWithKeywordAt(body, position, "default"))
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

            int caseCloseBrace = FindMatchingBrace(body, position);
            if (caseCloseBrace < 0)
            {
                return false;
            }

            parsedCases.Add(new ReflectionScriptSwitchCase(isDefault, labelExpression, body[(position + 1)..caseCloseBrace]));
            position = caseCloseBrace + 1;
        }

        cases = parsedCases.ToArray();
        return cases.Length > 0;
    }

    private static bool TryParseCatchPart(string text, out string catchVariableName, out string catchBody, out int endIndex)
    {
        catchVariableName = null;
        catchBody = null;
        endIndex = 0;
        int openBrace = FindTopLevelChar(text, '{');
        if (openBrace < 0)
        {
            return false;
        }

        string header = text[..openBrace].Trim();
        if (!StartsWithKeyword(header, "catch"))
        {
            return false;
        }

        catchVariableName = header["catch".Length..].Trim();
        if (catchVariableName.Length == 0)
        {
            catchVariableName = "error";
        }

        if (!IsValidVariableName(catchVariableName))
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(text, openBrace);
        if (closeBrace < 0)
        {
            return false;
        }

        catchBody = text[(openBrace + 1)..closeBrace];
        endIndex = closeBrace + 1;
        return true;
    }

    private static bool TryParseFinallyPart(string text, out string finallyBody, out int endIndex)
    {
        finallyBody = null;
        endIndex = 0;
        int openBrace = FindTopLevelChar(text, '{');
        if (openBrace < 0 || text[..openBrace].Trim() != "finally")
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(text, openBrace);
        if (closeBrace < 0)
        {
            return false;
        }

        finallyBody = text[(openBrace + 1)..closeBrace];
        endIndex = closeBrace + 1;
        return true;
    }

    private static bool StartsWithKeyword(string text, string keyword)
    {
        text = text.TrimStart();
        if (!text.StartsWith(keyword, StringComparison.Ordinal))
        {
            return false;
        }

        int next = keyword.Length;
        return next >= text.Length || !IsIdentifierPart(text[next]);
    }

    private static bool StartsWithKeywordAt(string text, int position, string keyword)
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

    private static bool TryParseForeachStatement(string statement, out string variableName, out string enumerableExpression, out string body)
    {
        variableName = null;
        enumerableExpression = null;
        body = null;
        if (!statement.StartsWith("foreach ", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0 || closeBrace != statement.Length - 1)
        {
            return false;
        }

        string header = statement["foreach ".Length..openBrace].Trim();
        int inIndex = FindForeachInIndex(header);
        if (inIndex < 0)
        {
            return false;
        }

        variableName = header[..inIndex].Trim();
        enumerableExpression = header[(inIndex + " in ".Length)..].Trim();
        if (variableName.Length == 0 || enumerableExpression.Length == 0 || !IsValidVariableName(variableName))
        {
            return false;
        }

        body = statement[(openBrace + 1)..closeBrace];
        return true;
    }

    private static bool TryParseWhileStatement(string statement, out string condition, out string body)
    {
        condition = null;
        body = null;
        if (!statement.StartsWith("while ", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0 || closeBrace != statement.Length - 1)
        {
            return false;
        }

        condition = StripOuterParentheses(statement["while ".Length..openBrace].Trim());
        body = statement[(openBrace + 1)..closeBrace];
        return condition.Length > 0;
    }

    private static bool TryParseDoWhileStatement(string statement, out string body, out string condition)
    {
        body = null;
        condition = null;
        if (!statement.StartsWith("do", StringComparison.Ordinal))
        {
            return false;
        }

        int position = SkipWhitespace(statement, "do".Length);
        if (position >= statement.Length || statement[position] != '{')
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, position);
        if (closeBrace < 0)
        {
            return false;
        }

        string tail = statement[(closeBrace + 1)..].Trim().TrimEnd(';').Trim();
        if (!StartsWithKeywordAt(tail, 0, "while"))
        {
            return false;
        }

        body = statement[(position + 1)..closeBrace];
        condition = StripOuterParentheses(tail["while".Length..].Trim());
        return condition.Length > 0;
    }

    private static bool TryParseForStatement(string statement, out string initializer, out string condition, out string updater, out string body)
    {
        initializer = null;
        condition = null;
        updater = null;
        body = null;
        if (!statement.StartsWith("for ", StringComparison.Ordinal))
        {
            return false;
        }

        int openBrace = FindTopLevelChar(statement, '{');
        if (openBrace < 0)
        {
            return false;
        }

        int closeBrace = FindMatchingBrace(statement, openBrace);
        if (closeBrace < 0 || closeBrace != statement.Length - 1)
        {
            return false;
        }

        string header = StripOuterParentheses(statement["for ".Length..openBrace].Trim());
        string[] headerParts = SplitForHeader(header);
        if (headerParts.Length != 3)
        {
            return false;
        }

        initializer = headerParts[0].Trim();
        condition = headerParts[1].Trim();
        updater = headerParts[2].Trim();
        body = statement[(openBrace + 1)..closeBrace];
        return true;
    }

    private static string[] SplitForHeader(string header)
    {
        List<string> parts = new();
        StringBuilder current = new();
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i < header.Length; i++)
        {
            char c = header[i];
            if (c == '"')
            {
                current.Append(c);
                if (inString && i + 1 < header.Length && header[i + 1] == '"')
                {
                    current.Append(header[i + 1]);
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
                else if (c == ';' && parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0)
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
            parts.Add(current.ToString().Trim());
            current.Clear();
        }
    }

    private static int FindForeachInIndex(string header)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i <= header.Length - " in ".Length; i++)
        {
            char c = header[i];
            if (c == '"')
            {
                if (inString && i + 1 < header.Length && header[i + 1] == '"')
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

            if (parenthesisLevel == 0
                && braceLevel == 0
                && bracketLevel == 0
                && header.AsSpan(i).StartsWith(" in ", StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsValidVariableName(string variableName)
    {
        if (string.IsNullOrWhiteSpace(variableName) || !IsIdentifierStart(variableName[0]))
        {
            return false;
        }

        return variableName.Skip(1).All(IsIdentifierPart);
    }

    private static bool IsIdentifierStart(char c)
    {
        return char.IsLetter(c) || c == '_';
    }

    private static bool IsIdentifierPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_';
    }

    private static string StripOuterParentheses(string text)
    {
        text = text.Trim();
        if (text.StartsWith('(') && text.EndsWith(')'))
        {
            return text[1..^1].Trim();
        }

        return text;
    }

    private static bool TryParseComparison(string expression, out string left, out string op, out string right)
    {
        foreach (string candidate in new[] { "==", "!=", ">=", "<=", ">", "<" })
        {
            int index = FindTopLevelOperator(expression, candidate);
            if (index >= 0)
            {
                left = expression[..index].Trim();
                op = candidate;
                right = expression[(index + candidate.Length)..].Trim();
                return left.Length > 0 && right.Length > 0;
            }
        }

        left = null;
        op = null;
        right = null;
        return false;
    }

    private static int FindTopLevelOperator(string text, string op)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        for (int i = 0; i <= text.Length - op.Length; i++)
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
                continue;
            }

            if (c == ')')
            {
                parenthesisLevel--;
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

            if (parenthesisLevel == 0 && bracketLevel == 0 && text.AsSpan(i).StartsWith(op, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindTopLevelBinaryOperator(string text, char[] operators)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
        int bracketLevel = 0;
        for (int i = text.Length - 1; i >= 0; i--)
        {
            char c = text[i];
            if (c == '"')
            {
                if (i > 0 && text[i - 1] == '"')
                {
                    i--;
                    continue;
                }

                inString = !inString;
                continue;
            }

            if (inString)
            {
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

            if (parenthesisLevel == 0
                && braceLevel == 0
                && bracketLevel == 0
                && operators.Contains(c)
                && !IsUnarySign(text, i))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsUnarySign(string text, int index)
    {
        char sign = text[index];
        if (sign is not ('+' or '-'))
        {
            return false;
        }

        int before = index - 1;
        while (before >= 0 && char.IsWhiteSpace(text[before]))
        {
            before--;
        }

        if (before < 0)
        {
            return true;
        }

        return text[before] is '(' or '[' or '{' or ',' or ';' or '+' or '-' or '*' or '/' or '=' or '!' or '<' or '>';
    }

    private static bool IsWrappedInOuterParentheses(string text)
    {
        text = text.Trim();
        if (!text.StartsWith('(') || !text.EndsWith(')'))
        {
            return false;
        }

        int closeIndex = FindMatchingToken(text, 0, '(', ')');
        return closeIndex == text.Length - 1;
    }

    private static int FindTopLevelChar(string text, char value, int startIndex = 0)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int bracketLevel = 0;
        for (int i = Math.Max(0, startIndex); i < text.Length; i++)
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
            else if (c == '[')
            {
                bracketLevel++;
            }
            else if (c == ']')
            {
                bracketLevel--;
            }
            else if (c == value && parenthesisLevel == 0 && bracketLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindMatchingBrace(string text, int openBraceIndex)
    {
        bool inString = false;
        int braceLevel = 0;
        for (int i = openBraceIndex; i < text.Length; i++)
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

            if (c == '{')
            {
                braceLevel++;
            }
            else if (c == '}')
            {
                braceLevel--;
                if (braceLevel == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private ReflectionScriptResult EvaluateArguments(ReflectionScriptContext context, string argsText, out object[] args)
    {
        if (string.IsNullOrWhiteSpace(argsText))
        {
            args = [];
            return ReflectionScriptResult.FromValue(args);
        }

        string[] parts = SplitArguments(argsText);
        args = new object[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            ReflectionScriptResult result = EvaluateExpression(context, parts[i].Trim());
            if (!result.Success)
            {
                args = [];
                return result;
            }

            args[i] = result.ReturnValue;
        }

        return ReflectionScriptResult.FromValue(args);
    }

    private static bool TryParseCall(string part, out string methodName, out string argsText)
    {
        methodName = null;
        argsText = null;
        int openIndex = part.IndexOf('(');
        if (openIndex <= 0 || !part.EndsWith(')'))
        {
            return false;
        }

        methodName = part[..openIndex].Trim();
        argsText = part[(openIndex + 1)..^1];
        return methodName.Length > 0;
    }

    private static bool TryParseIndexedPart(string part, out string basePart, out string[] indexExpressions)
    {
        basePart = null;
        indexExpressions = [];
        int firstOpen = FindTopLevelBracket(part, '[');
        if (firstOpen < 0)
        {
            return false;
        }

        basePart = part[..firstOpen].Trim();
        if (basePart.Length == 0)
        {
            return false;
        }

        List<string> indexes = new();
        int position = firstOpen;
        while (position < part.Length)
        {
            while (position < part.Length && char.IsWhiteSpace(part[position]))
            {
                position++;
            }

            if (position >= part.Length || part[position] != '[')
            {
                return false;
            }

            int close = FindMatchingToken(part, position, '[', ']');
            if (close < 0)
            {
                throw new InvalidOperationException("Indexer is incomplete.");
            }

            indexes.Add(part[(position + 1)..close]);
            position = close + 1;
        }

        indexExpressions = indexes.ToArray();
        return true;
    }

    private static bool TryParseIndexedArrayLiteralRoot(string root, out string arrayArgsText, out string[] indexExpressions)
    {
        arrayArgsText = null;
        indexExpressions = [];
        root = root.Trim();
        if (!root.StartsWith('['))
        {
            return false;
        }

        int arrayClose = FindMatchingToken(root, 0, '[', ']');
        if (arrayClose < 0)
        {
            return false;
        }

        arrayArgsText = root[1..arrayClose];
        List<string> indexes = new();
        int position = arrayClose + 1;
        while (position < root.Length)
        {
            while (position < root.Length && char.IsWhiteSpace(root[position]))
            {
                position++;
            }

            if (position >= root.Length)
            {
                break;
            }

            if (root[position] != '[')
            {
                return false;
            }

            int indexClose = FindMatchingToken(root, position, '[', ']');
            if (indexClose < 0)
            {
                throw new InvalidOperationException("Indexer is incomplete.");
            }

            indexes.Add(root[(position + 1)..indexClose]);
            position = indexClose + 1;
        }

        indexExpressions = indexes.ToArray();
        return true;
    }

    private static int FindTopLevelBracket(string text, char bracket)
    {
        bool inString = false;
        int parenthesisLevel = 0;
        int braceLevel = 0;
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
            else if (c == bracket && parenthesisLevel == 0 && braceLevel == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool TryParseConstructorExpression(string expression, out Type type, out string argsText, out string memberPath)
    {
        type = null;
        argsText = null;
        memberPath = null;

        if (!expression.StartsWith("new ", StringComparison.Ordinal))
        {
            return false;
        }

        int typeStart = SkipWhitespace(expression, "new ".Length);
        if (typeStart >= expression.Length || expression[typeStart] != '{')
        {
            return false;
        }

        int typeEnd = FindMatchingToken(expression, typeStart, '{', '}');
        if (typeEnd < 0)
        {
            throw new InvalidOperationException("Constructor type literal is incomplete.");
        }

        if (!TryParseTypeLiteral(expression[typeStart..(typeEnd + 1)], out type))
        {
            return false;
        }

        int argsStart = SkipWhitespace(expression, typeEnd + 1);
        if (argsStart >= expression.Length || expression[argsStart] != '(')
        {
            return false;
        }

        int argsEnd = FindMatchingToken(expression, argsStart, '(', ')');
        if (argsEnd < 0)
        {
            throw new InvalidOperationException("Constructor argument list is incomplete.");
        }

        argsText = expression[(argsStart + 1)..argsEnd];
        int tailStart = SkipWhitespace(expression, argsEnd + 1);
        if (tailStart < expression.Length)
        {
            if (expression[tailStart] != '.')
            {
                return false;
            }

            memberPath = expression[(tailStart + 1)..].Trim();
        }

        return true;
    }

    private static bool TryParseTypeLiteral(string text, out Type type)
    {
        type = null;
        if (!text.StartsWith('{') || !text.EndsWith('}') || text.Length < 3)
        {
            return false;
        }

        string typeName = text[1..^1].Trim();
        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(typeName, out type))
        {
            throw new InvalidOperationException("Type not found: " + typeName);
        }

        return true;
    }

    private static int SkipWhitespace(string text, int start)
    {
        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        return start;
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

    private static string[] SplitArguments(string argsText)
    {
        return SplitTopLevel(argsText, ',');
    }

    private static string[] SplitMemberAccess(string expression)
    {
        return SplitTopLevel(expression, '.');
    }

    private static string[] SplitTopLevel(string text, char separator)
    {
        return SplitTopLevel(text, separator.ToString(CultureInfo.InvariantCulture));
    }

    private static string[] SplitTopLevel(string text, string separator)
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
                else if (parenthesisLevel == 0 && braceLevel == 0 && bracketLevel == 0 && text.AsSpan(i).StartsWith(separator, StringComparison.Ordinal))
                {
                    AddPart();
                    i += separator.Length - 1;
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

    private static ReflectionScriptResult ApplyBinaryOperator(object left, char op, object right)
    {
        try
        {
            if (op == '+')
            {
                return ReflectionScriptResult.FromValue(AddValues(left, right));
            }

            if (!IsNumeric(left) || !IsNumeric(right))
            {
                return ReflectionScriptResult.ArithmeticError("Arithmetic operator requires numeric operands: " + op);
            }

            if (op == '/' && IsZero(right))
            {
                return ReflectionScriptResult.ArithmeticError("Division by zero.");
            }

            return ReflectionScriptResult.FromValue(op switch
            {
                '-' => SubtractValues(left, right),
                '*' => MultiplyValues(left, right),
                '/' => DivideValues(left, right),
                _ => throw new InvalidOperationException("Unsupported arithmetic operator: " + op)
            });
        }
        catch (Exception ex)
        {
            return ReflectionScriptResult.ArithmeticError("Arithmetic error: " + ex.Message);
        }
    }

    private static object AddValues(object left, object right)
    {
        if (left is string || right is string)
        {
            return Convert.ToString(left, CultureInfo.InvariantCulture)
                + Convert.ToString(right, CultureInfo.InvariantCulture);
        }

        if (left is double || right is double || left is float || right is float)
        {
            return Convert.ToDouble(left, CultureInfo.InvariantCulture)
                + Convert.ToDouble(right, CultureInfo.InvariantCulture);
        }

        if (left is decimal || right is decimal)
        {
            return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                + Convert.ToDecimal(right, CultureInfo.InvariantCulture);
        }

        return Convert.ToInt64(left, CultureInfo.InvariantCulture)
            + Convert.ToInt64(right, CultureInfo.InvariantCulture);
    }

    private static object SubtractValues(object left, object right)
    {
        if (left is double || right is double || left is float || right is float)
        {
            return Convert.ToDouble(left, CultureInfo.InvariantCulture)
                - Convert.ToDouble(right, CultureInfo.InvariantCulture);
        }

        if (left is decimal || right is decimal)
        {
            return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                - Convert.ToDecimal(right, CultureInfo.InvariantCulture);
        }

        return Convert.ToInt64(left, CultureInfo.InvariantCulture)
            - Convert.ToInt64(right, CultureInfo.InvariantCulture);
    }

    private static object MultiplyValues(object left, object right)
    {
        if (left is double || right is double || left is float || right is float)
        {
            return Convert.ToDouble(left, CultureInfo.InvariantCulture)
                * Convert.ToDouble(right, CultureInfo.InvariantCulture);
        }

        if (left is decimal || right is decimal)
        {
            return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                * Convert.ToDecimal(right, CultureInfo.InvariantCulture);
        }

        return Convert.ToInt64(left, CultureInfo.InvariantCulture)
            * Convert.ToInt64(right, CultureInfo.InvariantCulture);
    }

    private static object DivideValues(object left, object right)
    {
        if (left is decimal || right is decimal)
        {
            return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                / Convert.ToDecimal(right, CultureInfo.InvariantCulture);
        }

        return Convert.ToDouble(left, CultureInfo.InvariantCulture)
            / Convert.ToDouble(right, CultureInfo.InvariantCulture);
    }

    private static bool IsZero(object value)
    {
        return Convert.ToDecimal(value, CultureInfo.InvariantCulture) == 0m;
    }

    private static bool CompareValues(object left, string op, object right)
    {
        if (op is "==" or "!=")
        {
            bool equal = IsNumeric(left) && IsNumeric(right)
                ? Convert.ToDecimal(left, CultureInfo.InvariantCulture) == Convert.ToDecimal(right, CultureInfo.InvariantCulture)
                : Equals(left, right);
            return op == "==" ? equal : !equal;
        }

        int comparison;
        if (IsNumeric(left) && IsNumeric(right))
        {
            comparison = Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDecimal(right, CultureInfo.InvariantCulture));
        }
        else
        {
            comparison = string.Compare(
                Convert.ToString(left, CultureInfo.InvariantCulture),
                Convert.ToString(right, CultureInfo.InvariantCulture),
                StringComparison.Ordinal);
        }

        return op switch
        {
            ">" => comparison > 0,
            "<" => comparison < 0,
            ">=" => comparison >= 0,
            "<=" => comparison <= 0,
            _ => false
        };
    }

    private static bool IsNumeric(object value)
    {
        return value is byte or sbyte
            or short or ushort
            or int or uint
            or long or ulong
            or float or double
            or decimal;
    }

    private enum StatementFlow
    {
        None,
        Return,
        Break,
        Continue
    }

    private sealed class ExecutionBudgetState
    {
        public ExecutionBudgetState(DateTime startedUtc)
        {
            this.StartedUtc = startedUtc;
        }

        public DateTime StartedUtc { get; }

        public int InstructionCount { get; set; }
    }

    private sealed class ExecutionBudgetFrame : IDisposable
    {
        private readonly ReflectionScriptContext context;
        private readonly ReflectionScriptExecutionBudget previousBudget;
        private readonly bool hadPreviousState;
        private readonly object previousState;
        private readonly IDisposable capsLockScope;
        private bool disposed;

        public ExecutionBudgetFrame(
            ReflectionScriptContext context,
            ReflectionScriptExecutionBudget previousBudget,
            bool hadPreviousState,
            object previousState,
            IDisposable capsLockScope)
        {
            this.context = context;
            this.previousBudget = previousBudget;
            this.hadPreviousState = hadPreviousState;
            this.previousState = previousState;
            this.capsLockScope = capsLockScope;
        }

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.context.ExecutionBudget = this.previousBudget;
            if (this.hadPreviousState)
            {
                this.context.Variables[ExecutionBudgetStateVariableKey] = this.previousState;
            }
            else
            {
                this.context.Variables.Remove(ExecutionBudgetStateVariableKey);
            }

            this.capsLockScope?.Dispose();
            this.disposed = true;
        }
    }

    private sealed class LocalFunctionScope
    {
        public LocalFunctionScope(Dictionary<string, ReflectionScriptLocalFunction> functions)
        {
            this.Functions = functions;
        }

        public Dictionary<string, ReflectionScriptLocalFunction> Functions { get; }

        public HashSet<string> CallStack { get; } = new(StringComparer.Ordinal);
    }

    private sealed class LocalFunctionScopeFrame : IDisposable
    {
        private readonly ReflectionScriptContext context;
        private readonly bool hadPrevious;
        private readonly object previous;
        private bool disposed;

        public LocalFunctionScopeFrame(ReflectionScriptContext context, bool hadPrevious, object previous)
        {
            this.context = context;
            this.hadPrevious = hadPrevious;
            this.previous = previous;
        }

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            if (this.hadPrevious)
            {
                this.context.Variables[LocalFunctionScopeVariableKey] = this.previous;
            }
            else
            {
                this.context.Variables.Remove(LocalFunctionScopeVariableKey);
            }

            this.disposed = true;
        }
    }

    private sealed record StatementExecutionResult(StatementFlow Flow, ReflectionScriptResult Result)
    {
        public bool DidReturn => this.Flow == StatementFlow.Return;

        public bool ShouldBubble => this.Flow is StatementFlow.Return or StatementFlow.Break or StatementFlow.Continue;

        public static StatementExecutionResult Return(ReflectionScriptResult result)
        {
            return new StatementExecutionResult(StatementFlow.Return, result);
        }

        public static StatementExecutionResult Break()
        {
            return new StatementExecutionResult(StatementFlow.Break, ReflectionScriptResult.FromValue(null));
        }

        public static StatementExecutionResult Continue()
        {
            return new StatementExecutionResult(StatementFlow.Continue, ReflectionScriptResult.FromValue(null));
        }

        public static StatementExecutionResult Stop(ReflectionScriptResult result)
        {
            return new StatementExecutionResult(StatementFlow.None, result);
        }
    }

    private static ReflectionScriptResolveResult ResolveError(string errorMessage)
    {
        var classification = ReflectionScriptError.ClassifyMessage(errorMessage);
        return new ReflectionScriptResolveResult
        {
            Kind = ReflectionScriptResolveKind.Missing,
            ErrorMessage = errorMessage,
            ErrorKind = classification.Kind,
            ErrorCode = classification.Code,
            ErrorMember = classification.MemberName
        };
    }

    private static ReflectionScriptResolveResult ResolveError(ReflectionScriptResult result)
    {
        return new ReflectionScriptResolveResult
        {
            Kind = ReflectionScriptResolveKind.Missing,
            ErrorMessage = result?.ErrorMessage,
            ErrorKind = result?.ErrorKind,
            ErrorCode = result?.ErrorCode,
            ErrorMember = result?.ErrorMember
        };
    }

    private static bool TryReadLiteral(string expression, out object value)
    {
        if (expression == "null")
        {
            value = null;
            return true;
        }

        if (expression == "true")
        {
            value = true;
            return true;
        }

        if (expression == "false")
        {
            value = false;
            return true;
        }

        if (expression.StartsWith('"') && expression.EndsWith('"') && expression.Length >= 2)
        {
            value = expression[1..^1].Replace("\"\"", "\"");
            return true;
        }

        if (int.TryParse(expression, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
        {
            value = intValue;
            return true;
        }

        if (double.TryParse(expression, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleValue))
        {
            value = doubleValue;
            return true;
        }

        value = null;
        return false;
    }
}
