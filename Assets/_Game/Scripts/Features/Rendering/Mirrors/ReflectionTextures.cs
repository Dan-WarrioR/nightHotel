using System.Collections.Generic;
using UnityEngine;

namespace NightHotel.Features.Rendering.Mirrors
{
    public sealed class ReflectionTextures
    {
        private const int DepthBufferBits = 24;
        private const int MinimumTextureSize = 16;
        private const float CoverageToResolution = 2f;
        private const float MinimumCoverageResolution = 0.25f;

        private readonly List<RenderTexture> _activeTextures = new();

        public RenderTexture Get(Camera viewerCamera, float coverage, float resolutionScale)
        {
            float coverageScale = Mathf.Clamp(Mathf.Sqrt(coverage) * CoverageToResolution, MinimumCoverageResolution, 1f);
            float textureScale = resolutionScale * coverageScale;
            int width = Mathf.Max(MinimumTextureSize, Mathf.RoundToInt(viewerCamera.pixelWidth * textureScale));
            int height = Mathf.Max(MinimumTextureSize, Mathf.RoundToInt(viewerCamera.pixelHeight * textureScale));

            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.DefaultHDR, DepthBufferBits)
            {
                useMipMap = true,
                autoGenerateMips = true,
            };
            var texture = RenderTexture.GetTemporary(descriptor);
            texture.filterMode = FilterMode.Trilinear;
            _activeTextures.Add(texture);
            return texture;
        }

        public void ReleaseAll()
        {
            foreach (var texture in _activeTextures)
            {
                RenderTexture.ReleaseTemporary(texture);
            }

            _activeTextures.Clear();
        }
    }
}
