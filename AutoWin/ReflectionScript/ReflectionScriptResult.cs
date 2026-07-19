namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptResult
{
    public const string KindArgument = "Argument";
    public const string KindAppLaunch = "AppLaunch";
    public const string KindArithmetic = "Arithmetic";
    public const string KindBudget = "Budget";
    public const string KindConversion = "Conversion";
    public const string KindConstructor = "Constructor";
    public const string KindControlFlow = "ControlFlow";
    public const string KindDependency = "Dependency";
    public const string KindExpression = "Expression";
    public const string KindExtensionMember = "ExtensionMember";
    public const string KindFunction = "Function";
    public const string KindIndexer = "Indexer";
    public const string KindInvocation = "Invocation";
    public const string KindMember = "Member";
    public const string KindParse = "Parse";
    public const string KindPolicy = "Policy";
    public const string KindRuntime = "Runtime";
    public const string KindThrown = "Thrown";
    public const string KindType = "Type";
    public const string KindUnsupported = "Unsupported";

    public const string CodeArgumentError = "RS_ARGUMENT_ERROR";
    public const string CodeAppLaunchDenied = "RS_APP_DENIED";
    public const string CodeAppLaunchStartError = "RS_APP_START_ERROR";
    public const string CodeAmbiguousOverload = "RS_AMBIGUOUS_OVERLOAD";
    public const string CodeArithmeticError = "RS_ARITHMETIC_ERROR";
    public const string CodeArgumentCountError = "RS_ARGUMENT_COUNT_ERROR";
    public const string CodeBudgetExceeded = "RS_BUDGET_EXCEEDED";
    public const string CodeConversionError = "RS_CONVERSION_ERROR";
    public const string CodeControlFlowError = "RS_CONTROL_FLOW_ERROR";
    public const string CodeConstructorError = "RS_CONSTRUCTOR_ERROR";
    public const string CodeConstructorNotFound = "RS_CONSTRUCTOR_NOT_FOUND";
    public const string CodeIndexerError = "RS_INDEXER_ERROR";
    public const string CodeInvalidHostEmCall = "RS_INVALID_HOST_EM_CALL";
    public const string CodeInvocationError = "RS_INVOCATION_ERROR";
    public const string CodeMemberNotFound = "RS_MEMBER_NOT_FOUND";
    public const string CodeMemberSetError = "RS_MEMBER_SET_ERROR";
    public const string CodeMemberNotWritable = "RS_MEMBER_NOT_WRITABLE";
    public const string CodeNotEnumerable = "RS_NOT_ENUMERABLE";
    public const string CodeOverloadNotFound = "RS_OVERLOAD_NOT_FOUND";
    public const string CodeParseError = "RS_PARSE_ERROR";
    public const string CodePolicyDenied = "RS_POLICY_DENIED";
    public const string CodeTypeNotFound = "RS_TYPE_NOT_FOUND";
    public const string CodeMethodDefinitionError = "RS_METHOD_DEFINITION_ERROR";
    public const string CodePropertyDefinitionError = "RS_PROPERTY_DEFINITION_ERROR";
    public const string CodeExtensionMemberDependencyCycle = "RS_EM_DEPENDENCY_CYCLE";
    public const string CodeExtensionMemberDependencyMissing = "RS_EM_DEPENDENCY_MISSING";
    public const string CodeExtensionMemberDependencySelf = "RS_EM_DEPENDENCY_SELF";
    public const string CodeExtensionMemberDependencyUnsupported = "RS_EM_DEPENDENCY_UNSUPPORTED";
    public const string CodeExtensionMemberDependencyAmbiguous = "RS_EM_DEPENDENCY_AMBIGUOUS";
    public const string CodeExtensionMemberImportIncompatibleConflict = "RS_EM_IMPORT_INCOMPATIBLE_CONFLICT";
    public const string CodeExtensionMemberImportIncompatibleDataType = "RS_EM_IMPORT_INCOMPATIBLE_DATA_TYPE";
    public const string CodeExtensionMemberImportInvalid = "RS_EM_IMPORT_INVALID";
    public const string CodeExtensionMemberImportNonScript = "RS_EM_IMPORT_NON_SCRIPT";
    public const string CodeExtensionMemberImportPrivateConflict = "RS_EM_IMPORT_PRIVATE_CONFLICT";
    public const string CodeExtensionMemberSafetyDenied = "RS_EM_SAFETY_DENIED";
    public const string CodeExtensionMemberSafetyUnknown = "RS_EM_SAFETY_UNKNOWN";
    public const string CodeExtensionMemberNotFound = "RS_EM_NOT_FOUND";
    public const string CodeExpressionError = "RS_EXPRESSION_ERROR";
    public const string CodeFunctionArgumentError = "RS_FUNCTION_ARGUMENT_ERROR";
    public const string CodeFunctionNotFound = "RS_FUNCTION_NOT_FOUND";
    public const string CodeMemberNotInvokable = "RS_MEMBER_NOT_INVOKABLE";
    public const string CodeRecursiveFunction = "RS_RECURSIVE_FUNCTION";
    public const string CodeRuntimeError = "RS_RUNTIME_ERROR";
    public const string CodeThrownError = "RS_THROWN_ERROR";
    public const string CodeUnsupportedStatement = "RS_UNSUPPORTED_STATEMENT";

    public bool Success { get; init; }

    public object ReturnValue { get; init; }

    public string ErrorMessage { get; init; }

    public string ErrorLocation { get; init; }

    public string ErrorKind { get; init; }

    public string ErrorCode { get; init; }

    public string ErrorMember { get; init; }

    public string DisplayErrorMessage => ReflectionScriptSourceLocation.FormatMessage(this.ErrorLocation, this.ErrorMessage);

    public static ReflectionScriptResult FromValue(object value)
    {
        return new ReflectionScriptResult
        {
            Success = true,
            ReturnValue = value
        };
    }

    public static ReflectionScriptResult FromError(
        string errorMessage,
        string errorLocation = null,
        string errorKind = null,
        string errorCode = null,
        string errorMember = null)
    {
        var classification = ReflectionScriptError.ClassifyMessage(errorMessage);
        return new ReflectionScriptResult
        {
            Success = false,
            ErrorMessage = errorMessage,
            ErrorLocation = errorLocation,
            ErrorKind = errorKind ?? classification.Kind,
            ErrorCode = errorCode ?? classification.Code,
            ErrorMember = errorMember ?? classification.MemberName
        };
    }

    public static ReflectionScriptResult FromResolveError(ReflectionScriptResolveResult result, string errorLocation = null)
    {
        if (result is null)
        {
            return FromError("Resolve result is required.", errorLocation);
        }

        if (result.Success)
        {
            return FromValue(result.Value);
        }

        return FromError(
            result.ErrorMessage,
            errorLocation,
            result.ErrorKind,
            result.ErrorCode,
            result.ErrorMember);
    }

    public static ReflectionScriptResult FromIssue(ReflectionScriptIssue issue)
    {
        if (issue is null)
        {
            return FromError("ReflectionScript issue is required.", errorKind: KindParse, errorCode: CodeParseError);
        }

        return FromError(
            issue.Message,
            issue.Location,
            issue.Kind ?? KindParse,
            issue.Code ?? CodeParseError,
            issue.MemberName);
    }

    public static ReflectionScriptResult MemberNotFound(string memberName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Member not found: " + memberName,
            errorLocation,
            KindMember,
            CodeMemberNotFound,
            memberName);
    }

    public static ReflectionScriptResult AccessDenied(string memberName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Access denied: " + memberName,
            errorLocation,
            KindPolicy,
            CodePolicyDenied,
            memberName);
    }

    public static ReflectionScriptResult MemberNotWritable(string memberName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Member is read-only: " + memberName,
            errorLocation,
            KindMember,
            CodeMemberNotWritable,
            memberName);
    }

    public static ReflectionScriptResult MemberNotInvokable(string memberName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Member is not invokable: " + memberName,
            errorLocation,
            KindMember,
            CodeMemberNotInvokable,
            memberName);
    }

    public static ReflectionScriptResult MemberSetError(string memberName, string errorMessage, string errorLocation = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindMember,
            CodeMemberSetError,
            memberName);
    }

    public static ReflectionScriptResult InvalidHostEmCall(string memberName, string errorLocation = null)
    {
        return FromError(
            "Invalid host.em call: " + memberName,
            errorLocation,
            KindMember,
            CodeInvalidHostEmCall,
            memberName);
    }

    public static ReflectionScriptResult IndexerError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindIndexer, CodeIndexerError);
    }

    public static ReflectionScriptResult ArgumentError(string errorMessage, string errorLocation = null, string errorCode = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindArgument,
            errorCode ?? ClassifyArgumentErrorCode(errorMessage));
    }

    public static ReflectionScriptResult ArgumentCountError(string errorMessage, string errorLocation = null)
    {
        return ArgumentError(errorMessage, errorLocation, CodeArgumentCountError);
    }

    public static ReflectionScriptResult OverloadNotFound(string errorMessage, string errorLocation = null)
    {
        return ArgumentError(errorMessage, errorLocation, CodeOverloadNotFound);
    }

    public static ReflectionScriptResult AmbiguousOverload(string errorMessage, string errorLocation = null)
    {
        return ArgumentError(errorMessage, errorLocation, CodeAmbiguousOverload);
    }

    public static ReflectionScriptResult ConstructorNotFound(string typeName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Constructor not found: " + typeName,
            errorLocation,
            KindConstructor,
            CodeConstructorNotFound,
            typeName);
    }

    public static ReflectionScriptResult ConstructorError(string typeName, string errorMessage, string errorLocation = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindConstructor,
            CodeConstructorError,
            typeName);
    }

    public static ReflectionScriptResult BudgetExceeded(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindBudget, CodeBudgetExceeded);
    }

    public static ReflectionScriptResult ConversionError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindConversion, CodeConversionError);
    }

    public static ReflectionScriptResult InvocationError(string memberName, string errorMessage, string errorLocation = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindInvocation,
            CodeInvocationError,
            memberName);
    }

    public static ReflectionScriptResult ParseError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindParse, CodeParseError);
    }

    public static ReflectionScriptResult ExpressionError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindExpression, CodeExpressionError);
    }

    public static ReflectionScriptResult ControlFlowError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindControlFlow, CodeControlFlowError);
    }

    public static ReflectionScriptResult UnsupportedStatement(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindUnsupported, CodeUnsupportedStatement);
    }

    public static ReflectionScriptResult FunctionNotFound(string functionName, string errorLocation = null)
    {
        return FromError(
            "Function not found: " + functionName,
            errorLocation,
            KindFunction,
            CodeFunctionNotFound,
            functionName);
    }

    public static ReflectionScriptResult FunctionArgumentError(string functionName, string errorMessage, string errorLocation = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindFunction,
            CodeFunctionArgumentError,
            functionName);
    }

    public static ReflectionScriptResult RecursiveFunction(string functionName, string errorLocation = null)
    {
        return FromError(
            "Recursive local function call is not supported: " + functionName,
            errorLocation,
            KindFunction,
            CodeRecursiveFunction,
            functionName);
    }

    public static ReflectionScriptResult ThrownError(string message, string errorLocation = null)
    {
        return FromError(
            "Thrown error: " + message,
            errorLocation,
            KindThrown,
            CodeThrownError);
    }

    public static ReflectionScriptResult RuntimeError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindRuntime, CodeRuntimeError);
    }

    public static ReflectionScriptResult ArithmeticError(string errorMessage, string errorLocation = null)
    {
        return FromError(errorMessage, errorLocation, KindArithmetic, CodeArithmeticError);
    }

    public static ReflectionScriptResult NotEnumerable(string expression, string errorLocation = null)
    {
        return FromError(
            "Expression is not enumerable: " + expression,
            errorLocation,
            KindType,
            CodeNotEnumerable,
            expression);
    }

    public static ReflectionScriptResult TypeNotFound(string typeName, string errorLocation = null, string errorMessage = null)
    {
        return FromError(
            errorMessage ?? "Type not found: " + typeName,
            errorLocation,
            KindType,
            CodeTypeNotFound,
            typeName);
    }

    public static ReflectionScriptResult ExtensionMemberNotFound(string memberName, string errorMessage = null, string errorLocation = null)
    {
        return FromError(
            errorMessage ?? "Extension member not found: " + memberName,
            errorLocation,
            KindExtensionMember,
            CodeExtensionMemberNotFound,
            memberName);
    }

    public static ReflectionScriptResult ExtensionMemberDependencyError(
        string errorCode,
        string memberName,
        string errorMessage,
        string errorLocation = null)
    {
        return FromError(
            errorMessage,
            errorLocation,
            KindDependency,
            string.IsNullOrWhiteSpace(errorCode) ? CodeExtensionMemberDependencyMissing : errorCode,
            memberName);
    }

    public ReflectionScriptResult WithErrorLocation(string errorLocation)
    {
        if (this.Success || !string.IsNullOrWhiteSpace(this.ErrorLocation))
        {
            return this;
        }

        return new ReflectionScriptResult
        {
            Success = false,
            ReturnValue = this.ReturnValue,
            ErrorMessage = this.ErrorMessage,
            ErrorLocation = errorLocation,
            ErrorKind = this.ErrorKind,
            ErrorCode = this.ErrorCode,
            ErrorMember = this.ErrorMember
        };
    }

    private static string ClassifyArgumentErrorCode(string errorMessage)
    {
        if (errorMessage?.StartsWith("Ambiguous overload", System.StringComparison.Ordinal) == true
            || errorMessage?.StartsWith("Ambiguous member overload", System.StringComparison.Ordinal) == true)
        {
            return CodeAmbiguousOverload;
        }

        if (errorMessage?.StartsWith("Argument count mismatch", System.StringComparison.Ordinal) == true
            || (errorMessage?.StartsWith("Function ", System.StringComparison.Ordinal) == true
                && errorMessage.Contains(" expects ", System.StringComparison.Ordinal)))
        {
            return CodeArgumentCountError;
        }

        if (errorMessage?.StartsWith("Argument types do not match member ", System.StringComparison.Ordinal) == true)
        {
            return CodeOverloadNotFound;
        }

        return CodeArgumentError;
    }
}
