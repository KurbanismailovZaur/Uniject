using System;
using System.Runtime.CompilerServices;
using Uniject.Bindings;
using Uniject.Exceptions;

namespace Uniject
{
    public partial class Container
    {
        private Binding _resolving;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsBuiltIn(Type type) => type == typeof(Container) || type == typeof(IObjectBuilder);

        public T Resolve<T>() => (T)Resolve(typeof(T));

        public object Resolve(Type contractType)
        {
            var binding = FindBinding(contractType);
            if (binding == null)
                return ResolveMissingOrBuiltIn(contractType);

            if (binding.CachedInstance != null && binding.Scope == Scope.Cached)
                return binding.CachedInstance;

            return binding.Container.ResolveBinding(binding, InjectContext.CreateRoot(binding.Container, contractType));
        }

        internal object Resolve(Type contractType, InjectContext context)
        {
            context.EnsureIsValid(nameof(context));
            var binding = FindBinding(contractType);
            if (binding == null)
                return ResolveMissingOrBuiltIn(contractType);

            if (binding.CachedInstance != null && binding.Scope == Scope.Cached)
                return binding.CachedInstance;

            if (binding.Container != context.Container)
                context = context.WithContainer(binding.Container);

            return binding.Container.ResolveBinding(binding, context);
        }

        internal object ResolveParameter(Type type, Type consumerType, object consumer, int position)
        {
            var binding = FindBinding(type);
            if (binding == null)
                return ResolveMissingOrBuiltIn(type);

            if (binding.CachedInstance != null && binding.Scope == Scope.Cached)
                return binding.CachedInstance;

            var context = new InjectContext(binding.Container, type, consumerType, consumer, position);
            return binding.Container.ResolveBinding(binding, context);
        }

        public (T, bool resolved) TryResolve<T>()
        {
            var instance = TryResolve(typeof(T));
            return instance == null ? (default, false) : ((T)instance, true);
        }

        public object TryResolve(Type contractType)
        {
            var binding = FindBinding(contractType);
            if (binding == null)
                return IsBuiltIn(contractType) ? this : null;

            if (binding.CachedInstance != null && binding.Scope == Scope.Cached)
                return binding.CachedInstance;

            try
            {
                return binding.Container.ResolveBinding(binding, InjectContext.CreateRoot(binding.Container, contractType));
            }
            catch (NoBindingFoundException)
            {
                return null;
            }
        }

        private object ResolveBinding(Binding binding, InjectContext context)
        {
            EnterResolving(binding);
            try
            {
                return binding.GetInstance(context);
            }
            finally
            {
                ExitResolving(binding);
            }
        }

        private object ResolveMissingOrBuiltIn(Type type)
        {
            if (IsBuiltIn(type))
                return this;

            throw new NoBindingFoundException(
                $"No binding found for type {type}. Dependencies stack: {DescribePath(type)}.");
        }

        private string DescribePath(Type last)
        {
            var path = new System.Collections.Generic.Stack<Type>();
            path.Push(last);
            for (var current = _resolving; current != null; current = current.PreviousResolution)
                path.Push(current.ContractType);

            return string.Join(" ← ", path);
        }

        // Привязка принадлежит одному контейнеру. Повторный вход в неё через
        // подконтейнер тоже образует цикл, но локальная привязка того же типа допустима.
        private void EnterResolving(Binding binding)
        {
            if (binding.IsResolving)
                throw new Exception($"Circular dependency detected while resolving type {binding.ContractType}. " +
                    $"Dependencies stack: {DescribePath(binding.ContractType)}.");

            binding.IsResolving = true;
            binding.PreviousResolution = _resolving;
            _resolving = binding;
        }

        private void ExitResolving(Binding binding)
        {
            _resolving = binding.PreviousResolution;
            binding.PreviousResolution = null;
            binding.IsResolving = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding FindBinding(Type contractType)
        {
            ThrowIfDisposed();
            if (contractType == null)
                throw new ArgumentNullException(nameof(contractType));

            var binding = FindLocalBinding(contractType);
            if (binding != null)
                return binding;

            return _parentContainer == null || IsBuiltIn(contractType) ? null : FindAncestorBinding(contractType);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding FindLocalBinding(Type contractType)
        {
            if (_firstBinding == null || _firstBinding.ContractType == contractType)
                return _firstBinding;

            return _bindings != null && _bindings.TryGetValue(contractType, out var binding) ? binding : null;
        }

        private Binding FindAncestorBinding(Type contractType)
        {
            var slow = this;
            var advance = false;

            for (var current = _parentContainer; current != null; current = current._parentContainer)
            {
                current.ThrowIfDisposed();
                var binding = current.FindLocalBinding(contractType);
                if (binding != null)
                    return binding;

                if (advance)
                    slow = slow._parentContainer;
                if (current == slow)
                    throw new InvalidOperationException("A cycle was detected in the container hierarchy.");

                advance = !advance;
            }

            return null;
        }
    }
}
