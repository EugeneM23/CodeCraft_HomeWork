using System.Collections.Generic;
using Atomic.Entities;
using Game.Horde;
using Game.Voxels;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's blood and slime (VoxelSpray, TankBloodStains): the goo a death throws (a budget a frame, the rest in a
    /// ring for later frames), a torn body's chunks, the burst from under the hull, the splash of a run-over corpse, the
    /// acid's splashes on the ground; the cockroaches' own goo splats. What spills, how much and which way is
    /// <see cref="HordeGoreUseCase"/>'s. A view of the horde entity: <see cref="HordeBehaviour"/> calls it in its frame's
    /// order (VoxelSpray draws from UnityEngine.Random, so the order of the calls is the look). Allocates nothing per frame.
    /// </summary>
    public sealed class HordeGoreView : IEntityInit
    {
        /// <summary>Launch speed (m/s) and drop size (times the blood's) of the goo a death throws.</summary>
        private const float GOO_SPEED = 6.5f;
        private const float GOO_SIZE = 3f;

        /// <summary>Drops of the goo a run-over corpse throws.</summary>
        private const int SQUASH_DROPS = 54;

        /// <summary>Skin of a torn body's chunks: the zombie's greens.</summary>
        private static readonly Color32[] TornSkin =
        {
            new Color(0.46f, 0.6f, 0.28f), new Color(0.36f, 0.5f, 0.22f), new Color(0.55f, 0.62f, 0.3f)
        };

        private readonly HordeArtConfig _art;
        private readonly HordeOptions _options;
        /// <summary>Blood and meat: the goo a death and a squashed corpse throw (VoxelSpray.Goo).</summary>
        private Color32[] _goo;
        private bool _splat;      // deaths splat (VoxelSpray.Splat): a horde with its own goo, the cockroaches
        /// <summary>Deaths whose goo waits for a later frame (bloodPerFrame a frame): a ring.</summary>
        private readonly Vector3[] _gooQueue = new Vector3[128];
        /// <summary>Which way the shell that tore each queued death flew (zero: none): its goo is thrown on that way.</summary>
        private readonly Vector3[] _gooShot = new Vector3[128];
        /// <summary>The throw factor of the shell that tore each queued death (1: none, or no HE skill).</summary>
        private readonly float[] _gooPower = new float[128];
        private int _gooHead;
        private int _gooCount;
        private float _bloodSize;
        private Color32[] _acidDrops;
        /// <summary>Skin of each part of a torn body (VoxelSpray.Chunks), from the zombie's atlas; null: TornSkin.</summary>
        private Color32[][] _tornSkins;

        public HordeGoreView(HordeArtConfig art, HordeOptions options)
        {
            _art = art;
            _options = options ?? new HordeOptions();
        }

        public void Init(IEntity entity)
        {
            var look = new BloodLook();
            // Their own spill (the cockroaches: a pale yellowish goo, the user); red blood when the options give none.
            bool ownGoo = HordeGoreUseCase.HasOwnGoo(_options.bloodPalette);
            if (ownGoo)
                look.palette = _options.bloodPalette;
            Color32[] blood = look.ToVoxels();
            _bloodSize = look.dropSize;
            _splat = ownGoo;
            _goo = ownGoo
                ? new Color32[] { blood[0], blood[blood.Length - 1], blood[0], _options.bloodPalette[0], _options.bloodPalette[_options.bloodPalette.Length - 1] }
                : new Color32[] { blood[0], blood[blood.Length - 1], blood[0], new Color(0.55f, 0.12f, 0.12f), new Color(0.7f, 0.28f, 0.28f) };
            _acidDrops = new Color32[] { _art.acidColor, Color.Lerp(_art.acidColor, Color.black, 0.4f) };
            // A torn body's parts in the zombie's own colours, sampled from its atlas in the editor (the user; the crowd mesh
            // is not readable in play: Tools/Horde/Sample Torn Skins); TornSkin when the art has none.
            _tornSkins = _art.tornSkins?.ForChunks();
        }

        /// <summary>
        /// The frame's deaths begin: goo of the last frames' deaths past the budget comes first. Returns the sprays the frame
        /// has had (<see cref="Spill"/> goes on counting them).
        /// </summary>
        public int SpillQueued()
        {
            // Goo of the last frames' deaths past the budget comes first: a burst of sixty spreads its goo over frames,
            // but every death gets it.
            int sprays = 0;
            while (_gooCount > 0 && HordeGoreUseCase.HasSprayLeft(sprays, _options.bloodPerFrame))
            {
                Goo(_gooQueue[_gooHead], _gooShot[_gooHead], _gooPower[_gooHead]);
                _gooHead = (_gooHead + 1) % _gooQueue.Length;
                _gooCount--;
                sprays++;
            }

            return sprays;
        }

        /// <summary>
        /// A monster a shell hit and killed is torn into head, torso, arms and legs (VoxelSpray.Chunks), thrown away from the
        /// tank (<paramref name="tank"/>, the player's vehicle's root), instead of lying whole: the user's bigger pieces. Its
        /// goo still comes (<see cref="Spill"/>).
        /// </summary>
        public void TearApart(float3 position, int row, Vector3 shot, float power, Transform tank)
        {
            float height = HordeGoreUseCase.TornHeight(_options.Kind(row).RenderScale, HordeUseCase.BodyScaleOf(_art));
            Vector3 at = position;
            Vector3 away = HordeGoreUseCase.TearThrow(at, shot, power, tank, out float push);
            VoxelSpray.Chunks(at, height, away, TornSkin, _goo, _tornSkins, push);
        }

        /// <summary>
        /// The spill of <paramref name="death"/> from <paramref name="at"/> (the body's middle), as
        /// <see cref="HordeGoreUseCase.PickSpill"/> says: blood from under the tracks, a splat, goo thrown up (on the shell's
        /// way, <paramref name="shot"/>, <paramref name="power"/>) while the frame's budget lasts (<paramref name="sprays"/>),
        /// past it queued for a later frame.
        /// </summary>
        public void Spill(in HordeDeathEvent death, bool torn, Vector3 at, Vector3 shot, float power, in HordeTankHull hull,
            ref int sprays)
        {
            switch (HordeGoreUseCase.PickSpill(torn, death.Cause, _splat, sprays, _options.bloodPerFrame))
            {
                case HordeSpill.UnderHull:
                    CrushSpray(death.Position, hull);
                    break;
                case HordeSpill.Splat:
                    VoxelSpray.Splat(at, _goo, _bloodSize * GOO_SIZE);
                    break;
                case HordeSpill.Goo:
                    Goo(at, shot, power);
                    sprays++;
                    break;
                case HordeSpill.Queued:
                    QueueGoo(at, shot, power);
                    break;
            }
        }

        /// <summary>
        /// Corpses the moving tank's tracks ran over (<paramref name="squashed"/>): each a short splash of goo thrown out to
        /// its side of the hull, the tracks bloodied.
        /// </summary>
        public void SpillSquashed(List<Vector3> squashed, in HordeSquash squash)
        {
            for (int i = 0; i < squashed.Count; i++)
            {
                Vector3 direction = HordeGoreUseCase.SquashThrow(squashed[i], squash, out Vector3 at);
                VoxelSpray.Goo(at, direction, SQUASH_DROPS, 5.5f, 0.45f, _goo, _bloodSize * GOO_SIZE, squash.Velocity * 0.25f, 0.4f);
                TankBloodStains.Squash(squashed[i], 0.6f, _splat);
            }
        }

        /// <summary>A shot that ended on the ground gets a small splash of acid while the frame's budget lasts (<paramref name="splashes"/>).</summary>
        public void SplashAcid(in HordeShotEvent e, ref int splashes)
        {
            if (!HordeGoreUseCase.SplashesAcid(e.Type, splashes, _options.acidSplashPerFrame))
                return;
            VoxelSpray.Burst((Vector3)e.Position + Vector3.up * 0.1f, Vector3.up, _options.acidSplashDrops, 1.5f, 3f, 0.8f,
                _acidDrops, _bloodSize);
            splashes++;
        }

        /// <summary>
        /// A body popped under the moving hull (<see cref="HordeDeathCause.Crushed"/>): blood and bits burst out from under
        /// the belly to every side as hard as an HE shell's hit (VoxelSpray.UnderHull), flat along the ground, carried a
        /// little by the tank; the tracks over it take the blood (TankBloodStains.Squash, as a squashed corpse's).
        /// </summary>
        private void CrushSpray(float3 position, in HordeTankHull hull)
        {
            // Out from under the belly to every side, as hard as an HE shell's hit (the user): from the hull's footprint edge,
            // below the belly, flat; nothing comes up through the hull. Only the tracks over it take blood.
            Vector3 inherit = hull.Body != null ? hull.Body.linearVelocity * 0.25f : Vector3.zero;
            if (hull.Root != null)
                VoxelSpray.UnderHull(position, hull.Root.TransformPoint(hull.Center), hull.Root.rotation, hull.Half,
                    position.y, VoxelSpray.UNDER_HULL_DROPS, VoxelSpray.UNDER_HULL_BITS, VoxelSpray.UNDER_HULL_SPEED, _goo,
                    HordeGoreUseCase.FleshOf(_tornSkins, TornSkin), VoxelSpray.UNDER_HULL_DROP_SIZE, VoxelSpray.UNDER_HULL_BIT_SIZE,
                    inherit);

            TankBloodStains.Squash(position, 0.6f, _splat);
        }

        /// <summary>
        /// Sticky goo lifts out of a body, hangs and drops: big drops (VoxelSpray.Goo). A shell's kill throws most of it on
        /// the way the shell flew (VoxelSpray.ShotGoo; <paramref name="shot"/> zero: all of it up).
        /// </summary>
        /// <param name="power">The tearing shell's «Мощный фугас» factor: the goo flies that much faster (1: none).</param>
        private void Goo(Vector3 at, Vector3 shot, float power) =>
            VoxelSpray.ShotGoo(at, shot, HordeGoreUseCase.GooDrops(_options.bloodDrops), GOO_SPEED * power, 0.5f, _goo,
                _bloodSize * GOO_SIZE, default, 0.3f, VoxelSpray.HE_SPLASH, power);

        /// <summary>A death's goo for a later frame (the oldest gives way when the ring is full).</summary>
        private void QueueGoo(Vector3 at, Vector3 shot, float power)
        {
            if (_gooCount == _gooQueue.Length)
            {
                _gooHead = (_gooHead + 1) % _gooQueue.Length;
                _gooCount--;
            }

            _gooQueue[(_gooHead + _gooCount) % _gooQueue.Length] = at;
            _gooShot[(_gooHead + _gooCount) % _gooQueue.Length] = shot;
            _gooPower[(_gooHead + _gooCount) % _gooQueue.Length] = power;
            _gooCount++;
        }
    }
}
