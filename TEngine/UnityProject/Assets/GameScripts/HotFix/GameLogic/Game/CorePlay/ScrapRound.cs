using System;
using System.Collections.Generic;

namespace GameLogic.GamePlay.CorePlay
{
    public enum ScrapTool { Remove, Collect, Shuffle }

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
            public readonly int BoxId;
            public bool IsBox => BoxId != 0;
            public bool Collected { get; internal set; }

            internal Piece(int elementId, int layer, int boxId = 0)
            {
                ElementId = elementId;
                Layer = layer;
                BoxId = boxId;
            }
        }

        private readonly List<Piece> _pieces;
        private readonly Random _random;
        private readonly List<int> _slots = new List<int>(SlotCount);
        private int _insertion = -1;

        public IReadOnlyList<Piece> Pieces => _pieces;
        public IReadOnlyList<int> Slots => _slots;
        public int Remaining { get; private set; }
        private readonly List<int> _containers = new List<int>();
        private readonly List<int> _picked = new List<int>();
        public IReadOnlyList<int> PickedBoxes => _picked;
        public int OrdinaryCount => _pieces.Count - _containers.Count;
        public int BoxesLeft => _containers.Count - _picked.Count;
        public int Cleared => OrdinaryCount - Remaining - _slots.Count;
        public ScrapRoundState State { get; private set; }

        public ScrapRound(IReadOnlyList<int> elementIds, int pieceCount, int layerCapacity, int seed)
        {
            if (elementIds.Count == 0 || pieceCount <= 0 || pieceCount % MatchCount != 0 || layerCapacity <= 0)
                throw new ArgumentException("订单需要至少一种元素、三的倍数件垃圾和正数层容量。");

            Remaining = pieceCount;
            _pieces = new List<Piece>(pieceCount);
            _random = new Random(seed);
            var candidates = new List<int>(elementIds);
            var groups = new List<int>(pieceCount / MatchCount);

            // 三件成组生成。同一轮候选用完才重复，可以让小局也抽到不同种类。
            for (int i = 0; i < pieceCount / MatchCount; i++)
            {
                int candidate = i % candidates.Count;
                if (candidate == 0) Shuffle(candidates, 0, candidates.Count, _random);
                groups.Add(candidates[candidate]);
            }

            // 开局留一组。之后交错发放未凑齐的组，始终预留补齐一组所需的两个槽。
            var ids = new List<int>(pieceCount) { groups[0], groups[0], groups[0] };
            var pending = new List<int>();
            int next = 1;
            while (next < groups.Count || pending.Count > 0)
            {
                while (next < groups.Count && pending.Count < SlotCount - MatchCount + 1)
                {
                    int id = groups[next++];
                    ids.Add(id);
                    pending.Add(id);
                }
                int index = _random.Next(pending.Count);
                int completing = pending[index];
                pending.RemoveAt(index);
                ids.Add(completing);
                ids.Add(completing);
            }

            int layerCount = 1 + (pieceCount - 1) / layerCapacity;
            for (int layer = 0; layer < layerCount; layer++)
            {
                int count = pieceCount / layerCount + (layer < pieceCount % layerCount ? 1 : 0);
                for (int i = 0; i < count; i++)
                    _pieces.Add(new Piece(ids[_pieces.Count], layer));
            }
        }

        // 首次命中率与选单显示一致，命中后才有机会追加同类容器。
        internal void RollContainers(GameConfig.gallery.Order order, GameConfig.Tables tables)
        {
            int layer = _pieces[OrdinaryCount-1].Layer + 1;
            void Roll(int type, int chance)
            {
                int element = tables.TbBox.Get(type).ElementId;
                for (int i=0; i<order.MaxPerType && _random.Next(100)<chance; i++)
                {
                    _containers.Add(type);
                    _pieces.Add(new Piece(element,layer,type));
                }
            }
            Roll(1,order.Parcel);
            Roll(2,order.Safe);
            Roll(3,order.LargeSafe);
        }

        internal int PickedCount(int type)
        {
            int count = 0;
            foreach (int id in _picked) if (id == type) count++;
            return count;
        }

        internal bool TryPickBox(int index, bool exposed)
        {
            var piece = _pieces[index];
            if (!exposed || !piece.IsBox || piece.Collected || InFlight || State != ScrapRoundState.Playing)
                return false;
            piece.Collected = true;
            _picked.Add(piece.BoxId);
            UpdateState();
            return true;
        }

        private void UpdateState()
        {
            if (Remaining == 0 && _slots.Count == 0 && BoxesLeft == 0) State = ScrapRoundState.Won;
            else State = _slots.Count == SlotCount ? ScrapRoundState.Full : ScrapRoundState.Playing;
        }

        internal GameLogic.Data.OrderSnapshot SavedLayout { get; private set; }
        internal bool InFlight => _insertion >= 0;

        internal ScrapRound(GameLogic.Data.OrderSnapshot saved)
        {
            _random = new Random();
            _pieces = new List<Piece>(saved.elements.Length);
            if (saved.containerTypes != null) _containers.AddRange(saved.containerTypes);
            int ordinary = saved.elements.Length - _containers.Count;
            for (int i = 0; i < saved.elements.Length; i++)
            {
                int type = i < ordinary ? 0 : _containers[i-ordinary];
                _pieces.Add(new Piece(saved.elements[i], saved.layers[i],type) { Collected = saved.collected[i] });
                if (type == 0 && !saved.collected[i]) Remaining++;
                if (type != 0 && saved.collected[i]) _picked.Add(type);
            }
            _slots.AddRange(saved.slots);
            State = _slots.Count == SlotCount ? ScrapRoundState.Full : ScrapRoundState.Playing;
            SavedLayout = saved;
        }

        internal GameLogic.Data.OrderSnapshot Snapshot(float[] poses)
        {
            int n = _pieces.Count;
            var s = new GameLogic.Data.OrderSnapshot { elements = new int[n], layers = new int[n],
                containersRolled = true, containerTypes = _containers.ToArray(),
                collected = new bool[n], poses = poses, slots = _slots.ToArray() };
            for (int i = 0; i < n; i++)
            {
                s.elements[i] = _pieces[i].ElementId;
                s.layers[i] = _pieces[i].Layer;
                s.collected[i] = _pieces[i].Collected;
            }
            return s;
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
            if (State != ScrapRoundState.Playing || _insertion >= 0 || piece.IsBox || piece.Collected) return false;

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
            UpdateState();
        }

        public bool CanUse(ScrapTool tool)
        {
            if (State == ScrapRoundState.Won || _insertion >= 0) return false;
            switch (tool)
            {
                case ScrapTool.Remove:
                    return _slots.Count > 0;
                case ScrapTool.Collect:
                    return _slots.Count > 0 || Remaining >= MatchCount;
                case ScrapTool.Shuffle:
                    return State == ScrapRoundState.Playing && Remaining > 1;
                default:
                    return false;
            }
        }

        // 移回槽尾的物件。已消掉的组不在槽中，不能被恢复。
        public List<int> ReturnToBin()
        {
            if (!CanUse(ScrapTool.Remove)) return null;
            int count = Math.Min(MatchCount, _slots.Count);
            var returned = _slots.GetRange(_slots.Count - count, count);
            _slots.RemoveRange(_slots.Count - count, count);
            foreach (int index in returned) _pieces[index].Collected = false;
            Remaining += count;
            State = ScrapRoundState.Playing;
            return returned;
        }

        // 优先已有两件的组，同优先级取最左侧。直接消除，满槽时也不需要第八格。
        public List<int> CompleteGroup()
        {
            if (!CanUse(ScrapTool.Collect)) return null;
            int start = 0;
            for (int i = 1; i < _slots.Count; i++)
            {
                if (_pieces[_slots[i]].ElementId != _pieces[_slots[i - 1]].ElementId) continue;
                start = i - 1;
                break;
            }
            // 空槽时每种剩余物件都能凑成整组。随机抽一件，再从乱序列表取两件同类。
            List<int> candidates = null;
            if (_slots.Count == 0)
            {
                candidates = new List<int>(Remaining);
                for (int i = 0; i < OrdinaryCount; i++)
                    if (!_pieces[i].Collected) candidates.Add(i);
                Shuffle(candidates, 0, candidates.Count, _random);
            }
            int id = _pieces[candidates == null ? _slots[start] : candidates[0]].ElementId;
            var group = new List<int>(MatchCount);
            for (int i = start; i < _slots.Count && _pieces[_slots[i]].ElementId == id; i++)
                group.Add(_slots[i]);
            int inSlots = group.Count;
            int count = candidates?.Count ?? OrdinaryCount;
            for (int i = 0; i < count && group.Count < MatchCount; i++)
            {
                int index = candidates == null ? i : candidates[i];
                if (!_pieces[index].Collected && _pieces[index].ElementId == id) group.Add(index);
            }
            if (group.Count != MatchCount) return null;
            _slots.RemoveRange(start, inSlots);
            for (int i = inSlots; i < group.Count; i++) _pieces[group[i]].Collected = true;
            Remaining -= MatchCount - inSlots;
            UpdateState();
            return group;
        }
    }
}
