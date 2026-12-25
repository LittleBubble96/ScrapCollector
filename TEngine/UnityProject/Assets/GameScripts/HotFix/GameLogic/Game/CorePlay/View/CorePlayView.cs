using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    public class CorePlayView : MonoBehaviour
    {
        private GameViewRoot _gameViewRoot;
        private ScrapRoundView _scrapView;
        internal ScrapRoundView ScrapView => _scrapView;
        private CorePlayGamePlay _gamePlay;

        public async UniTask OnCreateAsync()
        {
            GameObject gameViewRoot = await GameModule.Resource.LoadGameObjectAsync("GameViewRoot", transform, gameObject.GetCancellationTokenOnDestroy());
            if (gameViewRoot)
            {
                _gameViewRoot = gameViewRoot.GetComponent<GameViewRoot>();
                _gameViewRoot.Init();
                _scrapView = gameViewRoot.AddComponent<ScrapRoundView>();
                _scrapView.Initialize(_gameViewRoot);
            }
        }

        public void Initialize(CorePlayGamePlay game)
        {
            if (_gamePlay == game) return;
            if (_gamePlay != null) _gamePlay.OnScrapRoundStarted -= StartRound;
            _gamePlay = game;
            game.OnScrapRoundStarted += StartRound;
        }

        private void StartRound(ScrapRound round) => _scrapView.StartRound(_gamePlay, round);
        public void OnEnterGameAnim() => _gameViewRoot?.OnEnterGameAnim();

        public void OnEndGameAnim()
        {
            _scrapView?.Clear();
            _gameViewRoot?.OnEndGameAnim();
        }

        private void OnDestroy()
        {
            if (_gamePlay != null) _gamePlay.OnScrapRoundStarted -= StartRound;
        }
    }
}
