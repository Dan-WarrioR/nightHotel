using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
if (EditorApplication.isPlaying) return "PLAYING - aborted";
var log = new System.Text.StringBuilder();
var inv = System.Globalization.CultureInfo.InvariantCulture;
const string playerDir = "Assets/_Game/Content/Characters/Player/";
const string cupPath = "Assets/_Game/Prefabs/Props/CoffeeCup.prefab";
const string playerPath = "Assets/_Game/Prefabs/Characters/PlayerCharacter.prefab";
const string pitchParameter = "LookPitch";
const float cupHeight = 0.094f;
var holdEyePosition = new Vector3(0.03f, -0.21f, 0.28f);
const float holdTilt = 0f;
const float cupYaw = 0f;
const float cupRollCompensation = -3.1f;
const float sipPitchFollow = 0.6f;
var sipRim = new Vector3(0.02f, -0.04f, 0.115f);
const float sipStartTilt = 36f;
const float sipEndTilt = 44f;
var pitches = new[] { -60f, -30f, 0f, 30f };

var cupRoot = PrefabUtility.LoadPrefabContents(cupPath);
var gripTransform = cupRoot.transform.Find("RightHandGrip");
float cupScale = cupRoot.transform.localScale.x;
Vector3 gripLocalPosition = gripTransform.localPosition * cupScale;
Quaternion gripLocalRotation = gripTransform.localRotation;
PrefabUtility.UnloadPrefabContents(cupRoot);

var playerRoot = PrefabUtility.LoadPrefabContents(playerPath);
var animator = playerRoot.GetComponentsInChildren<Animator>(true).First(candidate => candidate.avatar && candidate.avatar.isHuman);
var poseHandler = new HumanPoseHandler(animator.avatar, animator.transform);
var humanPose = new HumanPose();
poseHandler.GetHumanPose(ref humanPose);
for (int i = 0; i < humanPose.muscles.Length; i++) humanPose.muscles[i] = 0f;
poseHandler.SetHumanPose(ref humanPose);
var neutralMuscles = humanPose.muscles.ToArray();

var leftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
var rightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
Vector3 eye = (leftEye.position + rightEye.position) * 0.5f;
Quaternion bodyRotation = playerRoot.transform.rotation;
LimbFrame.TryCreate(animator, AvatarIKGoal.RightHand, out var hand);
var hintOffset = new Vector3(0.15f, -0.25f, 0f);
var rightMuscles = Enumerable.Range(0, HumanTrait.MuscleCount).Where(index =>
{
    string muscle = HumanTrait.MuscleName[index];
    return muscle.StartsWith("Right Shoulder") || muscle.StartsWith("Right Arm") || muscle.StartsWith("Right Forearm") || muscle.StartsWith("Right Hand");
}).ToArray();

float[] SolveArm(Vector3 cupEyePosition, float tiltDegrees, float pitchDegrees, string label)
{
    var reset = new HumanPose { bodyPosition = humanPose.bodyPosition, bodyRotation = humanPose.bodyRotation, muscles = neutralMuscles.ToArray() };
    poseHandler.SetHumanPose(ref reset);
    Quaternion view = bodyRotation * Quaternion.Euler(pitchDegrees, 0f, 0f);
    Vector3 cupPosition = eye + view * cupEyePosition;
    Quaternion cupRotation = view * Quaternion.Euler(0f, 0f, cupRollCompensation) * Quaternion.Euler(-tiltDegrees, 0f, 0f) * Quaternion.Euler(0f, cupYaw, 0f);
    Vector3 gripPosition = cupPosition + cupRotation * gripLocalPosition;
    Quaternion gripRotation = cupRotation * gripLocalRotation;
    for (int pass = 0; pass < 3; pass++)
    {
        var goal = new IKGoal { Position = gripPosition, Rotation = gripRotation, Hint = hand.GetDefaultHint(gripPosition, hintOffset), Weight = 1f, RotationWeight = 1f, Grip = 0f };
        IKLimbSolver.Solve(hand, goal, null, null);
    }
    var solved = new HumanPose();
    poseHandler.GetHumanPose(ref solved);
    var applied = new HumanPose { bodyPosition = humanPose.bodyPosition, bodyRotation = humanPose.bodyRotation, muscles = solved.muscles.ToArray() };
    poseHandler.SetHumanPose(ref applied);
    log.AppendLine(string.Format(inv, "{0}: {1:F3} m / {2:F1} deg off target", label, Vector3.Distance(hand.AnchorPosition, gripPosition), Quaternion.Angle(hand.AnchorRotation, gripRotation)));
    return rightMuscles.Select(index => solved.muscles[index]).ToArray();
}

