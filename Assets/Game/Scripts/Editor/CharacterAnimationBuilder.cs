using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The test character's look and animation, from the Mixamo «Pro Sword and Shield» pack (copies in Assets/Game).
    /// - Y Bot is Humanoid with its own avatar; the clips use that avatar.
    /// - The clips loop; their height and turn are baked into the pose, their travel goes to root motion, which the
    ///   Animator drops: the motor moves the character, the body stays over the capsule.
    /// - AC_Hero blends idle → walk → run by speed; past the run's own speed the run plays faster (MotionScale);
    ///   Crouch switches to the crouch idle.
    /// Rebuilt from nothing each time.
    /// </summary>
    public static class CharacterAnimationBuilder
    {
        public const string MODEL_PATH = "Assets/Game/Models/Characters/YBot/SK_YBot.fbx";
        public const string CONTROLLER_PATH = ANIMATIONS + "/AC_Hero.controller";
        // The clips' own root speeds, m/s, measured on 2026-12-11 before their travel was baked into the pose.
        public const float WALK_CLIP_SPEED = 1.39f;
        public const float RUN_CLIP_SPEED = 3.77f;

        private const string ANIMATIONS = "Assets/Game/Animations/Characters/YBot";
        private const string IDLE = ANIMATIONS + "/YBot_Idle.fbx";
        private const string WALK = ANIMATIONS + "/YBot_Walk.fbx";
        private const string RUN = ANIMATIONS + "/YBot_Run.fbx";
        private const string CROUCH_IDLE = ANIMATIONS + "/YBot_CrouchIdle.fbx";
        private const float CROUCH_IN = 0.15f;
        private const float CROUCH_OUT = 0.2f;

        public static bool HasModel => AssetDatabase.LoadAssetAtPath<GameObject>(MODEL_PATH) != null;

        /// <summary>The character's animator controller, or null when the model is not in the project.</summary>
        public static RuntimeAnimatorController Build()
        {
            if (!HasModel)
                return null;

            Avatar avatar = ImportModel();
            foreach (string clip in new[] { IDLE, WALK, RUN, CROUCH_IDLE })
                ImportClip(clip, avatar);
            return BuildController();
        }

        private static Avatar ImportModel()
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(MODEL_PATH);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(MODEL_PATH).OfType<Avatar>().First();
        }

        private static void ImportClip(string path, Avatar avatar)
        {
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = Path.GetFileNameWithoutExtension(path);
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;        // the turn baked into the pose
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;         // the height baked, feet on the ground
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

        private static AnimationClip Clip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));

        private static RuntimeAnimatorController BuildController()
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

            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = CharacterAnimationUseCase.SPEED;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(IDLE), 0f);
            tree.AddChild(Clip(WALK), WALK_CLIP_SPEED);
            tree.AddChild(Clip(RUN), RUN_CLIP_SPEED);
            locomotion.speedParameterActive = true;
            locomotion.speedParameter = CharacterAnimationUseCase.MOTION_SCALE;

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState crouch = machine.AddState("Crouch");
            crouch.motion = Clip(CROUCH_IDLE);
            AddTransition(locomotion, crouch, AnimatorConditionMode.If, CROUCH_IN);
            AddTransition(crouch, locomotion, AnimatorConditionMode.IfNot, CROUCH_OUT);
            machine.defaultState = locomotion;

            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.AddCondition(mode, 0f, CharacterAnimationUseCase.CROUCH);
            transition.hasExitTime = false;
            transition.duration = duration;
        }
    }
}
