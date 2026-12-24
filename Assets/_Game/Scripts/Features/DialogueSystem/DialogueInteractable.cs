using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Interaction;
using NightHotel.GameData.DialogueSystem;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField, Required, FoldoutGroup("References")] private DialogueRunner runner;
        [SerializeField, Required] private Dialogue dialogue;

        public bool CanInteract => !runner.IsPlaying;

        public bool Interact(Character interactor)
        {
            runner.PlayAsync(dialogue, destroyCancellationToken).Forget();
            return true;
        }
    }
}
