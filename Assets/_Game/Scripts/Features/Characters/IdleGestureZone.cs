using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Collider))]
    public sealed class IdleGestureZone : MonoBehaviour
    {
        [SerializeField, Required] private IdleGestureSet gestureSet;
        [SerializeField, Required, FoldoutGroup("References")] private Collider zoneCollider;

        private readonly List<CharacterIdleGestures> _charactersInside = new();

#if UNITY_EDITOR
        private void OnValidate()
        {
            zoneCollider ??= GetComponent<Collider>();
        }
#endif

        private void Awake()
        {
            Debug.Assert(zoneCollider.isTrigger, $"{name} must use a trigger collider.", this);
        }

        private void OnDisable()
        {
            foreach (var idleGestures in _charactersInside)
            {
                if (idleGestures)
                {
                    idleGestures.RemoveSet(gestureSet);
                }
            }

            _charactersInside.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            var character = other.GetComponentInParent<Character>();
            if (!character || _charactersInside.Contains(character.IdleGestures))
            {
                return;
            }

            character.IdleGestures.AddSet(gestureSet);
            _charactersInside.Add(character.IdleGestures);
        }

        private void OnTriggerExit(Collider other)
        {
            var character = other.GetComponentInParent<Character>();
            if (!character || !_charactersInside.Remove(character.IdleGestures))
            {
                return;
            }

            character.IdleGestures.RemoveSet(gestureSet);
        }
    }
}