Vector3 SipCupPosition(float tiltDegrees)
{
    Vector3 axis = Quaternion.Euler(-tiltDegrees, 0f, 0f) * Vector3.up;
    return sipRim - axis * (cupHeight * cupScale);
}

AnimationClip WriteClip(string name, float[] times, float[][] armKeys, bool isLooping)
{
    string path = playerDir + name + ".anim";
    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    if (!clip) { clip = new AnimationClip { name = name }; AssetDatabase.CreateAsset(clip, path); }
    clip.ClearCurves();
    for (int muscle = 0; muscle < rightMuscles.Length; muscle++)
    {
        var curve = new AnimationCurve(times.Select((time, key) => new Keyframe(time, armKeys[key][muscle])).ToArray());
        for (int key = 0; key < curve.length; key++) { AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.ClampedAuto); AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.ClampedAuto); }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), HumanTrait.MuscleName[rightMuscles[muscle]]), curve);
    }
    var settings = AnimationUtility.GetAnimationClipSettings(clip);
    settings.loopTime = isLooping;
    AnimationUtility.SetAnimationClipSettings(clip, settings);
    EditorUtility.SetDirty(clip);
    return clip;
}

string Suffix(float pitch) => pitch < 0f ? "_Up" + (-pitch).ToString("0", inv) : pitch > 0f ? "_Down" + pitch.ToString("0", inv) : string.Empty;
var holdClips = new List<AnimationClip>();
var drinkClips = new List<AnimationClip>();
foreach (float pitch in pitches)
{
    var holdArm = SolveArm(holdEyePosition, holdTilt, pitch, "hold pitch " + pitch);
    var sipStartArm = SolveArm(SipCupPosition(sipStartTilt), sipStartTilt, pitch * sipPitchFollow, "sip start pitch " + pitch);
    var sipEndArm = SolveArm(SipCupPosition(sipEndTilt), sipEndTilt, pitch * sipPitchFollow, "sip end pitch " + pitch);
    holdClips.Add(WriteClip("PlayerCupHold" + Suffix(pitch), new[] { 0f, 1f }, new[] { holdArm, holdArm }, true));
    drinkClips.Add(WriteClip("PlayerCupDrink" + Suffix(pitch), new[] { 0f, 0.5f, 1.2f, 1.7f }, new[] { holdArm, sipStartArm, sipEndArm, holdArm }, false));
}
PrefabUtility.UnloadPrefabContents(playerRoot);

var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(playerDir + "PlayerFirstPerson.controller");
if (!controller.parameters.Any(parameter => parameter.name == pitchParameter))
{
    controller.AddParameter(pitchParameter, AnimatorControllerParameterType.Float);
}

BlendTree BuildTree(string name, List<AnimationClip> clips)
{
    var tree = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = pitchParameter, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
    AssetDatabase.AddObjectToAsset(tree, controller);
    for (int index = 0; index < clips.Count; index++)
    {
        tree.AddChild(clips[index], pitches[index]);
    }
    return tree;
}

var heldLayer = controller.layers.First(layer => layer.name == "HeldItem");
foreach (var childState in heldLayer.stateMachine.states)
{
    var state = childState.state;
    if (state.motion is BlendTree oldTree)
    {
        AssetDatabase.RemoveObjectFromAsset(oldTree);
    }

    if (state.name == "CupHold")
    {
        state.motion = BuildTree("CupHoldByPitch", holdClips);
    }
    else if (state.name == "CupDrink")
    {
        state.motion = BuildTree("CupDrinkByPitch", drinkClips);
    }
}
EditorUtility.SetDirty(controller);
AssetDatabase.SaveAssets();
log.AppendLine("clips: " + string.Join(", ", holdClips.Concat(drinkClips).Select(clip => clip.name)));
return log.ToString();
