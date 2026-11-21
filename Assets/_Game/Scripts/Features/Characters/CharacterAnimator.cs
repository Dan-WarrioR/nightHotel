using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
        private const float LookTargetDistance = 10f;

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, BoxGroup("Locomotion")] private float moveDampTime = 0.1f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookWeight = 1f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookBodyWeight = 0.1f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookHeadWeight = 0.6f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookClampWeight = 0.5f;

        private Transform _head;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
            movement ??= GetComponentInParent<CharacterMovement>();
            look ??= GetComponentInParent<CharacterLook>();
        }
#endif

        private void Awake()
        {
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector3 localVelocity = movement.transform.InverseTransformDirection(movement.HorizontalVelocity);
            animator.SetFloat(MoveXHash, localVelocity.x, moveDampTime, deltaTime);
            animator.SetFloat(MoveZHash, localVelocity.z, moveDampTime, deltaTime);
            animator.SetBool(IsCrouchingHash, movement.IsCrouching);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            Vector3 lookTarget = _head.position + look.LookRotation * Vector3.forward * LookTargetDistance;
            animator.SetLookAtWeight(lookWeight, lookBodyWeight, lookHeadWeight, 0f, lookClampWeight);
            animator.SetLookAtPosition(lookTarget);
        }
    }
}