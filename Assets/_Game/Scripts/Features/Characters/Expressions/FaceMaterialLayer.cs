using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightHotel.Features.Characters.Expressions
{
    public sealed class FaceMaterialLayer
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int ShadeColorId = Shader.PropertyToID("_ShadeColor");
        private static readonly int ShadeTextureId = Shader.PropertyToID("_ShadeTex");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionTextureId = Shader.PropertyToID("_EmissionMap");

        private readonly SkinnedMeshRenderer _faceRenderer;
        private readonly Material[] _materials;
        private readonly Dictionary<FaceMaterial, int> _materialIndices = new();
        private readonly Dictionary<(int MaterialIndex, int PropertyId), Color> _appliedColors = new();
        private readonly Dictionary<(int MaterialIndex, int PropertyId), Color> _fromColors = new();
        private readonly Dictionary<(int MaterialIndex, int PropertyId), Color> _toColors = new();
        private readonly Dictionary<(int MaterialIndex, int PropertyId), Texture> _textures = new();
        private readonly MaterialPropertyBlock _propertyBlock = new();

        public FaceMaterialLayer(SkinnedMeshRenderer faceRenderer)
        {
            Debug.Assert(faceRenderer != null, "Face material layer needs a face renderer.");
            _faceRenderer = faceRenderer;
            _materials = faceRenderer.sharedMaterials;
            foreach (FaceMaterial faceMaterial in Enum.GetValues(typeof(FaceMaterial)))
            {
                string token = GetMaterialToken(faceMaterial);
                for (int materialIndex = 0; materialIndex < _materials.Length; materialIndex++)
                {
                    var material = _materials[materialIndex];
                    if (material != null && material.name.Contains(token))
                    {
                        _materialIndices[faceMaterial] = materialIndex;
                        break;
                    }
                }
            }
        }

        public void SetTarget(EmotionPreset preset)
        {
            _fromColors.Clear();
            _toColors.Clear();
            foreach (var (key, color) in _appliedColors)
            {
                _fromColors[key] = color;
                _toColors[key] = GetBaseColor(key);
            }

            _textures.Clear();
            if (preset == null)
            {
                return;
            }

            foreach (var materialOverride in preset.MaterialOverrides)
            {
                bool hasMaterial = _materialIndices.TryGetValue(materialOverride.Material, out int materialIndex);
                Debug.Assert(hasMaterial, $"{preset.name}: face has no {materialOverride.Material} material.", preset);
                if (!hasMaterial)
                {
                    continue;
                }

                var key = (materialIndex, GetPropertyId(materialOverride.Property));
                if (!materialOverride.IsTexture)
                {
                    _toColors[key] = materialOverride.Color;
                    _fromColors.TryAdd(key, GetBaseColor(key));
                    continue;
                }

                Debug.Assert(materialOverride.Texture != null, $"{preset.name}: {materialOverride.Material} {materialOverride.Property} has no texture.", preset);
                if (materialOverride.Texture != null)
                {
                    _textures[key] = materialOverride.Texture;
                }
            }
        }

        public void Blend(float progress)
        {
            foreach (var (key, toColor) in _toColors)
            {
                _appliedColors[key] = Color.Lerp(_fromColors[key], toColor, progress);
            }

            if (progress >= 1f)
            {
                foreach (var (key, toColor) in _toColors)
                {
                    if (toColor == GetBaseColor(key))
                    {
                        _appliedColors.Remove(key);
                    }
                }
            }

            WritePropertyBlocks();
        }

        private void WritePropertyBlocks()
        {
            for (int materialIndex = 0; materialIndex < _materials.Length; materialIndex++)
            {
                _propertyBlock.Clear();
                bool hasOverrides = false;
                foreach (var (key, color) in _appliedColors)
                {
                    if (key.MaterialIndex == materialIndex)
                    {
                        _propertyBlock.SetColor(key.PropertyId, color);
                        hasOverrides = true;
                    }
                }

                foreach (var (key, texture) in _textures)
                {
                    if (key.MaterialIndex == materialIndex)
                    {
                        _propertyBlock.SetTexture(key.PropertyId, texture);
                        hasOverrides = true;
                    }
                }

                _faceRenderer.SetPropertyBlock(hasOverrides ? _propertyBlock : null, materialIndex);
            }
        }

        private Color GetBaseColor((int MaterialIndex, int PropertyId) key)
        {
            return _materials[key.MaterialIndex].GetColor(key.PropertyId);
        }

        private static int GetPropertyId(FaceMaterialProperty property)
        {
            return property switch
            {
                FaceMaterialProperty.BaseColor => BaseColorId,
                FaceMaterialProperty.BaseTexture => BaseTextureId,
                FaceMaterialProperty.ShadeColor => ShadeColorId,
                FaceMaterialProperty.ShadeTexture => ShadeTextureId,
                FaceMaterialProperty.EmissionColor => EmissionColorId,
                _ => EmissionTextureId,
            };
        }

        private static string GetMaterialToken(FaceMaterial faceMaterial)
        {
            return faceMaterial switch
            {
                FaceMaterial.Skin => "_Face_",
                FaceMaterial.Brows => "_FaceBrow_",
                FaceMaterial.Eyeline => "_FaceEyeline_",
                FaceMaterial.EyeWhite => "_EyeWhite_",
                FaceMaterial.EyeIris => "_EyeIris_",
                FaceMaterial.EyeHighlight => "_EyeHighlight_",
                _ => "_FaceMouth_",
            };
        }
    }
}
