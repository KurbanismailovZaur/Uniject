using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Uniject
{
    public partial class Container
    {
        private enum DisposalState
        {
            Alive,
            Disposing,
            Disposed
        }

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private sealed class ReferenceEqualityComparer<T> : IEqualityComparer<T> where T : class
        {
            public static ReferenceEqualityComparer<T> Instance { get; } = new();

            public bool Equals(T x, T y) => ReferenceEquals(x, y);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private Container _ownerContainer;
        private Stack<IDisposable> _disposables;
        private HashSet<IDisposable> _disposablesSet;
        private HashSet<IDisposable> _disposedDisposableHistory;
        private List<Container> _ownedChildContainers;
        private HashSet<Container> _ownedChildContainersSet;
        private DisposalState _disposalState;

        internal void RegisterDisposable(object instance, Type contractType)
        {
            ThrowIfDisposed();

            if (contractType == null)
                throw new ArgumentNullException(nameof(contractType));

            if (instance is not IDisposable disposable)
                throw new InvalidOperationException(
                    $"Instance {(instance == null ? "null" : $"of type {instance.GetType()}")} " +
                    $"registered for contract {contractType} " +
                    $"must implement {typeof(IDisposable)}.");

            if (ReferenceEquals(disposable, this))
                throw new InvalidOperationException(
                    $"Container can not register itself for disposal for contract {contractType}.");

            _disposablesSet ??= new HashSet<IDisposable>(ReferenceEqualityComparer<IDisposable>.Instance);
            if (_disposablesSet.Add(disposable))
                (_disposables ??= new Stack<IDisposable>()).Push(disposable);
        }

        internal void RegisterOwnedChildContainer(Container childContainer)
        {
            ThrowIfDisposed();

            if (childContainer == null)
                throw new ArgumentNullException(nameof(childContainer));

            if (ReferenceEquals(childContainer, this))
                throw new ArgumentException("Container can not own itself.", nameof(childContainer));

            if (childContainer._ownerContainer != null &&
                !ReferenceEquals(childContainer._ownerContainer, this))
            {
                throw new InvalidOperationException("Container is already owned by another container.");
            }

            _ownedChildContainersSet ??= new HashSet<Container>(ReferenceEqualityComparer<Container>.Instance);
            if (_ownedChildContainersSet.Add(childContainer))
            {
                (_ownedChildContainers ??= new List<Container>()).Add(childContainer);
                childContainer._ownerContainer = this;
            }
        }

        internal void UnregisterOwnedChildContainer(Container childContainer)
        {
            if (childContainer == null)
                throw new ArgumentNullException(nameof(childContainer));

            if (_ownedChildContainersSet == null || !_ownedChildContainersSet.Remove(childContainer))
                return;

            for (var i = _ownedChildContainers.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_ownedChildContainers[i], childContainer))
                    continue;

                _ownedChildContainers.RemoveAt(i);
                childContainer._ownerContainer = null;
                childContainer._disposedDisposableHistory = null;
                break;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ThrowIfDisposed()
        {
            if (_disposalState != DisposalState.Alive)
                throw new ObjectDisposedException(nameof(Container));
        }

        public void Dispose()
        {
            if (_disposalState != DisposalState.Alive)
                return;

            // В одном контейнере повторы уже отсеяны при регистрации.
            // Общее множество нужно только для дерева владельцев.
            HashSet<IDisposable> disposed = null;
            if (_ownerContainer != null || _ownedChildContainers?.Count > 0)
                disposed = new HashSet<IDisposable>(ReferenceEqualityComparer<IDisposable>.Instance);

            if (_ownerContainer != null)
                _disposedDisposableHistory = disposed;

            Dispose(disposed);
        }

        private void Dispose(HashSet<IDisposable> disposed)
        {
            if (_disposalState != DisposalState.Alive)
            {
                if (_disposedDisposableHistory != null)
                    disposed.UnionWith(_disposedDisposableHistory);

                return;
            }

            _disposalState = DisposalState.Disposing;
            List<Exception> exceptions = null;

            try
            {
                var children = _ownedChildContainers;
                _ownedChildContainers = null;
                _ownedChildContainersSet = null;

                if (children != null)
                {
                    for (var i = children.Count - 1; i >= 0; i--)
                    {
                        var child = children[i];
                        try
                        {
                            child.Dispose(disposed);
                        }
                        catch (Exception exception)
                        {
                            AddFlattenedException(exceptions ??= new List<Exception>(), exception);
                        }
                        finally
                        {
                            child._ownerContainer = null;
                            child._disposedDisposableHistory = null;
                        }
                    }
                }

                while (_disposables != null && _disposables.TryPop(out var disposable))
                {
                    if (disposed != null && !disposed.Add(disposable))
                        continue;

                    try
                    {
                        disposable.Dispose();
                    }
                    catch (Exception exception)
                    {
                        AddFlattenedException(exceptions ??= new List<Exception>(), exception);
                    }
                }
            }
            finally
            {
                _disposables = null;
                _disposablesSet = null;
                _singleTarget = null;
                _injectQueue = null;
                _queuedInstances = null;
                _firstBinding = null;
                _bindings = null;
                _nonLazyBindings = null;
                _disposalState = DisposalState.Disposed;
            }

            if (exceptions?.Count > 0)
                throw new AggregateException(exceptions);
        }

        private static void AddFlattenedException(List<Exception> exceptions, Exception exception)
        {
            if (exception is AggregateException aggregateException)
            {
                foreach (var innerException in aggregateException.InnerExceptions)
                    AddFlattenedException(exceptions, innerException);

                return;
            }

            exceptions.Add(exception);
        }
    }
}
