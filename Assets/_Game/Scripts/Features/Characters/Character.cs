using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterLook), typeof(CharacterInteractor))]
    public sealed class Character : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterInteractor interactor;

        public CharacterMovement Movement => movement;
        public CharacterLook Look => look;
        public CharacterInteractor Interactor => interactor;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            look ??= GetComponent<CharacterLook>();
            interactor ??= GetComponent<CharacterInteractor>();
        }
#endif
    }
}