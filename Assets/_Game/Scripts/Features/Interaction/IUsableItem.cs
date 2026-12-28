using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;

namespace NightHotel.Features.Interaction
{
    public interface IUsableItem
    {
        public bool CanUse { get; }

        public UniTask UseAsync(Character user, CancellationToken cancellationToken);
    }
}
