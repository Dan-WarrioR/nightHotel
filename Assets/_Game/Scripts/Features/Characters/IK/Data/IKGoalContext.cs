using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;

namespace NightHotel.Features.Characters.IK.Data
{
    public readonly struct IKGoalContext
    {
        public IKGoalContext(LimbFrame frame, IKPose pose)
        {
            Frame = frame;
            Pose = pose;
        }

        public LimbFrame Frame { get; }
        public IKPose Pose { get; }
    }
}
