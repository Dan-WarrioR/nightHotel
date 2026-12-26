using System;
using System.Collections.Generic;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Doors
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DoorSlide : MonoBehaviour
    {
        [Serializable]
        private sealed class SlidingPanel
        {
            [SerializeField, Required] private Transform panel;
            [SerializeField] private Vector3 openOffset;

            public Transform Panel => panel;
            public Vector3 OpenOffset => openOffset;
        }

        private const float ClosedAmount = 0f;
        private const float OpenAmount = 1f;

        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider presenceTrigger;
        [SerializeField, Required, FoldoutGroup("References")] private List<SlidingPanel> panels = new();
        [SerializeField] private float openTime = 0.8f;
        [SerializeField] private Ease openEase = Ease.InOutSine;
        [SerializeField] private float closeTime = 1.2f;
        [SerializeField] private Ease closeEase = Ease.InOutSine;

        private readonly List<CharacterController> _occupants = new();
        private Vector3[] _closedLocalPositions;
        private float _openAmount;
        private Tween _slideTween;

#if UNITY_EDITOR
        private void OnValidate()
        {
            presenceTrigger ??= GetComponent<BoxCollider>();
        }
#endif

        private void Awake()
        {
            Debug.Assert(presenceTrigger.isTrigger, $"{name}: presence collider must be a trigger.", this);
            Debug.Assert(panels.Count > 0, $"{name}: sliding door needs at least one panel.", this);
            Debug.Assert(openTime > 0f && closeTime > 0f, $"{name}: open and close times must be positive.", this);

            _closedLocalPositions = new Vector3[panels.Count];
            for (int panelIndex = 0; panelIndex < panels.Count; panelIndex++)
            {
                Debug.Assert(panels[panelIndex].Panel, $"{name}: sliding panel {panelIndex} has no transform.", this);
                _closedLocalPositions[panelIndex] = panels[panelIndex].Panel.localPosition;
            }
        }

        private void OnDisable()
        {
            _occupants.Clear();
            _slideTween.Stop();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other is CharacterController controller && !_occupants.Contains(controller))
            {
                _occupants.Add(controller);
                RefreshTarget();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other is CharacterController controller && _occupants.Remove(controller))
            {
                RefreshTarget();
            }
        }

        private void RefreshTarget()
        {
            _occupants.RemoveAll(controller => !controller);
            SlideTo(_occupants.Count > 0 ? OpenAmount : ClosedAmount);
        }

        private void SlideTo(float targetAmount)
        {
            _slideTween.Stop();
            float remainingAmount = Mathf.Abs(targetAmount - _openAmount);
            if (remainingAmount <= 0f)
            {
                return;
            }

            bool isOpening = targetAmount > _openAmount;
            float duration = (isOpening ? openTime : closeTime) * remainingAmount;
            _slideTween = Tween.Custom(this, _openAmount, targetAmount, duration, (door, amount) => door.ApplyAmount(amount), isOpening ? openEase : closeEase);
        }

        private void ApplyAmount(float amount)
        {
            _openAmount = amount;
            for (int panelIndex = 0; panelIndex < panels.Count; panelIndex++)
            {
                var slidingPanel = panels[panelIndex];
                slidingPanel.Panel.localPosition = _closedLocalPositions[panelIndex] + slidingPanel.OpenOffset * amount;
            }
        }
    }
}
