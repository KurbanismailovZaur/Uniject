using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Uniject.Reflection;

namespace Uniject
{
    public readonly struct InjectContext
    {
        private readonly int _position;

        public Container Container { get; }
        public Type ContractType { get; }
        public Type ConsumerType { get; }
        public object ConsumerInstance { get; }
        // Сгенерированному коду достаточно типа и позиции. Полные метаданные
        // нужны, только когда источник действительно читает ParameterInfo.
        public ParameterInfo ParameterInfo
        {
            get
            {
                if (ConsumerType == null)
                    return null;

                var parameters = ConsumerInstance == null
                    ? ReflectionCache.GetConstructorInjectionData(ConsumerType).parametersInfo
                    : ReflectionCache.GetMethodInjectionData(ConsumerType).parametersInfo;
                return parameters[_position];
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal InjectContext(
            Container container,
            Type contractType,
            Type consumerType = null,
            object consumerInstance = null,
            int position = 0)
        {
            Container = container ?? throw new ArgumentNullException(nameof(container));
            ContractType = contractType ?? throw new ArgumentNullException(nameof(contractType));
            ConsumerType = consumerType;
            ConsumerInstance = consumerInstance;
            _position = position;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static InjectContext CreateRoot(Container container, Type contractType) =>
            new(container, contractType);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal InjectContext WithContainer(Container container) =>
            new(container, ContractType, ConsumerType, ConsumerInstance, _position);

        internal void EnsureIsValid(string parameterName)
        {
            if (Container == null || ContractType == null)
                throw new ArgumentException("Inject context must be initialized.", parameterName);
        }
    }
}
