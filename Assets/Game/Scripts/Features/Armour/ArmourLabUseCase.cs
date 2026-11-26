using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>A flat mark to leave on a struck plate (a scorch, a scratch); none when <see cref="Width"/> is 0.</summary>
    public struct ArmourMarkSpec
    {
        public Color32 Color;
        public float Width;
        public float Length;

        /// <summary>The way the mark's length runs along the plate.</summary>
        public Vector3 Along;
    }

    /// <summary>
    /// The armour stand's rules (TankArmourLab): the loaded shell's numbers, what each event of a traced shell
    /// does to the tank (sparks, dents, holes, bursts, sounds), its readout line and colour, and how its tracer
    /// plays the path back. The trace itself is ArmourShotUseCase's.
    /// </summary>
    public static class ArmourLabUseCase
    {
        /// <summary>The share of the blast radius a burst carves (ExplosionUseCase.VOXEL_CRATER_SHARE).</summary>
        private const float HE_CRATER_SHARE = 0.32f;

        private static readonly Color RicochetColor = new(0.45f, 0.8f, 1f);
        private static readonly Color NoPenColor = new(1f, 0.55f, 0.2f);
        private static readonly Color PenColor = new(0.4f, 1f, 0.35f);
        private static readonly Color ModuleColor = new(1f, 0.3f, 0.3f);
        private static readonly Color32 Scorch = new(28, 26, 24, 255);
        private static readonly Color32 Scratch = new(196, 198, 200, 255);

        /// <summary>A shell type's armour numbers (TankAmmoConfig).</summary>
        public static ArmourShell ShellOf(ShellKind kind, TankAmmoConfig config)
        {
            ShellAmmo ammo = config.Get(kind);
            return new ArmourShell(ammo.penetration, ammo.calibre, ammo.speed, 0.08f);
        }

        /// <summary>Whether the tracer, <paramref name="played"/> m along, has reached the shell's next event.</summary>
        public static bool IsHitDue(List<ArmourHit> hits, int next, float played) =>
            next < hits.Count && hits[next].Distance <= played;

        /// <summary>
        /// One event of a shell, on the tank: a high-explosive shell bursts on the first thing it strikes, whatever
        /// its armour did to it; then sparks, a dent or a hole by the outcome, and its sound. False when the shell
        /// struck something with no armour (the ground): nothing more comes of it. <paramref name="mark"/> is the
        /// flat mark to leave on the plate, if any.
        /// </summary>
        /// <param name="config">The shell types (the HE burst's radius).</param>
        /// <param name="sparks">The lab's sparks; null throws none.</param>
        public static bool ApplyHit(ShellKind kind, in ArmourHit hit, float holeRadius, TankAmmoConfig config, VoxelSparks sparks,
            out ArmourMarkSpec mark)
        {
            mark = default;
            if (kind == ShellKind.HighExplosive)
                Burst(hit, config);

            if (hit.IsTerrain)
            {
                CombatVfxUseCase.Emit(sparks, hit.Point, hit.Normal, hit.Direction, 12);
                return false;
            }

            ArmourResult r = hit.Result;
            VoxelBody body = hit.Body;
            switch (r.Outcome)
            {
                case ArmourOutcome.Ricochet:
                    CombatVfxUseCase.Emit(sparks, hit.Point, hit.Normal, Vector3.Reflect(hit.Direction, hit.Normal), 70);
                    // A bright scratch along the glance.
                    mark = new ArmourMarkSpec
                    {
                        Color = Scratch, Width = 0.05f, Length = 0.4f, Along = Vector3.ProjectOnPlane(hit.Direction, hit.Normal)
                    };
                    ArmourLabSounds.Play(ArmourOutcome.Ricochet, hit.Point);
                    break;
                case ArmourOutcome.NoPenetration:
                    CombatVfxUseCase.Emit(sparks, hit.Point, hit.Normal, hit.Direction, 35);
                    if (body != null)
                    {
                        // A dent: about one voxel off the face, never through the plate; and a scorch round it.
                        VoxelDamage.Punch(hit.Point, hit.Direction, 0.07f, 2f, 6, body);
                        mark = new ArmourMarkSpec
                        {
                            Color = Scorch, Width = 0.14f, Length = 0.14f, Along = Vector3.ProjectOnPlane(Vector3.up, hit.Normal)
                        };
                    }

                    ArmourLabSounds.Play(ArmourOutcome.NoPenetration, hit.Point);
                    break;
                case ArmourOutcome.Penetration:
                case ArmourOutcome.SpacedPassed:
                    CombatVfxUseCase.Emit(sparks, hit.Point, hit.Normal, hit.Direction, 40);
                    if (body != null)
                    {
                        float radius = r.Outcome == ArmourOutcome.SpacedPassed ? holeRadius * 0.6f : holeRadius;
                        VoxelDamage.Punch(hit.Point, hit.Direction, radius, 6f, 60, body);
                    }

                    ArmourLabSounds.Play(ArmourOutcome.Penetration, hit.Point);
                    break;
                case ArmourOutcome.ModuleHit:
                    if (body != null)
                        VoxelDamage.Punch(hit.Point, hit.Direction, 0.25f, 4f, 40, body);
                    break;
            }

            return true;
        }

        /// <summary>A high-explosive burst: the shell's blast crater and smoke, as the cannon's own (ExplosionUseCase).</summary>
        public static void Burst(in ArmourHit hit, TankAmmoConfig config)
        {
            float radius = AmmoUseCase.DEFAULT_RADIUS * config.Get(ShellKind.HighExplosive).radiusFactor;
            LabRigUseCase.Blast(hit.Point, radius, HE_CRATER_SHARE, 9f, 0.7f);
        }

        /// <summary>
        /// Where a flat mark lies on the struck plate: just over the surface, its length along
        /// <paramref name="along"/> (or the plate's own forward if that lies flat against it).
        /// </summary>
        public static void ComputeMarkPose(in ArmourHit hit, Vector3 along, out Vector3 position, out Quaternion rotation)
        {
            if (along.sqrMagnitude < 1e-6f)
                along = Vector3.ProjectOnPlane(Vector3.forward, hit.Normal);
            position = hit.Point + hit.Normal * 0.02f;
            rotation = Quaternion.LookRotation(hit.Normal, along);
        }

        /// <summary>The readout line with the shell type first: «[ББ] ВЛД: …».</summary>
        public static string FormatLine(ShellKind kind, in ArmourHit hit, TankAmmoConfig config) =>
            $"[{config.Get(kind).shortName}] {FormatLine(hit)}";

        /// <summary>The readout line of a hit: zone, nominal and effective mm, angle, penetration, the outcome.</summary>
        public static string FormatLine(in ArmourHit hit)
        {
            ArmourResult r = hit.Result;
            if (r.Outcome == ArmourOutcome.ModuleHit)
                return $"{hit.Zone}: {ArmourMath.Label(r.Outcome)}";
            string over = r.Overmatched ? ", перекрытие калибром" : "";
            return $"{hit.Zone}: {r.Nominal:0} мм → {r.Effective:0} мм, угол {r.Angle:0}°, пробитие {r.Penetration:0} мм{over} — {ArmourMath.Label(r.Outcome)}";
        }

        /// <summary>The help line over the readout: the shell loaded and the keys.</summary>
        public static string FormatHint(in ShellAmmo ammo) =>
            $"ЛКМ — снаряд: <b>{ammo.fullName}</b> ({ammo.calibre:0} мм, пробитие {ammo.penetration:0} мм ±8%)   " +
            "Q — сменить снаряд   Shift+ЛКМ — пулемёт   B — карта брони";

        /// <summary>The marker colour of an outcome.</summary>
        public static Color PickOutcomeColour(ArmourOutcome outcome) => outcome switch
        {
            ArmourOutcome.Ricochet => RicochetColor,
            ArmourOutcome.NoPenetration => NoPenColor,
            ArmourOutcome.ModuleHit => ModuleColor,
            _ => PenColor
        };

        /// <summary>Adds <paramref name="item"/> to the end of <paramref name="list"/> and drops the oldest past <paramref name="max"/>.</summary>
        public static void AddCapped<T>(List<T> list, T item, int max)
        {
            list.Add(item);
            while (list.Count > max)
                list.RemoveAt(0);
        }
    }
}
