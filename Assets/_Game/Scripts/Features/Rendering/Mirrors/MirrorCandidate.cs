namespace NightHotel.Features.Rendering.Mirrors
{
    public readonly struct MirrorCandidate
    {
        public MirrorCandidate(PlanarMirror mirror, float coverage)
        {
            Mirror = mirror;
            Coverage = coverage;
        }

        public PlanarMirror Mirror { get; }
        public float Coverage { get; }
    }
}
