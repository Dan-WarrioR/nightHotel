using NightHotel.GameData.Environment;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Environment
{
    public sealed class SurfaceOverride : MonoBehaviour
    {
        [SerializeField, Required] private SurfaceType surface;

        public SurfaceType Surface => surface;
    }
}
