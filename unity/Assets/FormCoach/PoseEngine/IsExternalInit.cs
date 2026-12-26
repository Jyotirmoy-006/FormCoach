// Enables C# 9 'init' accessors on Unity and netstandard2.1, which don't ship this type.
// The compiler only needs the type to exist; it has no runtime behaviour.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
