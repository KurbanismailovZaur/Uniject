using System;
using Uniject.Contexts;
using UnityEngine;

namespace Uniject
{
    public partial class Container
    {
        internal struct Hierarchy
        {
            private Container _next;
            public Container Current { get; private set; }

            internal Hierarchy(Container first)
            {
                _next = first;
                Current = null;
            }

            public Hierarchy GetEnumerator() => this;

            public bool MoveNext()
            {
                if (_next == null)
                    return false;

                Current = _next;
                _next = Current._parentContainer;
                return true;
            }
        }

        // Некоторые источники должны отвергать цикл даже при совпадении в первом контексте.
        private void ValidateHierarchy()
        {
            var slow = this;
            var fast = _parentContainer;
            while (fast != null && fast._parentContainer != null)
            {
                if (slow == fast)
                    throw new InvalidOperationException("A cycle was detected in the container hierarchy.");

                slow = slow._parentContainer;
                fast = fast._parentContainer._parentContainer;
            }
        }

        internal Hierarchy GetSelfAndParents()
        {
            ThrowIfDisposed();
            ValidateHierarchy();
            return new Hierarchy(this);
        }

        internal bool IsStrictDescendantOf(Container ancestor)
        {
            ThrowIfDisposed();
            if (ancestor == null)
                throw new ArgumentNullException(nameof(ancestor));

            ValidateHierarchy();
            for (var current = _parentContainer; current != null; current = current._parentContainer)
            {
                if (current == ancestor)
                    return true;
            }

            return false;
        }

        public Context GetNearestContext()
        {
            ThrowIfDisposed();
            if (_parentContainer != null)
                ValidateHierarchy();

            for (var container = this; container != null; container = container._parentContainer)
            {
                var context = container.Context;
                if (context is not null && context != null)
                    return context;
            }

            return null;
        }

        public (Context context, Transform parentTransform) GetInfoAboutNearestParentForGameObjects()
        {
            ThrowIfDisposed();
            if (_parentContainer != null)
                ValidateHierarchy();

            for (var container = this; container != null; container = container._parentContainer)
            {
                var parent = container._parentTransformForGameObjects;
                var context = container.Context;
                if (parent is not null && parent != null)
                    return (context, parent);

                if (context is null || context == null)
                    continue;

                if (context is GameObjectContext)
                    return (context, context.transform);

                if (context is SceneContext)
                    return (context, null);
            }

            return default;
        }
    }
}
