using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Items
{
    [RequireComponent(typeof(Renderer))]
    public sealed class LiquidSlosh : MonoBehaviour
    {
        private const float EmptyFill = 0.001f;
        private const float MaxStepSeconds = 0.05f;
        private const float MaxAccelerationInGravities = 4f;
        private const float MinimumGravity = 0.01f;
        private static readonly int SurfacePlaneId = Shader.PropertyToID("_SurfacePlaneOS");

        [SerializeField, Required, FoldoutGroup("References")] private Renderer liquidRenderer;
        [SerializeField, BoxGroup("Fill"), Range(0f, 1f)] private float fill = 0.84f;
        [SerializeField, BoxGroup("Slosh")] private float frequency = 2.2f;
        [SerializeField, BoxGroup("Slosh"), Range(0f, 1f)] private float dampingRatio = 0.12f;
        [SerializeField, BoxGroup("Slosh"), Range(0f, 2f)] private float accelerationResponse = 0.5f;
        [SerializeField, BoxGroup("Slosh"), Range(0f, 10f)] private float rotationResponse = 1.5f;
        [SerializeField, BoxGroup("Slosh"), Range(0f, 45f)] private float maxTiltDegrees = 22f;
        [SerializeField, BoxGroup("Slosh"), Range(0f, 90f)] private float maxCupTiltDegrees = 20f;

        public float Fill
        {
            get => fill;
            set => fill = Mathf.Clamp01(value);
        }

        private MaterialPropertyBlock _propertyBlock;
        private Vector3 _bottomLocal;
        private Vector3 _topLocal;
        private Vector2 _tilt;
        private Vector2 _tiltVelocity;
        private Vector3 _previousCenter;
        private Vector3 _previousVelocity;
        private Quaternion _previousRotation;
        private bool _hasHistory;

#if UNITY_EDITOR
        private void OnValidate()
        {
            liquidRenderer ??= GetComponent<Renderer>();
        }
#endif

        private void Awake()
        {
            _propertyBlock = new MaterialPropertyBlock();
            Bounds localBounds = liquidRenderer.localBounds;
            _bottomLocal = new Vector3(localBounds.center.x, localBounds.min.y, localBounds.center.z);
            _topLocal = new Vector3(localBounds.center.x, localBounds.max.y, localBounds.center.z);
        }

        private void OnEnable()
        {
            _hasHistory = false;
            _tilt = Vector2.zero;
            _tiltVelocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            bool hasLiquid = fill > EmptyFill;
            liquidRenderer.enabled = hasLiquid;
            if (!hasLiquid)
            {
                _hasHistory = false;
                return;
            }

            Vector3 center = transform.TransformPoint(Vector3.Lerp(_bottomLocal, _topLocal, fill));
            Quaternion rotation = transform.rotation;
            float deltaTime = Mathf.Min(Time.deltaTime, MaxStepSeconds);
            if (_hasHistory && deltaTime > 0f)
            {
                Simulate(center, rotation, deltaTime);
            }
            else
            {
                _previousVelocity = Vector3.zero;
            }

            _previousCenter = center;
            _previousRotation = rotation;
            _hasHistory = true;
            UploadSurface();
        }

        private void Simulate(Vector3 center, Quaternion rotation, float deltaTime)
        {
            float gravity = Mathf.Max(Physics.gravity.magnitude, MinimumGravity);
            Vector3 velocity = (center - _previousCenter) / deltaTime;
            Vector3 acceleration = Vector3.ClampMagnitude((velocity - _previousVelocity) / deltaTime, gravity * MaxAccelerationInGravities);
            _previousVelocity = velocity;

            Vector2 targetTilt = new Vector2(acceleration.x, acceleration.z) / gravity * accelerationResponse;
            Vector3 wallRotation = RotationDelta(_previousRotation, rotation);
            Vector3 upMotion = Vector3.Cross(wallRotation, Vector3.up);
            _tiltVelocity -= new Vector2(upMotion.x, upMotion.z) * rotationResponse;

            float angularFrequency = 2f * Mathf.PI * frequency;
            Vector2 springAcceleration = (targetTilt - _tilt) * (angularFrequency * angularFrequency) - _tiltVelocity * (2f * dampingRatio * angularFrequency);
            _tiltVelocity += springAcceleration * deltaTime;
            _tilt += _tiltVelocity * deltaTime;
            ClampTilt();
        }

        private void ClampTilt()
        {
            float maxTilt = Mathf.Tan(maxTiltDegrees * Mathf.Deg2Rad);
            float tiltMagnitude = _tilt.magnitude;
            if (tiltMagnitude <= maxTilt)
            {
                return;
            }

            Vector2 tiltDirection = _tilt / tiltMagnitude;
            _tilt = tiltDirection * maxTilt;
            float outwardSpeed = Vector2.Dot(_tiltVelocity, tiltDirection);
            if (outwardSpeed > 0f)
            {
                _tiltVelocity -= tiltDirection * outwardSpeed;
            }
        }

        private void UploadSurface()
        {
            Vector3 levelNormal = new Vector3(_tilt.x, 1f, _tilt.y).normalized;
            Vector3 surfaceNormal = Vector3.RotateTowards(transform.up, levelNormal, maxCupTiltDegrees * Mathf.Deg2Rad, 0f);
            Vector3 objectNormal = transform.localToWorldMatrix.transpose.MultiplyVector(surfaceNormal);
            Vector3 objectCenter = Vector3.Lerp(_bottomLocal, _topLocal, fill);
            liquidRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetVector(SurfacePlaneId, new Vector4(objectNormal.x, objectNormal.y, objectNormal.z, -Vector3.Dot(objectNormal, objectCenter)));
            liquidRenderer.SetPropertyBlock(_propertyBlock);
        }

        private static Vector3 RotationDelta(Quaternion previousRotation, Quaternion rotation)
        {
            (rotation * Quaternion.Inverse(previousRotation)).ToAngleAxis(out float angleDegrees, out Vector3 axis);
            if (angleDegrees > 180f)
            {
                angleDegrees -= 360f;
            }

            if (float.IsInfinity(axis.x) || Mathf.Approximately(angleDegrees, 0f))
            {
                return Vector3.zero;
            }

            return axis * (angleDegrees * Mathf.Deg2Rad);
        }
    }
}
