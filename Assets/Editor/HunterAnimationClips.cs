using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Run from the menu or with -executeMethod HunterAnimationClips.Build.
public static class HunterAnimationClips
{
    private const string Folder = "Assets/Members/NguyenVanHai/Animations/Player/Hunter";
    private const string Sheet = "Assets/Members/NguyenVanHai/Sprites/Details/Hunter_Combat_4Dir_Sheet.png";
    private const string BowDrawSheet = "Assets/Members/NguyenVanHai/Sprites/Details/HunterBowDraw_4Dir.png";
    private static readonly string[] Directions = { "Down", "Left", "Right", "Up" };
    private static readonly Vector2[] Positions = { Vector2.down, Vector2.left, Vector2.right, Vector2.up };

    [MenuItem("Dungeon Eater/Build Hunter Animation Clips")]
    public static void Build()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "/Hunter.controller");
        if (controller == null) throw new InvalidOperationException("Hunter.controller is missing");
        var sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>()
            .ToDictionary(sprite => sprite.name, sprite => sprite);
        ConfigureBowDrawSprites();
        var drawSprites = AssetDatabase.LoadAllAssetsAtPath(BowDrawSheet).OfType<Sprite>()
            .ToDictionary(sprite => sprite.name, sprite => sprite);

        AnimationClip[] run = new AnimationClip[4];
        AnimationClip[] draw = new AnimationClip[4];
        AnimationClip[] bow = new AnimationClip[4];
        for (int direction = 0; direction < Directions.Length; direction++)
        {
            string suffix = Directions[direction];
            // The source sheet labels its two side-view rows opposite to their drawn facing.
            string sourceDirection = suffix == "Left" ? "Right" : suffix == "Right" ? "Left" : suffix;
            Sprite[] walkFrames = Enumerable.Range(0, 6)
                .Select(index => GetSprite(sprites, $"Hunter_Walk_{sourceDirection}_{index}"))
                .ToArray();
            run[direction] = SpriteClip($"HunterRun_{suffix}", walkFrames, 0.075f, true);
            Sprite drawPose = GetSprite(drawSprites, $"HunterBowDraw_{suffix}");
            draw[direction] = SpriteClip($"HunterBowDraw_{suffix}",
                new[] { walkFrames[0], drawPose, drawPose }, 0.12f, false);
            bow[direction] = SpriteClip($"HunterBowShoot_{suffix}",
                new[] { drawPose, drawPose, walkFrames[0] }, 0.075f, false);
            if (suffix == "Left" || suffix == "Right")
                SpriteClip($"HunterIdle_{suffix}", new[] { walkFrames[0] }, 0.1f, true);
        }

        var teleport = TeleportClip();
        EnsureParameter(controller, "WeaponType", AnimatorControllerParameterType.Int);
        EnsureParameter(controller, "IsChargingBow", AnimatorControllerParameterType.Bool);
        EnsureParameter(controller, "Teleport", AnimatorControllerParameterType.Trigger);

        var machine = controller.layers[0].stateMachine;
        var swordState = machine.states.Select(child => child.state).First(state => state.name == "Attack");
        var walkState = machine.states.Select(child => child.state).First(state => state.name == "Walk" || state.name == "Run");
        walkState.name = "Run";
        walkState.motion = DirectionalTree(controller, "Hunter Run", run);

        var drawState = GetOrAddState(machine, "BowDraw", new Vector3(610f, -60f));
        drawState.motion = DirectionalTree(controller, "Hunter Bow Draw", draw);
        var bowState = GetOrAddState(machine, "BowShoot", new Vector3(610f, 90f));
        bowState.motion = DirectionalTree(controller, "Hunter Bow Shoot", bow);
        var teleportState = GetOrAddState(machine, "Teleport", new Vector3(610f, 240f));
        teleportState.motion = teleport;

        foreach (var transition in machine.anyStateTransitions.Where(t => t.destinationState == swordState))
        {
            // Keep the existing sword trigger and narrow it to the sword weapon.
            if (!transition.conditions.Any(condition => condition.parameter == "WeaponType"))
                transition.AddCondition(AnimatorConditionMode.Equals, 0f, "WeaponType");
        }
        EnsureAnyStateTransition(machine, bowState, "IsAttack", "WeaponType", 1f);
        EnsureAnyStateTransition(machine, drawState, "IsChargingBow", "WeaponType", 1f);
        EnsureAnyStateTransition(machine, teleportState, "Teleport", null, 0f);
        EnsureReturnTransitions(drawState, machine.states.Select(child => child.state).First(state => state.name == "Idle"), walkState, "IsChargingBow");
        EnsureReturnTransitions(bowState, machine.states.Select(child => child.state).First(state => state.name == "Idle"), walkState);
        EnsureTeleportReturn(teleportState, machine.states.Select(child => child.state).First(state => state.name == "Idle"));

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Hunter clips built: 4 run, 4 bow draw, 4 bow shot, 1 teleport; existing sword slash clips retained.");
    }

    private static void ConfigureBowDrawSprites()
    {
        var importer = AssetImporter.GetAtPath(BowDrawSheet) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Bow draw sheet is missing: " + BowDrawSheet);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 220f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        const int cell = 627;
        importer.spritesheet = new[]
        {
            BowSprite("Down", 0, cell), BowSprite("Up", cell, cell),
            BowSprite("Left", 0, 0), BowSprite("Right", cell, 0)
        };
        importer.SaveAndReimport();
    }

    private static SpriteMetaData BowSprite(string direction, int x, int y)
    {
        return new SpriteMetaData
        {
            name = "HunterBowDraw_" + direction,
            rect = new Rect(x, y, 627, 627),
            alignment = (int)SpriteAlignment.Custom,
            pivot = new Vector2(0.5f, 0.16f)
        };
    }

    private static Sprite GetSprite(System.Collections.Generic.IDictionary<string, Sprite> sprites, string name)
    {
        if (!sprites.TryGetValue(name, out var sprite)) throw new InvalidOperationException("Sprite missing: " + name);
        return sprite;
    }

    private static AnimationClip SpriteClip(string name, Sprite[] frames, float frameTime, bool loop)
    {
        string path = $"{Folder}/{name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = name, frameRate = 60f };
            AssetDatabase.CreateAsset(clip, path);
        }
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = frames.Select((sprite, index) => new ObjectReferenceKeyframe
            { time = index * frameTime, value = sprite }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        AnimationUtility.SetAnimationClipSettings(clip, new AnimationClipSettings
        {
            loopTime = loop,
            stopTime = frames.Length * frameTime
        });
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimationClip TeleportClip()
    {
        string path = $"{Folder}/HunterTeleport.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip { name = "HunterTeleport", frameRate = 60f };
            AssetDatabase.CreateAsset(clip, path);
        }
        var alpha = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.06f, 0.15f),
            new Keyframe(0.12f, 0.75f), new Keyframe(0.18f, 0.12f),
            new Keyframe(0.28f, 1f));
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(SpriteRenderer), "m_Color.a"), alpha);
        AnimationUtility.SetAnimationClipSettings(clip, new AnimationClipSettings
        {
            loopTime = false,
            stopTime = 0.28f
        });
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static BlendTree DirectionalTree(AnimatorController controller, string name, AnimationClip[] clips)
    {
        var existing = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller))
            .OfType<BlendTree>().FirstOrDefault(tree => tree.name == name);
        var tree = existing ?? new BlendTree { name = name };
        if (existing == null) AssetDatabase.AddObjectToAsset(tree, controller);
        tree.blendType = BlendTreeType.SimpleDirectional2D;
        tree.blendParameter = "MoveX";
        tree.blendParameterY = "MoveY";
        tree.useAutomaticThresholds = false;
        tree.children = clips.Select((clip, index) => new ChildMotion
            { motion = clip, position = Positions[index], timeScale = 1f }).ToArray();
        EditorUtility.SetDirty(tree);
        return tree;
    }

    private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        if (!controller.parameters.Any(parameter => parameter.name == name)) controller.AddParameter(name, type);
    }

    private static AnimatorState GetOrAddState(AnimatorStateMachine machine, string name, Vector3 position)
    {
        return machine.states.Select(child => child.state).FirstOrDefault(state => state.name == name)
            ?? machine.AddState(name, position);
    }

    private static void EnsureAnyStateTransition(AnimatorStateMachine machine, AnimatorState destination,
        string firstParameter, string secondParameter, float secondThreshold)
    {
        if (machine.anyStateTransitions.Any(transition => transition.destinationState == destination)) return;
        var transition = machine.AddAnyStateTransition(destination);
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(AnimatorConditionMode.If, 0f, firstParameter);
        if (secondParameter != null)
            transition.AddCondition(AnimatorConditionMode.Equals, secondThreshold, secondParameter);
    }

    private static void EnsureReturnTransitions(AnimatorState state, AnimatorState idle, AnimatorState run,
        string activeParameter = "IsAttack")
    {
        if (state.transitions.Any(transition => transition.destinationState == idle)) return;
        foreach (var destination in new[] { idle, run })
        {
            var transition = state.AddTransition(destination);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(AnimatorConditionMode.IfNot, 0f, activeParameter);
            transition.AddCondition(destination == run ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                0f, "IsMoving");
        }
    }

    private static void EnsureTeleportReturn(AnimatorState state, AnimatorState idle)
    {
        if (state.transitions.Any(transition => transition.destinationState == idle)) return;
        var transition = state.AddTransition(idle);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = 0f;
    }
}
