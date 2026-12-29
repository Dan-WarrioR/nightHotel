using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    public sealed class HandSteadiness
    {
        private readonly Transform _view;
        private readonly LimbFrame _hand;
        private float _weight;
        private Vector3 _steadyLocalPosition;
        private Quaternion _steadyLocalRotation;

        public HandSteadiness(Transform view, LimbFrame hand)
        {
            Debug.Assert(view != null && hand != null, "Hand steadiness needs a view and a hand frame.");
            _view = view;
            _hand = hand;
        }

        public void Reset()
        {
            _weight = 0f;
        }

        public void Apply(bool isActive, float steadiness, float sharpness, float fadeDuration, float deltaTime)
        {
            float previousWeight = _weight;
            _weight = Mathf.MoveTowards(_weight, isActive ? steadiness : 0f, deltaTime / fadeDuration);
            if (_weight <= 0f)
            {
                return;
            }

            Vector3 handPosition = _hand.AnchorPosition;
            Quaternion handRotation = _hand.AnchorRotation;
            Vector3 localPosition = _view.InverseTransformPoint(handPosition);
            Quaternion localRotation = Quaternion.Inverse(_view.rotation) * handRotation;
            if (previousWeight <= 0f)
            {
                _steadyLocalPosition = localPosition;
                _steadyLocalRotation = localRotation;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-sharpness * deltaTime);
                _steadyLocalPosition = Vector3.Lerp(_steadyLocalPosition, localPosition, blend);
                _steadyLocalRotation = Quaternion.Slerp(_steadyLocalRotation, localRotation, blend);
            }

            var goal = new IKGoal
            {
                Position = Vector3.Lerp(handPosition, _view.TransformPoint(_steadyLocalPosition), _weight),
                Rotation = Quaternion.Slerp(handRotation, _view.rotation * _steadyLocalRotation, _weight),
                Hint = _hand.MiddleBone.position,
                Weight = 1f,
                RotationWeight = 1f,
            };
            IKLimbSolver.Solve(_hand, goal, null, null, IKAnchor.Palm);
        }
    }
}
