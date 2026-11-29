using UltEvents;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class InteractionFocusEvents : MonoBehaviour, IInteractionFocusListener
    {
        [SerializeField] private UltEvent focusStarted = new();
        [SerializeField] private UltEvent focusEnded = new();

        public void OnFocusStarted()
        {
            focusStarted.Invoke();
        }

        public void OnFocusEnded()
        {
            focusEnded.Invoke();
        }
    }
}
