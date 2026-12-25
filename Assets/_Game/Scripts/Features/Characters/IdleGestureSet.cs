using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [CreateAssetMenu(fileName = "IdleGestureSet", menuName = "Night Hotel/Characters/Idle Gesture Set")]
    public sealed class IdleGestureSet : ScriptableObject
    {
        [SerializeField] private List<string> gestureStates = new();
        [SerializeField, MinMaxSlider(1f, 120f, true)] private Vector2 delayRange = new(10f, 25f);

        public IReadOnlyList<string> GestureStates => gestureStates;
        public Vector2 DelayRange => delayRange;
    }
}
