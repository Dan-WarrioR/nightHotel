using NightHotel.Features.Characters;

namespace NightHotel.Features.Interaction
{
    public interface IInteractable
    {
        public bool CanInteract => true;

        public bool CanInteractWith(Character interactor)
        {
            return CanInteract;
        }

        public bool Interact(Character interactor);
    }
}
