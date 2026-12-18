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
            public int CurrentLayer { get; internal set; }
            public readonly int BoxId;
            public bool IsBox => BoxId != 0;
            public bool Collected { get; internal set; }

            internal Piece(int elementId, int layer, int boxId = 0)
            {
                ElementId = elementId;
                Layer = layer;
                CurrentLayer = layer;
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

        // 每列对应一种随机抽取的物品，最后几列留给大件。按列跨层合计为三的倍数。
        internal ScrapRound(GameConfig.gallery.Order order, GameConfig.Tables tables, int seed)
        {
            _random = new Random(seed);
            Remaining = order.PieceCount;
            _pieces = new List<Piece>(Remaining);
            var small = new List<int>();
            var large = new List<int>();
            foreach (var item in tables.TbScrapElement.DataList)
            {
                if (!item.EnabledForCorePlay) continue;
                (item.SizePercent > 100 ? large : small).Add(item.Id);
            }
            Shuffle(small, 0, small.Count, _random);
            Shuffle(large, 0, large.Count, _random);
            var kinds = small.GetRange(0, order.Types - order.LargeGroups);
            kinds.AddRange(large.GetRange(0, order.LargeGroups));
            var ids = new List<int>();
            for (int layer = 0; layer < order.Layers.Count; layer++)
            {
                ids.Clear();
                var counts = order.Layers[layer].Split(',');
                for (int col = 0; col < counts.Length; col++)
                {
                    int copies = int.Parse(counts[col]);
                    for (int n = 0; n < copies; n++) ids.Add(kinds[col]);
                }
                Shuffle(ids, 0, ids.Count, _random);
                foreach (int id in ids) _pieces.Add(new Piece(id, layer));
            }
        }

        // 先试走实际能点到的路径。只在即将卡槽时调整局部绘制顺序，
        // 避免把桶底的整组物件直接提到开局表面。原始深度跟随物件保存。
        internal List<int> PlanOpening(Func<List<int>, int, bool> reachable)
        {
            var live = new List<int>(OrdinaryCount);
            for (int i = 0; i < OrdinaryCount; i++) live.Add(i);
            var tray = new List<int>(SlotCount);
            var order = new List<int>(OrdinaryCount);
            int verified = 0;

            while (live.Count > 0)
            {
                int pick = -1;
                int depth = _pieces[live[0]].Layer;
                // 留两个空位给尚未配对的物件。只剩一个空位时必须直接三消。
                int needed = tray.Count == SlotCount - 1 ? 2 : 1;
                for (int j = 0; j < live.Count && tray.Count > 0; j++)
                {
                    if (_pieces[live[j]].Layer > depth + 1 && tray.Count < SlotCount - 2) break;
                    int candidate = _pieces[live[j]].ElementId;
                    int first = tray.IndexOf(candidate);
                    if (first < 0 || (needed == 2 && first == tray.LastIndexOf(candidate))) continue;
                    if (j > 0 && !reachable(live, j)) continue;
                    pick = j;
                    break;
                }

                if (pick < 0 && tray.Count >= SlotCount - 2)
                {
                    // 已验证的这一段保留原来的前后关系，补齐件紧随其后。
                    // 前段清空后，它就是最上方的可点物件。
                    order.Sort(verified, order.Count - verified, Comparer<int>.Default);
                    pick = live.FindIndex(index =>
                    {
                        int key = _pieces[index].ElementId;
                        return tray.Contains(key) && (needed == 1 || tray.IndexOf(key) != tray.LastIndexOf(key));
                    });
                    verified = order.Count + 1;
                }
                if (pick < 0) pick = 0;
                int index = live[pick];
                live.RemoveAt(pick);
                order.Add(index);
                int id = _pieces[index].ElementId;
                if (tray.IndexOf(id) == tray.LastIndexOf(id)) tray.Add(id);
                else
                {
                    tray.Remove(id);
                    tray.Remove(id);
                }
            }
            if (verified == 0) return null;
            order.Sort(verified, order.Count - verified, Comparer<int>.Default);
            return order;
        }

        internal void ApplyOpeningOrder(List<int> order)
        {
            var original = _pieces.ToArray();
            for (int i = 0; i < order.Count; i++) _pieces[i] = original[order[i]];
        }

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

        internal bool TryPickBox(int index)
        {
            var piece = _pieces[index];
            if (!piece.IsBox || piece.Collected || InFlight || State != ScrapRoundState.Playing)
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
                if (saved.currentLayers?.Length == saved.elements.Length)
                    _pieces[i].CurrentLayer = saved.currentLayers[i];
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
                currentLayers = new int[n],
                containersRolled = true, containerTypes = _containers.ToArray(),
                collected = new bool[n], poses = poses, slots = _slots.ToArray() };
            for (int i = 0; i < n; i++)
            {
                s.elements[i] = _pieces[i].ElementId;
                s.layers[i] = _pieces[i].Layer;
                s.currentLayers[i] = _pieces[i].CurrentLayer;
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

        // 槽内物件先加入各自的组。只对桶内候选计算一次可见性，容器不参与。
        public List<int> CompleteGroup(Func<int, int> visibilityRank = null)
        {
            if (!CanUse(ScrapTool.Collect)) return null;
            var groups = new Dictionary<int, List<int>>();
            void Add(int index)
            {
                int id = _pieces[index].ElementId;
                if (!groups.TryGetValue(id, out var list))
                    groups[id] = list = new List<int>(MatchCount);
                if (list.Count < MatchCount) list.Add(index);
            }
            foreach (int index in _slots) Add(index);

            var candidates = new List<(int visibility, int layer, int index)>();
            var ranks = new int[OrdinaryCount];
            for (int i = 0; i < OrdinaryCount; i++)
            {
                var piece = _pieces[i];
                if (piece.Collected || (_slots.Count > 0 && !groups.ContainsKey(piece.ElementId))) continue;
                ranks[i] = visibilityRank?.Invoke(i) ?? 0;
                candidates.Add((ranks[i], piece.CurrentLayer, i));
            }
            candidates.Sort();
            foreach (var candidate in candidates) Add(candidate.index);

            // 按整组比较：需补件数、完全被盖住的件数、部分被盖住的件数、总深度、最深层。
            List<int> group = null;
            (int needed, int hidden, int partial, int depth, int deepest) best = default;
            int ties = 0;
            foreach (var list in groups.Values)
            {
                if (list.Count != MatchCount) continue;
                int needed = 0, hidden = 0, partial = 0, depth = 0, deepest = 0;
                foreach (int index in list)
                {
                    var piece = _pieces[index];
                    if (piece.Collected) continue;
                    needed++;
                    if (ranks[index] == 2) hidden++;
                    if (ranks[index] == 1) partial++;
                    depth += piece.CurrentLayer;
                    deepest = Math.Max(deepest, piece.CurrentLayer);
                }
                var score = (needed, hidden, partial, depth, deepest);
                int comparison = group == null ? -1 : score.CompareTo(best);
                if (comparison > 0) continue;
                if (comparison < 0) ties = 0;
                if (_random.Next(++ties) != 0) continue;
                best = score;
                group = list;
            }
            if (group == null) return null;
            int inSlots = MatchCount - best.needed;
            if (inSlots > 0) _slots.RemoveRange(_slots.IndexOf(group[0]), inSlots);
            for (int i = inSlots; i < group.Count; i++) _pieces[group[i]].Collected = true;
            Remaining -= best.needed;
            UpdateState();
            return group;
        }
    }
}
