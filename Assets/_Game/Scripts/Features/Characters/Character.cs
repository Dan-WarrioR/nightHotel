using NightHotel.Features.Characters.Expressions;
using NightHotel.Features.Characters.IK;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterLook), typeof(CharacterInteractor))]
    [RequireComponent(typeof(CharacterInventory), typeof(CharacterSeating))]
    public sealed class Character : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterSeating seating;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterInteractor interactor;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterInventory inventory;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterIK ik;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterExpressions expressions;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterHeldItem heldItem;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterActions actions;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterIdleGestures idleGestures;
        [SerializeField, FoldoutGroup("References")] private CharacterFlashlight flashlight;

        public CharacterMovement Movement => movement;
        public CharacterSeating Seating => seating;
        public CharacterLook Look => look;
        public CharacterInteractor Interactor => interactor;
        public CharacterInventory Inventory => inventory;
        public CharacterIK IK => ik;
        public CharacterExpressions Expressions => expressions;
        public CharacterHeldItem HeldItem => heldItem;
        public CharacterActions Actions => actions;
        public CharacterIdleGestures IdleGestures => idleGestures;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            seating ??= GetComponent<CharacterSeating>();
            look ??= GetComponent<CharacterLook>();
            interactor ??= GetComponent<CharacterInteractor>();
            inventory ??= GetComponent<CharacterInventory>();
            ik ??= GetComponentInChildren<CharacterIK>();
            expressions ??= GetComponentInChildren<CharacterExpressions>();
            heldItem ??= GetComponentInChildren<CharacterHeldItem>();
            actions ??= GetComponentInChildren<CharacterActions>();
            idleGestures ??= GetComponentInChildren<CharacterIdleGestures>();
            flashlight ??= GetComponentInChildren<CharacterFlashlight>();
        }
#endif

        public bool TryGetFlashlight(out CharacterFlashlight characterFlashlight)
        {
            characterFlashlight = flashlight;
            return flashlight;
        }
    }
}
