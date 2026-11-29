using NightHotel.Features.Characters;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class DebugInteractable : MonoBehaviour, IInteractable
    {
        public void Interact(Character interactor)
        {
            Debug.Log($"{name} interacted by {interactor.name}", this);
        }
    }
}
