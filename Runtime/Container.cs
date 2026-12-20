using System;
using System.Collections.Generic;
using Uniject.Components;
using Uniject.Contexts;
using Uniject.Lifecycle;
using Uniject.Reflection;
using UnityEngine;

namespace Uniject
{
    public partial class Container : IObjectBuilder, IDisposable
    {
        private Container _parentContainer;
        private Transform _parentTransformForGameObjects;
        private object _singleTarget;
        private Queue<object> _injectQueue;
        private HashSet<object> _queuedInstances;

        public Transform ParentTransformForGameObjects
        {
            get => _parentTransformForGameObjects;
            set
            {
                ThrowIfDisposed();
                _parentTransformForGameObjects = value;
            }
        }
        public Context Context { get; private set; }

        public bool IsBuilded { get; private set; }

        public Container(Container parentContainer = null, Transform parentTransformForGameObjects = null, Context context = null)
        {
            _parentContainer = parentContainer;
            _parentTransformForGameObjects = parentTransformForGameObjects;
            Context = context;
        }

        public void SetParentContainer(Container parentContainer)
        {
            ThrowIfDisposed();
            _parentContainer = parentContainer;
        }

        internal void ResolveNonLazyBindings()
        {
            ThrowIfDisposed();

            if (_nonLazyBindings == null)
                return;

            foreach (var binding in _nonLazyBindings)
            {
                EnterResolving(binding);

                try
                {
                    binding.PrepareNonLazyInstance();
                }
                finally
                {
                    ExitResolving(binding);
                }
            }
        }

        internal void RunEntryPoints()
        {
            ThrowIfDisposed();

            if (!_hasEntryPoints || _nonLazyBindings == null)
                return;

            foreach (var binding in _nonLazyBindings)
            {
                if (!binding.IsEntryPoint)
                    continue;

                ((IEntryPoint)binding.CachedInstance).Run();
            }
        }

        public void Inject(object instance)
        {
            ThrowIfDisposed();

            var type = instance.GetType();
            var invoker = ReflectionCache.GetMethodInvoker(type);
            invoker?.Invoke(new InjectionArguments(this, type, instance));
        }

        // Несколько экземпляров одного типа в префабе или очереди используют
        // один делегат. Состояние ограничено обходом, вложенный Inject независим.
        private struct InjectionBatch
        {
            private Type _type;
            private Func<InjectionArguments, object> _invoker;

            public void Inject(Container container, object target)
            {
                container.ThrowIfDisposed();
                var type = target.GetType();
                if (type != _type)
                {
                    _invoker = ReflectionCache.GetMethodInvoker(type);
                    _type = type;
                }

                _invoker?.Invoke(new InjectionArguments(container, type, target));
            }
        }

        public void Inject(IEnumerable<object> instances)
        {
            ThrowIfDisposed();

            var batch = new InjectionBatch();
            if (instances is object[] array)
            {
                foreach (var item in array)
                    batch.Inject(this, item);
                return;
            }

            // Наследник списка может переопределить порядок через IEnumerable<object>.
            if (instances is List<object> list && list.GetType() == typeof(List<object>))
            {
                foreach (var item in list)
                    batch.Inject(this, item);
                return;
            }

            foreach (var instance in instances)
                batch.Inject(this, instance);
        }

        public void AddToInjectionQueue(object instance)
        {
            ThrowIfDisposed();

            if (instance == null)
                throw new ArgumentNullException(nameof(instance), "Instance can not be null.");

            if (_injectQueue == null)
            {
                if (_singleTarget == null)
                {
                    _singleTarget = instance;
                    return;
                }

                CreateQueue(4);
            }

            if (!_queuedInstances.Add(instance))
                throw new ArgumentException("Instance already added to inject queue.", nameof(instance));

            _injectQueue.Enqueue(instance);
        }

        public void AddToInjectionQueue(params object[] instances)
        {
            ThrowIfDisposed();

            if (instances == null)
                throw new ArgumentNullException(nameof(instances), "Instances array can not be null.");

            ReserveInjectionQueue(instances.Length);

            foreach (var instance in instances)
                AddToInjectionQueue(instance);
        }

        internal void ReserveInjectionQueue(int additional)
        {
            if (_injectQueue != null || additional < 2)
                return;

            // Установщики и обход иерархии часто добавляют цели несколькими
            // порциями. Оставляем запас, чтобы не копировать первую порцию сразу.
            var count = additional + (_singleTarget == null ? 0 : 1);
            CreateQueue(count + Math.Max(4, count / 4));
        }

        private void CreateQueue(int capacity)
        {
            _injectQueue = new Queue<object>(capacity);
            _queuedInstances = new HashSet<object>(capacity);
            if (_singleTarget != null)
            {
                _queuedInstances.Add(_singleTarget);
                _injectQueue.Enqueue(_singleTarget);
                _singleTarget = null;
            }
        }

        internal void InjectQueuedInstances()
        {
            ThrowIfDisposed();

            // Метод инъекции может поставить в очередь следующую цель или себя.
            while (_singleTarget != null)
            {
                var current = _singleTarget;
                _singleTarget = null;
                Inject(current);
            }

            if (_injectQueue == null)
                return;

            var batch = new InjectionBatch();
            while (_injectQueue != null && _injectQueue.TryDequeue(out var target))
            {
                _queuedInstances.Remove(target);
                batch.Inject(this, target);
            }

            _injectQueue = null;
            _queuedInstances = null;
        }

        public void Build()
        {
            ThrowIfDisposed();

            if (IsBuilded)
                return;

            IsBuilded = true;

            ResolveNonLazyBindings();
            InjectQueuedInstances();
            RunEntryPoints();
        }

        public T Instantiate<T>() => (T)Instantiate(typeof(T));

        public T Instantiate<T>(Type concreteType) => (T)Instantiate(concreteType);

        public object Instantiate(Type concreteType)
        {
            ThrowIfDisposed();

            var invoker = ReflectionCache.GetConstructorInvoker(concreteType);
            return invoker(new InjectionArguments(this, concreteType, null));
        }

        public GameObject Instantiate(GameObject prefab)
        {
            ThrowIfDisposed();

            var cloned = UnityEngine.Object.Instantiate(prefab);

            if (cloned.TryGetComponent<InjectTargets>(out var injectionTargets))
                Inject(injectionTargets.Targets);

            return cloned;
        }

        public TComponent Instantiate<TComponent>(TComponent prefab) where TComponent : Component
        {
            return (TComponent)Instantiate(prefab as Component);
        }

        public Component Instantiate(Component prefab)
        {
            ThrowIfDisposed();

            var cloned = UnityEngine.Object.Instantiate(prefab);

            if (cloned.TryGetComponent<InjectTargets>(out var injectionTargets))
                Inject(injectionTargets.Targets);

            return cloned;
        }

        public TComponent AddComponent<TComponent>(GameObject gameObject) where TComponent : Component
        {
            return (TComponent)AddComponent(gameObject, typeof(TComponent));
        }

        public Component AddComponent(GameObject gameObject, Type componentType)
        {
            ThrowIfDisposed();

            var component = gameObject.AddComponent(componentType);
            Inject(component);
            return component;
        }

        public TComponent AddComponent<TComponent>(Component component) where TComponent : Component
        {
            return (TComponent)AddComponent(component, typeof(TComponent));
        }

        public Component AddComponent(Component component, Type componentType)
        {
            ThrowIfDisposed();

            component = component.gameObject.AddComponent(componentType);
            Inject(component);
            return component;
        }
    }
}
