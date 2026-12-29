using DanWRTools.Audio;
using NightHotel.Features.Environment;
using NightHotel.GameData.Environment;
using Sirenix.OdinInspector;
using UnityEngine;
using VContainer;

namespace NightHotel.Features.Characters
{
    public sealed class CharacterFootsteps : MonoBehaviour
    {
        private sealed class Foot
        {
            public Transform Bone;
            public float RestHeight = float.MaxValue;
            public bool IsLifted;
            public float LastStepTime = float.MinValue;
        }

        private const int MaxSurfaceHits = 8;
        private const float RayStartHeight = 0.5f;
        private const float RayLength = 1f;
        private const float SurfaceProbeRadius = 0.1f;

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required] private SurfaceLibrary surfaces;
        [SerializeField, BoxGroup("Ground")] private LayerMask groundMask = 1;
        [SerializeField, BoxGroup("Ground")] private LayerMask surfaceMask = ~0;
        [SerializeField, BoxGroup("Detection")] private float liftHeight = 0.05f;
        [SerializeField, BoxGroup("Detection")] private float plantHeight = 0.02f;
        [SerializeField, BoxGroup("Detection")] private float restDriftSpeed = 0.05f;
        [SerializeField, BoxGroup("Detection")] private float minMoveSpeed = 0.3f;
        [SerializeField, BoxGroup("Detection")] private float minStepInterval = 0.2f;
        [SerializeField, BoxGroup("Volume")] private float quietSpeed = 1f;
        [SerializeField, BoxGroup("Volume")] private float loudSpeed = 4f;
        [SerializeField, BoxGroup("Volume"), Range(0f, 1f)] private float quietVolume = 0.4f;

        private readonly Collider[] _surfaceHits = new Collider[MaxSurfaceHits];
        private IAudioService _audioService;
        private Foot _leftFoot;
        private Foot _rightFoot;
        private Vector3 _lastPosition;
        private float _speed;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
        }
#endif

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
        }

        private void Awake()
        {
            Debug.Assert(liftHeight > plantHeight, $"{name}: lift height must be above plant height.", this);
            Debug.Assert(loudSpeed > quietSpeed, $"{name}: loud speed must be above quiet speed.", this);
            _leftFoot = new Foot { Bone = animator.GetBoneTransform(HumanBodyBones.LeftFoot) };
            _rightFoot = new Foot { Bone = animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            Debug.Assert(_leftFoot.Bone && _rightFoot.Bone, $"{name}: footsteps need a humanoid avatar with foot bones.", this);
            _lastPosition = transform.position;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            Vector3 position = transform.position;
            Vector3 travelled = Vector3.ProjectOnPlane(position - _lastPosition, Vector3.up);
            _lastPosition = position;
            _speed = travelled.magnitude / deltaTime;
            UpdateFoot(_leftFoot, deltaTime);
            UpdateFoot(_rightFoot, deltaTime);
        }

        private void UpdateFoot(Foot foot, float deltaTime)
        {
            Vector3 footPosition = foot.Bone.position;
            if (!Physics.Raycast(footPosition + Vector3.up * RayStartHeight, Vector3.down, out RaycastHit groundHit, RayLength, groundMask, QueryTriggerInteraction.Ignore))
            {
                foot.IsLifted = true;
                return;
            }

            float height = footPosition.y - groundHit.point.y;
            foot.RestHeight = Mathf.Min(foot.RestHeight + restDriftSpeed * deltaTime, height);
            float lift = height - foot.RestHeight;
            if (!foot.IsLifted)
            {
                foot.IsLifted = lift > liftHeight;
                return;
            }

            if (lift > plantHeight)
            {
                return;
            }

            foot.IsLifted = false;
            if (_speed < minMoveSpeed || Time.time - foot.LastStepTime < minStepInterval)
            {
                return;
            }

            foot.LastStepTime = Time.time;
            PlayStep(groundHit);
        }

        private void PlayStep(RaycastHit groundHit)
        {
            if (_audioService == null)
            {
                return;
            }

            var surface = FindSurface(groundHit);
            var handle = _audioService.Play(surface.Footstep, groundHit.point);
            handle.SetVolume(Mathf.Lerp(quietVolume, 1f, Mathf.InverseLerp(quietSpeed, loudSpeed, _speed)));
        }

        private SurfaceType FindSurface(RaycastHit groundHit)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(groundHit.point, SurfaceProbeRadius, _surfaceHits, surfaceMask, QueryTriggerInteraction.Collide);
            for (int index = 0; index < hitCount; index++)
            {
                if (_surfaceHits[index].isTrigger && _surfaceHits[index].TryGetComponent(out SurfaceOverride zoneOverride))
                {
                    return zoneOverride.Surface;
                }
            }

            var groundOverride = groundHit.collider.GetComponentInParent<SurfaceOverride>();
            if (groundOverride)
            {
                return groundOverride.Surface;
            }

            return surfaces.Find(FindHitMaterial(groundHit));
        }

        private static Material FindHitMaterial(RaycastHit groundHit)
        {
            if (!groundHit.collider.TryGetComponent(out Renderer groundRenderer))
            {
                return null;
            }

            var materials = groundRenderer.sharedMaterials;
            if (materials.Length <= 1 || groundHit.triangleIndex < 0 || groundHit.collider is not MeshCollider meshCollider || !meshCollider.sharedMesh)
            {
                return groundRenderer.sharedMaterial;
            }

            var mesh = meshCollider.sharedMesh;
            int indexOffset = groundHit.triangleIndex * 3;
            for (int subMesh = 0; subMesh < mesh.subMeshCount && subMesh < materials.Length; subMesh++)
            {
                var descriptor = mesh.GetSubMesh(subMesh);
                if (indexOffset >= descriptor.indexStart && indexOffset < descriptor.indexStart + descriptor.indexCount)
                {
                    return materials[subMesh];
                }
            }

            return groundRenderer.sharedMaterial;
        }
    }
}
