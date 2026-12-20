using System;
using System.Collections.Generic;
using System.Reflection;
using Uniject.Attributes;
using UnityEngine;

namespace Uniject.Reflection
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Только метаданные и статические делегаты.
    public static class ReflectionCache
    {
        private static readonly Dictionary<Type, ConstructorInjectionData> _constructors = new();
        private static readonly Dictionary<Type, MethodInjectionData> _methods = new();

        // В горячем пути нужны только делегаты. Для типов без [Inject] сохраняем null.
        // Метаданные заполняем отдельно, при рефлексии или запросе ParameterInfo.
        private static readonly Dictionary<Type, Func<InjectionArguments, object>> _constructorInvokers = new();
        private static readonly Dictionary<Type, Func<InjectionArguments, object>> _methodInvokers = new();

        internal static Func<InjectionArguments, object> GetConstructorInvoker(Type concreteType)
        {
            if (concreteType == null)
                throw new ArgumentNullException(nameof(concreteType));

            if (_constructorInvokers.TryGetValue(concreteType, out var cached))
                return cached;

            var invoker = FindInvoker(concreteType, "<Uniject>New");
            if (invoker == null)
                invoker = Reflect(GetConstructorInjectionData(concreteType));

            return _constructorInvokers[concreteType] = invoker;
        }

        internal static Func<InjectionArguments, object> GetMethodInvoker(Type concreteType)
        {
            if (_methodInvokers.TryGetValue(concreteType, out var cached))
                return cached;

            var invoker = FindInvoker(concreteType, "<Uniject>Inject");
            if (invoker == null)
            {
                var data = GetMethodInjectionData(concreteType);
                if (data.hasInjectMethod)
                {
                    var owner = data.methodInfo.DeclaringType;
                    invoker = owner == concreteType ? Reflect(data) : GetMethodInvoker(owner);
                }
            }

            return _methodInvokers[concreteType] = invoker;
        }

        private static Func<InjectionArguments, object> Reflect(ConstructorInjectionData data) =>
            arguments => data.constructorInfo.Invoke(arguments.ToArray(data.parametersInfo));

        private static Func<InjectionArguments, object> Reflect(MethodInjectionData data) =>
            arguments => data.methodInfo.Invoke(arguments.Target, arguments.ToArray(data.parametersInfo));

        private static Func<InjectionArguments, object> FindInvoker(Type owner, string name)
        {
#if UNIJECT_DISABLE_BAKING
            return null;
#else
            if (owner.ContainsGenericParameters)
                return null;

            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = owner.GetMethod(name, flags);
            return (Func<InjectionArguments, object>)method?.CreateDelegate(typeof(Func<InjectionArguments, object>));
#endif
        }

        public static ConstructorInjectionData GetConstructorInjectionData(Type concreteType)
        {
            if (concreteType == null)
                throw new ArgumentNullException(nameof(concreteType));

            if (_constructors.TryGetValue(concreteType, out var cached))
                return cached;

            if (concreteType.IsInterface)
                throw new ArgumentException($"Type {concreteType} can not be instantiated because it is an interface.", 
                    nameof(concreteType));

            if (concreteType.IsAbstract)
                throw new ArgumentException($"Type {concreteType} can not be instantiated because it is abstract.", 
                    nameof(concreteType));

            if (typeof(Component).IsAssignableFrom(concreteType))
                throw new ArgumentException($"Type {concreteType} can not be instantiated from constructor because it is a Unity Component.",
                    nameof(concreteType));

            var injected = default(ConstructorInfo);
            var best = default(ConstructorInfo);
            var bestParameters = Array.Empty<ParameterInfo>();

            foreach (var constructor in concreteType.GetConstructors())
            {
                var parameters = constructor.GetParameters();
                var hasInjectAttribute = constructor.IsDefined(typeof(InjectAttribute), false);

                if (hasInjectAttribute)
                {
                    if (injected != null)
                        throw new InvalidOperationException($"Multiple [Inject] constructors found for type {concreteType}.");

                    injected = constructor;
                    best = constructor;
                    bestParameters = parameters;
                    continue;
                }

                if (injected == null && (best == null || parameters.Length > bestParameters.Length))
                {
                    best = constructor;
                    bestParameters = parameters;
                }
            }

            if (best == null)
                throw new InvalidOperationException($"No public constructor found for type {concreteType}. " +
                    "If it is declared, managed code stripping may have removed it: mark it with [Inject].");

            return _constructors[concreteType] = new ConstructorInjectionData(best, bestParameters);
        }

        public static MethodInjectionData GetMethodInjectionData(Type concreteType)
        {
            if (concreteType == null)
                throw new ArgumentNullException(nameof(concreteType));

            if (_methods.TryGetValue(concreteType, out var cached))
                return cached;

            for (var currentType = concreteType; currentType != null && currentType != typeof(object);
                 currentType = currentType.BaseType)
            {
                if (currentType != concreteType && _methods.TryGetValue(currentType, out cached))
                    return _methods[concreteType] = cached;

                var injectMethod = default(MethodInfo);

                var methods = currentType.GetMethods(
                    BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

                foreach (var method in methods)
                {
                    if (!method.IsDefined(typeof(InjectAttribute), false))
                        continue;

                    if (injectMethod != null)
                        throw new InvalidOperationException($"Multiple inject methods found for type {currentType}.");

                    injectMethod = method;
                }

                if (injectMethod != null)
                {
                    var parameters = injectMethod.GetParameters();

                    if (parameters.Length == 0)
                        throw new InvalidOperationException($"Inject method with 0 parameters found for type {currentType}.");

                    return _methods[concreteType] = new MethodInjectionData(injectMethod, parameters, true);
                }
            }

            return _methods[concreteType] = new MethodInjectionData(null, Array.Empty<ParameterInfo>(), false);
        }
    }
}
