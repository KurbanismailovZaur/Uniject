using System;
using System.Collections.Generic;
using Uniject.Bindings;
using Uniject.Contexts;
using Uniject.Reflection;
using UnityEngine;

namespace Uniject.InstanceGetters
{
    public class InstanceGetterFromComponentInHierarchy : InstanceGetter
    {
        public InstanceGetterFromComponentInHierarchy(Container container, Type concreteType) : base(container)
        {
            if (!TypeValidator.TypeIsInterfaceOrComponent(concreteType))
                throw new ArgumentException(
                    $"Type {concreteType} for {nameof(InstanceGetterFromComponentInHierarchy)} " +
                    "must be a Component or an interface.");
        }

        public override object GetInstance(
            Type concreteType,
            CreateOptions createOptions,
            InjectContext context)
        {
            var hierarchy = context.Container.GetSelfAndParents();
            var hasContext = false;
            foreach (var owner in hierarchy)
            {
                var current = owner.Context;
                if (current is null)
                    continue;

                if (current == null)
                    throw new InvalidOperationException(
                        $"{nameof(InstanceGetterFromComponentInHierarchy)} encountered a destroyed Context " +
                        "in the binding owner's container hierarchy.");

                hasContext = true;
                var component = FindInContext(current, owner, concreteType);
                if (component != null)
                    return component;
            }

            if (!hasContext)
                throw new InvalidOperationException(
                    $"{nameof(InstanceGetterFromComponentInHierarchy)} requires a live GameObjectContext " +
                    "or SceneContext in the binding owner's container hierarchy.");

            var checkedContexts = new List<string>();
            foreach (var owner in hierarchy)
            {
                if (owner.Context != null)
                    checkedContexts.Add($"{owner.Context.GetType().Name} on GameObject '{owner.Context.gameObject.name}'");
            }

            throw new InvalidOperationException(
                $"{nameof(InstanceGetterFromComponentInHierarchy)} could not find a component assignable to type " +
                $"{concreteType}. Checked contexts: {string.Join(" -> ", checkedContexts)}.");
        }

        private static Component FindInContext(Context context, Container owner, Type type)
        {
            if (context is GameObjectContext)
            {
                var result = FindFromRoot(context.transform, type, owner);
                if (result != null)
                    return result;
            }
            else if (context is SceneContext)
            {
                var scene = context.gameObject.scene;
                if (!scene.IsValid() || !scene.isLoaded)
                    throw new InvalidOperationException(
                        $"{nameof(InstanceGetterFromComponentInHierarchy)} cannot search " +
                        $"{context.GetType().Name} because its Scene is invalid or not loaded.");

                var pool = StaticCollections.collectionPool;
                var roots = pool.SpawnList<GameObject>();
                try
                {
                    scene.GetRootGameObjects(roots);
                    foreach (var root in roots)
                    {
                        var result = FindFromRoot(root.transform, type, owner);
                        if (result != null)
                            return result;
                    }
                }
                finally
                {
                    pool.DespawnList(roots);
                }
            }
            else
                throw new InvalidOperationException(
                    $"{nameof(InstanceGetterFromComponentInHierarchy)} does not support Context type " +
                    $"{context.GetType()}. Only GameObjectContext and SceneContext are supported.");

            return FindFromRoot(owner.ParentTransformForGameObjects, type, owner);
        }

        private static Component FindFromRoot(Transform root, Type type, Container owner)
        {
            if (root == null)
                return null;

            // Unity ищет в глубину. Достаточно проверить границы на пути к первому совпадению.
            var candidate = root.GetComponentInChildren(type, true);
            if (candidate == null)
                return null;

            var pool = StaticCollections.collectionPool;
            var contexts = pool.SpawnList<Context>();
            try
            {
                candidate.GetComponentsInParent(true, contexts);
                if (!HasLogicalDescendantContext(owner, contexts))
                    return candidate.gameObject.TryGetComponent(type, out var first) ? first : null;

                // Первое совпадение скрыто дочерним контейнером. Проверяем оставшиеся ветви.
                root.GetComponentsInParent(true, contexts);
                if (HasLogicalDescendantContext(owner, contexts))
                    return null;

                var pending = pool.SpawnStack<Transform>();
                try
                {
                    pending.Push(root);
                    while (pending.TryPop(out var current))
                    {
                        current.GetComponents(contexts);
                        if (HasLogicalDescendantContext(owner, contexts))
                            continue;

                        if (current.TryGetComponent(type, out var component))
                            return component;

                        for (var i = current.childCount - 1; i >= 0; i--)
                            pending.Push(current.GetChild(i));
                    }
                }
                finally
                {
                    pool.DespawnStack(pending);
                }
            }
            finally
            {
                pool.DespawnList(contexts);
            }

            return null;
        }

        private static bool HasLogicalDescendantContext(Container contextContainer, List<Context> contexts)
        {
            foreach (var context in contexts)
            {
                if (context == null || context.Container == null)
                    continue;

                if (context.Container.IsStrictDescendantOf(contextContainer))
                    return true;
            }

            return false;
        }
    }
}
