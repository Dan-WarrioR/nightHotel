using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace NightHotel.Features.Characters.Expressions
{
    public sealed class FaceShapeLayer
    {
        private const float WeightScale = 100f;

        private readonly SkinnedMeshRenderer _faceRenderer;
        private readonly Dictionary<string, int> _shapeIndices = new();
        private readonly HashSet<int> _vrmShapeIndices = new();
        private readonly Dictionary<int, float> _fromWeights = new();
        private readonly Dictionary<int, float> _toWeights = new();

        public FaceShapeLayer(SkinnedMeshRenderer faceRenderer, Vrm10Instance vrmInstance)
        {
            Debug.Assert(faceRenderer != null && faceRenderer.sharedMesh != null && vrmInstance != null, "Face shape layer needs a face mesh and a VRM instance.");
            _faceRenderer = faceRenderer;
            var faceMesh = faceRenderer.sharedMesh;
            for (int shapeIndex = 0; shapeIndex < faceMesh.blendShapeCount; shapeIndex++)
            {
                _shapeIndices[faceMesh.GetBlendShapeName(shapeIndex)] = shapeIndex;
            }

            CollectVrmShapes(vrmInstance);
        }

        public void SetTarget(EmotionPreset preset)
        {
            _fromWeights.Clear();
            foreach (int shapeIndex in _toWeights.Keys)
            {
                float weight = GetWeight(shapeIndex);
                if (weight > 0f)
                {
                    _fromWeights[shapeIndex] = weight;
                }
            }

            _toWeights.Clear();
            foreach (int shapeIndex in _fromWeights.Keys)
            {
                _toWeights[shapeIndex] = 0f;
            }

            if (preset == null)
            {
                return;
            }

            foreach (var shape in preset.Shapes)
            {
                if (TryGetShapeIndex(preset, shape.ShapeName, out int shapeIndex))
                {
                    _toWeights[shapeIndex] = shape.Weight;
                    _fromWeights.TryAdd(shapeIndex, GetWeight(shapeIndex));
                }
            }
        }

        public void Blend(float progress)
        {
            foreach (var (shapeIndex, toWeight) in _toWeights)
            {
                _faceRenderer.SetBlendShapeWeight(shapeIndex, Mathf.Lerp(_fromWeights[shapeIndex], toWeight, progress) * WeightScale);
            }
        }

        private void CollectVrmShapes(Vrm10Instance vrmInstance)
        {
            string facePath = _faceRenderer.transform.RelativePathFrom(vrmInstance.transform);
            foreach (var (_, clip) in vrmInstance.Vrm.Expression.Clips)
            {
                if (clip == null)
                {
                    continue;
                }

                foreach (var binding in clip.MorphTargetBindings)
                {
                    if (binding.RelativePath == facePath)
                    {
                        _vrmShapeIndices.Add(binding.Index);
                    }
                }
            }
        }

        private bool TryGetShapeIndex(EmotionPreset preset, string shapeName, out int shapeIndex)
        {
            bool isFound = _shapeIndices.TryGetValue(shapeName ?? string.Empty, out shapeIndex);
            Debug.Assert(isFound, $"{preset.name}: face has no blendshape '{shapeName}'.", preset);
            bool isVrmShape = isFound && _vrmShapeIndices.Contains(shapeIndex);
            Debug.Assert(!isVrmShape, $"{preset.name}: '{shapeName}' is driven by a VRM expression clip.", preset);
            return isFound && !isVrmShape;
        }

        private float GetWeight(int shapeIndex)
        {
            return _faceRenderer.GetBlendShapeWeight(shapeIndex) / WeightScale;
        }
    }
}
