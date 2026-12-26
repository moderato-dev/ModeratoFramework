// netstandard2.0 lacks the type the compiler needs for records and init accessors.
#pragma warning disable IDE0130 // Namespace must be System.Runtime.CompilerServices for the compiler to find it.
namespace System.Runtime.CompilerServices;
#pragma warning restore IDE0130

internal static class IsExternalInit;
