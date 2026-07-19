using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed record ReflectionScriptDiagnosticInfo(
    string Kind,
    string Code,
    string Meaning);

[PeerAccessibleDyn]
public static class ReflectionScriptDiagnosticCatalog
{
    private static readonly ReflectionScriptDiagnosticInfo[] Items =
    [
        Entry(ReflectionScriptResult.KindPolicy, ReflectionScriptResult.CodePolicyDenied, "Access policy blocked the operation."),
        Entry(ReflectionScriptResult.KindMember, ReflectionScriptResult.CodeMemberNotFound, "Requested member or symbol was not found."),
        Entry(ReflectionScriptResult.KindMember, ReflectionScriptResult.CodeMemberNotWritable, "Member exists but is read-only or not settable."),
        Entry(ReflectionScriptResult.KindMember, ReflectionScriptResult.CodeMemberSetError, "Member setter failed while writing a value."),
        Entry(ReflectionScriptResult.KindMember, ReflectionScriptResult.CodeMemberNotInvokable, "Member exists but cannot be invoked as a method."),
        Entry(ReflectionScriptResult.KindMember, ReflectionScriptResult.CodeInvalidHostEmCall, "host.em helper exists but was called with an invalid argument shape."),
        Entry(ReflectionScriptResult.KindFunction, ReflectionScriptResult.CodeFunctionNotFound, "Local function was not found."),
        Entry(ReflectionScriptResult.KindFunction, ReflectionScriptResult.CodeFunctionArgumentError, "Local function received the wrong arguments."),
        Entry(ReflectionScriptResult.KindFunction, ReflectionScriptResult.CodeRecursiveFunction, "Recursive local function call was blocked."),
        Entry(ReflectionScriptResult.KindArgument, ReflectionScriptResult.CodeArgumentError, "Built-in or helper argument misuse."),
        Entry(ReflectionScriptResult.KindArgument, ReflectionScriptResult.CodeArgumentCountError, "Wrong argument count or shape."),
        Entry(ReflectionScriptResult.KindArgument, ReflectionScriptResult.CodeOverloadNotFound, "No callable overload matched the provided argument types."),
        Entry(ReflectionScriptResult.KindArgument, ReflectionScriptResult.CodeAmbiguousOverload, "More than one overload matched equally well."),
        Entry(ReflectionScriptResult.KindConstructor, ReflectionScriptResult.CodeConstructorNotFound, "No constructor matched the provided arguments."),
        Entry(ReflectionScriptResult.KindConstructor, ReflectionScriptResult.CodeConstructorError, "Constructor threw or failed during execution."),
        Entry(ReflectionScriptResult.KindInvocation, ReflectionScriptResult.CodeInvocationError, "Method invocation threw or failed during execution."),
        Entry(ReflectionScriptResult.KindConversion, ReflectionScriptResult.CodeConversionError, "Cast or typed assignment conversion failed."),
        Entry(ReflectionScriptResult.KindIndexer, ReflectionScriptResult.CodeIndexerError, "Indexed get/set failed."),
        Entry(ReflectionScriptResult.KindArithmetic, ReflectionScriptResult.CodeArithmeticError, "Arithmetic operands or operation were invalid."),
        Entry(ReflectionScriptResult.KindExpression, ReflectionScriptResult.CodeExpressionError, "Expression syntax or operand was invalid."),
        Entry(ReflectionScriptResult.KindType, ReflectionScriptResult.CodeNotEnumerable, "Runtime value was not enumerable."),
        Entry(ReflectionScriptResult.KindType, ReflectionScriptResult.CodeTypeNotFound, "Type literal or parameter type could not be resolved."),
        Entry(ReflectionScriptResult.KindDependency, ReflectionScriptResult.CodeExtensionMemberDependencyMissing, "Extension member dependency is missing."),
        Entry(ReflectionScriptResult.KindDependency, ReflectionScriptResult.CodeExtensionMemberDependencyCycle, "Extension member dependency graph contains a cycle."),
        Entry(ReflectionScriptResult.KindDependency, ReflectionScriptResult.CodeExtensionMemberDependencySelf, "Extension member depends on itself."),
        Entry(ReflectionScriptResult.KindDependency, ReflectionScriptResult.CodeExtensionMemberDependencyUnsupported, "Dependency path is not a same-host EM name."),
        Entry(ReflectionScriptResult.KindDependency, ReflectionScriptResult.CodeExtensionMemberDependencyAmbiguous, "Extension member dependency resolves to multiple EMs."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberNotFound, "Extension member was not found."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberImportInvalid, "EM import item is invalid."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberImportNonScript, "EM import item is not ReflectionScript-based."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberImportIncompatibleDataType, "EM import target data type is incompatible."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberImportPrivateConflict, "EM import would replace a private or non-shareable member."),
        Entry(ReflectionScriptResult.KindExtensionMember, ReflectionScriptResult.CodeExtensionMemberImportIncompatibleConflict, "EM import conflicts with an incompatible existing member."),
        Entry(ReflectionScriptResult.KindAppLaunch, ReflectionScriptResult.CodeAppLaunchDenied, "App launch policy denied the request."),
        Entry(ReflectionScriptResult.KindAppLaunch, ReflectionScriptResult.CodeAppLaunchStartError, "App launch was allowed but process start failed."),
        Entry(ReflectionScriptResult.KindControlFlow, ReflectionScriptResult.CodeControlFlowError, "break or continue was used outside a loop."),
        Entry(ReflectionScriptResult.KindUnsupported, ReflectionScriptResult.CodeUnsupportedStatement, "Statement form was recognized but unsupported in this location."),
        Entry(ReflectionScriptResult.KindParse, ReflectionScriptResult.CodeParseError, "Analyzer or parser validation failed."),
        Entry(ReflectionScriptResult.KindParse, ReflectionScriptResult.CodeMethodDefinitionError, "Method definition expression is invalid."),
        Entry(ReflectionScriptResult.KindParse, ReflectionScriptResult.CodePropertyDefinitionError, "Property definition expression is invalid."),
        Entry(ReflectionScriptResult.KindBudget, ReflectionScriptResult.CodeBudgetExceeded, "Execution budget was exceeded."),
        Entry(ReflectionScriptResult.KindThrown, ReflectionScriptResult.CodeThrownError, "Script raised an error with throw."),
        Entry(ReflectionScriptResult.KindRuntime, ReflectionScriptResult.CodeRuntimeError, "Runtime failed outside a more specific category.")
    ];

    [PeerAccessibleDyn]
    public static IReadOnlyList<ReflectionScriptDiagnosticInfo> All => Items;

    [PeerAccessibleDyn]
    public static string[] Codes => Items.Select(item => item.Code).ToArray();

    [PeerAccessibleDyn]
    public static ReflectionScriptDiagnosticInfo Find(string code)
    {
        return Items.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.Ordinal));
    }

    private static ReflectionScriptDiagnosticInfo Entry(string kind, string code, string meaning)
    {
        return new ReflectionScriptDiagnosticInfo(kind, code, meaning);
    }
}
