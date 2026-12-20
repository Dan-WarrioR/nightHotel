#if UNITY_EDITOR
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEngine;
using UniVRM10;

namespace NightHotel.Features.Characters.Expressions
{
    internal static class VRoidFaceShapes
    {
        private const string ShapePrefix = "Fcl_";
        private const char PartSeparator = '_';
        private const string OtherGroup = "Other";

        private static ValueDropdownList<string> _dropdown;

        public static ValueDropdownList<string> Dropdown => _dropdown ??= BuildDropdown();

        private static ValueDropdownList<string> BuildDropdown()
        {
            var shapeNames = new SortedSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(VRM10Object)))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                var vrmObject = AssetDatabase.LoadAssetAtPath<VRM10Object>(assetPath);
                var modelRoot = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (vrmObject == null || modelRoot == null)
                {
                    continue;
                }

                CollectFreeShapes(vrmObject, modelRoot.transform, shapeNames);
            }

            var dropdown = new ValueDropdownList<string>();
            foreach (string shapeName in shapeNames)
            {
                dropdown.Add(GetDisplayPath(shapeName), shapeName);
            }

            return dropdown;
        }

        private static void CollectFreeShapes(VRM10Object vrmObject, Transform modelRoot, SortedSet<string> shapeNames)
        {
            foreach (var skinnedRenderer in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skinnedRenderer.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0)
                {
                    continue;
                }

                string rendererPath = skinnedRenderer.transform.RelativePathFrom(modelRoot);
                var boundShapes = new HashSet<int>();
                foreach (var (_, clip) in vrmObject.Expression.Clips)
                {
                    if (clip == null)
                    {
                        continue;
                    }

                    foreach (var binding in clip.MorphTargetBindings)
                    {
                        if (binding.RelativePath == rendererPath)
                        {
                            boundShapes.Add(binding.Index);
                        }
                    }
                }

                for (int shapeIndex = 0; shapeIndex < mesh.blendShapeCount; shapeIndex++)
                {
                    if (!boundShapes.Contains(shapeIndex))
                    {
                        shapeNames.Add(mesh.GetBlendShapeName(shapeIndex));
                    }
                }
            }
        }

        private static string GetDisplayPath(string shapeName)
        {
            if (!shapeName.StartsWith(ShapePrefix))
            {
                return OtherGroup + "/" + shapeName;
            }

            string partAndName = shapeName.Substring(ShapePrefix.Length);
            int separatorIndex = partAndName.IndexOf(PartSeparator);
            if (separatorIndex <= 0 || separatorIndex == partAndName.Length - 1)
            {
                return OtherGroup + "/" + shapeName;
            }

            string part = partAndName.Substring(0, separatorIndex);
            string name = partAndName.Substring(separatorIndex + 1);
            string group = part switch
            {
                "BRW" => "Brows",
                "EYE" => "Eyes",
                "MTH" => "Mouth",
                "HA" => "Teeth",
                "ALL" => "Face",
                _ => part,
            };
            return group + "/" + name;
        }
    }
}
#endif
