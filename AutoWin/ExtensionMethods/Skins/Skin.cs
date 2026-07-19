using AutoWin.ExtensionMethods;
using System;
using System.Collections.Generic;
using System.Reflection;
using Windows.Data.Xml.Dom;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
namespace AutoWin.ExtensionMethods.Skins;

//public interface ISkin
//{
//    object Body { get; set; }
//    Type BodyType { get; }

//    /// <summary>
//    /// If body fits skin, return skin.  Otherwise return null
//    /// </summary>
//    public static ISkin TryGetSkin(Type skinType, object body)
//    {
//        if (skinType.IsAbstract) return null;
//        if (!typeof(ISkin).IsAssignableFrom(skinType)) return null;
//        Type baseType = skinType.BaseType;
//        while (baseType != null)
//        {
//            if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(Skin<>)) break;
//            baseType = baseType.BaseType;
//        }
//        if (baseType is null) return null;
//        Type bodyType = body.GetType();
//        if (baseType.GetGenericArguments()[0].IsAssignableFrom(bodyType))
//        {
//            try
//            {
//                return (ISkin)Activator.CreateInstance(skinType, body);
//            }
//            catch (Exception) { }
//            return null;
//        }
//        //try to match generic skins by mapping generic parameters
//        Type skinParamType = baseType.GetGenericArguments()[0];
//        try
//        {
//            Dictionary<Type, Type> map = new();
//            if (skinParamType.IsAssignableOpenBaseTypeOf(bodyType, map))
//            {
//                if (skinType.ContainsGenericParameters)
//                {
//                    bool missingParam = false;
//                    Type[] skinParams = skinType.GetGenericArguments();
//                    for (int i = 0; i < skinParams.Length; i++)
//                    {
//                        if (map.ContainsKey(skinParams[i])) skinParams[i] = map[skinParams[i]]; else { missingParam = true; break; }
//                    }
//                    if (!missingParam)
//                    {
//                        Type closedSkinType = skinType.MakeGenericType(skinParams);
//                        return (ISkin)Activator.CreateInstance(closedSkinType, body);
//                    }
//                }
//                else
//                {
//                    return (ISkin)Activator.CreateInstance(skinType, body);
//                }
//            }
//        }
//        catch (Exception) { }
//        return null;
//    }

//    public static List<ISkin> ScanSkinsInAppDomain(object body)
//    {
//        List<ISkin> skins = new();
//        Type bodyType = body.GetType();
//        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
//        foreach (Assembly assembly in assemblies)
//        {
//            foreach (Type skinType in assembly.GetTypes())
//            {
//                ISkin skin1 = TryGetSkin(skinType, body);
//                if (skin1 != null) skins.Add(skin1);
//            }
//        }
//        return skins;
//    }

//public static List<ISkin> ScanSkinsInAppDomainOld(object body)
//{
//    List<ISkin> skins = new();
//    Type bodyType = body.GetType();
//    Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
//    foreach (Assembly assembly in assemblies)
//    {
//        foreach (Type type1 in assembly.GetTypes())
//        {
//            if (type1.IsAbstract) continue;
//            if (typeof(ISkin).IsAssignableFrom(type1))
//            {
//                Type baseType = type1.BaseType;
//                while (baseType != null)
//                {
//                    if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(Skin<>)) break;
//                    baseType = baseType.BaseType;
//                }
//                if (baseType is null) continue;
//                if (baseType.GetGenericArguments()[0].IsAssignableFrom(bodyType))
//                {
//                    try
//                    {
//                        ISkin skin1 = (ISkin)Activator.CreateInstance(type1, body);
//                        skins.Add(skin1);
//                    }
//                    catch (Exception)
//                    {
//                    }
//                    continue;
//                }
//                //try to match generic skins
//                Type paramType = baseType.GetGenericArguments()[0];
//                Type argType = bodyType;
//                Type finalArgType = null;
//                if (paramType.IsGenericType && argType.IsGenericType)
//                {
//                    while (true)
//                    {
//                        if (!paramType.IsGenericType)
//                        {
//                            finalArgType = argType;
//                            break;
//                        }
//                        if (!argType.IsGenericType) break;
//                        if (paramType.Name != argType.Name) break;
//                        paramType = paramType.GetGenericArguments()[0];
//                        argType = argType.GetGenericArguments()[0];
//                    }
//                    if (finalArgType != null)
//                    {
//                        try
//                        {
//                            Type closedType = type1.MakeGenericType(finalArgType);
//                            ISkin skin1 = (ISkin)Activator.CreateInstance(closedType, body);
//                            skins.Add(skin1);
//                        }
//                        catch (Exception)
//                        {
//                        }
//                    }
//                }
//            }
//        }
//    }
//    return skins;
//}
//}

