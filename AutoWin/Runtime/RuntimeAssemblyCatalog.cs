using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace AutoWin;

public sealed record RuntimeAssemblyLoadResult(string AssemblyPath, Assembly Assembly, string ErrorMessage)
{
    public bool Success => Assembly is not null && string.IsNullOrEmpty(ErrorMessage);
}

/// <summary>
/// Central runtime catalog for assemblies and loadable types. This keeps type discovery
/// consistent across scripting, instance creation, and future plugin loading features.
/// </summary>
public static class RuntimeAssemblyCatalog
{
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, Assembly> LoadedAssembliesByPath = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Type> TypesByLookupName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<Type, IReadOnlyList<Type>> ConcreteAssignableTypesByBaseType = new();

    public static IReadOnlyList<Assembly> GetAssemblies()
    {
        lock (SyncRoot)
        {
            List<Assembly> assemblies = new(AppDomain.CurrentDomain.GetAssemblies());
            foreach (Assembly assembly in LoadedAssembliesByPath.Values)
            {
                if (!assemblies.Contains(assembly))
                {
                    assemblies.Add(assembly);
                }
            }

            return assemblies;
        }
    }

    public static Assembly LoadAssembly(string path)
    {
        RuntimeAssemblyLoadResult result = TryLoadAssembly(path);
        if (result.Success)
        {
            return result.Assembly;
        }

        throw new InvalidOperationException(result.ErrorMessage);
    }

    public static RuntimeAssemblyLoadResult TryLoadAssembly(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return new RuntimeAssemblyLoadResult(path ?? "", null, "Assembly path is required.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            return new RuntimeAssemblyLoadResult(path, null, ex.Message);
        }

        if (!File.Exists(fullPath))
        {
            return new RuntimeAssemblyLoadResult(fullPath, null, "Assembly file does not exist.");
        }

        try
        {
            lock (SyncRoot)
            {
                if (LoadedAssembliesByPath.TryGetValue(fullPath, out Assembly cachedAssembly))
                {
                    return new RuntimeAssemblyLoadResult(fullPath, cachedAssembly, "");
                }

                AssemblyName selectedAssemblyName = AssemblyName.GetAssemblyName(fullPath);
                Assembly existingAssemblyByName = FindLoadedAssemblyByName(selectedAssemblyName);
                if (existingAssemblyByName is not null)
                {
                    RegisterLoadedAssembly(fullPath, existingAssemblyByName);
                    LoadAdjacentReferencedAssemblies(existingAssemblyByName, Path.GetDirectoryName(fullPath));
                    return new RuntimeAssemblyLoadResult(fullPath, existingAssemblyByName, "");
                }

                Assembly existingAssembly = FindLoadedAssemblyByPath(fullPath);
                if (existingAssembly is not null)
                {
                    RegisterLoadedAssembly(fullPath, existingAssembly);
                    LoadAdjacentReferencedAssemblies(existingAssembly, Path.GetDirectoryName(fullPath));
                    return new RuntimeAssemblyLoadResult(fullPath, existingAssembly, "");
                }

                Assembly loadedAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(fullPath);
                RegisterLoadedAssembly(fullPath, loadedAssembly);
                LoadAdjacentReferencedAssemblies(loadedAssembly, Path.GetDirectoryName(fullPath));
                return new RuntimeAssemblyLoadResult(fullPath, loadedAssembly, "");
            }
        }
        catch (Exception ex)
        {
            return new RuntimeAssemblyLoadResult(fullPath, null, ex.Message);
        }
    }

    public static IReadOnlyList<Type> GetLoadableTypes()
    {
        return GetAssemblies()
            .SelectMany(GetLoadableTypes)
            .Distinct()
            .ToArray();
    }

