using NightHotel.Features.Characters;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PickableItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private CharacterInventory.ItemStack item;

        public void Interact(Character interactor)
        {
            interactor.Inventory.Add(item.Item, item.Quantity);
            Destroy(gameObject);
        }
    }
}
