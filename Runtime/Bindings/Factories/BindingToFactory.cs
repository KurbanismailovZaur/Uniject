using System;
using Uniject.InstanceGetters;

namespace Uniject.Bindings.Factories
{
    public class BindingToFactory<TResult, TFactory> : Binding where TFactory : Factory<TResult>, new()
    {
        private InstanceGetter _instanceGetter;
        private bool _hasSource;

        public InstanceGetter InstanceGetter
        {
            get
            {
                if (!_hasSource)
                    InstanceGetter = new InstanceGetterFromConstructor(Container);

                return _instanceGetter;
            }
            set
            {
                _hasSource = true;
                _instanceGetter = value;
            }
        }

        public Type ResultContractType { get; set; }
        public Type ResultConcreteType { get; set; }

        public BindingToFactory(Container container, Type resultType, Type factoryType) : base(container, factoryType)
        {
            ResultContractType = resultType;
            ResultConcreteType = resultType;
        }

        private object CreateFactory()
        {
            var factory = new TFactory();
            factory.Construct(InstanceGetter, ResultContractType, ResultConcreteType);
            return factory;
        }

        protected internal override object GetInstance(InjectContext context)
        {
            if (Scope == Scope.Transient)
                return CreateFactory();

            return CachedInstance ??= CreateFactory();
        }
    }
}
