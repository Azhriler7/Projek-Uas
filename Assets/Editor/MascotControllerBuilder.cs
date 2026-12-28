using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Membuat Animator Controller Raku langsung di editor yang sedang dipakai.
//
// Alasannya kompatibilitas: integrasi ini dites di Unity 6, tetapi repo
// kelompok masih Unity 2022.3. File .controller hasil Unity 6 tidak dipush.
// Script ini jalan otomatis saat project dibuka di editor mana pun, lalu
// membuat controller dari klip FBX yang sama. Hasil generate-nya masuk
// .gitignore, jadi tidak ada file hasil upgrade yang ikut ter-push.
[InitializeOnLoad]
public static class MascotControllerBuilder
{
    private const string FbxPath = "Assets/Resources/Mascot/raku.fbx";
    private const string EntryPath = "Assets/Resources/Mascot/raku-entry.fbx";
    private const string TexturePath = "Assets/Resources/Mascot/raku.png";
    private const string ControllerPath = "Assets/Resources/Mascot/MascotAnimator.controller";

    private static readonly string[] ClipNames =
        { "Idle", "Wave", "Talk", "Walk", "Run", "Jump", "Entry" };

    static MascotControllerBuilder()
    {
        EditorApplication.delayCall += () => EnsureController(false);
    }

    [MenuItem("Tools/Mascot/Rebuild Animator Controller")]
    public static void RebuildFromMenu()
    {
        EnsureController(true);
    }

    public static void EnsureController(bool forceRebuild)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        ConfigureTextureImporter();
        ConfigureModelImporter();

