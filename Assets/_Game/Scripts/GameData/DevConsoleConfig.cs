using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData
{
    [CreateAssetMenu(fileName = "DevConsoleConfig", menuName = "Night Hotel/Dev Console Config")]
    public sealed class DevConsoleConfig : ScriptableObject
    {
        [SerializeField, Required] private GameObject coffeeCupPrefab;

        public GameObject CoffeeCupPrefab => coffeeCupPrefab;
    }
}
