using System;
using System.Collections.Generic;
using NightHotel.GameData.Items;
using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    public sealed class CharacterInventory : MonoBehaviour
    {
        [Serializable]
        public struct ItemStack
        {
            [SerializeField, Required] private Item item;
            [SerializeField] private int quantity;

            public Item Item => item;
            public int Quantity => quantity;
        }

        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;
        [SerializeField] private List<ItemStack> defaultItems = new();

        [ShowInInspector, ReadOnly] private readonly Dictionary<Item, int> _itemQuantities = new();

        public int GetQuantity(Item item)
        {
            Debug.Assert(item != null, "Inventory item is null.", this);
            return item != null && _itemQuantities.TryGetValue(item, out int heldQuantity) ? heldQuantity : 0;
        }

        public bool Has(Item item, int quantity = 1)
        {
            return GetQuantity(item) >= quantity;
        }

        public void Add(Item item, int quantity = 1)
        {
            if (!IsValidRequest(item, quantity))
            {
                return;
            }

            int totalQuantity = GetQuantity(item) + quantity;
            _itemQuantities[item] = totalQuantity;
            eventBus.Raise(GameTag.Inventory_Events_Added, new InventoryItemEventArgs(item, quantity, totalQuantity));
        }

        public bool Remove(Item item, int quantity = 1)
        {
            if (!IsValidRequest(item, quantity))
            {
                return false;
            }

            int heldQuantity = GetQuantity(item);
            if (heldQuantity < quantity)
            {
                return false;
            }

            int totalQuantity = heldQuantity - quantity;
            if (totalQuantity == 0)
            {
                _itemQuantities.Remove(item);
            }
            else
            {
                _itemQuantities[item] = totalQuantity;
            }

            eventBus.Raise(GameTag.Inventory_Events_Removed, new InventoryItemEventArgs(item, quantity, totalQuantity));
            return true;
        }

        private void Awake()
        {
            foreach (ItemStack defaultItem in defaultItems)
            {
                Add(defaultItem.Item, defaultItem.Quantity);
            }
        }

        private bool IsValidRequest(Item item, int quantity)
        {
            bool isValid = item != null && quantity > 0;
            Debug.Assert(isValid, $"Invalid inventory request: item '{item}', quantity {quantity}.", this);
            return isValid;
        }
    }
}
