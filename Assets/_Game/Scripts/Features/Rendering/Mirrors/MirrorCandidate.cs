namespace NightHotel.Features.Rendering.Mirrors
{
    public readonly struct MirrorCandidate
    {
        public PlanarMirror Mirror { get; }
        public float Coverage { get; }

        public MirrorCandidate(PlanarMirror mirror, float coverage)
        {
            Mirror = mirror;
            Coverage = coverage;
        }
    }
}
