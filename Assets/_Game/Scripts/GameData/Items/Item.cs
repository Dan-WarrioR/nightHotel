using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData.Items
{
    [CreateAssetMenu(fileName = "Item", menuName = "Night Hotel/Item")]
    public sealed class Item : ScriptableObject
    {
        [SerializeField, Required] private GameTagSo gameTag;

        public GameTag Tag => gameTag;
    }
}
