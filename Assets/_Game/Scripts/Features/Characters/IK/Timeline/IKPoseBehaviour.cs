using NightHotel.Features.Characters.IK.Poses;
using UnityEngine.Playables;

namespace NightHotel.Features.Characters.IK.Timeline
{
    public sealed class IKPoseBehaviour : PlayableBehaviour
    {
        public IKPose Pose { get; private set; }
        public float Grip { get; private set; }

        public void Setup(IKPose pose, float grip)
        {
            Pose = pose;
            Grip = grip;
        }
    }
}
