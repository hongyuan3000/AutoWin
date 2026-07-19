using System;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed class ReflectionScriptError
{
    [PeerAccessibleDyn]
    public string Message { get; init; } = "";

    [PeerAccessibleDyn]
    public string Code { get; init; } = "RS_RUNTIME_ERROR";

    [PeerAccessibleDyn]
    public string Kind { get; init; } = "Runtime";

    [PeerAccessibleDyn]
    public string MemberName { get; init; } = "";

    [PeerAccessibleDyn]
    public string HostId { get; init; } = "";

    [PeerAccessibleDyn]
    public string Location { get; init; } = "";

    [PeerAccessibleDyn]
    public bool IsPolicyDenied { get; init; }

    public static ReflectionScriptError FromResult(ReflectionScriptResult result, DynHost host)
    {
        string message = result?.ErrorMessage ?? "Unknown ReflectionScript error.";
        var classification = ClassifyMessage(message);
        string kind = string.IsNullOrWhiteSpace(result?.ErrorKind) ? classification.Kind : result.ErrorKind;
        string code = string.IsNullOrWhiteSpace(result?.ErrorCode) ? classification.Code : result.ErrorCode;
        string memberName = string.IsNullOrWhiteSpace(result?.ErrorMember) ? classification.MemberName : result.ErrorMember;
        bool isPolicyDenied = classification.IsPolicyDenied
            || string.Equals(kind, "Policy", StringComparison.Ordinal)
            || string.Equals(code, "RS_POLICY_DENIED", StringComparison.Ordinal);

        return new ReflectionScriptError
        {
            Message = classification.Message,
            Code = code,
            Kind = kind,
            MemberName = memberName,
            HostId = host?.HostId.ToString() ?? "",
            Location = result?.ErrorLocation ?? "",
            IsPolicyDenied = isPolicyDenied
        };
    }

    internal static (string Kind, string Code, string MemberName, string Message, bool IsPolicyDenied) ClassifyMessage(string message)
    {
        message ??= "Unknown ReflectionScript error.";
        string kind = "Runtime";
        string code = "RS_RUNTIME_ERROR";
        string memberName = "";
        bool isPolicyDenied = false;
        string displayMessage = message;

        if (message.StartsWith("Access denied:", StringComparison.Ordinal))
        {
            kind = "Policy";
            code = "RS_POLICY_DENIED";
            memberName = ReadValueAfterColon(message);
            isPolicyDenied = true;
        }
        else if (message.StartsWith("Thrown error:", StringComparison.Ordinal))
        {
            kind = "Thrown";
            code = "RS_THROWN_ERROR";
            displayMessage = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Member not found:", StringComparison.Ordinal))
        {
            kind = "Member";
            code = "RS_MEMBER_NOT_FOUND";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Extension member not found:", StringComparison.Ordinal))
        {
            kind = "ExtensionMember";
            code = "RS_EM_NOT_FOUND";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Missing extension member dependency for ", StringComparison.Ordinal))
        {
            kind = "Dependency";
            code = "RS_EM_DEPENDENCY_MISSING";
            memberName = ReadValueAfterPrefixBeforeColon(message, "Missing extension member dependency for ");
        }
        else if (message.StartsWith("Extension member dependency cycle:", StringComparison.Ordinal))
        {
            kind = "Dependency";
            code = "RS_EM_DEPENDENCY_CYCLE";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Extension member depends on itself:", StringComparison.Ordinal))
        {
            kind = "Dependency";
            code = "RS_EM_DEPENDENCY_SELF";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Unsupported dependency path on ", StringComparison.Ordinal))
        {
            kind = "Dependency";
            code = "RS_EM_DEPENDENCY_UNSUPPORTED";
            memberName = ReadValueAfterPrefixBeforeColon(message, "Unsupported dependency path on ");
        }
        else if (message.StartsWith("Member is read-only:", StringComparison.Ordinal)
            || message.StartsWith("Member is not settable:", StringComparison.Ordinal)
            || message.StartsWith("Static member is not writable by ReflectionScript:", StringComparison.Ordinal)
            || message.StartsWith("Indexer is read-only.", StringComparison.Ordinal))
        {
            kind = "Member";
            code = "RS_MEMBER_NOT_WRITABLE";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Invalid host.em call:", StringComparison.Ordinal))
        {
            kind = "Member";
            code = "RS_INVALID_HOST_EM_CALL";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Cannot set member ", StringComparison.Ordinal)
            || message.StartsWith("Cannot set static member ", StringComparison.Ordinal))
        {
            kind = "Member";
            code = "RS_MEMBER_SET_ERROR";
            memberName = message.StartsWith("Cannot set static member ", StringComparison.Ordinal)
                ? ReadValueAfterPrefixBeforeColon(message, "Cannot set static member ")
                : ReadValueAfterPrefixBeforeColon(message, "Cannot set member ");
        }
        else if (message.StartsWith("Function not found:", StringComparison.Ordinal))
        {
            kind = "Function";
            code = "RS_FUNCTION_NOT_FOUND";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Function ", StringComparison.Ordinal)
            && message.Contains(" expects ", StringComparison.Ordinal))
        {
            kind = "Function";
            code = "RS_FUNCTION_ARGUMENT_ERROR";
        }
        else if (message.StartsWith("Recursive local function call is not supported:", StringComparison.Ordinal))
        {
            kind = "Function";
            code = "RS_RECURSIVE_FUNCTION";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Constructor not found:", StringComparison.Ordinal))
        {
            kind = "Constructor";
            code = "RS_CONSTRUCTOR_NOT_FOUND";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Cannot construct ", StringComparison.Ordinal))
        {
            kind = "Constructor";
            code = "RS_CONSTRUCTOR_ERROR";
            memberName = ReadValueAfterPrefixBeforeColon(message, "Cannot construct ");
        }
        else if (message.StartsWith("Cannot invoke member ", StringComparison.Ordinal)
            || message.StartsWith("Cannot invoke static member ", StringComparison.Ordinal))
        {
            if (message.Contains("Argument types do not match member ", StringComparison.Ordinal)
                || message.Contains("Ambiguous overload ", StringComparison.Ordinal)
                || message.Contains("Ambiguous member overload ", StringComparison.Ordinal)
                || message.Contains(": expected ", StringComparison.Ordinal))
            {
                kind = "Argument";
                code = ClassifyArgumentErrorCode(message);
            }
            else
            {
                kind = "Invocation";
                code = "RS_INVOCATION_ERROR";
            }

            memberName = message.StartsWith("Cannot invoke static member ", StringComparison.Ordinal)
                ? ReadValueAfterPrefixBeforeColon(message, "Cannot invoke static member ")
                : ReadValueAfterPrefixBeforeColon(message, "Cannot invoke member ");
        }
        else if (message.StartsWith("Cannot cast ", StringComparison.Ordinal)
            || message.StartsWith("cast ", StringComparison.Ordinal))
        {
            kind = "Conversion";
            code = "RS_CONVERSION_ERROR";
        }
        else if (message.StartsWith("sleep expects ", StringComparison.Ordinal)
            || message.StartsWith("cast expects ", StringComparison.Ordinal)
            || message.StartsWith("cast first argument must ", StringComparison.Ordinal)
            || message.StartsWith("emOptions expects ", StringComparison.Ordinal)
            || message.StartsWith("Argument types do not match member ", StringComparison.Ordinal)
            || message.StartsWith("Ambiguous overload", StringComparison.Ordinal)
            || message.StartsWith("Ambiguous member overload", StringComparison.Ordinal)
            || message.Contains(": expected ", StringComparison.Ordinal)
            || (!message.StartsWith("Indexer ", StringComparison.Ordinal)
                && message.Contains(" expects ", StringComparison.Ordinal)))
        {
            kind = "Argument";
            code = ClassifyArgumentErrorCode(message);
        }
        else if (message.StartsWith("Indexer ", StringComparison.Ordinal)
            || message.StartsWith("Indexed target ", StringComparison.Ordinal)
            || message.StartsWith("Cannot get indexer:", StringComparison.Ordinal)
            || message.StartsWith("Cannot set indexer:", StringComparison.Ordinal)
            || message.StartsWith("Ambiguous indexer.", StringComparison.Ordinal))
        {
            kind = "Indexer";
            code = "RS_INDEXER_ERROR";
        }
        else if (message.StartsWith("Execution instruction budget exceeded:", StringComparison.Ordinal)
            || message.StartsWith("Execution time budget exceeded:", StringComparison.Ordinal))
        {
            kind = "Budget";
            code = "RS_BUDGET_EXCEEDED";
        }
        else if (message.StartsWith("Expression is not enumerable:", StringComparison.Ordinal))
        {
            kind = "Type";
            code = "RS_NOT_ENUMERABLE";
        }
        else if (message.StartsWith("Type not found:", StringComparison.Ordinal))
        {
            kind = "Type";
            code = "RS_TYPE_NOT_FOUND";
            memberName = ReadValueAfterColon(message);
        }
        else if (message.StartsWith("Boolean negation requires ", StringComparison.Ordinal)
            || message.StartsWith("Operator requires ", StringComparison.Ordinal)
            || message.StartsWith("Return expression is required.", StringComparison.Ordinal)
            || message.StartsWith("Expression is required.", StringComparison.Ordinal)
            || message.StartsWith("Array literal is incomplete.", StringComparison.Ordinal)
            || message.StartsWith("Member path is required after '.'", StringComparison.Ordinal))
        {
            kind = "Expression";
            code = "RS_EXPRESSION_ERROR";
        }
        else if (message.StartsWith("break can only ", StringComparison.Ordinal)
            || message.StartsWith("continue can only ", StringComparison.Ordinal))
        {
            kind = "ControlFlow";
            code = "RS_CONTROL_FLOW_ERROR";
        }
        else if (message.StartsWith("Function declarations are only supported ", StringComparison.Ordinal))
        {
            kind = "Unsupported";
            code = "RS_UNSUPPORTED_STATEMENT";
        }
        else if (message.Contains("Duplicate local function:", StringComparison.Ordinal)
            || message.Contains("Function name is required.", StringComparison.Ordinal)
            || message.Contains("Function parameter list ", StringComparison.Ordinal)
            || message.Contains("Function body ", StringComparison.Ordinal)
            || message.Contains("Invalid parameter name ", StringComparison.Ordinal)
            || message.Contains("Duplicate parameter ", StringComparison.Ordinal)
            || message.Contains("Parameter type not found ", StringComparison.Ordinal))
        {
            kind = "Parse";
            code = "RS_PARSE_ERROR";
        }
        else if (message.StartsWith("Arithmetic operator requires numeric operands:", StringComparison.Ordinal)
            || message.StartsWith("Arithmetic error:", StringComparison.Ordinal)
            || message.StartsWith("Division by zero.", StringComparison.Ordinal))
        {
            kind = "Arithmetic";
            code = "RS_ARITHMETIC_ERROR";
        }

        return (kind, code, memberName, displayMessage, isPolicyDenied);
    }

    [PeerAccessibleDyn]
    public override string ToString()
    {
        return this.Message;
    }

    private static string ReadValueAfterColon(string message)
    {
        int index = message.IndexOf(':');
        return index >= 0 && index + 1 < message.Length
            ? message[(index + 1)..].Trim()
            : "";
    }

    private static string ReadValueAfterPrefixBeforeColon(string message, string prefix)
    {
        if (message?.StartsWith(prefix, StringComparison.Ordinal) != true)
        {
            return "";
        }

        int start = prefix.Length;
        int end = message.IndexOf(':', start);
        if (end < 0)
        {
            end = message.Length;
        }

        return message[start..end].Trim();
    }

    private static string ClassifyArgumentErrorCode(string message)
    {
        if (message?.StartsWith("Ambiguous overload", StringComparison.Ordinal) == true
            || message?.StartsWith("Ambiguous member overload", StringComparison.Ordinal) == true
            || message?.Contains("Ambiguous overload ", StringComparison.Ordinal) == true
            || message?.Contains("Ambiguous member overload ", StringComparison.Ordinal) == true)
        {
            return ReflectionScriptResult.CodeAmbiguousOverload;
        }

        if (message?.StartsWith("Argument count mismatch", StringComparison.Ordinal) == true
            || message?.Contains(": expected ", StringComparison.Ordinal) == true
            || (message?.StartsWith("Function ", StringComparison.Ordinal) == true
                && message.Contains(" expects ", StringComparison.Ordinal)))
        {
            return ReflectionScriptResult.CodeArgumentCountError;
        }

        if (message?.StartsWith("Argument types do not match member ", StringComparison.Ordinal) == true
            || message?.Contains("Argument types do not match member ", StringComparison.Ordinal) == true)
        {
            return ReflectionScriptResult.CodeOverloadNotFound;
        }

        return ReflectionScriptResult.CodeArgumentError;
    }
}
