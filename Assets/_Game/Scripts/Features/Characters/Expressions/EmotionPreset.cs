using System;
using System.Collections.Generic;
using PrimeTween;
using NightHotel.GameData.Characters;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.Expressions
{
    [CreateAssetMenu(fileName = "EmotionPreset", menuName = "Night Hotel/Characters/Emotion Preset")]
    public sealed class EmotionPreset : Emotion
    {
        [Serializable]
        public sealed class ShapeWeight
        {
            [SerializeField, ValueDropdown("GetShapeNames")] private string shapeName;
            [SerializeField, Range(0f, 1f)] private float weight = 1f;

            public string ShapeName => shapeName;
            public float Weight => weight;

#if UNITY_EDITOR
            private static IEnumerable<ValueDropdownItem<string>> GetShapeNames()
            {
                return VRoidFaceShapes.Dropdown;
            }
#endif
        }

        [Serializable]
        public sealed class MaterialOverride
        {
            [SerializeField] private FaceMaterial material = FaceMaterial.EyeHighlight;
            [SerializeField] private FaceMaterialProperty property = FaceMaterialProperty.BaseColor;
            [SerializeField, ColorUsage(true, true), HideIf(nameof(IsTexture))] private Color color = Color.white;
            [SerializeField, ShowIf(nameof(IsTexture))] private Texture texture;

            public FaceMaterial Material => material;
            public FaceMaterialProperty Property => property;
            public Color Color => color;
            public Texture Texture => texture;
            public bool IsTexture => property is FaceMaterialProperty.BaseTexture or FaceMaterialProperty.ShadeTexture or FaceMaterialProperty.EmissionTexture;
        }

        [SerializeField, BoxGroup("Blend")] private float duration = 0.25f;
        [SerializeField, BoxGroup("Blend")] private Ease ease = Ease.InOutQuad;
        [SerializeField] private List<ShapeWeight> shapes = new();
        [SerializeField] private List<MaterialOverride> materialOverrides = new();
        [SerializeField, BoxGroup("Body")] private IdleGestureSet idleGestures;

        public float Duration => duration;
        public Ease Ease => ease;
        public IReadOnlyList<ShapeWeight> Shapes => shapes;
        public IReadOnlyList<MaterialOverride> MaterialOverrides => materialOverrides;
        public IdleGestureSet IdleGestures => idleGestures;
    }
}
