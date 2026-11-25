using AIKit.Crowd;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace Game.Horde
{
    /// <summary>
    /// The pile-up (the user: a crowd that climbs itself over a high wall, «World War Z»): melee monsters blocked at a wall
    /// they cannot step up lie down in a heap of bodies (an AI Kit <see cref="CrowdStackLayer"/>: stacks of the bodies lying
    /// in each cell, each body on the ones under it), the ones behind run up the heap, from its top they scale the face and drop down the far side; when
    /// the crowd stops coming the heap's bodies get up and it slumps. Who does what is their pile rules (AI Kit), run for
    /// every monster in <see cref="HordePileJob"/>. Off until <see cref="EnablePile"/>.
    /// </summary>
    public sealed partial class HordeSimulation
    {
        private static readonly ProfilerMarker PileMarker = new("Horde.Job.Pile");

        private CrowdStackLayer _pileLayer;
        private HordePileSettings _pileSettings;
        // Per slot: the pile phase as of the last step (read by everyone) and the one this step writes (swapped at Complete).
        private NativeArray<byte> _pilePhase;
        private NativeArray<byte> _pilePhaseNext;
        private NativeArray<byte> _pilePose;
        private NativeArray<float> _pileBlocked;
        private NativeArray<float> _pileCalm;
        private NativeArray<float> _pileStall;
        private NativeArray<float> _pileTry;
        private NativeArray<float> _pileSince;
        private NativeArray<float> _pileLastHeap;
        private NativeArray<float> _pileTop;
        private NativeArray<float2> _pileWish;
        private NativeArray<byte> _pileTally;
        private NativeArray<int> _pileTotals;
        private CrowdRuleTable _pileRules;
        private bool _pileRan;
        private float _pileDt;
        private float _pileRidge;
        private float _pileGoal;
        private float _pilePost;

        /// <summary>Bodies held at a crossable wall after the last step (a big crowd of them lengthens the heap's crest).</summary>
        public int PilePressing { get; private set; }

        /// <summary>Bodies at the heap round the target after the last step (<see cref="HordePileSettings.GoalHeap"/>: it is sized for them).</summary>
        public int PileAtGoal { get; private set; }

        /// <summary>The heap round the target stands this high, m (<see cref="HordePileSettings.GoalHeap"/>).</summary>
        public float PileGoalHeight => _pileGoal;

        /// <summary>How far the heap's crest runs each way along the wall from the point across from the target, m (0: a cone).</summary>
        public float PileRidge => _pileRidge;

        /// <summary>The pile-up is on (<see cref="EnablePile"/>).</summary>
        public bool PileEnabled => _pileLayer != null && _pileRules != null && _pileRules.IsCreated;

        /// <summary>The heap's height layer (null while off): for debug views.</summary>
        public CrowdStackLayer PileLayer => _pileLayer;

        public HordePileSettings PileSettings => _pileSettings;

        /// <summary>The pile phase of a slot after the last step (<see cref="HordePilePhases"/>).</summary>
        public byte GetPilePhase(int index) => index >= 0 && index < Capacity ? _pilePhase[index] : (byte)0;

        /// <summary>
        /// Turns the pile-up on over the nav grid's area, deciding by <paramref name="rules"/> (its owner keeps and disposes
        /// it; <c>HordePileRules.Compile</c> in the game). Between steps.
        /// </summary>
        public void EnablePile(in HordePileSettings settings, CrowdRuleTable rules)
        {
            ThrowIfRunning();
            _pileSettings = settings;
            _pileRules = rules;
            float2 min = _grid.Settings.Origin;
            float2 max = min + (float2)_grid.Size * _grid.CellSize;
            // A body adds its share of a layer over a cell: a layer's thickness over the bodies one layer takes on the cell.
            float perBody = settings.LayerHeight / math.max(settings.BodiesPerSquareMetre * settings.CellSize * settings.CellSize, 0.05f);
            _pileLayer?.Dispose();
            _pileLayer = new CrowdStackLayer(CrowdStackSettings.Cover(min, max, settings.CellSize, perBody), Capacity);
            if (!_pileCalm.IsCreated)
            {
                _pileCalm = new NativeArray<float>(Capacity, Allocator.Persistent);
                _pileStall = new NativeArray<float>(Capacity, Allocator.Persistent);
                _pileTry = new NativeArray<float>(Capacity, Allocator.Persistent);
                _pileSince = new NativeArray<float>(Capacity, Allocator.Persistent);
                _pileLastHeap = new NativeArray<float>(Capacity, Allocator.Persistent);
                _pileTop = new NativeArray<float>(Capacity, Allocator.Persistent);
            }
        }

        /// <summary>Pile tuning while on (the heap's own shape stays as it was enabled). Between steps.</summary>
        public void SetPileSettings(in HordePileSettings settings)
        {
            ThrowIfRunning();
            _pileSettings = settings;
        }

        private void AllocatePile(int capacity)
        {
            _pilePhase = new NativeArray<byte>(capacity, Allocator.Persistent);
            _pilePhaseNext = new NativeArray<byte>(capacity, Allocator.Persistent);
            _pilePose = new NativeArray<byte>(capacity, Allocator.Persistent);
            _pileWish = new NativeArray<float2>(capacity, Allocator.Persistent);
            _pileBlocked = new NativeArray<float>(capacity, Allocator.Persistent); // the steering reads it too (who is held up)
            _pileTally = new NativeArray<byte>(capacity, Allocator.Persistent);
            _pileTotals = new NativeArray<int>(2, Allocator.Persistent);
        }

        private void ResetPile(int i)
        {
            _pilePhase[i] = 0;
            _pilePhaseNext[i] = 0;
            _pilePose[i] = 0;
            _pileWish[i] = float2.zero;
            _pileBlocked[i] = 0f;
            if (_pileCalm.IsCreated)
            {
                _pileCalm[i] = 0f;
                _pileStall[i] = 0f;
                _pileTry[i] = 0f;
                _pileSince[i] = 0f;
                _pileLastHeap[i] = 0f;
                _pileTop[i] = 0f;
            }
        }

        private void ClearPile()
        {
            for (int i = 0; i < Capacity; i++)
                ResetPile(i);
            _pileLayer?.Clear();
            _pileRidge = 0f; // a new wave's heap starts as a cone
            _pileGoal = 0f;
            PilePressing = 0;
            PileAtGoal = 0;
        }

        /// <summary>The heap's height for this step (reads the slots' positions and last phases).</summary>
        private JobHandle ScheduleHeap(float dt, JobHandle dependsOn)
        {
            _pileRan = PileEnabled;
            if (!_pileRan)
                return dependsOn;
            return _pileLayer.Schedule(_position, _pilePhase, HordePilePhases.HEAP_MASK, _pileSince, _highWater, dependsOn);
        }

        /// <summary>The pile rules and moves after the steering (<paramref name="steer"/>) and the heap (<paramref name="heap"/>).</summary>
        private JobHandle SchedulePileStep(JobHandle steer, JobHandle heap, float dt, in HordeGridView grid, in HordeTank tank)
        {
            if (!_pileRan)
                return steer;
            _pileDt = dt;
            _pilePost = math.cmax(tank.HalfExtents.xz);
            JobHandle pile = new HordePileJob
            {
                Position = _position,
                NextPosition = _nextPosition,
                State = _state,
                Velocity = _velocity,
                Heading = _heading,
                AnimTime = _animTime,
                StateTime = _stateTime,
                Pitch = _pitch,
                SpeedScale = _speedScale,
                Kind = _kind,
                Kinds = _kinds,
                PhaseIn = _pilePhase,
                PhaseOut = _pilePhaseNext,
                Pose = _pilePose,
                Blocked = _pileBlocked,
                Calm = _pileCalm,
                Stall = _pileStall,
                Try = _pileTry,
                Since = _pileSince,
                LastHeap = _pileLastHeap,
                Top = _pileTop,
                Wish = _pileWish,
                CellStart = _cellStart,
                Sorted = _sorted,
                HashSize = _hashSize,
                HashOrigin = _hashOrigin,
                HashCell = HASH_CELL,
                Grid = grid,
                Heap = _pileLayer.View,
                Rank = _pileLayer.Ranks,
                LayerStep = _pileLayer.Settings.LayerHeight,
                Rules = _pileRules.Rules,
                Conditions = _pileRules.Conditions,
                Fallback = _pileRules.Fallback,
                Tank = tank,
                Pile = _pileSettings,
                Clock = _clock,
                Ridge = _pileRidge,
                Tally = _pileTally,
                GoalHeight = _pileGoal,
                DeltaTime = dt,
                Marker = PileMarker
            }.ScheduleBatch(Capacity, BATCH, JobHandle.CombineDependencies(steer, heap));
            // Alongside the rest of the frame (the tally waits only for the pile step).
            JobHandle tally = new HordePileTallyJob
            {
                Tally = _pileTally,
                Count = _highWater,
                Total = _pileTotals
            }.Schedule(pile);
            return JobHandle.CombineDependencies(pile, tally);
        }

        private void SwapPile()
        {
            if (!_pileRan)
                return;
            (_pilePhase, _pilePhaseNext) = (_pilePhaseNext, _pilePhase);
            _pileRan = false;
            // A big crowd held at the wall lengthens the heap's crest along it (the user: a wider heap for 30 000); it stays as long
            // as it grew till a new wave.
            PilePressing = _pileTotals[0];
            if (PilePressing > _pileSettings.RidgePress)
                _pileRidge = math.min(_pileSettings.RidgeMax, _pileRidge + _pileSettings.RidgeRate * _pileDt);
            // The heap round the target grows (and slumps) toward the size its crowd fits in (the user: the cockroaches heap up
            // round their target), a share of them in it and the rest running over it.
            PileAtGoal = _pileTotals[1];
            if (_pileSettings.GoalHeap)
            {
                float cell = _pileLayer.Settings.CellSize;
                float want = HordePileJob.GoalHeightFor(PileAtGoal * _pileSettings.GoalShare, _pileLayer.Settings.LayerHeight * cell * cell,
                    _pilePost, _pileSettings);
                float step = want > _pileGoal ? _pileSettings.GoalRise : _pileSettings.GoalFall;
                _pileGoal += math.clamp(want - _pileGoal, -step * _pileDt, step * _pileDt);
            }
        }

        private void DisposePile()
        {
            _pileLayer?.Dispose();
            _pileLayer = null;
            if (_pilePhase.IsCreated) _pilePhase.Dispose();
            if (_pilePhaseNext.IsCreated) _pilePhaseNext.Dispose();
            if (_pilePose.IsCreated) _pilePose.Dispose();
            if (_pileWish.IsCreated) _pileWish.Dispose();
            if (_pileTally.IsCreated) _pileTally.Dispose();
            if (_pileTotals.IsCreated) _pileTotals.Dispose();
            if (_pileBlocked.IsCreated) _pileBlocked.Dispose();
            if (_pileCalm.IsCreated) _pileCalm.Dispose();
            if (_pileStall.IsCreated) _pileStall.Dispose();
            if (_pileTry.IsCreated) _pileTry.Dispose();
            if (_pileSince.IsCreated) _pileSince.Dispose();
            if (_pileLastHeap.IsCreated) _pileLastHeap.Dispose();
            if (_pileTop.IsCreated) _pileTop.Dispose();
        }
    }
}
