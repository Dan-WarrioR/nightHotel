using NightHotel.Features.Characters;
using NightHotel.Features.Interaction;
using NightHotel.GameData.Items;
using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Doors
{
    [RequireComponent(typeof(DoorSwing))]
    public sealed class DoorLock : MonoBehaviour, IInteractable
    {
        [SerializeField, Required] private Item key;
        [SerializeField, Required, FoldoutGroup("References")] private DoorSwing swing;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;

        public bool CanInteract => swing.IsLocked;

#if UNITY_EDITOR
        private void OnValidate()
        {
            swing ??= GetComponent<DoorSwing>();
        }
#endif

        public bool Interact(Character interactor)
        {
            if (!interactor.Inventory.Has(key))
            {
                eventBus.Raise(GameTag.Door_Locked);
                return false;
            }

            swing.IsLocked = false;
            eventBus.Raise(GameTag.Door_Unlocked);
            return true;
        }

        private void Awake()
        {
            swing.IsLocked = true;
        }
    }
}
