using System;
using System.IO;
using Uniject.Attributes;
using Uniject.Contexts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Uniject
{
    public class SceneLoader
    {
        private readonly Container _container;

        [Inject]
        public SceneLoader(Container container) => _container = container;

        public async Awaitable LoadSceneAdditiveAsync(int sceneBuildIndex, LocalPhysicsMode localPhysicsMode = LocalPhysicsMode.None,
            Action<Container> installMethod = null)
        {
            string scenePath = SceneUtility.GetScenePathByBuildIndex(sceneBuildIndex);
            string sceneName = Path.GetFileNameWithoutExtension(scenePath);
            await LoadSceneAdditiveAsync(sceneName, localPhysicsMode, installMethod);
        }

        public async Awaitable LoadSceneAdditiveAsync(string sceneName, LocalPhysicsMode localPhysicsMode = LocalPhysicsMode.None,
            Action<Container> installMethod = null)
        {
            Scene loadedScene = default;
            void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != sceneName)
                    return;
                    
                loadedScene = scene;
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            await SceneManager.LoadSceneAsync(sceneName, new LoadSceneParameters(LoadSceneMode.Additive, localPhysicsMode));
            SceneManager.sceneLoaded -= OnSceneLoaded;

            var rootObjects = loadedScene.GetRootGameObjects();
            var sceneContext = default(SceneContext);

            foreach (var gameObject in rootObjects)
            {
                if (gameObject.TryGetComponent(out sceneContext))   
                    break;
            }

            sceneContext.Initialize(_container);
            installMethod?.Invoke(sceneContext.Container);
        }
    }
}
