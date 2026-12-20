using System;
using Uniject.InstanceGetters;

namespace Uniject.Bindings.Pools
{
    public class BindingToPool<TResult, TPool> : Binding 
        where TResult : class
        where TPool : Pool<TResult>, new()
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
        public int InitialSize { get; set; }
        public int MaxSize { get; set; }
        public ExpandType ExpandType { get; set; }
        public bool WithoutGameObjectActivation { get; set; }

        public BindingToPool(Container container, Type resultType, Type poolType) : base(container, poolType)
        {
            ResultContractType = resultType;
            ResultConcreteType = resultType;
            MaxSize = -1;
        }

        private object CreatePool()
        {
            var pool = new TPool();
            pool.Initialize(InstanceGetter, ResultContractType, ResultConcreteType, InitialSize, MaxSize, ExpandType,
                WithoutGameObjectActivation);
            return pool;
        }

        protected internal override object GetInstance(InjectContext context)
        {
            if (Scope == Scope.Transient)
                return CreatePool();

            return CachedInstance ??= CreatePool();
        }
    }
}
