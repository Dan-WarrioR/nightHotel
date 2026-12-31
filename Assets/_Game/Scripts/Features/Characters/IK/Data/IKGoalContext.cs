using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;

namespace NightHotel.Features.Characters.IK.Data
{
    public readonly struct IKGoalContext
    {
        public LimbFrame Frame { get; }
        public IKPose Pose { get; }

        public IKGoalContext(LimbFrame frame, IKPose pose)
        {
            Frame = frame;
            Pose = pose;
        }
    }
}
