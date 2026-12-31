using System;
using GameLogic.Data;
using TEngine;

namespace GameLogic.GamePlay.CorePlay
{
    public class CorePlayGamePlay
    {
        private bool _isGameRunning;
        private int _currentLevelId;
        public bool IsGameRunning => _isGameRunning;
        public int CurrentLevelId => _currentLevelId;
        public ScrapRound Scrap { get; private set; }
        public int CompletedGroupCount => (Scrap?.Cleared ?? 0) / ScrapRound.MatchCount;
        public int GetRequiredAnswerCount() => Scrap.OrdinaryCount / ScrapRound.MatchCount;
        public event Action<ScrapRound> OnScrapRoundStarted;
        public void EndGame() => _isGameRunning = false;
        public bool IsGameOver() => !_isGameRunning;

        public bool BeginOrder(CollectionData archive, string entry)
        {
            var tables = ConfigSystem.Instance.Tables;
            var spec = tables.TbOrder.GetOrDefault(archive.activeOrder);
            if (spec == null) return false;

            bool resume = entry == "resume";
            if (resume && !(archive.board?.elements?.Length > 0)) return false;
            ScrapRound round;
            using (EntryPerf.Sample(EntryPerf.Stage.GenerateRound))
                round = resume ? new ScrapRound(archive.board)
                    : new ScrapRound(spec, tables, UnityEngine.Random.Range(0, int.MaxValue));
            if (!resume)
            {
                using (EntryPerf.Sample(EntryPerf.Stage.RollBoxes))
                    round.RollContainers(spec, tables, archive);
                // 贴图异步加载前先锁定本单掉落。
                using (EntryPerf.Sample(EntryPerf.Stage.Snapshot))
                    archive.board = round.Snapshot(null);
            }

            _currentLevelId = archive.activeOrder;
            Scrap = round;
            _isGameRunning = round.State == ScrapRoundState.Playing;
            using (EntryPerf.Sample(EntryPerf.Stage.BIReport))
                BiMgr.LevelStarted(_currentLevelId, spec.Title, "", entry, resume,
                    CompletedGroupCount, GetRequiredAnswerCount());
            OnScrapRoundStarted?.Invoke(round);
            return true;
        }

        public void SettleScrap()
        {
            Scrap.Settle();
            switch (Scrap.State)
            {
                case ScrapRoundState.Won:
                    CompleteLevel();
                    break;
                case ScrapRoundState.Full:
                    _isGameRunning = false;
                    break;
            }
        }

        internal void SettleScrapTool()
        {
            // 槽满后允许用移除或凑齐继续，最后一组仍走统一的通关流程。
            _isGameRunning = true;
            SettleScrap();
        }
        private void CompleteLevel()
        {
            if (!_isGameRunning) return;
            _isGameRunning = false;
            BiMgr.LevelCompleted(CompletedGroupCount, "manual");
            GameEvent.Send(EventDefine.Event_LevelCompleted, _currentLevelId);
        }

    }
}
