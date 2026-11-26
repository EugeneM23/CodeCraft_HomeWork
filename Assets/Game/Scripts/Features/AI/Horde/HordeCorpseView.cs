using System.Collections.Generic;
using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's corpses: one ring per kind (<see cref="HordeCorpses"/>), lying, then sinking into the ground; run over
    /// by the moving tank's tracks (<see cref="HordeCorpseUseCase"/> says which deaths leave one, when and where they are
    /// run over). A view of the horde entity: <see cref="HordeBehaviour"/> calls it in its frame's order. Allocates
    /// nothing per frame.
    /// </summary>
    public sealed class HordeCorpseView : IEntityInit, IEntityDispose
    {
        private readonly HordeArtConfig _art;
        private readonly HordeOptions _options;
        private readonly HordeCorpses[] _corpses = new HordeCorpses[HordeKinds.COUNT];
        private readonly List<Vector3> _squashed = new(16);

        public HordeCorpseView(HordeArtConfig art, HordeOptions options)
        {
            _art = art;
            _options = options ?? new HordeOptions();
        }

        /// <summary>Where the corpses the last <see cref="Squash"/> ran over lay.</summary>
        public List<Vector3> Squashed => _squashed;

        /// <summary>Corpses of the kind row <paramref name="row"/> (null before Init and after Dispose).</summary>
        public HordeCorpses Of(int row) => _corpses[row];

        public void Init(IEntity entity)
        {
            float bodyScale = HordeUseCase.BodyScaleOf(_art);
            for (int row = 0; row < HordeKinds.COUNT; row++)
            {
                float scale = _options.Kind(row).RenderScale;
                _corpses[row] = new HordeCorpses(_art.corpseMesh, _art.material, _options.corpseCapacity, _options.corpseLie,
                    _options.corpseSink, HordeCorpseUseCase.SinkDepth(scale, bodyScale));
                _corpses[row].SetLook(scale, _art.TintOf(row), _art.EmissionOf(row));
            }
        }

        public void Dispose(IEntity entity)
        {
            for (int k = 0; k < _corpses.Length; k++)
            {
                _corpses[k]?.Dispose();
                _corpses[k] = null;
            }
        }

        /// <summary>A corpse of kind row <paramref name="row"/> where a monster died, facing its way, from <paramref name="time"/>.</summary>
        public void Add(int row, float3 position, float heading, float time) => _corpses[row].Add(position, heading, time);

        /// <summary>
        /// The corpses of kind row <paramref name="row"/> in <paramref name="squash"/>'s band are gone at once
        /// (HordeCorpses.Squash): how many; where they lay is in <see cref="Squashed"/>.
        /// </summary>
        public int Squash(int row, in HordeSquash squash, float time) =>
            _corpses[row].Count == 0 ? 0
                : _corpses[row].Squash(squash.Bottom, squash.Rotation, squash.Band, HordeCorpseUseCase.SQUASH_MARGIN, time, _squashed);

        /// <summary>Frees the sunk corpses of kind row <paramref name="row"/>, uploads the new ones and draws them.</summary>
        public void Draw(int row, Bounds bounds, float time)
        {
            _corpses[row].Update(time);
            _corpses[row].Draw(bounds, time);
        }

        /// <summary>The game is paused: the corpses of kind row <paramref name="row"/> drawn as they lie.</summary>
        public void DrawPaused(int row, Bounds bounds, float time) => _corpses[row].Draw(bounds, time);

        /// <summary>Every corpse gone (a new arena).</summary>
        public void Clear()
        {
            for (int k = 0; k < HordeKinds.COUNT; k++)
                _corpses[k].Clear();
        }
    }
}
