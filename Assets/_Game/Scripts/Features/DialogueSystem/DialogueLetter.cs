using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody))]
    public sealed class DialogueLetter : MonoBehaviour
    {
        private const int VerticesPerCharacter = 4;
        private const float ColliderThickness = 0.004f;
        private const string MeshName = "DialogueLetter";
        private static readonly int[] QuadTriangles = { 0, 1, 2, 2, 3, 0 };

        [SerializeField, Required, FoldoutGroup("References")] private MeshFilter meshFilter;
        [SerializeField, Required, FoldoutGroup("References")] private MeshRenderer meshRenderer;
        [SerializeField, Required, FoldoutGroup("References")] private Rigidbody body;
        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider boxCollider;

        private readonly Vector3[] _vertices = new Vector3[VerticesPerCharacter];
        private readonly Vector4[] _uvs0 = new Vector4[VerticesPerCharacter];
        private readonly Vector2[] _uvs2 = new Vector2[VerticesPerCharacter];
        private readonly Color32[] _colors = new Color32[VerticesPerCharacter];
        private Mesh _mesh;
        private Vector3 _launchScale;
        private float _shrinkStartTime;
        private float _shrinkDuration;
        private float _landedLifetime;
        private bool _hasLanded;

#if UNITY_EDITOR
        private void OnValidate()
        {
            meshFilter ??= GetComponent<MeshFilter>();
            meshRenderer ??= GetComponent<MeshRenderer>();
            body ??= GetComponent<Rigidbody>();
            boxCollider ??= GetComponent<BoxCollider>();
        }
#endif

        public void Launch(TMP_MeshInfo meshInfo, int vertexIndex, Transform textTransform, Vector3 velocity, Vector3 angularVelocity, float landedLifetime, float maxLifetime, float shrinkDuration)
        {
            gameObject.SetActive(false);
            Vector3 center = (meshInfo.vertices[vertexIndex] + meshInfo.vertices[vertexIndex + 2]) * 0.5f;
            FillMesh(meshInfo, vertexIndex, center);
            meshRenderer.sharedMaterial = meshInfo.material;

            _launchScale = textTransform.lossyScale;
            transform.SetPositionAndRotation(textTransform.TransformPoint(center), textTransform.rotation);
            transform.localScale = _launchScale;
            Vector3 meshSize = _mesh.bounds.size;
            boxCollider.size = new Vector3(meshSize.x, meshSize.y, ColliderThickness / Mathf.Max(Mathf.Abs(_launchScale.z), Mathf.Epsilon));
            _shrinkStartTime = Time.time + maxLifetime;
            _shrinkDuration = Mathf.Max(shrinkDuration, Mathf.Epsilon);
            _landedLifetime = landedLifetime;
            _hasLanded = false;

            gameObject.SetActive(true);
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;
        }

        private void Awake()
        {
            _mesh = new Mesh { name = MeshName };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_vertices);
            _mesh.SetTriangles(QuadTriangles, 0);
            meshFilter.sharedMesh = _mesh;
        }

        private void Update()
        {
            float shrinkProgress = (Time.time - _shrinkStartTime) / _shrinkDuration;
            if (shrinkProgress <= 0f)
            {
                return;
            }

            if (shrinkProgress >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }

            transform.localScale = _launchScale * (1f - shrinkProgress * shrinkProgress);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_hasLanded || collision.rigidbody)
            {
                return;
            }

            _hasLanded = true;
            _shrinkStartTime = Mathf.Min(_shrinkStartTime, Time.time + _landedLifetime);
        }

        private void OnDestroy()
        {
            if (_mesh)
            {
                Destroy(_mesh);
            }
        }

        private void FillMesh(TMP_MeshInfo meshInfo, int vertexIndex, Vector3 center)
        {
            for (int cornerIndex = 0; cornerIndex < VerticesPerCharacter; cornerIndex++)
            {
                int sourceIndex = vertexIndex + cornerIndex;
                _vertices[cornerIndex] = meshInfo.vertices[sourceIndex] - center;
                _uvs0[cornerIndex] = meshInfo.uvs0[sourceIndex];
                _uvs2[cornerIndex] = meshInfo.uvs2[sourceIndex];
                _colors[cornerIndex] = meshInfo.colors32[sourceIndex];
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs0);
            _mesh.SetUVs(1, _uvs2);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }
    }
}
