using System;
using System.ComponentModel;
using System.Reflection;

namespace Uniject.Reflection
{
    /// <summary>Аргументы одного вызова, сгенерированного Unity.Uniject.CodeGen.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly struct InjectionArguments
    {
        private readonly Container _container;
        private readonly Type _consumerType;

        public object Target { get; }

        internal InjectionArguments(Container container, Type consumerType, object target)
        {
            _container = container;
            _consumerType = consumerType;
            Target = target;
        }

        public object Get(Type type, int index) => _container.ResolveParameter(type, _consumerType, Target, index);

        internal object[] ToArray(ParameterInfo[] parameters)
        {
            if (parameters.Length == 0)
                return Array.Empty<object>();

            var arguments = new object[parameters.Length];
            for (var i = 0; i < arguments.Length; i++)
                arguments[i] = Get(parameters[i].ParameterType, i);

            return arguments;
        }
    }
}
