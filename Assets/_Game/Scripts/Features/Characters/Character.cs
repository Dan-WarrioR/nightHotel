using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterLook))]
    public sealed class Character : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;

        public CharacterMovement Movement => movement;
        public CharacterLook Look => look;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            look ??= GetComponent<CharacterLook>();
        }
#endif
    }
}