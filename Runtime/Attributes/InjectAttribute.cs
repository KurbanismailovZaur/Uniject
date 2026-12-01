using System;
using UnityEngine.Scripting;

namespace Uniject.Attributes
{
    /// <summary>
    /// Marks the constructor or method the container uses for injection.
    /// </summary>
    /// <remarks>
    /// Required on inject methods and optional on constructors. A marked constructor wins over
    /// the other constructors of its type, and managed code stripping is guaranteed to keep it
    /// together with its declaring type and parameter types. With Managed Stripping Level Medium
    /// or High, Unity strips unmarked constructors that only the container calls. A class without
    /// a declared constructor needs an explicit parameterless one to carry the attribute.
    /// </remarks>
    // UnityLinker strips PreserveAttribute descendants from the members it keeps.
    // RequireAttributeUsages keeps this one, because ReflectionCache finds members by it.
    [RequireAttributeUsages]
    [AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Method, Inherited = false)]
    public class InjectAttribute : PreserveAttribute
    {
    }
}
