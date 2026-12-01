using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterIK : MonoBehaviour
    {
        [Serializable]
        private sealed class LimbSettings
        {
            [SerializeField] private Vector3 hintOffset;
            [SerializeField, Range(0.1f, 1f)] private float rotationLead = 0.7f;

            public LimbSettings()
            {
            }

            public LimbSettings(Vector3 hintOffset)
            {
                this.hintOffset = hintOffset;
            }

            public Vector3 HintOffset => hintOffset;
            public float RotationLead => rotationLead;
        }

        private const int LimbCount = 4;
        private const float HintMidpointFraction = 0.5f;
        private static readonly float[] FingerCurlAngles = { 55f, 70f, 45f };
        private static readonly float[] ThumbCurlAngles = { 10f, 20f, 30f };

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, FoldoutGroup("Limbs")] private LimbSettings leftHand = new(new Vector3(-0.15f, -0.25f, 0f));
        [SerializeField, FoldoutGroup("Limbs")] private LimbSettings rightHand = new(new Vector3(0.15f, -0.25f, 0f));
        [SerializeField, FoldoutGroup("Limbs")] private LimbSettings leftFoot = new(new Vector3(0f, 0f, 0.3f));
        [SerializeField, FoldoutGroup("Limbs")] private LimbSettings rightFoot = new(new Vector3(0f, 0f, 0.3f));
        [SerializeField, BoxGroup("Hands"), Range(0f, 1f)] private float fingerCurl = 0.8f;

        private readonly IKLimb[] _limbs = new IKLimb[LimbCount];
        private readonly LimbSettings[] _limbSettings = new LimbSettings[LimbCount];

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
        }
#endif

        public IKLimb GetLimb(AvatarIKGoal goal)
        {
            IKLimb limb = _limbs[(int)goal];
            Debug.Assert(limb != null, $"{goal} IK limb is unavailable.", this);
            return limb;
        }

        private void Awake()
        {
            _limbSettings[(int)AvatarIKGoal.LeftHand] = leftHand;
            _limbSettings[(int)AvatarIKGoal.RightHand] = rightHand;
            _limbSettings[(int)AvatarIKGoal.LeftFoot] = leftFoot;
            _limbSettings[(int)AvatarIKGoal.RightFoot] = rightFoot;

            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                var goal = (AvatarIKGoal)limbIndex;
                if (LimbFrame.TryCreate(animator, goal, out LimbFrame frame))
                {
                    _limbs[limbIndex] = new IKLimb(frame);
                }
                else
                {
                    Debug.LogError($"{goal} bones are missing, its IK is disabled.", this);
                }
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            Transform root = animator.transform;
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                IKLimb limb = _limbs[limbIndex];
                var goal = (AvatarIKGoal)limbIndex;
                var hint = (AvatarIKHint)limbIndex;
                if (limb == null || !limb.IsActive)
                {
                    animator.SetIKPositionWeight(goal, 0f);
                    animator.SetIKHintPositionWeight(hint, 0f);
                    continue;
                }

                IKTarget target = limb.Target;
                Quaternion boneRotation = limb.Frame.GetBoneRotation(target.Rotation);
                Vector3 bonePosition = limb.Frame.GetBonePosition(target.Position + limb.Offset, boneRotation);
                animator.SetIKPositionWeight(goal, limb.Weight);
                animator.SetIKPosition(goal, bonePosition);

                Vector3 hintPosition = Vector3.Lerp(limb.Frame.RootBone.position, bonePosition, HintMidpointFraction) + root.TransformDirection(_limbSettings[limbIndex].HintOffset);
                animator.SetIKHintPositionWeight(hint, limb.Weight);
                animator.SetIKHintPosition(hint, hintPosition);
            }
        }

        private void LateUpdate()
        {
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                IKLimb limb = _limbs[limbIndex];
                if (limb == null)
                {
                    continue;
                }

                LimbSettings settings = _limbSettings[limbIndex];
                if (limb.IsActive)
                {
                    float rotationWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(limb.Weight / settings.RotationLead));
                    Transform endBone = limb.Frame.EndBone;
                    endBone.rotation = Quaternion.Slerp(endBone.rotation, limb.Frame.GetBoneRotation(limb.Target.Rotation), rotationWeight);
                }

                float curl = limb.Grip * fingerCurl;
                if (curl > 0f && limb.Frame.HasFingers)
                {
                    ApplyFingerCurl(limb.Frame, curl);
                }
            }
        }

        private static void ApplyFingerCurl(LimbFrame frame, float curl)
        {
            Vector3 palmNormal = -frame.Up;
            Vector3 fingerHinge = Vector3.Cross(frame.Forward, palmNormal).normalized;
            for (int fingerIndex = 0; fingerIndex < LimbFrame.FingerCount; fingerIndex++)
            {
                bool isThumb = fingerIndex == LimbFrame.ThumbIndex;
                Vector3 hinge = isThumb ? GetThumbHinge(frame, palmNormal) : fingerHinge;
                if (hinge == Vector3.zero)
                {
                    continue;
                }

                float[] curlAngles = isThumb ? ThumbCurlAngles : FingerCurlAngles;
                for (int jointIndex = 0; jointIndex < LimbFrame.JointsPerFinger; jointIndex++)
                {
                    Transform joint = frame.GetFingerJoint(fingerIndex, jointIndex);
                    if (joint != null)
                    {
                        joint.rotation = Quaternion.AngleAxis(curlAngles[jointIndex] * curl, hinge) * joint.rotation;
                    }
                }
            }
        }

        private static Vector3 GetThumbHinge(LimbFrame frame, Vector3 palmNormal)
        {
            Transform thumbProximal = frame.GetFingerJoint(LimbFrame.ThumbIndex, 0);
            Transform thumbIntermediate = frame.GetFingerJoint(LimbFrame.ThumbIndex, 1);
            if (thumbProximal == null || thumbIntermediate == null)
            {
                return Vector3.zero;
            }

            return Vector3.Cross(thumbIntermediate.position - thumbProximal.position, palmNormal).normalized;
        }
    }
}
