using NightHotel.Core.HSM;
using NightHotel.GameData;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace NightHotel.Features.Composition
{
    public abstract class SceneLifetimeScope<TEntryState> : InspectorLifetimeScope where TEntryState : State
    {
        [SerializeField, Required] private GameScenesConfig scenesConfig;

        private bool _isCoreSceneRequested;

        protected override void Awake()
        {
            if (parentReference.Type != typeof(CoreLifetimeScope))
            {
                parentReference = ParentReference.Create<CoreLifetimeScope>();
            }

            RequestCoreScene();
            base.Awake();
        }

        protected sealed override void ConfigureServices(IContainerBuilder builder)
        {
            ConfigureScene(builder);
            builder.RegisterBuildCallback(EnterEntryState);
        }

        protected abstract void ConfigureScene(IContainerBuilder builder);

        private void RequestCoreScene()
        {
            if (_isCoreSceneRequested)
            {
                return;
            }

            _isCoreSceneRequested = true;
            string coreScenePath = scenesConfig.CoreScene.ScenePath;

            if (!SceneManager.GetSceneByPath(coreScenePath).isLoaded)
            {
                SceneManager.LoadSceneAsync(coreScenePath, LoadSceneMode.Additive);
            }
        }

        private static void EnterEntryState(IObjectResolver resolver)
        {
            resolver.Resolve<StateMachine>().ChangeState(resolver.Resolve<TEntryState>());
        }
    }
}
