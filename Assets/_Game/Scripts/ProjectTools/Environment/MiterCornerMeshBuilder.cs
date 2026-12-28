using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NightHotel.ProjectTools.Environment
{
    public static class MiterCornerMeshBuilder
    {
        public enum CornerKind
        {
            Outer,
            Inner,
        }

        private readonly struct CornerSpec
        {
            public CornerSpec(string modelPath, CornerKind kind, float depthScale, float stripLength, string assetName)
            {
                ModelPath = modelPath;
                Kind = kind;
                DepthScale = depthScale;
                StripLength = stripLength;
                AssetName = assetName;
            }

            public string ModelPath { get; }
            public CornerKind Kind { get; }
            public float DepthScale { get; }
            public float StripLength { get; }
            public string AssetName { get; }
        }

        private struct CornerVertex
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Vector4 Tangent;
            public Vector2 Uv;
        }

        public const string OutputFolder = "Assets/_Game/Content/Environment/Lobby/Models/Generated";
        public const float WallGap = 0.003f;
        public const float WainscotDepthScale = 0.5f;
        public const float WainscotStripLength = 0.049f;
        public const float CorniceStripLength = 0.3f;
        public const float CorridorCorniceStripLength = 0.2f;

        private const string MenuPath = "Night Hotel/Environment/Build Miter Corners";
        private const string WainscotModelPath = "Assets/_Game/Content/Environment/Lobby/Models/Wainscot.fbx";
        private const string CorniceModelPath = "Assets/_Game/Content/Environment/Lobby/Models/Cornice.fbx";
        private const string CorniceSmallModelPath = "Assets/_Game/Content/Environment/Corridor/Models/CorniceSmall.fbx";
        private const string CorridorCrownModelPath = "Assets/_Game/Content/Environment/Corridor/Models/CorridorCrown.fbx";
        private const float ModelHalfWidth = 0.5f;
        private const float PlaneEpsilon = 0.00001f;

        private static readonly CornerSpec[] Specs =
        {
            new(WainscotModelPath, CornerKind.Outer, WainscotDepthScale, WainscotStripLength, "WainscotCorner_Outer"),
            new(WainscotModelPath, CornerKind.Inner, WainscotDepthScale, WainscotStripLength, "WainscotCorner_Inner"),
            new(CorniceModelPath, CornerKind.Inner, 1f, CorniceStripLength, "CorniceCorner_Inner"),
            new(CorniceSmallModelPath, CornerKind.Inner, 1f, CorridorCorniceStripLength, "CorniceSmallCorner_Inner"),
            new(CorniceSmallModelPath, CornerKind.Outer, 1f, CorridorCorniceStripLength, "CorniceSmallCorner_Outer"),
            new(CorridorCrownModelPath, CornerKind.Inner, 1f, CorridorCorniceStripLength, "CorridorCrownCorner_Inner"),
        };

        [MenuItem(MenuPath)]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolder))
            {
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(OutputFolder).Replace('\\', '/'), System.IO.Path.GetFileName(OutputFolder));
            }

            foreach (var spec in Specs)
            {
                Build(spec);
            }

            AssetDatabase.SaveAssets();
        }

        public static string MeshPath(string assetName)
        {
            return $"{OutputFolder}/{assetName}.asset";
        }

        private static void Build(CornerSpec spec)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath);
            Debug.Assert(model, $"Miter corner source model is missing: {spec.ModelPath}");
            var filter = model.GetComponentInChildren<MeshFilter>();
            var source = filter.sharedMesh;
            var toModel = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            float depth = ModelDepth(source, toModel) * spec.DepthScale + WallGap;
            float wrap = spec.Kind == CornerKind.Outer ? depth : 0f;
            float shift = ModelHalfWidth - wrap;
            float clipLimit = spec.StripLength - wrap;

            var vertices = new List<CornerVertex>();
            var submeshTriangles = new List<List<int>>();
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                var triangles = new List<int>();
                int partStart = vertices.Count;
                AddClippedPart(source, submesh, toModel, spec, shift, clipLimit, vertices, triangles);
                int partEnd = vertices.Count;
                int reflectionOffset = partEnd - partStart;
                for (int index = partStart; index < partEnd; index++)
                {
                    vertices.Add(Reflect(vertices[index], spec.Kind));
                }

                int partTriangleCount = triangles.Count;
                for (int index = 0; index < partTriangleCount; index += 3)
                {
                    triangles.Add(triangles[index] + reflectionOffset);
                    triangles.Add(triangles[index + 2] + reflectionOffset);
                    triangles.Add(triangles[index + 1] + reflectionOffset);
                }

                submeshTriangles.Add(triangles);
            }

            var mesh = new Mesh
            {
                name = spec.AssetName,
            };
            mesh.SetVertices(vertices.ConvertAll(vertex => vertex.Position));
            mesh.SetNormals(vertices.ConvertAll(vertex => vertex.Normal));
            mesh.SetTangents(vertices.ConvertAll(vertex => vertex.Tangent));
            mesh.SetUVs(0, vertices.ConvertAll(vertex => vertex.Uv));
            mesh.subMeshCount = submeshTriangles.Count;
            for (int submesh = 0; submesh < submeshTriangles.Count; submesh++)
            {
                mesh.SetTriangles(submeshTriangles[submesh], submesh);
            }

            mesh.RecalculateBounds();
            SaveMesh(mesh, MeshPath(spec.AssetName));
        }

        private static float ModelDepth(Mesh source, Matrix4x4 toModel)
        {
            float depth = 0f;
            foreach (var vertex in source.vertices)
            {
                depth = Mathf.Max(depth, toModel.MultiplyPoint3x4(vertex).z);
            }

            return depth;
        }

        private static void AddClippedPart(Mesh source, int submesh, Matrix4x4 toModel, CornerSpec spec, float shift, float clipLimit, List<CornerVertex> vertices, List<int> triangles)
        {
            var positions = source.vertices;
            var normals = source.normals;
            var tangents = source.tangents;
            var uvs = source.uv;
            var normalMatrix = toModel.inverse.transpose;
            var indices = source.GetTriangles(submesh);
            for (int index = 0; index < indices.Length; index += 3)
            {
                var polygon = new List<CornerVertex>(3);
                for (int corner = 0; corner < 3; corner++)
                {
                    int sourceIndex = indices[index + corner];
                    var modelPosition = toModel.MultiplyPoint3x4(positions[sourceIndex]);
                    var modelNormal = normalMatrix.MultiplyVector(normals[sourceIndex]);
                    var tangent = tangents.Length > 0 ? tangents[sourceIndex] : new Vector4(1f, 0f, 0f, 1f);
                    var modelTangent = toModel.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z));
                    polygon.Add(new CornerVertex
                    {
                        Position = new Vector3(modelPosition.x + shift, modelPosition.y, modelPosition.z * spec.DepthScale + WallGap),
                        Normal = new Vector3(modelNormal.x, modelNormal.y, modelNormal.z / spec.DepthScale).normalized,
                        Tangent = ToTangent(new Vector3(modelTangent.x, modelTangent.y, modelTangent.z * spec.DepthScale).normalized, tangent.w),
                        Uv = uvs.Length > 0 ? uvs[sourceIndex] : Vector2.zero,
                    });
                }

                polygon = Clip(polygon, vertex => clipLimit - vertex.Position.x);
                polygon = Clip(polygon, vertex => MiterSide(vertex.Position, spec.Kind));
                if (polygon.Count < 3)
                {
                    continue;
                }

                int first = vertices.Count;
                vertices.AddRange(polygon);
                for (int fan = 1; fan < polygon.Count - 1; fan++)
                {
                    triangles.Add(first);
                    triangles.Add(first + fan);
                    triangles.Add(first + fan + 1);
                }
            }
        }

        private static float MiterSide(Vector3 position, CornerKind kind)
        {
            return kind == CornerKind.Outer ? position.x + position.z : position.x - position.z;
        }

        private static List<CornerVertex> Clip(List<CornerVertex> polygon, System.Func<CornerVertex, float> distance)
        {
            var result = new List<CornerVertex>(polygon.Count + 1);
            for (int index = 0; index < polygon.Count; index++)
            {
                var current = polygon[index];
                var next = polygon[(index + 1) % polygon.Count];
                float currentDistance = distance(current);
                float nextDistance = distance(next);
                bool currentInside = currentDistance >= -PlaneEpsilon;
                bool nextInside = nextDistance >= -PlaneEpsilon;
                if (currentInside)
                {
                    result.Add(current);
                }

                if (currentInside != nextInside)
                {
                    float blend = currentDistance / (currentDistance - nextDistance);
                    result.Add(Lerp(current, next, blend));
                }
            }

            return result;
        }

        private static CornerVertex Lerp(CornerVertex from, CornerVertex to, float blend)
        {
            var tangent = Vector3.Lerp(from.Tangent, to.Tangent, blend).normalized;
            return new CornerVertex
            {
                Position = Vector3.Lerp(from.Position, to.Position, blend),
                Normal = Vector3.Lerp(from.Normal, to.Normal, blend).normalized,
                Tangent = ToTangent(tangent, from.Tangent.w),
                Uv = Vector2.Lerp(from.Uv, to.Uv, blend),
            };
        }

        private static CornerVertex Reflect(CornerVertex vertex, CornerKind kind)
        {
            var reflectedTangent = ReflectVector(vertex.Tangent, kind);
            return new CornerVertex
            {
                Position = ReflectVector(vertex.Position, kind),
                Normal = ReflectVector(vertex.Normal, kind),
                Tangent = ToTangent(reflectedTangent, -vertex.Tangent.w),
                Uv = vertex.Uv,
            };
        }

        private static Vector3 ReflectVector(Vector3 value, CornerKind kind)
        {
            return kind == CornerKind.Outer
                ? new Vector3(-value.z, value.y, -value.x)
                : new Vector3(value.z, value.y, value.x);
        }

        private static Vector4 ToTangent(Vector3 direction, float handedness)
        {
            return new Vector4(direction.x, direction.y, direction.z, handedness);
        }

        private static void SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                return;
            }

            AssetDatabase.CreateAsset(mesh, path);
        }
    }
}
