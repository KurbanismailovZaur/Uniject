using System;
using Uniject.InstanceGetters;
using Uniject.Lifecycle;
using UnityEngine;

namespace Uniject.Bindings
{
    public class BindingToType : Binding
    {
        private InstanceGetter _instanceGetter;
        private bool _fromConstructor = true;
        private bool _needsPlacement;

        internal int RegistrationOrder { get; set; }

        public InstanceGetter InstanceGetter
        {
            get => _fromConstructor
                ? _instanceGetter ??= new InstanceGetterFromConstructor(Container)
                : _instanceGetter;
            set => SetGetter(value, true);
        }

        public bool IsNonLazy { get; set; }
        public bool IsEntryPoint { get; set; }
        public bool ShouldDisposeWithContainer { get; private set; }
        public string ObjectName { get; set; }
        public Transform UnderTransform { get; set; }
        public bool IsNonLazyCreated { get; private set; }

        public BindingToType(Container container, Type contractType) : base(container, contractType)
        {
        }

        // BindInstance и BindInstances получают готовый объект без возможности
        // смены источника. В порядок запуска их включит AsEntryPoint.
        internal void UseExistingInstance(object instance)
        {
            Scope = Scope.Cached;
            CachedInstance = instance;
            IsNonLazyCreated = true;
        }

        private CreateOptions GetCreateOptions()
        {
            var (context, parentTransform) = Container.GetInfoAboutNearestParentForGameObjects();
            return new CreateOptions(ObjectName, UnderTransform, parentTransform, context);
        }

        protected virtual object CreateAndConfigureInstance(InjectContext injectContext)
        {
            if (ShouldDisposeWithContainer && Scope != Scope.Cached)
                throw new InvalidOperationException("A binding disposed with the container must remain cached.");

            IsNonLazyCreated = true;

            var instance = _fromConstructor
                ? Container.Instantiate(ConcreteType)
                : _instanceGetter.GetInstance(ConcreteType, _needsPlacement ? GetCreateOptions() : default, injectContext);

            if (ShouldDisposeWithContainer)
                Container.RegisterDisposable(instance, ContractType);

            return instance;
        }

        protected internal override object GetInstance(InjectContext context)
        {
            if (Scope == Scope.Transient)
            {
                if (CachedInstance != null)
                {
                    var cachedInstance = CachedInstance;
                    CachedInstance = null;
                    return cachedInstance;
                }

                return CreateAndConfigureInstance(context);
            }

            return CachedInstance ??= CreateAndConfigureInstance(context);
        }

        internal void PrepareNonLazyInstance()
        {
            if (!IsNonLazyCreated)
                CachedInstance ??= CreateAndConfigureInstance(
                    _fromConstructor ? default : InjectContext.CreateRoot(Container, ContractType));
        }

        internal void ConfigureScope(Scope scope)
        {
            EnsureCanConfigure();
            Scope = scope;
        }

        internal void ConfigureConcreteType(Type concreteType)
        {
            EnsureCanConfigure();
            ConcreteType = concreteType;
        }

        private void SetGetter(InstanceGetter instanceGetter, bool needsPlacement)
        {
            _fromConstructor = false;
            _instanceGetter = instanceGetter;
            _needsPlacement = needsPlacement;
        }

        internal void ConfigureInstanceGetter(InstanceGetter instanceGetter, bool needsPlacement = false)
        {
            EnsureCanConfigure();
            SetGetter(instanceGetter, needsPlacement);
        }

        internal void ConfigureConstructor(Type concreteType, Scope scope)
        {
            EnsureCanConfigure();
            ConcreteType = concreteType;
            Scope = scope;
            _fromConstructor = true;
            _instanceGetter = null;
        }

        internal void ConfigureObjectName(string objectName)
        {
            EnsureCanConfigure();
            ObjectName = objectName;
        }

        internal void ConfigureUnderTransform(Transform underTransform)
        {
            EnsureCanConfigure();
            UnderTransform = underTransform;
        }

        internal void ConfigureNonLazy()
        {
            EnsureCanConfigure();
            if (!IsNonLazy && RegistrationOrder != 0)
                Container.RegisterNonLazy(this);

            IsNonLazy = true;
        }

        internal void ConfigureAsEntryPoint()
        {
            EnsureCanConfigure();

            if (!typeof(IEntryPoint).IsAssignableFrom(ConcreteType))
                throw new InvalidOperationException($"Type {ConcreteType} is not assignable from {typeof(IEntryPoint)}");

            if (!IsNonLazy)
                ConfigureNonLazy();

            Scope = Scope.Cached;
            IsEntryPoint = true;
            if (RegistrationOrder != 0)
                Container.RegisterEntryPoint();
        }

        internal void ConfigureDisposeWithContainer()
        {
            Container.ThrowIfDisposed();

            if (Scope != Scope.Cached)
                throw new InvalidOperationException("Only cached bindings can be disposed with the container.");

            if (CachedInstance != null)
                Container.RegisterDisposable(CachedInstance, ContractType);
            else if (_instanceGetter is InstanceGetterFromInstance instanceGetter)
                Container.RegisterDisposable(instanceGetter.Instance, ContractType);

            ShouldDisposeWithContainer = true;
        }

        internal void EnsureCanConfigure()
        {
            Container.ThrowIfDisposed();

            if (ShouldDisposeWithContainer)
                throw new InvalidOperationException("The binding configuration is finalized by DisposeWithContainer().");
        }
    }
}
