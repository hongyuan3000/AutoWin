using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.ReflectionScript;

public static class ReflectionScriptTypeCatalog
{
    private static readonly (string Alias, Type Type)[] TypeAliases =
    [
        ("bool", typeof(bool)),
        ("byte", typeof(byte)),
        ("char", typeof(char)),
        ("DateTime", typeof(DateTime)),
        ("decimal", typeof(decimal)),
        ("double", typeof(double)),
        ("float", typeof(float)),
        ("ArrayList", typeof(System.Collections.ArrayList)),
        ("Hashtable", typeof(System.Collections.Hashtable)),
        ("int", typeof(int)),
        ("long", typeof(long)),
        ("object", typeof(object)),
        ("short", typeof(short)),
        ("sbyte", typeof(sbyte)),
        ("string", typeof(string)),
        ("uint", typeof(uint)),
        ("ulong", typeof(ulong)),
        ("ushort", typeof(ushort))
    ];

    private static readonly (string Alias, Type GenericTypeDefinition)[] GenericTypeAliases =
    [
        ("Dictionary", typeof(Dictionary<,>)),
        ("HashSet", typeof(HashSet<>)),
        ("List", typeof(List<>)),
        ("Queue", typeof(Queue<>)),
        ("Stack", typeof(Stack<>))
    ];

    public static IEnumerable<(string Alias, Type Type)> Aliases => TypeAliases;

    public static IEnumerable<(string Alias, Type GenericTypeDefinition)> GenericAliases => GenericTypeAliases;

    public static IReadOnlyList<(string Name, Type Type)> GetLoadableTypeNames()
    {
        Type[] types = RuntimeAssemblyCatalog.GetLoadableTypes()
            .Where(type => type.IsVisible && !type.ContainsGenericParameters)
            .Distinct()
            .ToArray();
        Dictionary<string, int> simpleNameCounts = types
            .GroupBy(type => type.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        List<(string Name, Type Type)> names = [];
        foreach (Type type in types.OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (simpleNameCounts[type.Name] == 1)
            {
                names.Add((type.Name, type));
            }

            string fullName = type.FullName ?? type.Name;
            if (!string.Equals(fullName, type.Name, StringComparison.Ordinal))
            {
                names.Add((fullName, type));
            }
        }

        return names
            .DistinctBy(item => item.Name, StringComparer.Ordinal)
            .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool TryResolveTypeName(string typeName, out Type type)
    {
        typeName = typeName?.Trim();
        if (typeName?.StartsWith('{') == true && typeName.EndsWith('}'))
        {
            typeName = typeName[1..^1].Trim();
        }

        if (TryResolveArrayType(typeName, out type))
        {
            return true;
        }

        type = TypeAliases.FirstOrDefault(alias =>
            string.Equals(alias.Alias, typeName, StringComparison.Ordinal)).Type;
        if (type is not null)
        {
            return true;
        }

        if (TryResolveGenericAlias(typeName, out type))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(typeName) && !typeName.Contains('.'))
        {
            IReadOnlyList<Type> matches = RuntimeAssemblyCatalog.FindTypesBySimpleName(typeName);
            type = matches.Count == 1 ? matches[0] : null;
            return type is not null;
        }

        type = RuntimeAssemblyCatalog.FindType(typeName)
            ?? Type.GetType(typeName, throwOnError: false);
        return type is not null;
    }

    private static bool TryResolveArrayType(string typeName, out Type type)
    {
        type = null;
        if (string.IsNullOrWhiteSpace(typeName) || !typeName.EndsWith("[]", StringComparison.Ordinal))
        {
            return false;
        }

        string elementTypeName = typeName[..^2].Trim();
        if (!TryResolveTypeName(elementTypeName, out Type elementType))
        {
            return false;
        }

        type = elementType.MakeArrayType();
        return true;
    }

    private static bool TryResolveGenericAlias(string typeName, out Type type)
    {
        type = null;
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return false;
        }

        int openIndex = FindTopLevelGenericOpen(typeName);
        if (openIndex <= 0 || !typeName.EndsWith('>'))
        {
            return false;
        }

        string aliasName = typeName[..openIndex].Trim();
        Type genericTypeDefinition = GenericTypeAliases.FirstOrDefault(alias =>
            string.Equals(alias.Alias, aliasName, StringComparison.Ordinal)).GenericTypeDefinition;
        if (genericTypeDefinition is null)
        {
            return false;
        }

        string argsText = typeName[(openIndex + 1)..^1];
        string[] argNames = SplitGenericArguments(argsText);
        Type[] argTypes = new Type[argNames.Length];
        for (int i = 0; i < argNames.Length; i++)
        {
            if (!TryResolveTypeName(argNames[i], out argTypes[i]))
            {
                return false;
            }
        }

        if (genericTypeDefinition.GetGenericArguments().Length != argTypes.Length)
        {
            return false;
        }

        type = genericTypeDefinition.MakeGenericType(argTypes);
        return true;
    }

    private static int FindTopLevelGenericOpen(string text)
    {
        int level = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '<')
            {
                if (level == 0)
                {
                    return i;
                }

                level++;
            }
            else if (c == '>')
            {
                level--;
            }
        }

        return -1;
    }

    private static string[] SplitGenericArguments(string argsText)
    {
        List<string> args = new();
        int level = 0;
        int start = 0;
        for (int i = 0; i < argsText.Length; i++)
        {
            char c = argsText[i];
            if (c == '<')
            {
                level++;
            }
            else if (c == '>')
            {
                level--;
            }
            else if (c == ',' && level == 0)
            {
                AddArg(i);
                start = i + 1;
            }
        }

        AddArg(argsText.Length);
        return args.ToArray();

        void AddArg(int end)
        {
            string arg = argsText[start..end].Trim();
            if (arg.Length > 0)
            {
                args.Add(arg);
            }
        }
    }
}
