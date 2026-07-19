using Microsoft.VisualBasic;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace AutoWin.ExtensionMethods;
public static class TypeExt
{
    public static Type GetSharedBaseType(this Type type1, Type type2)
    {
        if (type1 == null && type2 == null) return typeof(object);
        if (type1 == null) return type2;
        if (type2 == null) return type1;
        while (!type1.IsAssignableFrom(type2))
        {
            type1 = type1.BaseType;
        }
        return type1;
    }
    public static IList ToListOfSharedBaseType(this IEnumerable objects)
    {
        Type baseBype = null;
        foreach (object obj in objects)
        {
            Type type = obj?.GetType();
            baseBype = GetSharedBaseType(baseBype, type);
        }
        IList list = Activator.CreateInstance(typeof(List<>).MakeGenericType(baseBype)) as IList;
        foreach (object obj in objects)
        {
            list.Add(obj);
        }
        return list;
    }
    public static string GetGenericArgumentExtendedName(this Type t1)
    {
        if (t1.IsGenericType)
        {
            var genericArgNames = new List<string>();
            foreach (Type t2 in t1.GetGenericArguments())
                genericArgNames.Add(t2.GetGenericArgumentExtendedName());
            return t1.Name + "(" + Strings.Join(genericArgNames.ToArray(), ",") + ")";
        }
        else
        {
            return t1.Name;
        }
    }
    public static bool IsOpenTypeOf(this Type openType, Type closedType, Dictionary<Type, Type> genericParameterMap = null)
    {
        if (openType.IsGenericParameter)
        {
            if (genericParameterMap != null) genericParameterMap[openType]=closedType;
            return true;
        }
        if (!closedType.IsGenericType || !openType.IsGenericType) { return closedType == openType; }
        if (closedType.IsArray != openType.IsArray) return false;
        if (closedType.IsArray && openType.IsArray)
        {
            closedType = closedType.GetElementType();
            openType = openType.GetElementType();
        }
        if (closedType.GetGenericTypeDefinition() != openType.GetGenericTypeDefinition()) { return false; }
        Type[] closedArgs = closedType.GetGenericArguments();
        Type[] openArgs = openType.GetGenericArguments();
        if (closedArgs.Length != openArgs.Length) { return false; }
        for (int i = 0; i < closedArgs.Length; i++)
        {
            if (!IsOpenTypeOf( openArgs[i], closedArgs[i], genericParameterMap)) { return false; }
        }
        return true;
    }

    public static bool IsTypeOrDefOf(this Type openType, Type closedType, Dictionary<Type, Type> genericParameterMap = null)
    {
        //the outer type can be assigned instead of must be same.
        if (openType.IsGenericParameter)
        {
            if (genericParameterMap != null) genericParameterMap[openType] = closedType;
            return true;
        }
        if (!closedType.IsGenericType || !openType.IsGenericType) { return openType.IsAssignableFrom(closedType); }
        if (closedType.IsArray != openType.IsArray) return false;
        if (closedType.IsArray && openType.IsArray)
        {
            closedType = closedType.GetElementType();
            openType = openType.GetElementType();
        }
        Type[] closedArgs = closedType.GetGenericArguments();
        Type[] openArgs = openType.GetGenericArguments();
        if (closedArgs.Length != openArgs.Length) return false;
        if (!(openType == closedType))
        {
            Type closedOpenType = openType.GetGenericTypeDefinition().MakeGenericType(closedArgs);
            if (!closedOpenType.IsAssignableFrom(closedType)) return false;
        } 
        for (int i = 0; i < closedArgs.Length; i++)
        {
            if (!IsOpenTypeOf(openArgs[i], closedArgs[i], genericParameterMap)) return false;
        }
        return true;

        //while (closedType != null)
        //{
        //}
        //return false;
    }
    public static bool IsAssignableTypeOrDefOf(this Type openType, Type closedType, Dictionary<Type, Type> genericParameterMap = null)
    {
        //the outer type or its base type can be assigned instead of must be same.
        if (openType.IsGenericParameter)
        {
            if (genericParameterMap != null) genericParameterMap[openType] = closedType;
            return true;
        }
        while (closedType != null)
        {
            if (closedType.IsArray != openType.IsArray) goto next;
            if (closedType.IsArray && openType.IsArray)
            {
                closedType = closedType.GetElementType();
                openType = openType.GetElementType();
            }
            if (!closedType.IsGenericType || !openType.IsGenericType)
            {
                if (openType.IsGenericParameter)
                {
                    if (genericParameterMap != null) genericParameterMap[openType] = closedType;
                    return true;
                } else
                {
                    if (openType.IsAssignableFrom(closedType)) return true; else goto next;
                }
            }
            Type[] closedArgs = closedType.GetGenericArguments();
            Type[] openArgs = openType.GetGenericArguments();
            if (closedArgs.Length != openArgs.Length) goto next;
            if (!(openType == closedType))
            {
                Type closedOpenType;
                try
                {
                    closedOpenType = openType.GetGenericTypeDefinition().MakeGenericType(closedArgs);
                }
                catch (Exception)
                {
                    goto next;
                }
                 
                if (!closedOpenType.IsAssignableFrom(closedType)) goto next;
            }
            for (int i = 0; i < closedArgs.Length; i++)
            {
                if (!IsOpenTypeOf(openArgs[i], closedArgs[i], genericParameterMap)) goto next;
            }
            return true;
next:
            closedType=closedType.BaseType;
        }
        return false;
    }