        Dictionary<string, AnimationClip> clips = LoadClips();
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(EntryPath))
        {
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal) &&
                clip.name.EndsWith("|Entry", StringComparison.Ordinal))
                clips["Entry"] = clip;
        }
        if (!clips.ContainsKey("Entry"))
            Debug.LogWarning("[Mascot] Klip Entry belum ditemukan di " + EntryPath);
        if (clips.Count == 0)
        {
            Debug.LogWarning("[Mascot] Klip animasi Raku belum ditemukan di " + FbxPath);
            return;
        }

        AnimatorController existing =
            AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null && !forceRebuild && ControllerLooksComplete(existing))
        {
            if (clips.TryGetValue("Entry", out AnimationClip entry) &&
                EnsureExit(existing.layers[0].stateMachine, entry))
            {
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
            }
            return;
        }

        if (existing != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller =
            AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Idle", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Talk", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        var states = new Dictionary<string, AnimatorState>();

        foreach (string clipName in ClipNames)
        {
            AnimationClip clip;
            if (!clips.TryGetValue(clipName, out clip)) continue;
            AnimatorState state = stateMachine.AddState(clipName);
            state.motion = clip;
            states[clipName] = state;
        }

        if (clips.TryGetValue("Entry", out AnimationClip entryClip))
            EnsureExit(stateMachine, entryClip);

        if (states.ContainsKey("Idle"))
            stateMachine.defaultState = states["Idle"];

        // Transisi sekali main: masuk tanpa exit time, balik ke Idle
        // sesudah satu putaran selesai.
        AddAnyStateTrigger(stateMachine, states, "Talk");
        AddAnyStateTrigger(stateMachine, states, "Wave");
        AddAnyStateTrigger(stateMachine, states, "Jump");
        AddAnyStateTrigger(stateMachine, states, "Idle");
        AddReturnToIdle(states, "Talk");
        AddReturnToIdle(states, "Wave");
        AddReturnToIdle(states, "Jump");
        AddReturnToIdle(states, "Entry");

        // Lokomosi dari parameter Speed: 0 Idle, 1 Walk, 2 Run.
        AddSpeedTransition(states, "Idle", "Walk", AnimatorConditionMode.Greater, 0.1f);
        AddSpeedTransition(states, "Walk", "Idle", AnimatorConditionMode.Less, 0.1f);
        AddSpeedTransition(states, "Walk", "Run", AnimatorConditionMode.Greater, 1.5f);
        AddSpeedTransition(states, "Run", "Walk", AnimatorConditionMode.Less, 1.5f);
        AddSpeedTransition(states, "Idle", "Run", AnimatorConditionMode.Greater, 1.5f);
        AddSpeedTransition(states, "Run", "Idle", AnimatorConditionMode.Less, 0.1f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[Mascot] Animator Controller Raku dibuat di " + ControllerPath);
    }

    // Kecepatan negatif hanya untuk state ini. Animasi berhenti di pose bawah
    // sampai pengelola AR menyembunyikan root, tanpa transisi kembali ke Idle.
    private static bool EnsureExit(AnimatorStateMachine machine, AnimationClip entry)
    {
        foreach (var child in machine.states)
            if (child.state.name == "Burrow") return false;
        AnimatorState exit = machine.AddState("Burrow");
        exit.motion = entry;
        exit.speed = -1.7f;
        return true;
    }

    private static bool ControllerLooksComplete(AnimatorController controller)
    {
        if (controller.layers.Length == 0) return false;
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        // Scan memakai controller yang sama. Entry hanya diputar setelah material siap.
        if (stateMachine.defaultState == null || stateMachine.defaultState.name != "Idle") return false;
        if (stateMachine.states.Length < ClipNames.Length) return false;
        foreach (ChildAnimatorState child in stateMachine.states)
        {
            if (child.state.motion == null || child.state.motion.name.StartsWith("__preview__", StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private static Dictionary<string, AnimationClip> LoadClips()
    {
        var clips = new Dictionary<string, AnimationClip>();
        foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
        {
            AnimationClip clip = asset as AnimationClip;
            if (clip == null) continue;
            if (clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;

            foreach (string clipName in ClipNames)
            {
                if (clip.name == clipName ||
                    clip.name.EndsWith("|" + clipName, StringComparison.Ordinal) ||
                    clip.name.EndsWith("_" + clipName, StringComparison.Ordinal))
                {
                    clips[clipName] = clip;
                }
            }
        }
        return clips;
    }

    private static void ConfigureModelImporter()
    {
        ModelImporter importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer == null) return;

        bool changed = false;

        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }
        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }
        if (!importer.importAnimation)
        {
            importer.importAnimation = true;
            changed = true;
        }
        if (importer.motionNodeName != "Root")
        {
            importer.motionNodeName = "Root";
            changed = true;
        }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            changed = true;
        }
        if (importer.materialLocation != ModelImporterMaterialLocation.InPrefab)
        {
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            changed = true;
        }

        ModelImporterClipAnimation[] clipAnimations = importer.clipAnimations;
        if (clipAnimations == null || clipAnimations.Length == 0)
            clipAnimations = importer.defaultClipAnimations;

        if (clipAnimations != null && clipAnimations.Length > 0)
        {
            bool clipsChanged = false;
            foreach (ModelImporterClipAnimation clipAnimation in clipAnimations)
            {
                bool shouldLoop =
                    clipAnimation.name.EndsWith("Idle", StringComparison.Ordinal) ||
                    clipAnimation.name.EndsWith("Walk", StringComparison.Ordinal) ||
                    clipAnimation.name.EndsWith("Run", StringComparison.Ordinal);
                if (clipAnimation.loopTime != shouldLoop)
                {
                    clipAnimation.loopTime = shouldLoop;
                    clipsChanged = true;
                }
            }
            if (clipsChanged)
            {
                importer.clipAnimations = clipAnimations;
                changed = true;
            }
        }

        if (changed)
        {
            importer.SaveAndReimport();
            Debug.Log("[Mascot] Import setting FBX Raku disesuaikan (Generic, Root, loop Idle/Walk/Run).");
        }
    }

    private static void ConfigureTextureImporter()
    {
        TextureImporter importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (!importer.sRGBTexture)
        {
            importer.sRGBTexture = true;
            changed = true;
        }
        if (!importer.mipmapEnabled)
        {
            importer.mipmapEnabled = true;
            changed = true;
        }
        if (importer.maxTextureSize != 1024)
        {
            importer.maxTextureSize = 1024;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();
    }

    private static void AddAnyStateTrigger(
        AnimatorStateMachine stateMachine,
        Dictionary<string, AnimatorState> states,
        string trigger)
    {
        AnimatorState target;
        if (!states.TryGetValue(trigger, out target)) return;
        AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(target);
        transition.hasExitTime = false;
        transition.duration = trigger == "Talk" ? 0f : 0.15f;
        transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    private static void AddReturnToIdle(
        Dictionary<string, AnimatorState> states, string from)
    {
        AnimatorState fromState;
        AnimatorState idleState;
        if (!states.TryGetValue(from, out fromState)) return;
        if (!states.TryGetValue("Idle", out idleState)) return;
        AnimatorStateTransition transition = fromState.AddTransition(idleState);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = from == "Entry" ? 0f : 0.15f;
    }

    private static void AddSpeedTransition(
        Dictionary<string, AnimatorState> states,
        string from,
        string to,
        AnimatorConditionMode mode,
        float threshold)
    {
        AnimatorState fromState;
        AnimatorState toState;
        if (!states.TryGetValue(from, out fromState)) return;
        if (!states.TryGetValue(to, out toState)) return;
        AnimatorStateTransition transition = fromState.AddTransition(toState);
        transition.hasExitTime = false;
        transition.duration = 0.15f;
        transition.AddCondition(mode, threshold, "Speed");
    }
}
