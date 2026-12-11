using System;
using System.Collections.Generic;

namespace GameLogic.GamePlay.CorePlay
{
    public enum ScrapRoundState
    {
        Playing,
        Won,
        Full
    }

    /// <summary>一局订单的桶内和槽内状态。编号对应独立实例，元素 ID 只用于三消。</summary>
    public sealed class ScrapRound
    {
        public const int SlotCount = 7;
        public const int MatchCount = 3;

        public sealed class Piece
        {
            public readonly int ElementId;
            public readonly int Layer;
            public bool Collected { get; internal set; }

            internal Piece(int elementId, int layer)
            {
                ElementId = elementId;
                Layer = layer;
            }
        }

        private readonly List<Piece> _pieces;
        private readonly List<int> _slots = new List<int>(SlotCount);
        private int _insertion = -1;

        public IReadOnlyList<Piece> Pieces => _pieces;
        public IReadOnlyList<int> Slots => _slots;
        public int Remaining { get; private set; }
        public int Cleared => _pieces.Count - Remaining - _slots.Count;
        public ScrapRoundState State { get; private set; }

        public ScrapRound(IReadOnlyList<int> elementIds, int pieceCount, int layerCapacity, int seed)
        {
            if (elementIds.Count == 0 || pieceCount <= 0 || pieceCount % MatchCount != 0 || layerCapacity <= 0)
                throw new ArgumentException("订单需要至少一种元素、三的倍数件垃圾和正数层容量。");

            Remaining = pieceCount;
            _pieces = new List<Piece>(pieceCount);
            var random = new Random(seed);
            var candidates = new List<int>(elementIds);
            var ids = new List<int>(pieceCount);

            // 三件成组生成。同一轮候选用完才重复，可以让小局也抽到不同种类。
            for (int i = 0; i < pieceCount / MatchCount; i++)
            {
                int candidate = i % candidates.Count;
                if (candidate == 0) Shuffle(candidates, 0, candidates.Count, random);
                for (int copy = 0; copy < MatchCount; copy++) ids.Add(candidates[candidate]);
            }

            // 从表层往底层切。先切再洗牌，跨层的一组三件依然全部留在同一局。
            for (int start = 0, layer = 0; start < pieceCount; start += layerCapacity, layer++)
            {
                int end = Math.Min(start + layerCapacity, pieceCount);
                Shuffle(ids, start, end, random);
                for (int i = start; i < end; i++) _pieces.Add(new Piece(ids[i], layer));
            }
        }

        private static void Shuffle(List<int> ids, int start, int end, Random random)
        {
            for (int i = end - 1; i > start; i--)
            {
                int other = random.Next(start, i + 1);
                (ids[i], ids[other]) = (ids[other], ids[i]);
            }
        }

        public bool TryCollect(int pieceIndex, out int insertion)
        {
            insertion = -1;
            var piece = _pieces[pieceIndex];
            if (State != ScrapRoundState.Playing || _insertion >= 0 || piece.Collected) return false;

            insertion = _slots.Count;
            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                if (_pieces[_slots[i]].ElementId != piece.ElementId) continue;
                insertion = i + 1;
                break;
            }

            piece.Collected = true;
            Remaining--;
            _slots.Insert(insertion, pieceIndex);
            _insertion = insertion;
            return true;
        }

        public int GetMatchStart()
        {
            if (_insertion < MatchCount - 1) return -1;
            int id = _pieces[_slots[_insertion]].ElementId;
            int start = _insertion - MatchCount + 1;
            for (int i = start; i < _insertion; i++)
            {
                if (_pieces[_slots[i]].ElementId != id) return -1;
            }
            return start;
        }

        public void Settle()
        {
            if (_insertion < 0) return;
            int match = GetMatchStart();
            if (match >= 0) _slots.RemoveRange(match, MatchCount);
            _insertion = -1;

            // 最后一格也能组成三消，移除之后才判断槽满。
            if (Remaining == 0 && _slots.Count == 0) State = ScrapRoundState.Won;
            else if (_slots.Count == SlotCount) State = ScrapRoundState.Full;
        }
    }
}