    public static IReadOnlyList<Type> GetLoadableTypes(Assembly assembly)
    {
        if (assembly is null)
        {
            return Array.Empty<Type>();
        }

        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(type => type is not null).ToArray();
        }
    }

    public static Type FindType(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string lookupName = name.Trim();
        lock (SyncRoot)
        {
            if (TypesByLookupName.TryGetValue(lookupName, out Type cachedType))
            {
                return cachedType;
            }

            Type type = FindTypeWithoutCache(lookupName);
            TypesByLookupName[lookupName] = type;
            return type;
        }
    }

    public static IReadOnlyList<Type> FindTypesBySimpleName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Array.Empty<Type>();
        }

        string lookupName = name.Trim();
        return GetLoadableTypes()
            .Where(type => string.Equals(type.Name, lookupName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<Type> FindConcreteAssignableTypes(Type baseType)
    {
        if (baseType is null)
        {
            return Array.Empty<Type>();
        }

        lock (SyncRoot)
        {
            if (ConcreteAssignableTypesByBaseType.TryGetValue(baseType, out IReadOnlyList<Type> cachedTypes))
            {
                return cachedTypes;
            }

            IReadOnlyList<Type> types = GetLoadableTypes()
                .Where(type => IsConcreteAssignableType(type, baseType))
                .OrderBy(type => type.FullName ?? type.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            ConcreteAssignableTypesByBaseType[baseType] = types;
            return types;
        }
    }

    private static Assembly FindLoadedAssemblyByPath(string fullPath)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                if (!string.IsNullOrEmpty(assembly.Location) &&
                    string.Equals(Path.GetFullPath(assembly.Location), fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    return assembly;
                }
            }
            catch (NotSupportedException)
            {
            }
        }

        return null;
    }

    private static Assembly FindLoadedAssemblyByName(AssemblyName assemblyName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            AssemblyName loadedName = assembly.GetName();
            if (string.Equals(loadedName.Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase))
            {
                return assembly;
            }
        }

        return null;
    }

    private static void LoadAdjacentReferencedAssemblies(Assembly assembly, string directory)
    {
        if (assembly is null || string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
        {
            if (FindLoadedAssemblyByName(reference) is not null)
            {
                continue;
            }

            string candidatePath = Path.Combine(directory, reference.Name + ".dll");
            if (!File.Exists(candidatePath))
            {
                continue;
            }

            string fullCandidatePath = Path.GetFullPath(candidatePath);
            if (LoadedAssembliesByPath.ContainsKey(fullCandidatePath))
            {
                continue;
            }

            Assembly dependency = AssemblyLoadContext.Default.LoadFromAssemblyPath(fullCandidatePath);
            RegisterLoadedAssembly(fullCandidatePath, dependency);
            LoadAdjacentReferencedAssemblies(dependency, Path.GetDirectoryName(fullCandidatePath));
        }
    }

    private static void RegisterLoadedAssembly(string fullPath, Assembly assembly)
    {
        LoadedAssembliesByPath[fullPath] = assembly;
        ClearTypeCaches();
    }

    private static void ClearTypeCaches()
    {
        TypesByLookupName.Clear();
        ConcreteAssignableTypesByBaseType.Clear();
    }

    private static Type FindTypeWithoutCache(string name)
    {
        StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        if (name.Contains("."))
        {
            return GetLoadableTypes().FirstOrDefault(type =>
                string.Equals(type.FullName, name, comparison) ||
                (type.FullName?.EndsWith("." + name, comparison) ?? false));
        }

        return GetLoadableTypes().FirstOrDefault(type => string.Equals(type.Name, name, comparison));
    }

    private static bool IsConcreteAssignableType(Type type, Type baseType)
    {
        if (type is null)
        {
            return false;
        }

        if (!baseType.IsAssignableFrom(type))
        {
            return false;
        }

        if (type.IsInterface || type.IsAbstract || type.ContainsGenericParameters)
        {
            return false;
        }

        return type.IsVisible && !IsCompilerGeneratedOrSpecialName(type);
    }

    private static bool IsCompilerGeneratedOrSpecialName(Type type)
    {
        return type.IsSpecialName
            || type.Name.Contains('<', StringComparison.Ordinal)
            || type.FullName?.Contains("<>", StringComparison.Ordinal) == true
            || type.GetCustomAttribute<CompilerGeneratedAttribute>() is not null;
    }
}
