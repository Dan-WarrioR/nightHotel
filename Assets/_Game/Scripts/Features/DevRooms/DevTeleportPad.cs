using NightHotel.Features.Characters;
using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.DevRooms
{
    [RequireComponent(typeof(Collider))]
    public sealed class DevTeleportPad : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private string roomName;
        [SerializeField, Required, FoldoutGroup("References")] private Renderer glow;
        [SerializeField, Required, FoldoutGroup("References")] private Renderer beam;
        [SerializeField, BoxGroup("Glow")] private Color armedColor = new(0.2f, 0.8f, 0.95f);
        [SerializeField, BoxGroup("Glow")] private Color disarmedColor = new(0.35f, 0.38f, 0.42f);
        [SerializeField, BoxGroup("Glow")] private float pulseSpeed = 2f;
        [SerializeField, BoxGroup("Glow"), Range(0f, 1f)] private float pulseDepth = 0.4f;
        [SerializeField, BoxGroup("Glow"), Range(0f, 1f)] private float beamAlpha = 0.18f;

        public bool IsReturnPad => string.IsNullOrWhiteSpace(roomName);

        private MaterialPropertyBlock _propertyBlock;
        private DevHub _hub;
        private bool _isArmed = true;

        [Inject]
        public void Construct(DevHub hub)
        {
            _hub = hub;
            if (IsReturnPad)
            {
                _hub.RegisterReturnPad(this);
            }
        }

        public void Disarm()
        {
            _isArmed = false;
        }

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float pulse = _isArmed ? 1f - pulseDepth * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed)) : 1f;
            Color color = (_isArmed ? armedColor : disarmedColor) * pulse;
            glow.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(EmissionColorId, color);
            glow.SetPropertyBlock(_propertyBlock);
            beam.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, new Color(color.r, color.g, color.b, beamAlpha));
            beam.SetPropertyBlock(_propertyBlock);
        }

        private void OnDestroy()
        {
            if (IsReturnPad && _hub)
            {
                _hub.UnregisterReturnPad(this);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isArmed || !_hub || !other.GetComponentInParent<Character>())
            {
                return;
            }

            if (IsReturnPad)
            {
                _hub.ReturnToHub();
            }
            else
            {
                _hub.TryEnterRoom(roomName);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<Character>())
            {
                _isArmed = true;
            }
        }
    }
}
