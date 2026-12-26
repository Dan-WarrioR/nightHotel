using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.Features.Rendering.Anomalies
{
    public sealed class AnomalyMaterials : MonoBehaviour
    {
        private const float DefaultCutoff = 0.5f;
        private const float DefaultSmoothness = 0.15f;
        private const float DefaultCull = (float)CullMode.Back;
        private const string AlphaTestKeyword = "_ALPHATEST_ON";
        private const string NormalMapKeyword = "_NORMALMAP";
        private const string MToonShaderName = "VRM10/Universal Render Pipeline/MToon10";
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int MToonCullId = Shader.PropertyToID("_M_CullMode");

        [SerializeField, Required] private Shader anomalyShader;
        [SerializeField, Required] private Shader mtoonAnomalyShader;
        [SerializeField] private List<Renderer> renderers = new();

        public event Action MaterialsCreated;

        public bool IsSwapped => _isSwapped;
        public IReadOnlyList<Material> Materials => _allEffectMaterials;

        private readonly List<Material[]> _originalMaterials = new();
        private readonly List<Material[]> _effectMaterials = new();
        private readonly List<Material> _allEffectMaterials = new();
        private readonly Dictionary<int, float> _floatValues = new();
        private readonly Dictionary<int, Vector4> _vectorValues = new();
        private bool _isSwapped;
        private int _userCount;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (renderers.Count == 0)
            {
                GetComponentsInChildren(true, renderers);
            }
        }
#endif

        public void Acquire()
        {
            _userCount++;
            if (!_isSwapped)
            {
                Swap();
            }
        }

        public void Release()
        {
            Debug.Assert(_userCount > 0, $"{name}: anomaly materials released more often than acquired.", this);
            _userCount = Mathf.Max(0, _userCount - 1);
            if (_userCount == 0)
            {
                Restore();
            }
        }

        public void SetFloat(int propertyId, float value)
        {
            _floatValues[propertyId] = value;
            foreach (var effectMaterial in _allEffectMaterials)
            {
                effectMaterial.SetFloat(propertyId, value);
            }
        }

        public void SetVector(int propertyId, Vector4 value)
        {
            _vectorValues[propertyId] = value;
            foreach (var effectMaterial in _allEffectMaterials)
            {
                effectMaterial.SetVector(propertyId, value);
            }
        }

        public void SetRenderingOff(bool isOff)
        {
            foreach (var targetRenderer in renderers)
            {
                targetRenderer.forceRenderingOff = isOff;
            }
        }

        public Bounds CalculateBounds()
        {
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Count; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }

            return bounds;
        }

        private void Awake()
        {
            Debug.Assert(renderers.Count > 0, $"{name}: anomaly materials have no renderers.", this);
        }

        private void OnDestroy()
        {
            Restore();
        }

        private void Swap()
        {
            _originalMaterials.Clear();
            _effectMaterials.Clear();
            _allEffectMaterials.Clear();
            foreach (var targetRenderer in renderers)
            {
                Material[] originals = targetRenderer.sharedMaterials;
                var effects = new Material[originals.Length];
                for (int index = 0; index < originals.Length; index++)
                {
                    effects[index] = CreateEffectMaterial(originals[index]);
                    _allEffectMaterials.Add(effects[index]);
                }

                _originalMaterials.Add(originals);
                _effectMaterials.Add(effects);
                targetRenderer.sharedMaterials = effects;
            }

            _isSwapped = true;
            foreach (var floatValue in _floatValues)
            {
                SetFloat(floatValue.Key, floatValue.Value);
            }

            foreach (var vectorValue in _vectorValues)
            {
                SetVector(vectorValue.Key, vectorValue.Value);
            }

            MaterialsCreated?.Invoke();
        }

        private void Restore()
        {
            if (!_isSwapped)
            {
                return;
            }

            for (int index = 0; index < renderers.Count; index++)
            {
                if (renderers[index])
                {
                    renderers[index].sharedMaterials = _originalMaterials[index];
                }
            }

            foreach (var effectMaterial in _allEffectMaterials)
            {
                Destroy(effectMaterial);
            }

            _originalMaterials.Clear();
            _effectMaterials.Clear();
            _allEffectMaterials.Clear();
            _floatValues.Clear();
            _vectorValues.Clear();
            _isSwapped = false;
        }

        private Material CreateEffectMaterial(Material source)
        {
            if (source && source.shader.name == MToonShaderName)
            {
                return CreateMToonEffectMaterial(source);
            }

            var effectMaterial = new Material(anomalyShader)
            {
                name = $"{(source ? source.name : "Missing")} (Anomaly)",
            };
            if (!source)
            {
                return effectMaterial;
            }

            int textureId = source.HasTexture(BaseMapId) ? BaseMapId : MainTexId;
            if (source.HasTexture(textureId))
            {
                effectMaterial.SetTexture(BaseMapId, source.GetTexture(textureId));
                effectMaterial.SetTextureScale(BaseMapId, source.GetTextureScale(textureId));
                effectMaterial.SetTextureOffset(BaseMapId, source.GetTextureOffset(textureId));
            }

            int colorId = source.HasColor(BaseColorId) ? BaseColorId : ColorId;
            if (source.HasColor(colorId))
            {
                effectMaterial.SetColor(BaseColorId, source.GetColor(colorId));
            }

            if (source.HasTexture(BumpMapId) && source.GetTexture(BumpMapId))
            {
                effectMaterial.SetTexture(BumpMapId, source.GetTexture(BumpMapId));
                effectMaterial.SetFloat(BumpScaleId, source.HasFloat(BumpScaleId) ? source.GetFloat(BumpScaleId) : 1f);
                effectMaterial.EnableKeyword(NormalMapKeyword);
            }

            effectMaterial.SetFloat(SmoothnessId, source.HasFloat(SmoothnessId) ? source.GetFloat(SmoothnessId) : DefaultSmoothness);
            effectMaterial.SetFloat(CullId, source.HasFloat(CullId) ? source.GetFloat(CullId) : source.HasFloat(MToonCullId) ? source.GetFloat(MToonCullId) : DefaultCull);

            if (source.renderQueue >= (int)RenderQueue.AlphaTest)
            {
                effectMaterial.EnableKeyword(AlphaTestKeyword);
                effectMaterial.SetFloat(AlphaClipId, 1f);
                effectMaterial.SetFloat(CutoffId, source.HasFloat(CutoffId) ? source.GetFloat(CutoffId) : DefaultCutoff);
            }

            return effectMaterial;
        }

        private Material CreateMToonEffectMaterial(Material source)
        {
            var effectMaterial = new Material(source)
            {
                name = $"{source.name} (Anomaly)",
            };
            effectMaterial.shader = mtoonAnomalyShader;
            effectMaterial.renderQueue = source.renderQueue;
            return effectMaterial;
        }
    }
}
