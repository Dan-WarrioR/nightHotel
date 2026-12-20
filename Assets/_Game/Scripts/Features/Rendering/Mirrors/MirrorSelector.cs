using System.Collections.Generic;
using UnityEngine;

namespace NightHotel.Features.Rendering.Mirrors
{
    public sealed class MirrorSelector
    {
        private const float FullCoverage = 1f;
        private const int FrustumPlaneCount = 6;
        private const float OcclusionProbeOffset = 0.1f;

        private readonly List<MirrorCandidate> _candidates = new();
        private readonly Plane[] _frustumPlanes = new Plane[FrustumPlaneCount];
        private readonly Vector3[] _surfaceCorners = new Vector3[PlanarMirror.SurfaceCornerCount];

        public IReadOnlyList<MirrorCandidate> Select(Camera viewerCamera, IReadOnlyList<PlanarMirror> mirrors, int maxCount, LayerMask occluderLayers)
        {
            _candidates.Clear();
            GeometryUtility.CalculateFrustumPlanes(viewerCamera, _frustumPlanes);
            Vector3 viewerPosition = viewerCamera.transform.position;

            for (int index = 0; index < mirrors.Count; index++)
            {
                var mirror = mirrors[index];
                if (IsVisible(mirror, viewerPosition) && !IsOccluded(mirror, viewerPosition, occluderLayers))
                {
                    _candidates.Add(new MirrorCandidate(mirror, CalculateScreenCoverage(viewerCamera, mirror)));
                }
            }

            _candidates.Sort(CompareByCoverageDescending);
            if (_candidates.Count > maxCount)
            {
                _candidates.RemoveRange(maxCount, _candidates.Count - maxCount);
            }

            return _candidates;
        }

        private bool IsVisible(PlanarMirror mirror, Vector3 viewerPosition)
        {
            if (!mirror.IsFacing(viewerPosition))
            {
                return false;
            }

            Bounds bounds = mirror.SurfaceBounds;
            float maxDistance = mirror.MaxRenderDistance;
            return bounds.SqrDistance(viewerPosition) <= maxDistance * maxDistance
                && GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds);
        }

        private bool IsOccluded(PlanarMirror mirror, Vector3 viewerPosition, LayerMask occluderLayers)
        {
            Vector3 probeOffset = mirror.PlaneNormal * OcclusionProbeOffset;
            if (!IsLineBlocked(viewerPosition, mirror.PlanePosition + probeOffset, occluderLayers))
            {
                return false;
            }

            mirror.GetSurfaceCorners(_surfaceCorners);
            foreach (Vector3 corner in _surfaceCorners)
            {
                if (!IsLineBlocked(viewerPosition, corner + probeOffset, occluderLayers))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsLineBlocked(Vector3 from, Vector3 to, LayerMask occluderLayers)
        {
            return Physics.Linecast(from, to, occluderLayers, QueryTriggerInteraction.Ignore);
        }

        private float CalculateScreenCoverage(Camera viewerCamera, PlanarMirror mirror)
        {
            mirror.GetSurfaceCorners(_surfaceCorners);

            var viewportMin = new Vector2(float.MaxValue, float.MaxValue);
            var viewportMax = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 corner in _surfaceCorners)
            {
                Vector3 viewportPoint = viewerCamera.WorldToViewportPoint(corner);
                if (viewportPoint.z <= 0f)
                {
                    return FullCoverage;
                }

                viewportMin = Vector2.Min(viewportMin, viewportPoint);
                viewportMax = Vector2.Max(viewportMax, viewportPoint);
            }

            viewportMin = Vector2.Max(viewportMin, Vector2.zero);
            viewportMax = Vector2.Min(viewportMax, Vector2.one);
            Vector2 size = Vector2.Max(viewportMax - viewportMin, Vector2.zero);
            return size.x * size.y;
        }

        private static int CompareByCoverageDescending(MirrorCandidate first, MirrorCandidate second)
        {
            return second.Coverage.CompareTo(first.Coverage);
        }
    }
}