    //public static bool IsTypeConstructible(this Type targetType, List<Type> typeList)
    //{
    //    // Base case: The type is directly in the list
    //    if (typeList.Contains(targetType))
    //        return true;

    //    // Check if the type is an array type
    //    if (targetType.IsArray)
    //        return IsTypeConstructible(targetType.GetElementType(), typeList);

    //    // Check if the type is a generic type
    //    if (targetType.IsGenericType)
    //    {
    //        var genericDefinition = targetType.GetGenericTypeDefinition();
    //        if (typeList.Contains(genericDefinition))
    //        {
    //            // Ensure all generic arguments are constructible
    //            return targetType.GetGenericArguments()
    //                .All(arg => IsTypeConstructible(arg, typeList));
    //        }
    //    }

    //    // Not constructible from the given types
    //    return false;
    //}


    //public static HashSet<Type> GetAllDependentTypes(this Type type)
    //{
    //    var result = new HashSet<Type>();
    //    collectTypes(type, result);
    //    return result;
    //}

    //private static void collectTypes(Type type, HashSet<Type> collectedTypes)
    //{
    //    if (type == null || collectedTypes.Contains(type))
    //    {
    //        return;
    //    }

    //    // Handle arrays
    //    if (type.IsArray)
    //    {
    //        collectTypes(type.GetElementType(), collectedTypes);
    //        return;
    //    }

    //    // Handle generic types
    //    if (type.IsGenericType)
    //    {
    //        // Include the generic type definition
    //        collectTypes(type.GetGenericTypeDefinition(), collectedTypes);

    //        // Recursively handle generic type arguments
    //        foreach (var arg in type.GetGenericArguments())
    //        {
    //            collectTypes(arg, collectedTypes);
    //        }
    //        return;
    //    } else
    //    {
    //        // Add the current type to the set
    //        collectedTypes.Add(type);
    //    }

    //    // For other types, you might also want to inspect base types, interfaces, etc., if relevant
    //}

    //// Function to find the corresponding method in the constructed or derived type
    //public static MethodInfo GetCorrespondingMethod(this Type constructedType, MethodInfo methodInDefinition, BindingFlags bindingFlags )
    //{
    //    // Traverse the type hierarchy to find the method
    //    while (constructedType != null)
    //    {
    //        // Get all methods in the current type
    //        MethodInfo[] methods = constructedType.GetMethods(bindingFlags);

    //        foreach (var method in methods)
    //        {
    //            // Compare the method name, generic method status, and parameters for matching
    //            if (method.Name == methodInDefinition.Name
    //                && method.IsGenericMethod == methodInDefinition.IsGenericMethod
    //                && ParametersMatch(method, methodInDefinition, constructedType))
    //            {
    //                return method;
    //            }
    //        }

    //        // If the method is not found, move up the hierarchy to the base type
    //        constructedType = constructedType.BaseType;
    //    }

    //    // Return null if no matching method is found
    //    return null;
    //}

    //// Helper function to match the parameters of the methods, resolving generic parameters
    //static bool ParametersMatch(MethodInfo constructedMethod, MethodInfo genericMethod, Type constructedType)
    //{
    //    var constructedParams = constructedMethod.GetParameters();
    //    var genericParams = genericMethod.GetParameters();

    //    if (constructedParams.Length != genericParams.Length)
    //    {
    //        return false;
    //    }

    //    // If the constructed type is generic, get the class-level generic arguments
    //    Type[] classGenericArguments = constructedType.IsGenericType ? constructedType.GetGenericArguments() : null;

