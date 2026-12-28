using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
if (EditorApplication.isPlaying) return "PLAYING - aborted";
const string vrmPath = "Assets/_Game/Content/Characters/Administrator/HotelAdministrator_final.vrm";
const string avatarPath = "Assets/_Game/Content/Characters/Administrator/HotelAdministrator_Avatar.asset";
const string avatarName = "HotelAdministrator_Avatar";
var curlLimits = new Dictionary<string, float[]>
{
    ["Thumb"] = new[] { -30f, -60f, -60f },
    ["Index"] = new[] { -90f, -100f, -80f },
    ["Middle"] = new[] { -90f, -100f, -80f },
    ["Ring"] = new[] { -90f, -100f, -80f },
    ["Little"] = new[] { -90f, -100f, -80f },
};
var joints = new[] { "Proximal", "Intermediate", "Distal" };

var previewScene = EditorSceneManager.NewPreviewScene();
var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(vrmPath));
UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model, previewScene);
var animator = model.GetComponentInChildren<Animator>();
var description = animator.avatar.humanDescription;
var human = description.human.ToArray();
int changedBones = 0;
for (int index = 0; index < human.Length; index++)
{
    if (!System.Enum.TryParse(human[index].humanName.Replace(" ", string.Empty), out HumanBodyBones bone)) continue;
    string boneName = bone.ToString();
    string finger = curlLimits.Keys.FirstOrDefault(name => boneName.Contains(name));
    int joint = System.Array.FindIndex(joints, name => boneName.EndsWith(name));
    if (finger == null || joint < 0 || (!boneName.StartsWith("Left") && !boneName.StartsWith("Right"))) continue;
    var min = Vector3.zero;
    var max = Vector3.zero;
    for (int dof = 0; dof < 3; dof++)
    {
        int muscle = HumanTrait.MuscleFromBone((int)bone, dof);
        if (muscle < 0) continue;
        min[dof] = HumanTrait.GetMuscleDefaultMin(muscle);
        max[dof] = HumanTrait.GetMuscleDefaultMax(muscle);
    }
    min.z = curlLimits[finger][joint];
    var boneTransform = animator.GetBoneTransform(bone);
    var child = boneTransform.childCount > 0 ? boneTransform.GetChild(0) : null;
    float length = Vector3.Distance(boneTransform.position, child ? child.position : boneTransform.parent.position);
    human[index].limit = new HumanLimit { useDefaultValues = false, min = min, max = max, center = Vector3.zero, axisLength = length };
    changedBones++;
}
description.human = human;
var avatar = AvatarBuilder.BuildHumanAvatar(animator.gameObject, description);
EditorSceneManager.ClosePreviewScene(previewScene);
if (!avatar.isValid) return "built avatar is not valid";
avatar.name = avatarName;
var existing = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
if (existing)
{
    EditorUtility.CopySerialized(avatar, existing);
    existing.name = avatarName;
    EditorUtility.SetDirty(existing);
    Object.DestroyImmediate(avatar);
}
else
{
    AssetDatabase.CreateAsset(avatar, avatarPath);
}
AssetDatabase.SaveAssets();
return "finger limits set on " + changedBones + " bones, saved " + avatarPath;
