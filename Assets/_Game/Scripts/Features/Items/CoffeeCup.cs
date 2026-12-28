using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Interaction;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Items
{
    [RequireComponent(typeof(HoldableItem))]
    public sealed class CoffeeCup : MonoBehaviour, IUsableItem
    {
        [SerializeField, BoxGroup("Animation")] private string drinkState = "CupDrink";
        [SerializeField, BoxGroup("Look"), Range(0f, 80f)] private float maxLookUpWhileDrinking = 30f;
        [SerializeField, BoxGroup("Look"), Range(0f, 80f)] private float maxLookDownWhileDrinking = 15f;

        public bool CanUse => true;

        public async UniTask UseAsync(Character user, CancellationToken cancellationToken)
        {
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            user.Look.LimitPitch(maxLookUpWhileDrinking, maxLookDownWhileDrinking);
            try
            {
                await user.HeldItem.PlayHandStateAsync(drinkState, lifetime.Token);
            }
            finally
            {
                if (user)
                {
                    user.Look.ReleasePitchLimit();
                }
            }
        }
    }
}
