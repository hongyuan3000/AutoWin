using System;
using System.Linq.Expressions;

namespace AutoWin.ExtensionMethods.Skins;

public static class ClassSkinFactory
{
    // Caches the ctor(T) -> TSkin delegate per closed TSkin/T
    static class CtorCache<TSkin, T>
    {
        public static readonly Func<T, TSkin> Create = Build();

        static Func<T, TSkin> Build()
        {
            var arg = Expression.Parameter(typeof(T), "arg");
            var ctor = typeof(TSkin).GetConstructor(new[] { typeof(T) });
            if (ctor is null)
                throw new InvalidOperationException(
                    $"Type {typeof(TSkin)} must have a public .ctor({typeof(T).Name}).");

            var newExpr = Expression.New(ctor, arg);
            return Expression.Lambda<Func<T, TSkin>>(newExpr, arg).Compile();
        }
    }

    /// <summary>
    /// Create a class-based skin TSkin with constructor TSkin(T body).
    /// For structs T, 'obj' is passed by value (copy). Use ref-skins for by-ref mutation.
    /// </summary>
    public static TSkin SK<T, TSkin>(this T obj)
        where TSkin : Skin<T>
        => CtorCache<TSkin, T>.Create(obj);
}
