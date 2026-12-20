using System;
using Uniject.Bindings;
using Uniject.Reflection;

namespace Uniject.InstanceGetters
{
    public class InstanceGetterFromConstructor : InstanceGetter
    {
        private Type _lastType;
        private Func<InjectionArguments, object> _constructor;

        public InstanceGetterFromConstructor(Container container) : base(container) { }

        public override object GetInstance(
            Type concreteType,
            CreateOptions createOptions,
            InjectContext context)
        {
            Container.ThrowIfDisposed();
            if (_constructor == null || _lastType != concreteType)
            {
                _constructor = ReflectionCache.GetConstructorInvoker(concreteType);
                _lastType = concreteType;
            }

            return _constructor(new InjectionArguments(Container, concreteType, null));
        }
    }
}
