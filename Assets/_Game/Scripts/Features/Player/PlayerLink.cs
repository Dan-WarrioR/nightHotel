using NightHotel.Features.Characters;

namespace NightHotel.Features.Player
{
    public sealed class PlayerLink
    {
        public Character Player { get; private set; }

        public void Attach(Character player)
        {
            Player = player;
        }

        public void Detach(Character player)
        {
            if (Player == player)
            {
                Player = null;
            }
        }
    }
}
