using System.Collections.Generic;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank gets bloody exactly where the gore hits it, on its voxel skin (VoxelizedModel), the way
    /// TankCrushBehaviour stains it: the death goo of zombies (VoxelSpray.Goo) that flies into the hull is caught
    /// by the debris step (VoxelDebris.SetStainBox: goo never collides with the tank) and splats there. A body part
    /// burst under a track (TankSquashBehaviour, the horde's corpses) bloodies that track only (the user): its voxel
    /// track parts round the spot, its belt (VoxelTrackRuts.AddTrackBlood), which then leaves bloody prints that fade
    /// over some 15 m of driving.
    ///
    /// The stains are taken into the tank's frame as they come (so they land where they hit as it drives on) and laid
    /// <see cref="STAINS_PER_STEP"/> a physics step: a burst of sixty deaths spreads its blood over a few tenths of a
    /// second instead of one frame. The plate keeps the stain for the run (VoxelBody.Paint); the wet clots laid on top
    /// by a squash (VoxelBody.Deposit) are loose like mud, and come off as the tank drives on.
    /// The rules (queue, joins, budget, colours, catch box) are <see cref="TankBloodUseCase"/>; this class walks the skin.
    /// </summary>
    public sealed class TankBloodBehaviour : IEntityInit, IEntityFixedTick, IEntityDispose
    {
        private static readonly Unity.Profiling.ProfilerMarker StainMarker = new("Crush.BloodStains");

        /// <summary>Stains laid a physics step at most (<see cref="TankBloodUseCase.STAINS_PER_STEP"/>).</summary>
        public const int STAINS_PER_STEP = TankBloodUseCase.STAINS_PER_STEP;

        /// <summary>
        /// Time (ms) a step lays stains for at most, past the first: a splat scans the skin round it (~0.2 ms in the editor), and
        /// the goo of sixty deaths landing on the deck (a thousand drops) must not take the frame. The rest wait.
        /// </summary>
        private const double STEP_BUDGET_MS = 1.5;
        private static readonly System.Diagnostics.Stopwatch s_clock = new();

        /// <summary>Size (m) of the splat a goo drop leaves: small, as each costs a scan of the skin round it (drops that land
        /// close join into bigger ones, TankBloodUseCase.MAX_MERGED_RADIUS).</summary>
        private const float GOO_SPLAT = 0.15f;

        private readonly Rigidbody _body;
        private readonly TankBloodUseCase.LocalStain[] _queue = new TankBloodUseCase.LocalStain[TankBloodStains.CAPACITY];
        private readonly List<Vector3> _hits = new(64);
        private readonly List<VoxelBody> _near = new(16);
        private VoxelizedModel _skin;
        private VoxelTrackRuts _ruts;
        /// <summary>The skin's track parts (their parent named Track*): the only ones a squash bloodies. Found at the first.</summary>
        private readonly List<VoxelBody> _trackParts = new(8);
        private bool _trackPartsFound;
        private bool _boxReady;
        private int _boxAge;

        /// <summary>Physics steps between remakes of the box (it follows the turret: a tenth of a second is near enough).</summary>
        private const int BOX_EVERY = 5;
        private Bounds _localBox;
        private int _head;
        private int _count;

        /// <summary>Stains laid since start (tests, the debug panel).</summary>
        public int Laid { get; private set; }

        public TankBloodBehaviour(Rigidbody body) => _body = body;

        public void Init(IEntity entity)
        {
            _skin = _body != null ? _body.GetComponent<VoxelizedModel>() : null;
            _ruts = _body != null ? _body.GetComponent<VoxelTrackRuts>() : null;
            TankBloodStains.Clear();
        }

        public void Dispose(IEntity entity)
        {
            VoxelWorld world = VoxelWorld.Instance;
            if (world != null && world.Debris != null)
                world.Debris.ClearStainBox();
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            if (_skin == null || _body == null)
                return;
            // The box follows the skin each step: the turret and its gun turn, and a box made once (gun forward) left the rear
            // deck out when the gun was turned (the user: the tank did not stain everywhere).
            if ((!_boxReady || ++_boxAge >= BOX_EVERY) && TryMakeBox())
                _boxAge = 0;
            if (!_boxReady)
                return;

            using (StainMarker.Auto())
            {
                Transform frame = _body.transform;
                VoxelWorld world = VoxelWorld.Instance;
                VoxelDebris debris = world != null ? world.Debris : null;
                if (debris != null)
                {
                    debris.SetStainBox(frame.TransformPoint(_localBox.center), frame.rotation, _localBox.extents);
                    _hits.Clear();
                    debris.TakeStainHits(_hits);
                    for (int i = 0; i < _hits.Count; i++)
                        TankBloodStains.Splat(_hits[i], GOO_SPLAT);
                }

                // Into the tank's frame as they come: they land where they hit.
                while (TankBloodStains.TryTake(out TankBloodStains.Stain stain))
                    TankBloodUseCase.Enqueue(_queue, ref _head, ref _count,
                        TankBloodUseCase.ToLocal(stain, frame.InverseTransformPoint(stain.Point)));

                if (_count == 0)
                    return;

                CacheBounds();
                int budget = TankBloodUseCase.StepBudget(_count);
                s_clock.Restart();
                int tracks = 0;
                for (int i = 0; i < budget && _count > 0; i++)
                {
                    if (i > 0 && s_clock.Elapsed.TotalMilliseconds > STEP_BUDGET_MS)
                        break;
                    if (!TankBloodUseCase.TryDequeue(_queue, ref _head, ref _count, ref tracks, out TankBloodUseCase.LocalStain next))
                        break;
                    if (next.Track)
                        LayOnTrack(frame.TransformPoint(next.Local), next.Radius, next.Amount, next.Slime);
                    else
                        Lay(frame.TransformPoint(next.Local), next.Radius, next.Clots);
                }
            }
        }

        /// <summary>A squash under a track: that track's voxel parts round the spot, and its belt and prints.</summary>
        private void LayOnTrack(Vector3 point, float radius, float amount, bool slime)
        {
            if (_ruts != null)
                _ruts.AddTrackBlood(point, amount, slime);

            if (!_trackPartsFound)
            {
                _trackPartsFound = true;
                IReadOnlyList<VoxelBody> parts = _skin.Bodies;
                for (int b = 0; b < parts.Count; b++)
                {
                    VoxelBody part = parts[b];
                    Transform parent = part != null ? part.transform.parent : null;
                    if (parent != null && TankBloodUseCase.IsTrackPart(parent.name))
                        _trackParts.Add(part);
                }
            }

            Color32 colour = TankBloodUseCase.PickBlood();
            for (int i = 0; i < _trackParts.Count; i++)
            {
                VoxelBody part = _trackParts[i];
                if (part != null && part.IsCreated && TankBloodUseCase.Reaches(part.WorldBounds.SqrDistance(point), radius))
                    part.Paint(point, radius, colour, TankBloodUseCase.PAINT_CHANCE);
            }

            Laid++;
        }

        /// <summary>Steps a stain takes toward the tank's middle to find skin under a spot in the air (goo is caught in a box).</summary>
        private const int MARCH_STEPS = 6;

        /// <summary>Steps (of DROP_STEP m) a stain goes down, in the tank's frame, to find the skin under a spot in the air.</summary>
        private const int DROP_STEPS = 18;
        private const float DROP_STEP = 0.12f;

        /// <summary>
        /// The blood on the skin at the spot; where the spot is in the air (the caught box is bigger than the skin), it goes
        /// on down to the first skin under it, as falling goo would have (the deck, a fender, the rear plate), and only
        /// where there is none (goo thrown at the side) toward the tank's middle. Going to the middle first put all
        /// the goo that fell on the deck onto the turret's sides (the user: the tank did not stain everywhere).
        /// </summary>
        private void Lay(Vector3 point, float radius, bool clots)
        {
            Color32 fall = TankBloodUseCase.PickBlood();
            Vector3 down = -_body.transform.up * DROP_STEP;
            for (int s = 0; s <= DROP_STEPS; s++)
            {
                // Painted only where skin is (a cheap look a few voxels down first): a sphere in the air over the deck met the
                // turret's box and scanned it for nothing at every step (24 ms in a step of a burst of sixty deaths).
                if (!OnSkin(point + down * s))
                    continue;
                // Skin here: laid once, even when it is all blood already (Paint gives 0) - going on down repainted a
                // soaked deck at every step.
                LayAt(point + down * s, radius, fall, clots);
                Laid++;
                return;
            }

            Vector3 step = TankBloodUseCase.MarchStep(point, _body.transform.TransformPoint(_localBox.center), radius);
            Color32 colour = TankBloodUseCase.PickBlood();
            for (int s = 0; s <= MARCH_STEPS; s++)
            {
                if (!OnSkin(point + step * s))
                    continue;
                LayAt(point + step * s, radius, colour, clots);
                Laid++;
                return;
            }
        }

        /// <summary>
        /// The skin parts' world bounds for this step's stains (<see cref="VoxelBody.WorldBounds"/> is 8 transforms): a stain
        /// looks for skin at up to 25 spots, each over every part, and worked them out afresh at each (2-3 ms a step).
        /// </summary>
        private Bounds[] _partBounds = new Bounds[32];

        private void CacheBounds()
        {
            IReadOnlyList<VoxelBody> parts = _skin.Bodies;
            if (_partBounds.Length < parts.Count)
                _partBounds = new Bounds[parts.Count];
            for (int b = 0; b < parts.Count; b++)
            {
                VoxelBody part = parts[b];
                _partBounds[b] = part != null && part.IsCreated ? part.WorldBounds : default;
            }
        }

        /// <summary>Whether skin lies at or a few voxels under a point (VoxelBody.TryGetColor): cheap, no sphere is scanned.</summary>
        private bool OnSkin(Vector3 point)
        {
            IReadOnlyList<VoxelBody> parts = _skin.Bodies;
            for (int b = 0; b < parts.Count; b++)
            {
                VoxelBody part = parts[b];
                if (part != null && part.IsCreated && part.SolidCount > 0 && _partBounds[b].Contains(point) &&
                    part.TryGetColor(point, out _))
                    return true;
            }

            return false;
        }

        private int LayAt(Vector3 point, float radius, Color32 colour, bool clots)
        {
            _near.Clear();
            IReadOnlyList<VoxelBody> parts = _skin.Bodies;
            for (int b = 0; b < parts.Count; b++)
            {
                VoxelBody part = parts[b];
                if (part != null && part.IsCreated && part.SolidCount > 0 &&
                    TankBloodUseCase.Reaches(_partBounds[b].SqrDistance(point), radius))
                    _near.Add(part);
            }

            int painted = 0;
            for (int i = 0; i < _near.Count; i++)
            {
                painted += _near[i].Paint(point, radius, colour, TankBloodUseCase.PAINT_CHANCE);
                if (clots)
                    painted += _near[i].Deposit(point, radius * 0.6f, TankBloodUseCase.Blood[0], TankBloodUseCase.CLOT_CHANCE);
            }

            return painted;
        }

        /// <summary>The skin's bounds in the tank's frame, once it is built: the box goo is caught in.</summary>
        private bool TryMakeBox()
        {
            IReadOnlyList<VoxelBody> parts = _skin.Bodies;
            if (parts.Count == 0)
                return false;

            Transform frame = _body.transform;
            bool any = false;
            var box = new Bounds();
            for (int b = 0; b < parts.Count; b++)
            {
                VoxelBody part = parts[b];
                if (part == null || !part.IsCreated)
                    continue;
                part.ReserveStains();
                Bounds world = part.WorldBounds;
                for (int k = 0; k < 8; k++)
                    TankBloodUseCase.Grow(ref box, ref any, frame.InverseTransformPoint(TankBloodUseCase.Corner(world, k)));
            }

            if (!any)
                return false;
            _localBox = TankBloodUseCase.Pad(box);
            _boxReady = true;
            return true;
        }
    }
}
