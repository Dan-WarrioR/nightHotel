using NightHotel.Features.Characters;

namespace NightHotel.Features.Interaction
{
    public interface IInteractable
    {
        public bool CanInteract => true;

        public void Interact(Character interactor);
    }
}
