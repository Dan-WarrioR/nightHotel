using System.Collections.Generic;
using DanWRTools.Audio;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData.Environment
{
    [CreateAssetMenu(fileName = "Surface", menuName = "Night Hotel/Surface Type")]
    public sealed class SurfaceType : ScriptableObject
    {
        [SerializeField, Required] private SoundEvent footstep;
        [SerializeField] private List<Material> materials = new();

        public SoundEvent Footstep => footstep;

        public IReadOnlyList<Material> Materials => materials;
    }
}
