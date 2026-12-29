using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core;
using NightHotel.GameData;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightHotel.Features.SceneManagement
{
    public sealed class SceneLoader
    {
        private readonly GameScenesConfig _scenesConfig;

        public SceneLoader(GameScenesConfig scenesConfig)
        {
            _scenesConfig = scenesConfig;
        }

        public async UniTask LoadAsync(SceneReference scene, CancellationToken cancellationToken)
        {
            await SceneManager.LoadSceneAsync(scene.ScenePath, LoadSceneMode.Additive).ToUniTask(cancellationToken: cancellationToken);
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(scene.ScenePath));
        }

        public async UniTask LoadAdditiveAsync(SceneReference scene, CancellationToken cancellationToken)
        {
            await SceneManager.LoadSceneAsync(scene.ScenePath, LoadSceneMode.Additive).ToUniTask(cancellationToken: cancellationToken);
        }

        public async UniTask UnloadAsync(SceneReference scene, CancellationToken cancellationToken)
        {
            await SceneManager.UnloadSceneAsync(scene.ScenePath).ToUniTask(cancellationToken: cancellationToken);
        }

        public async UniTask UnloadAllExceptCoreAsync(CancellationToken cancellationToken)
        {
            Scene coreScene = SceneManager.GetSceneByPath(_scenesConfig.CoreScene.ScenePath);
            Debug.Assert(coreScene.IsValid(), "The Core scene must be loaded or loading before other scenes are unloaded.");
            await UniTask.WaitUntil(() => coreScene.isLoaded, cancellationToken: cancellationToken);

            var scenesToUnload = new List<Scene>();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (scene.isLoaded && scene.path != _scenesConfig.CoreScene.ScenePath)
                {
                    scenesToUnload.Add(scene);
                }
            }

            foreach (Scene scene in scenesToUnload)
            {
                await SceneManager.UnloadSceneAsync(scene).ToUniTask(cancellationToken: cancellationToken);
            }

            await Resources.UnloadUnusedAssets().ToUniTask(cancellationToken: cancellationToken);
        }
    }
}
