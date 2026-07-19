using System.Collections.Generic;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptLanguageHintProvider
{
    public static IEnumerable<ReflectionScriptHint> GetLanguageHints()
    {
        yield return new ReflectionScriptHint("return ", "keyword", "return : return value");
        yield return new ReflectionScriptHint("throw ", "keyword", "throw : raise catchable runtime error");
        yield return CreateSnippetHint(
            "if condition {\r\n    \r\n}",
            "keyword snippet",
            "if condition { ... }",
            "if ".Length);
        yield return CreateSnippetHint(
            "else {\r\n    \r\n}",
            "keyword snippet",
            "else { ... }",
            "else {\r\n    ".Length);
        yield return CreateSnippetHint(
            "foreach item in expression {\r\n    \r\n}",
            "keyword snippet",
            "foreach item in expression { ... }",
            "foreach ".Length);
        yield return CreateSnippetHint(
            "while condition {\r\n    \r\n}",
            "keyword snippet",
            "while condition { ... }",
            "while ".Length);
        yield return CreateSnippetHint(
            "for i = 0; i < 10; i = i + 1 {\r\n    \r\n}",
            "keyword snippet",
            "for initializer; condition; updater { ... }",
            "for i = 0; i < 10; i = i + 1 {\r\n    ".Length);
        yield return CreateSnippetHint(
            "try {\r\n    \r\n} catch error {\r\n    \r\n}",
            "keyword snippet",
            "try { ... } catch error { ... }",
            "try {\r\n    ".Length);
        yield return CreateSnippetHint(
            "try {\r\n    \r\n} catch error {\r\n    print(error.Kind, error.Code, error.Message)\r\n} finally {\r\n    \r\n}",
            "keyword snippet",
            "try { ... } catch error { ... } finally { ... }",
            "try {\r\n    ".Length);
        yield return CreateSnippetHint(
            "try {\r\n    \r\n} finally {\r\n    \r\n}",
            "keyword snippet",
            "try { ... } finally { ... }",
            "try {\r\n    ".Length);
        yield return new ReflectionScriptHint("break", "keyword", "exit current loop");
        yield return new ReflectionScriptHint("continue", "keyword", "continue current loop");
        yield return CreateSnippetHint(
            "function name(parameters) {\r\n    \r\n}",
            "keyword snippet",
            "function name(parameters) { ... }",
            "function ".Length);
        yield return CreateSnippetHint(
            "function name(arg: {Type}) {\r\n    \r\n}",
            "keyword snippet",
            "function name(arg: {Type}) { ... }",
            "function ".Length);
        yield return CreateSnippetHint(
            "get {\r\n    return expression\r\n}\r\n\r\nset value {\r\n    \r\n}",
            "property snippet",
            "get { ... } set value { ... }",
            "get {\r\n    return ".Length);
        yield return CreateSnippetHint(
            "property {\r\n    get {\r\n        return expression\r\n    }\r\n\r\n    set value {\r\n        \r\n    }\r\n}",
            "property definition snippet",
            "property { get { ... } set value { ... } }",
            "property {\r\n    get {\r\n        return ".Length);
        yield return CreateSnippetHint(
            "method(arg: {Type}) {\r\n    return expression\r\n}",
            "method definition snippet",
            "method(arg: {Type}) { ... }",
            "method(arg: {Type}) {\r\n    return ".Length);
        yield return CreateSnippetHint(
            "options = emOptions()\r\noptions.ArgDefaultValues = [\"!\"]\r\nm = method(prefix: {string}, suffix: {string}) {\r\n    return prefix + suffix\r\n}\r\nhost.em.AddMethod(\"DynamicGreeting\", m, {string}, options)",
            "EM method snippet",
            "host.em.AddMethod with defaults",
            "options = emOptions()\r\noptions.ArgDefaultValues = [\"!\"]\r\nm = method(prefix: {string}, suffix: {string}) {\r\n    return ".Length);
        yield return new ReflectionScriptHint("new ", "keyword", "new {Type}(args)");
        yield return new ReflectionScriptHint("and", "operator", "logical and");
        yield return new ReflectionScriptHint("or", "operator", "logical or");
        yield return new ReflectionScriptHint("true", "literal", "Boolean true");
        yield return new ReflectionScriptHint("false", "literal", "Boolean false");
        yield return new ReflectionScriptHint("null", "literal", "null value");
        yield return new ReflectionScriptHint(
            "sleep()",
            "built-in function",
            "sleep(milliseconds)",
            "sleep(".Length,
            matchText: "sleep()");
        yield return new ReflectionScriptHint(
            "print()",
            "built-in function",
            "print(value1, value2, ...)",
            "print(".Length,
            matchText: "print()");
        yield return new ReflectionScriptHint(
            "cast({int}, )",
            "built-in function",
            "cast({Type}, value) : convert value to target type",
            "cast({int}, ".Length,
            matchText: "cast()");
        yield return new ReflectionScriptHint(
            "emOptions()",
            "built-in function",
            "emOptions() : EM creation options",
            "emOptions(".Length,
            matchText: "emOptions()");
    }

    private static ReflectionScriptHint CreateSnippetHint(string insertText, string description, string displayText, int caretOffset)
    {
        return new ReflectionScriptHint(
            insertText,
            description,
            displayText,
            caretOffset,
            matchText: displayText);
    }
}