[Serializable]
/// <summary>
/// Base type for Skin_* adapters. Skins are intentional discovery surfaces that can expose
/// IntelliSense-friendly operations or alternate dynamic behavior for a live AutoWin object.
/// </summary>
public abstract class Skin
{
    public abstract object BodyAsObject { get; set; }
    public abstract Type BodyType { get; }


    public static Skin CreateSkin(Type skinTypeOrSkinDef, object body)
    {
        if (body is null) return null;
        Skin skin = CreateDefaultSkin(skinTypeOrSkinDef, body.GetType());
        if (skin != null) skin.BodyAsObject = body;
        return skin;
    }

    /// <summary>
    /// If body fits skin, return skin.  Otherwise return null
    /// </summary>
    public static Skin CreateDefaultSkin(Type skinTypeOrSkinDef, Type bodyType)
    {
        if (skinTypeOrSkinDef.IsAbstract) return null;
        if (!typeof(Skin).IsAssignableFrom(skinTypeOrSkinDef)) return null;
        Type baseType = skinTypeOrSkinDef.BaseType;
        while (baseType != null)
        {
            if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(Skin<>)) break;
            baseType = baseType.BaseType;
        }
        if (baseType is null) return null;
        if (baseType.GetGenericArguments()[0].IsAssignableFrom(bodyType))
        {
            try
            {
                return (Skin)Activator.CreateInstance(skinTypeOrSkinDef, [default]);
            }
            catch (Exception) { }
            return null;
        }
        //try to match generic skins by mapping generic parameters
        Type skinParamType = baseType.GetGenericArguments()[0];
        try
        {
            Dictionary<Type, Type> map = new();
            if (skinParamType.IsAssignableTypeOrDefOf(bodyType, map))
            {
                if (skinTypeOrSkinDef.ContainsGenericParameters)
                {
                    bool missingParam = false;
                    Type[] skinParams = skinTypeOrSkinDef.GetGenericArguments();
                    for (int i = 0; i < skinParams.Length; i++)
                    {
                        if (map.ContainsKey(skinParams[i])) skinParams[i] = map[skinParams[i]]; else { missingParam = true; break; }
                    }
                    if (!missingParam)
                    {
                        Type closedSkinType = skinTypeOrSkinDef.MakeGenericType(skinParams);
                        return (Skin)Activator.CreateInstance(closedSkinType, [default]);
                    }
                }
                else
                {
                    return (Skin)Activator.CreateInstance(skinTypeOrSkinDef, [default]);
                }
            }
        }
        catch (Exception) { }
        return null;
    }

    public static List<Skin> ScanSkinsInAppDomain(object body)
    {
        List<Skin> skins = new();
        if (body is null) return skins;
        foreach (Assembly assembly in RuntimeAssemblyCatalog.GetAssemblies())
        {
            foreach (Type skinType in RuntimeAssemblyCatalog.GetLoadableTypes(assembly))
            {
                Skin skin1 = CreateSkin(skinType, body);
                if (skin1 != null) skins.Add(skin1);
            }
        }
        return skins;
    }

    public static string GetSkinTypeIdentity(Type skinType)
    {
        return skinType?.AssemblyQualifiedName
            ?? skinType?.FullName
            ?? skinType?.Name
            ?? "";
    }

    public static bool TryResolveSkinType(string skinTypeName, out Type skinType)
    {
        skinType = null;
        if (string.IsNullOrWhiteSpace(skinTypeName))
        {
            return false;
        }

        skinType = Type.GetType(skinTypeName, throwOnError: false);
        if (skinType is not null && typeof(Skin).IsAssignableFrom(skinType))
        {
            return true;
        }

        foreach (Assembly assembly in RuntimeAssemblyCatalog.GetAssemblies())
        {
            foreach (Type candidate in RuntimeAssemblyCatalog.GetLoadableTypes(assembly))
            {
                if (!typeof(Skin).IsAssignableFrom(candidate))
                {
                    continue;
                }

                if (string.Equals(candidate.AssemblyQualifiedName, skinTypeName, StringComparison.Ordinal)
                    || string.Equals(candidate.FullName, skinTypeName, StringComparison.Ordinal)
                    || string.Equals(candidate.Name, skinTypeName, StringComparison.Ordinal))
                {
                    skinType = candidate;
                    return true;
                }
            }
        }

        return false;
    }

}

[Serializable()]
public abstract class Skin<T> : Skin
{
    public T Body;

    public override object BodyAsObject
    {
        get
        {
            return this.Body;
        }
        set
        {
            this.Body = (T)value;
        }
    }
    public override Type BodyType => typeof(T);
    public Skin(T body)
    {
        this.Body =body;
    }
    public override string ToString()
    {
        return GetType().GetGenericArgumentExtendedName();
    }

}



