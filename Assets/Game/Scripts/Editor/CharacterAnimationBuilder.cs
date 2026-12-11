using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The test character's look and animation, from the Mixamo «Pro Sword and Shield» pack (copies in Assets/Game).
    /// - The model (Paladin) is Humanoid with its own avatar; the clips use that avatar.
    /// - Each clip's turn is baked into the pose. Its travel goes to root motion, which the Animator drops
    ///   (applyRootMotion off), so the motor moves the character and the body stays over the capsule. The height is
    ///   baked for the ground clips and dropped for the jumps: the motor already lifts the body.
    /// - AC_Hero, base layer:
    ///   - Locomotion blends idle → walk → run by speed; past the run's own speed the run plays faster (MotionScale);
    ///   - CrouchDown → Crouch (the crouch idle) → StandUp → Locomotion follow the Crouch flag (no crouch walk in the pack);
    ///   - Jump starts on the Jump trigger (a standing or a running jump by speed) and lands back on Grounded.
    /// - The Attack trigger: standing, the base layer's SlashFull swings with the whole body; on the move, the
    ///   upper-body layer swings over the running legs, and in the air always over the jump.
    /// Rebuilt from nothing each time.
    /// </summary>
    public static class CharacterAnimationBuilder
    {
        // The user swapped Y Bot for Mixamo's Paladin (with sword and shield) on 2026-12-11; the clips retarget through its avatar.
        public const string MODEL_PATH = "Assets/Game/Models/Characters/Paladin/SK_Paladin.fbx";
        public const string CONTROLLER_PATH = ANIMATIONS + "/AC_Hero.controller";
        // The clips' own root speeds, m/s, measured on 2026-12-11 before their travel was taken out.
        public const float WALK_CLIP_SPEED = 1.39f;
        public const float RUN_CLIP_SPEED = 3.77f;
        public const float RUNNING_JUMP_CLIP_SPEED = 2.87f;

        private const string ANIMATIONS = "Assets/Game/Animations/Characters/YBot";
        private const string CLIP_RIG_PATH = "Assets/Game/Models/Characters/YBot/SK_YBot.fbx";   // the clips' own rig
        private const string MASK_PATH = ANIMATIONS + "/AM_UpperBody.mask";
        private const string IDLE = ANIMATIONS + "/YBot_Idle.fbx";
        private const string WALK = ANIMATIONS + "/YBot_Walk.fbx";
        private const string RUN = ANIMATIONS + "/YBot_Run.fbx";
        private const string CROUCH_IDLE = ANIMATIONS + "/YBot_CrouchIdle.fbx";
        private const string CROUCH_DOWN = ANIMATIONS + "/YBot_CrouchDown.fbx";
        private const string STAND_UP = ANIMATIONS + "/YBot_StandUp.fbx";
        private const float CROUCH_SETTLE = 0.85f;   // share of the down / up clip after which it hands over
        private const string JUMP_IN_PLACE = ANIMATIONS + "/YBot_JumpInPlace.fbx";
        private const string JUMP = ANIMATIONS + "/YBot_Jump.fbx";
        private const string SLASH = ANIMATIONS + "/YBot_Slash.fbx";
        private const float CROUCH_IN = 0.15f;
        private const float CROUCH_OUT = 0.2f;
        private const float JUMP_IN = 0.05f;
        private const float LAND = 0.15f;
        private const float SLASH_IN = 0.05f;
        private const float SLASH_OUT = 0.15f;
        private const float SLASH_EXIT = 0.85f;
        private const float MOVING_SPEED = 0.5f;   // m/s: slower stands and slashes with the whole body

        private static readonly AvatarMaskBodyPart[] UpperBody =
        {
            AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftHandIK,
            AvatarMaskBodyPart.RightHandIK,
        };

        public static bool HasModel => AssetDatabase.LoadAssetAtPath<GameObject>(MODEL_PATH) != null;

        /// <summary>The character's animator controller, or null when the model is not in the project.</summary>
        public static RuntimeAnimatorController Build()
        {
            if (!HasModel)
                return null;

            ImportModel(MODEL_PATH);
            // The clips keep Y Bot's avatar: their own rig. Paladin's rig has eye bones the clips lack, so copying
            // its avatar onto them fails; Humanoid retargets from one avatar to the other at play time.
            Avatar avatar = ImportModel(CLIP_RIG_PATH);
            foreach (string clip in new[] { IDLE, WALK, RUN, CROUCH_IDLE })
                ImportClip(clip, avatar, true, true);
            foreach (string clip in new[] { JUMP_IN_PLACE, JUMP })
                ImportClip(clip, avatar, false, false);
            ImportClip(SLASH, avatar, false, true);
            foreach (string clip in new[] { CROUCH_DOWN, STAND_UP })
                ImportClip(clip, avatar, false, true);
            return BuildController(BuildMask());
        }

        private static Avatar ImportModel(string path)
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().First();
        }

        private static void ImportClip(string path, Avatar avatar, bool loop, bool bakeHeight)
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips.Length == 0)
            {
                // A rig the avatar does not fit gives no clips; writing the empty list would leave a raw, frozen clip.
                Debug.LogError($"[CharacterAnimationBuilder] {path}: no clips to import (does its rig fit {avatar.name}?).");
                return;
            }

            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = Path.GetFileNameWithoutExtension(path);
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;         // the turn baked into the pose
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = bakeHeight;    // baked: feet on the ground; not baked: the motor lifts the body
                clip.heightFromFeet = true;
                clip.keepOriginalPositionY = false;
                // The travel NOT baked: it goes to root motion, which the Animator drops (applyRootMotion off), so the
                // body stays over the capsule. Baking it kept the travel in the pose: the body ran off and snapped back.
                clip.lockRootPositionXZ = false;
                clip.keepOriginalPositionXZ = false;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static AvatarMask BuildMask()
        {
            AssetDatabase.DeleteAsset(MASK_PATH);
            AvatarMask mask = new();
            for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, UpperBody.Contains(part));
            AssetDatabase.CreateAsset(mask, MASK_PATH);
            return mask;
        }

        private static AnimationClip Clip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));

        private static RuntimeAnimatorController BuildController(AvatarMask upperBody)
        {
            AssetDatabase.DeleteAsset(CONTROLLER_PATH);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(CONTROLLER_PATH);
            controller.AddParameter(CharacterAnimationUseCase.SPEED, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = CharacterAnimationUseCase.MOTION_SCALE,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter(CharacterAnimationUseCase.CROUCH, AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = CharacterAnimationUseCase.GROUNDED,
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true,
            });
            controller.AddParameter(CharacterAnimationUseCase.JUMP, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(CharacterAnimationUseCase.ATTACK, AnimatorControllerParameterType.Trigger);

            BuildBaseLayer(controller);
            BuildAttackLayer(controller, upperBody);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void BuildBaseLayer(AnimatorController controller)
        {
            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = CharacterAnimationUseCase.SPEED;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(IDLE), 0f);
            tree.AddChild(Clip(WALK), WALK_CLIP_SPEED);
            tree.AddChild(Clip(RUN), RUN_CLIP_SPEED);
            locomotion.speedParameterActive = true;
            locomotion.speedParameter = CharacterAnimationUseCase.MOTION_SCALE;

            AnimatorState jump = controller.CreateBlendTreeInController("Jump", out BlendTree jumps, 0);
            jumps.blendType = BlendTreeType.Simple1D;
            jumps.blendParameter = CharacterAnimationUseCase.SPEED;
            jumps.useAutomaticThresholds = false;
            jumps.AddChild(Clip(JUMP_IN_PLACE), 0f);
            jumps.AddChild(Clip(JUMP), RUNNING_JUMP_CLIP_SPEED);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState crouch = machine.AddState("Crouch");
            crouch.motion = Clip(CROUCH_IDLE);

            AnimatorState down = machine.AddState("CrouchDown");
            down.motion = Clip(CROUCH_DOWN);
            AnimatorState up = machine.AddState("StandUp");
            up.motion = Clip(STAND_UP);

            // Standing → going down → crouched → getting up → standing; a change of mind on the way turns back at once.
            AddTransition(locomotion, down, CharacterAnimationUseCase.CROUCH, AnimatorConditionMode.If, CROUCH_IN);
            AddExit(down, crouch, CROUCH_IN);
            AddTransition(down, up, CharacterAnimationUseCase.CROUCH, AnimatorConditionMode.IfNot, CROUCH_IN);
            AddTransition(crouch, up, CharacterAnimationUseCase.CROUCH, AnimatorConditionMode.IfNot, CROUCH_IN);
            AddExit(up, locomotion, CROUCH_OUT);
            AddTransition(up, down, CharacterAnimationUseCase.CROUCH, AnimatorConditionMode.If, CROUCH_IN);
            AddTransition(down, jump, CharacterAnimationUseCase.JUMP, AnimatorConditionMode.If, JUMP_IN);
            AddTransition(up, jump, CharacterAnimationUseCase.JUMP, AnimatorConditionMode.If, JUMP_IN);
            AddTransition(locomotion, jump, CharacterAnimationUseCase.JUMP, AnimatorConditionMode.If, JUMP_IN);
            AddTransition(crouch, jump, CharacterAnimationUseCase.JUMP, AnimatorConditionMode.If, JUMP_IN);
            AddTransition(jump, locomotion, CharacterAnimationUseCase.GROUNDED, AnimatorConditionMode.If, LAND);

            // Standing still the slash takes the whole body; a run that starts meanwhile takes the legs back.
            AnimatorState slash = machine.AddState("SlashFull");
            slash.motion = Clip(SLASH);
            AnimatorStateTransition swing = locomotion.AddTransition(slash);
            swing.AddCondition(AnimatorConditionMode.If, 0f, CharacterAnimationUseCase.ATTACK);
            swing.AddCondition(AnimatorConditionMode.Less, MOVING_SPEED, CharacterAnimationUseCase.SPEED);
            swing.hasExitTime = false;
            swing.duration = SLASH_IN;
            AnimatorStateTransition done = slash.AddTransition(locomotion);
            done.hasExitTime = true;
            done.exitTime = SLASH_EXIT;
            done.duration = SLASH_OUT;
            AnimatorStateTransition run = slash.AddTransition(locomotion);
            run.AddCondition(AnimatorConditionMode.Greater, MOVING_SPEED, CharacterAnimationUseCase.SPEED);
            run.hasExitTime = false;
            run.duration = SLASH_OUT;
            AddTransition(slash, jump, CharacterAnimationUseCase.JUMP, AnimatorConditionMode.If, JUMP_IN);
            machine.defaultState = locomotion;
        }

        private static void BuildAttackLayer(AnimatorController controller, AvatarMask upperBody)
        {
            controller.AddLayer("Attack");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].avatarMask = upperBody;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;

            AnimatorStateMachine machine = controller.layers[1].stateMachine;
            AnimatorState empty = machine.AddState("Empty");
            empty.writeDefaultValues = false;   // no motion, no pose: the base layer shows through
            AnimatorState slash = machine.AddState("Slash");
            slash.motion = Clip(SLASH);
            machine.defaultState = empty;

            // On the move only the upper body slashes; the legs keep running.
            AnimatorStateTransition swing = empty.AddTransition(slash);
            swing.AddCondition(AnimatorConditionMode.If, 0f, CharacterAnimationUseCase.ATTACK);
            swing.AddCondition(AnimatorConditionMode.Greater, MOVING_SPEED, CharacterAnimationUseCase.SPEED);
            swing.hasExitTime = false;
            swing.duration = SLASH_IN;
            // In the air always the upper body: the legs keep the jump.
            AnimatorStateTransition airborne = empty.AddTransition(slash);
            airborne.AddCondition(AnimatorConditionMode.If, 0f, CharacterAnimationUseCase.ATTACK);
            airborne.AddCondition(AnimatorConditionMode.IfNot, 0f, CharacterAnimationUseCase.GROUNDED);
            airborne.hasExitTime = false;
            airborne.duration = SLASH_IN;
            AnimatorStateTransition back = slash.AddTransition(empty);
            back.hasExitTime = true;
            back.exitTime = SLASH_EXIT;
            back.duration = SLASH_OUT;
        }

        // When the clip is nearly over, hand over to the next state.
        private static void AddExit(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = CROUCH_SETTLE;
            transition.duration = duration;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, string parameter, AnimatorConditionMode mode,
            float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.AddCondition(mode, 0f, parameter);
            transition.hasExitTime = false;
            transition.duration = duration;
        }
    }
}
