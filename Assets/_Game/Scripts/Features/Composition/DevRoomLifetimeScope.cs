using Cysharp.Threading.Tasks;
using NightHotel.Core;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public sealed class DevRoomLifetimeScope : InspectorLifetimeScope
    {
        [SerializeField, Required] private SceneReference hubScene;

        protected override void Awake()
        {
            parentReference = ParentReference.Create<GameplayLifetimeScope>();
            bool isHubLoaded = Find<GameplayLifetimeScope>();
            base.Awake();
            if (!isHubLoaded)
            {
                LoadHubAsync().Forget();
            }
        }

        protected override void ConfigureServices(IContainerBuilder builder)
        {
        }

        private async UniTaskVoid LoadHubAsync()
        {
            Debug.Assert(hubScene.IsAssigned, "Dev room scope has no hub scene.", this);
            await SceneManager.LoadSceneAsync(hubScene.ScenePath, LoadSceneMode.Additive).ToUniTask(cancellationToken: destroyCancellationToken);
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(hubScene.ScenePath));
        }
    }
}
