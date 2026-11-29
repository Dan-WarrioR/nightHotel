using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterLook), typeof(CharacterInteractor))]
    [RequireComponent(typeof(CharacterInventory))]
    public sealed class Character : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterInteractor interactor;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterInventory inventory;

        public CharacterMovement Movement => movement;
        public CharacterLook Look => look;
        public CharacterInteractor Interactor => interactor;
        public CharacterInventory Inventory => inventory;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            look ??= GetComponent<CharacterLook>();
            interactor ??= GetComponent<CharacterInteractor>();
            inventory ??= GetComponent<CharacterInventory>();
        }
#endif
    }
}