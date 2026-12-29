using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData.Environment
{
    [CreateAssetMenu(fileName = "SurfaceLibrary", menuName = "Night Hotel/Surface Library")]
    public sealed class SurfaceLibrary : ScriptableObject
    {
        [SerializeField, Required] private SurfaceType defaultSurface;
        [SerializeField] private List<SurfaceType> surfaces = new();

        public SurfaceType DefaultSurface => defaultSurface;

        private Dictionary<Material, SurfaceType> _surfacesByMaterial;

        private void OnValidate()
        {
            _surfacesByMaterial = null;
        }

        public SurfaceType Find(Material material)
        {
            if (!material)
            {
                return defaultSurface;
            }

            _surfacesByMaterial ??= BuildLookup();
            return _surfacesByMaterial.TryGetValue(material, out var surface) ? surface : defaultSurface;
        }

        private Dictionary<Material, SurfaceType> BuildLookup()
        {
            var lookup = new Dictionary<Material, SurfaceType>();
            foreach (var surface in surfaces)
            {
                if (!surface)
                {
                    Debug.LogError($"{name}: the surface list has an empty entry.", this);
                    continue;
                }

                foreach (var material in surface.Materials)
                {
                    if (!material)
                    {
                        Debug.LogError($"{surface.name}: the material list has an empty entry.", surface);
                        continue;
                    }

                    if (!lookup.TryAdd(material, surface))
                    {
                        Debug.LogError($"{material.name} is listed in both {lookup[material].name} and {surface.name}.", material);
                    }
                }
            }

            return lookup;
        }
    }
}
