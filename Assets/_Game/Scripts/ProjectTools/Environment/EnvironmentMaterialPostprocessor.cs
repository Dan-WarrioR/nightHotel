using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.ProjectTools.Environment
{
    public sealed class EnvironmentMaterialPostprocessor : AssetPostprocessor
    {
        private const string EnvironmentRoot = "Assets/_Game/Content/Environment/";
        private const string PropShaderPath = "Assets/_Game/Content/Shaders/Surfaces/Prop.shader";
        private const string AlbedoSuffix = "_Albedo";
        private const string MaskSuffix = "_Mask";
        private const string BaseMapProperty = "_BaseMap";
        private const string MaskMapProperty = "_MaskMap";
        private const string SurfaceProperty = "_Surface";
        private const string AlphaClipProperty = "_AlphaClip";
        private const string LightEdgeProperty = "_LightEdge";
        private const string GlossShineProperty = "_GlossShine";
        private const string WorldTileProperty = "_WorldTile";
        private const string CullProperty = "_Cull";
        private const string WorldMappedFloor = "FloorTiles";
        private const float FloorTileMeters = 2f;
        private const float MeshMapped = 0f;
        private const string EmissionColorProperty = "_EmissionColor";
        private const string EmissionKeyword = "_EMISSION";
        private const float OpaqueSurface = 0f;
        private const float NarrowGlossShine = 1f;
        private const float WideGlossShine = 0f;
        private const uint ProcessorVersion = 12;
        private const int AfterPipelineOrder = 100;

        private static readonly Vector4 NarrowLightEdge = new(0.20f, 0.24f, 0f, 0f);
        private static readonly Vector4 WideLightEdge = new(0.04f, 0.50f, 0f, 0f);

        private static readonly string[] WideSurfaces =
        {
            "Counter", "Desk", "Surface", "Wall", "Wainscot", "Cornice", "Ceiling", "Floor", "Carpet", "Pillar", "Archway", "Curtain", "Window", "Entrance", "Corridor", "RoomDoor", "DoorCasing", "ElevatorPortal", "ElevatorCabin",
        };

        private static readonly string[] NarrowSurfaces =
        {
            "CounterBell", "DeskLamp", "FloorLamp", "CeilingLamp",
        };

        private static readonly string[] OpenEndedModules =
        {
            "CounterStraight", "DeskStraight",
        };

        public override uint GetVersion()
        {
            return ProcessorVersion;
        }

        public override int GetPostprocessOrder()
        {
            return AfterPipelineOrder;
        }

        private void OnPreprocessMaterialDescription(UnityEditor.AssetImporters.MaterialDescription description, Material material, AnimationClip[] clips)
        {
            ConvertToProp(material);
        }

        private void OnPostprocessMaterial(Material material)
        {
            ConvertToProp(material);
        }

        private void ConvertToProp(Material material)
        {
            if (!assetPath.StartsWith(EnvironmentRoot, StringComparison.Ordinal) || !material.HasTexture(BaseMapProperty))
            {
                return;
            }

            var albedo = material.GetTexture(BaseMapProperty);
            if (!albedo || IsTransparent(material, albedo))
            {
                return;
            }

            context.DependsOnSourceAsset(PropShaderPath);
            var propShader = AssetDatabase.LoadAssetAtPath<Shader>(PropShaderPath);
            Debug.Assert(propShader, $"Shader {PropShaderPath} is missing; {material.name} keeps URP Lit.");
            if (!propShader || material.shader == propShader)
            {
                return;
            }

            var mask = FindMask(albedo);
            bool isEmissive = material.IsKeywordEnabled(EmissionKeyword);
            material.shader = propShader;
            material.SetTexture(BaseMapProperty, albedo);
            material.SetTexture(MaskMapProperty, mask);
            bool isWide = StartsWithAny(material.name, WideSurfaces) && !StartsWithAny(material.name, NarrowSurfaces);
            material.SetVector(LightEdgeProperty, isWide ? WideLightEdge : NarrowLightEdge);
            material.SetFloat(GlossShineProperty, isWide ? WideGlossShine : NarrowGlossShine);
            material.SetFloat(WorldTileProperty, material.name == WorldMappedFloor ? FloorTileMeters : MeshMapped);
            material.SetFloat(CullProperty, (float)(StartsWithAny(material.name, OpenEndedModules) ? CullMode.Off : CullMode.Back));
            if (!isEmissive)
            {
                material.SetColor(EmissionColorProperty, Color.black);
            }
        }

        private static bool IsTransparent(Material material, Texture albedo)
        {
            bool isTransparentSurface = material.HasFloat(SurfaceProperty) && material.GetFloat(SurfaceProperty) > OpaqueSurface;
            bool isClipped = material.HasFloat(AlphaClipProperty) && material.GetFloat(AlphaClipProperty) > 0f;
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(albedo)) as TextureImporter;
            bool hasAlpha = importer && importer.DoesSourceTextureHaveAlpha();
            return isTransparentSurface || isClipped || hasAlpha;
        }

        private Texture2D FindMask(Texture albedo)
        {
            string albedoPath = AssetDatabase.GetAssetPath(albedo);
            int suffixIndex = albedoPath.LastIndexOf(AlbedoSuffix, StringComparison.Ordinal);
            if (suffixIndex < 0)
            {
                return null;
            }

            string maskPath = albedoPath.Substring(0, suffixIndex) + MaskSuffix + albedoPath.Substring(suffixIndex + AlbedoSuffix.Length);
            context.DependsOnSourceAsset(maskPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
        }

        private static bool StartsWithAny(string value, string[] prefixes)
        {
            foreach (string prefix in prefixes)
            {
                if (value.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
