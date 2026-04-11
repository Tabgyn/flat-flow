// Required to use C# 9 'init' accessors on netstandard2.1.
// The compiler emits a reference to this type; it is built-in on net5+ but absent on netstandard2.1.
#if NETSTANDARD2_1
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit { }
#endif
