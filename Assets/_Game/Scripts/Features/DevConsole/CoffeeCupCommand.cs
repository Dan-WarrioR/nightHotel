using DanWRTools.DevConsole;
using NightHotel.Features.Interaction;
using NightHotel.Features.Player;
using NightHotel.GameData;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace NightHotel.Features.DevConsole
{
    public sealed class CoffeeCupCommand : ConsoleCommand
    {
        private const string PlayerLayerName = "Player";
        private const float SpawnForwardDistance = 0.7f;
        private const float SpawnProbeHeight = 1.2f;
        private const float SpawnProbeDistance = 3f;

        public override string Name => "coffee";

        public override string Description => "Puts a coffee cup in the player's hand; it rests on the floor in front of the player when put away.";

        private PlayerLink _playerLink;
        private DevConsoleConfig _config;

        [Inject]
        public void Construct(PlayerLink playerLink, DevConsoleConfig config)
        {
            _playerLink = playerLink;
            _config = config;
        }

        protected override void Execute()
        {
            var player = _playerLink.Player;
            if (!player)
            {
                Debug.LogWarning("No player in the loaded scenes");
                return;
            }

            if (player.HeldItem.IsHolding)
            {
                Debug.LogWarning("The player already holds an item");
                return;
            }

            var playerTransform = player.transform;
            Vector3 probeOrigin = playerTransform.position + playerTransform.forward * SpawnForwardDistance + Vector3.up * SpawnProbeHeight;
            int probeLayers = Physics.DefaultRaycastLayers & ~LayerMask.GetMask(PlayerLayerName);
            bool isGrounded = Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit groundHit, SpawnProbeDistance, probeLayers, QueryTriggerInteraction.Ignore);
            Vector3 restPosition = isGrounded ? groundHit.point : playerTransform.position + playerTransform.forward * SpawnForwardDistance;
            Quaternion restRotation = Quaternion.LookRotation(playerTransform.forward, Vector3.up);

            var cupObject = Object.Instantiate(_config.CoffeeCupPrefab, restPosition, restRotation);
            bool isHoldable = cupObject.TryGetComponent(out HoldableItem cup);
            Debug.Assert(isHoldable, "The coffee cup prefab has no HoldableItem.", cupObject);
            SceneManager.MoveGameObjectToScene(cupObject, isGrounded ? groundHit.collider.gameObject.scene : player.gameObject.scene);
            player.HeldItem.Hold(cup);
        }
    }
}
