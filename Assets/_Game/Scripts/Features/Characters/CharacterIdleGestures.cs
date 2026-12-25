using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterIdleGestures : MonoBehaviour
    {
        public const string GestureTag = "Gesture";

        private const int BaseLayerIndex = 0;
        private const string HandsLayerName = "Hands";
        private const float MaxIdleSpeed = 0.05f;
        private static readonly int IdleStateHash = Animator.StringToHash("Idle");

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private Character character;
        [SerializeField, Required, BoxGroup("Gestures")] private IdleGestureSet defaultSet;
        [SerializeField, BoxGroup("Gestures")] private float fadeDuration = 0.4f;

        public IdleGestureSet DefaultSet => defaultSet;
        public IdleGestureSet ActiveSet => _activeSet;

        private readonly List<IdleGestureSet> _zoneSets = new();
        private IdleGestureSet _activeSet;
        private int _handsLayerIndex;
        private int _lastGestureIndex = -1;
        private float _delay;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
            character ??= GetComponentInParent<Character>();
            fadeDuration = Mathf.Max(0.01f, fadeDuration);
        }
#endif

        public void AddSet(IdleGestureSet gestureSet)
        {
            Debug.Assert(gestureSet, "Idle gesture set is missing.", this);
            _zoneSets.Add(gestureSet);
        }

        public void RemoveSet(IdleGestureSet gestureSet)
        {
            int index = _zoneSets.LastIndexOf(gestureSet);
            Debug.Assert(index >= 0, $"Idle gesture set {(gestureSet ? gestureSet.name : "null")} was never added.", this);
            if (index >= 0)
            {
                _zoneSets.RemoveAt(index);
            }
        }

        private void Awake()
        {
            _handsLayerIndex = animator.GetLayerIndex(HandsLayerName);
            Debug.Assert(_handsLayerIndex >= 0, $"Animator has no {HandsLayerName} layer.", this);
            Debug.Assert(defaultSet.GestureStates.Count > 0, $"Default idle gesture set {defaultSet.name} is empty.", this);
            _activeSet = defaultSet;
            ResetDelay();
        }

        private void Update()
        {
            var resolvedSet = ResolveActiveSet();
            if (resolvedSet != _activeSet)
            {
                _activeSet = resolvedSet;
                _lastGestureIndex = -1;
                ResetDelay();
            }

            bool isGesturing = IsGesturing();
            FadeHandsLayer(isGesturing ? 0f : 1f);

            if (!CanGesture())
            {
                ResetDelay();
                if (isGesturing && character.HeldItem.IsHolding)
                {
                    animator.CrossFadeInFixedTime(IdleStateHash, fadeDuration, BaseLayerIndex);
                }

                return;
            }

            if (isGesturing)
            {
                return;
            }

            _delay -= Time.deltaTime;
            if (_delay <= 0f)
            {
                PlayNextGesture();
            }
        }

        private IdleGestureSet ResolveActiveSet()
        {
            var emotion = character.Expressions.CurrentPreset;
            if (emotion && emotion.IdleGestures)
            {
                return emotion.IdleGestures;
            }

            return _zoneSets.Count > 0 ? _zoneSets[_zoneSets.Count - 1] : defaultSet;
        }

        private bool CanGesture()
        {
            return _activeSet.GestureStates.Count > 0
                && !character.Movement.IsCrouching
                && !character.Seating.IsSeated
                && !character.HeldItem.IsHolding
                && !character.Actions.IsPlaying
                && character.Movement.HorizontalVelocity.sqrMagnitude <= MaxIdleSpeed * MaxIdleSpeed;
        }

        private bool IsGesturing()
        {
            var stateInfo = animator.IsInTransition(BaseLayerIndex)
                ? animator.GetNextAnimatorStateInfo(BaseLayerIndex)
                : animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);
            return stateInfo.IsTag(GestureTag);
        }

        private void PlayNextGesture()
        {
            var gestureStates = _activeSet.GestureStates;
            int offset = _lastGestureIndex < 0 || gestureStates.Count == 1
                ? Random.Range(0, gestureStates.Count)
                : Random.Range(1, gestureStates.Count);
            _lastGestureIndex = (Mathf.Max(_lastGestureIndex, 0) + offset) % gestureStates.Count;
            animator.CrossFadeInFixedTime(gestureStates[_lastGestureIndex], fadeDuration, BaseLayerIndex);
            ResetDelay();
        }

        // The hands layer holds relaxed fingers all the time, which would override the finger poses of a gesture.
        private void FadeHandsLayer(float targetWeight)
        {
            float weight = Mathf.MoveTowards(animator.GetLayerWeight(_handsLayerIndex), targetWeight, Time.deltaTime / fadeDuration);
            animator.SetLayerWeight(_handsLayerIndex, weight);
        }

        private void ResetDelay()
        {
            Vector2 delayRange = _activeSet.DelayRange;
            _delay = Random.Range(delayRange.x, delayRange.y);
        }
    }
}
