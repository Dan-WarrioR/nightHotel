using System;
using NightHotel.GameData.Items;

namespace NightHotel.Features.Characters
{
    public sealed class InventoryItemEventArgs : EventArgs
    {
        public Item Item { get; }
        public int ChangedQuantity { get; }
        public int TotalQuantity { get; }

        public InventoryItemEventArgs(Item item, int changedQuantity, int totalQuantity)
        {
            Item = item;
            ChangedQuantity = changedQuantity;
            TotalQuantity = totalQuantity;
        }
    }
}
