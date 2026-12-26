using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering.Anomalies
{
    public sealed class AnomalyMaterialTags : MonoBehaviour
    {
        [Serializable]
        public sealed class Tag
        {
            [SerializeField] private string propertyName = string.Empty;
            [SerializeField] private float value = 1f;
            [SerializeField] private List<string> materialNames = new();

            public string PropertyName => propertyName;
            public float Value => value;
            public IReadOnlyList<string> MaterialNames => materialNames;

            public Tag()
            {
            }

            public Tag(string propertyName, float value, params string[] materialNames)
            {
                this.propertyName = propertyName;
                this.value = value;
                this.materialNames = new List<string>(materialNames);
            }
        }

        [SerializeField, Required] private AnomalyMaterials materials;
        [SerializeField] private List<Tag> tags = new()
        {
            new Tag("_EyePart", 1f, "EyeWhite"),
            new Tag("_EyePart", 2f, "EyeIris"),
            new Tag("_EyePart", 3f, "EyeHighlight", "EyeGlow"),
            new Tag("_FacePart", 1f, "FaceMouth", "FaceBrow", "FaceEyeline", "EyeWhite", "EyeIris"),
            new Tag("_FacePart", 2f, "EyeHighlight", "EyeGlow", "FaceDecal"),        };

#if UNITY_EDITOR
        private void OnValidate()
        {
            materials ??= GetComponent<AnomalyMaterials>();
        }
#endif

        private void OnEnable()
        {
            materials.MaterialsCreated += TagMaterials;
            if (materials.IsSwapped)
            {
                TagMaterials();
            }
        }

        private void OnDisable()
        {
            materials.MaterialsCreated -= TagMaterials;
        }

        private void TagMaterials()
        {
            foreach (var tag in tags)
            {
                int propertyId = Shader.PropertyToID(tag.PropertyName);
                foreach (var effectMaterial in materials.Materials)
                {
                    if (ContainsAny(effectMaterial.name, tag.MaterialNames))
                    {
                        effectMaterial.SetFloat(propertyId, tag.Value);
                    }
                }
            }
        }

        private static bool ContainsAny(string materialName, IReadOnlyList<string> fragments)
        {
            foreach (var fragment in fragments)
            {
                if (materialName.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
