using System;
using System.Collections.Generic;
using Uniject.Bindings;
using Uniject.Bindings.Factories;
using Uniject.Bindings.Pools;

namespace Uniject
{
    public partial class Container
    {
        // Подконтейнер с одной привязкой обходится без словаря.
        private Binding _firstBinding;
        private Dictionary<Type, Binding> _bindings;
        private List<BindingToType> _nonLazyBindings;
        private bool _hasEntryPoints;

        public BindingToBuilder<TContract> Bind<TContract>() => new(this, CreateBinding(typeof(TContract)));

        public BindingToTypeToBuilder Bind(Type contractType) => new(this, CreateBinding(contractType));

        private BindingToType CreateBinding(Type contractType)
        {
            ThrowIfDisposed();
            if (contractType == null)
                throw new ArgumentNullException(nameof(contractType));

            var binding = new BindingToType(this, contractType);
            RegisterBinding(contractType, binding);
            binding.RegistrationOrder = 1 + (_bindings?.Count ?? 0);
            return binding;
        }

        private void RegisterBinding(Type contractType, Binding binding)
        {
            if (!IsBuiltIn(contractType))
            {
                if (_firstBinding == null)
                {
                    _firstBinding = binding;
                    return;
                }

                if (_firstBinding.ContractType != contractType &&
                    (_bindings ??= new Dictionary<Type, Binding>()).TryAdd(contractType, binding))
                    return;
            }

            throw new InvalidOperationException($"Type {contractType} is already bound.");
        }

        internal void RegisterNonLazy(BindingToType binding)
        {
            // Отложенный вызов NonLazy на сохранённом билдере не меняет порядок Bind.
            _nonLazyBindings ??= new List<BindingToType>();
            var index = _nonLazyBindings.Count;
            while (index > 0 && _nonLazyBindings[index - 1].RegistrationOrder > binding.RegistrationOrder)
                index--;

            _nonLazyBindings.Insert(index, binding);
        }

        internal void RegisterEntryPoint() => _hasEntryPoints = true;

        public BindingToTypeCachedNonLazyBuilder BindInstance<T>(T instance)
        {
            ThrowIfDisposed();
            if (instance == null)
                throw new ArgumentNullException(nameof(instance));

            var binding = BindExisting(typeof(T), instance);
            return new BindingToTypeCachedNonLazyBuilder(this, binding);
        }

        public void BindInstances(params object[] instances)
        {
            ThrowIfDisposed();
            if (instances == null)
                throw new ArgumentNullException(nameof(instances));

            foreach (var instance in instances)
            {
                if (instance == null)
                    throw new ArgumentNullException(nameof(instances));

                BindExisting(instance.GetType(), instance);
            }
        }

        private BindingToType BindExisting(Type contractType, object instance)
        {
            var binding = CreateBinding(contractType);
            binding.UseExistingInstance(instance);
            return binding;
        }

        public BindingToFactoryToBuilder<TResult, TFactory> BindFactory<TResult, TFactory>()
            where TFactory : Factory<TResult>, new()
        {
            ThrowIfDisposed();
            var binding = new BindingToFactory<TResult, TFactory>(this, typeof(TResult), typeof(TFactory));
            RegisterBinding(typeof(TFactory), binding);
            return new BindingToFactoryToBuilder<TResult, TFactory>(this, binding);
        }

        public BindingToFactoryWithParameterToBuilder<TParam, TResult, TFactory> BindFactory<TParam, TResult, TFactory>()
            where TFactory : Factory<TParam, TResult>, new()
        {
            ThrowIfDisposed();
            var binding = new BindingToFactoryWithParameter<TParam, TResult, TFactory>(
                this, typeof(TParam), typeof(TResult), typeof(TFactory));
            RegisterBinding(typeof(TFactory), binding);
            return new BindingToFactoryWithParameterToBuilder<TParam, TResult, TFactory>(this, binding);
        }

        public BindingToPoolWithInitialSizeBuilder<TResult, TPool> BindPool<TResult, TPool>()
            where TResult : class
            where TPool : Pool<TResult>, new()
        {
            ThrowIfDisposed();
            var binding = new BindingToPool<TResult, TPool>(this, typeof(TResult), typeof(TPool));
            RegisterBinding(typeof(TPool), binding);
            return new BindingToPoolWithInitialSizeBuilder<TResult, TPool>(this, binding);
        }
    }
}
