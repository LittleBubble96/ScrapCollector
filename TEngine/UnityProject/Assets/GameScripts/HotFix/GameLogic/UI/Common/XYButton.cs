using UnityEngine.UI;

namespace GameLogic
{
    /// <summary>
    /// 全局 UI 交互锁。动画等异步流程通过 Acquire 获取令牌，令牌释放后自动恢复交互。
    /// 支持嵌套持有，避免多个流程并行时被其中一个提前解锁。
    /// </summary>
    public static class UIInteractionLock
    {
        private static readonly System.Collections.Generic.List<LockHandle> Locks = new();
        public static bool IsLocked => Locks.Count != 0;

        // 棋盘始终使用 IsLocked。弹窗仅能通过自己的锁，广告等其他锁仍优先。
        internal static bool Blocks(UIWindow window)
        {
            foreach (var handle in Locks)
                if (window == null || handle.AllowedWindow != window)
                    return true;
            return false;
        }

        public static System.IDisposable Acquire() => Acquire(null);

        internal static System.IDisposable Acquire(UIWindow allowedWindow)
        {
            var handle = new LockHandle(allowedWindow);
            Locks.Add(handle);
            return handle;
        }

        private sealed class LockHandle : System.IDisposable
        {
            internal readonly UIWindow AllowedWindow;

            internal LockHandle(UIWindow allowedWindow) => AllowedWindow = allowedWindow;
            public void Dispose() => Locks.Remove(this);
        }
    }

    public class XYButton : UIWidget
    {
        private Button _button;
        public bool Interactable { get => _button.interactable; set => _button.interactable = value; }
        public bool Enable { get => _button.enabled; set => _button.enabled = value; }

        private event UnityEngine.Events.UnityAction _clicked;
        private System.Action _itemClick;
        protected override void BindMemberProperty()
        {
            base.BindMemberProperty();
            _button = transform.GetComponent<Button>();
            if (_button.TryGetComponent<Game.UI.UIButtonScaleAnim>(out var anim))
                anim.Window = OwnerWindow;
            _button.onClick.AddListener(OnClick);
        }

        public void OnAddListener(UnityEngine.Events.UnityAction call) => _clicked += call;
        // 列表复用时只替换当前数据的回调，不清除其他监听。
        internal void SetItemClick(System.Action click) => _itemClick = click;
        private void OnClick()
        {
            var window = OwnerWindow;
            if (UIInteractionLock.Blocks(window) || !_button.isActiveAndEnabled || !_button.IsInteractable())
                return;
            if (window != null && (!window.IsOpen || window.IsAnimating))
                return;
            AudioSystem.Instance.PlayAudio(AudioDefine.btnClick_SFX, 1f);
            _clicked?.Invoke();
            _itemClick?.Invoke();
        }

        protected override void OnDestroy()
        {
            if (_button)
                _button.onClick.RemoveListener(OnClick);
            _clicked = null;
            _itemClick = null;
            base.OnDestroy();
        }
    }
}
