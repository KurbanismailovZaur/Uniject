using System;
using System.Collections.Generic;
using Uniject.Components;
using Uniject.Installers;
using UnityEngine;

namespace Uniject.Contexts
{
    public abstract class Context : MonoBehaviour
    {
        [SerializeField] protected bool _useSiblingInstallers = true;
        [SerializeField] protected List<MonoInstaller> _installers = new();
        [SerializeField] protected bool _injectInAllContextGameObjects = true;
        [SerializeField] protected List<MonoBehaviour> _injectTargets = new();
        [SerializeField] protected List<GameObjectContext> _gameObjectContexts = new();
        [SerializeField] protected Transform ParentTransformForGameObjects;
        
        public Container Container { get; protected set; }
        public bool IsInitialized { get; protected set; }
        public bool IsInstalled { get; protected set; }
        public bool IsBuilded { get; protected set; }

        protected abstract void InjectInAllContextGameObjects();

        public virtual void Initialize(Container parentContainer = null)
        {
            if (IsInitialized)
                return;
            
            IsInitialized = true;
            Container = new Container(parentContainer, ParentTransformForGameObjects, this); 

            foreach (var context in _gameObjectContexts)
                context.Initialize(Container);
        }

        public virtual void Install()
        {
            if (IsInstalled)
                return;

            IsInstalled = true;

            if (_useSiblingInstallers)
            {
                var pool = StaticCollections.collectionPool;
                var installers = pool.SpawnList<MonoInstaller>();
                try
                {
                    GetComponents(installers);
                    foreach (var installer in installers)
                        installer.Install(Container);
                }
                finally
                {
                    pool.DespawnList(installers);
                }
            }
            else
            {
                foreach (var installer in _installers)
                    installer.Install(Container);
            }

            if (_injectInAllContextGameObjects)
                InjectInAllContextGameObjects();
            else
            {
                foreach (var target in _injectTargets)
                {
                    if (target is InjectTargets injectTargetsComponent)
                        Container.AddToInjectionQueue(injectTargetsComponent.Targets);
                    else
                        Container.AddToInjectionQueue(target);
                }
            }

            foreach (var context in _gameObjectContexts)
                context.Install();
        }

        protected void InjectMonoBehavioursInHierarchies(
            IReadOnlyList<GameObject> rootGameObjects,
            Transform allowedGameObjectContextRoot = null)
        {
            if (rootGameObjects == null)
                throw new ArgumentNullException(nameof(rootGameObjects));

            var pool = StaticCollections.collectionPool;
            var targets = pool.SpawnList<MonoBehaviour>();
            try
            {
                for (var i = 0; i < rootGameObjects.Count; i++)
                {
                    var root = rootGameObjects[i];
                    if (root == null)
                        continue;

                    var rootTransform = root.transform;
                    if (rootTransform != allowedGameObjectContextRoot && root.TryGetComponent<GameObjectContext>(out _))
                        continue;

                    if (rootTransform.childCount == 0)
                    {
                        root.GetComponents(targets);
                        Enqueue(targets);
                    }
                    else
                        EnqueueBranch(rootTransform, targets);
                }
            }
            finally
            {
                pool.DespawnList(targets);
            }
        }

        private static bool HasNestedContext(List<MonoBehaviour> targets, Transform allowedRoot)
        {
            foreach (var target in targets)
            {
                if (target is GameObjectContext context && context.transform != allowedRoot)
                    return true;
            }

            return false;
        }

        private void EnqueueBranch(Transform root, List<MonoBehaviour> targets)
        {
            var pool = StaticCollections.collectionPool;
            var pending = pool.SpawnStack<Transform>();
            try
            {
                pending.Push(root);
                var canBatch = true;
                while (pending.TryPop(out var current))
                {
                    if (current != root && current.TryGetComponent<GameObjectContext>(out _))
                        continue;

                    // У узких ветвей проверяем границы до обхода дочерних объектов.
                    // У широких дешевле получить весь список одним вызовом Unity.
                    if (canBatch && current.childCount > 1)
                    {
                        current.GetComponentsInChildren(true, targets);
                        if (!HasNestedContext(targets, root))
                        {
                            Enqueue(targets);
                            continue;
                        }

                        // Второй полный обход поддеревьев здесь дал бы квадратичную
                        // сложность, если граница контекста находится глубоко внизу.
                        canBatch = false;
                    }

                    current.GetComponents(targets);
                    Enqueue(targets);
                    for (var i = current.childCount - 1; i >= 0; i--)
                        pending.Push(current.GetChild(i));
                }
            }
            finally
            {
                pool.DespawnStack(pending);
            }
        }

        private void Enqueue(List<MonoBehaviour> targets)
        {
            Container.ReserveInjectionQueue(targets.Count);
            foreach (var target in targets)
                Container.AddToInjectionQueue(target);
        }

        public virtual void Build()
        {
            if (IsBuilded)
                return;

            IsBuilded = true;

            Container.Build();

            foreach (var context in _gameObjectContexts)
                context.Build();
        }

        public void Run()
        {
            Initialize();
            Install();
            Build();
        }

        protected virtual void OnDestroy() => Container?.Dispose();
    }
}