    //    // If the generic method is present, get the method-level generic arguments
    //    Type[] methodGenericArguments = genericMethod.IsGenericMethod ? genericMethod.GetGenericArguments() : null;

    //    for (int i = 0; i < constructedParams.Length; i++)
    //    {
    //        Type constructedParamType = constructedParams[i].ParameterType;
    //        Type genericParamType = genericParams[i].ParameterType;

    //        // Resolve class-level generic parameters if applicable
    //        if (genericParamType.IsGenericParameter && classGenericArguments != null && genericParamType.DeclaringMethod == null)
    //        {
    //            int position = genericParamType.GenericParameterPosition;
    //            genericParamType = classGenericArguments[position];
    //        }

    //        // Resolve method-level generic parameters if applicable
    //        if (genericParamType.IsGenericParameter && methodGenericArguments != null && genericParamType.DeclaringMethod != null)
    //        {
    //            int position = genericParamType.GenericParameterPosition;
    //            genericParamType = methodGenericArguments[position];
    //        }

    //        // Compare the resolved parameter types
    //        if (constructedParamType != genericParamType)
    //        {
    //            return false;
    //        }
    //    }

    //    return true;
    //}


    //public static Type ReconstructType(this Type type, Dictionary<Type, Type> typeMapping)
    //{
    //    if (!type.IsGenericType)
    //    {
    //        if (typeMapping.TryGetValue(type, out Type mappedType)) return mappedType;
    //        return type;
    //    }
    //    if (type.IsGenericTypeDefinition)
    //    {
    //        Type[] gdefArgs = type.GetGenericArguments();
    //        for (int i = 0; i < gdefArgs.Length; i++)
    //        {
    //            if (typeMapping.TryGetValue(gdefArgs[i], out Type mappedType)) gdefArgs[i] = mappedType;
    //        }
    //        return type.MakeGenericType(gdefArgs);
    //    }
    //    Type typeDef= type.GetGenericTypeDefinition();
    //    Type[] gargs=type.GetGenericArguments();
    //    for (int i = 0; i < gargs.Length; i++)
    //    {
    //        gargs[i]=ReconstructType(gargs[i], typeMapping);
    //    }
    //    return typeDef.MakeGenericType(gargs);
    //}

    //// Function to find the corresponding constructor in the constructed or derived type
    //public static ConstructorInfo GetCorrespondingConstructor(this Type constructedType, ConstructorInfo constructorInDefinition, BindingFlags bindingFlags)
    //{
    //    // Traverse the type hierarchy to find the constructor
    //    while (constructedType != null)
    //    {
    //        // Get all constructors in the current type
    //        ConstructorInfo[] constructors = constructedType.GetConstructors(bindingFlags);

    //        foreach (var constructor in constructors)
    //        {
    //            // Compare the constructor parameters for matching
    //            if (ConstructorParametersMatch(constructor, constructorInDefinition, constructedType))
    //            {
    //                return constructor;
    //            }
    //        }

    //        // If the constructor is not found, move up the hierarchy to the base type
    //        constructedType = constructedType.BaseType;
    //    }

    //    // Return null if no matching constructor is found
    //    return null;
    //}

    //// Helper function to match the parameters of the constructors, resolving generic parameters
    //static bool ConstructorParametersMatch(ConstructorInfo constructedConstructor, ConstructorInfo genericConstructor, Type constructedType)
    //{
    //    var constructedParams = constructedConstructor.GetParameters();
    //    var genericParams = genericConstructor.GetParameters();

    //    if (constructedParams.Length != genericParams.Length)
    //    {
    //        return false;
    //    }

    //    // If the constructed type is generic, get the class-level generic arguments
    //    Type[] classGenericArguments = constructedType.IsGenericType ? constructedType.GetGenericArguments() : null;

    //    for (int i = 0; i < constructedParams.Length; i++)
    //    {
    //        Type constructedParamType = constructedParams[i].ParameterType;
    //        Type genericParamType = genericParams[i].ParameterType;

    //        // Resolve class-level generic parameters if applicable
    //        if (genericParamType.IsGenericParameter && classGenericArguments != null)
    //        {
    //            int position = genericParamType.GenericParameterPosition;
    //            genericParamType = classGenericArguments[position];
    //        }

    //        // Compare the resolved parameter types
    //        if (constructedParamType != genericParamType)
    //        {
    //            return false;
    //        }
    //    }

    //    return true;
    //}

}
