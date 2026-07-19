using System.Runtime.CompilerServices;
namespace AutoWin.ExtensionMethods.Skins;

/// <summary>
/// This is for demonstration of how extension skins can be made for structs.
/// It can not be inherited or used.
/// </summary>
/// <typeparam name="T"></typeparam>
public ref struct RefSkin<T>
{
    private ref T _body;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public RefSkin(ref T body) => _body = ref body;
    public ref T Body => ref _body;
}
