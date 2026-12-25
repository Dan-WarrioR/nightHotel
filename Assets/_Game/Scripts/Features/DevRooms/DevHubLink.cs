namespace NightHotel.Features.DevRooms
{
    public sealed class DevHubLink
    {
        public DevHub Hub { get; private set; }

        public void Attach(DevHub hub)
        {
            Hub = hub;
        }

        public void Detach(DevHub hub)
        {
            if (Hub == hub)
            {
                Hub = null;
            }
        }
    }
}
