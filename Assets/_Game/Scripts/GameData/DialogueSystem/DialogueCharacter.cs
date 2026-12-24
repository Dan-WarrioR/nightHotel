using UnityEngine;

namespace NightHotel.GameData.DialogueSystem
{
    [CreateAssetMenu(fileName = "DialogueCharacter", menuName = "Night Hotel/Dialogue Character")]
    public sealed class DialogueCharacter : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private Color color = Color.white;

        public string DisplayName => displayName;
        public Color Color => color;
    }
}
