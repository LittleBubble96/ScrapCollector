using GameLogic.GamePlay.CorePlay.View;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    public class CorePlayLayoutWidget : UIWidget
    {
        private RectTransform _slotCenter;
        private RectTransform _slotLeft;
        private RectTransform _slotRight;
        private RectTransform _slotTop;
        private RectTransform _slotBottom;

        private RectTransform _contentTop;
        private RectTransform _contentBottom;
        private RectTransform _contentLeft;
        private RectTransform _contentRight;
        private Camera _uiCamera;
        private Camera _gameCamera;
        private Canvas _canvas;
        private static readonly Plane GamePlane = new Plane(Vector3.forward, Vector3.zero);

        protected override void OnCreate()
        {
            base.OnCreate();
            _slotCenter = FindChildComponent<RectTransform>("SlotLayout");
            _slotLeft = FindChildComponent<RectTransform>("SlotLayout/Left");
            _slotRight = FindChildComponent<RectTransform>("SlotLayout/Right");
            _slotTop = FindChildComponent<RectTransform>("SlotLayout/Top");
            _slotBottom = FindChildComponent<RectTransform>("SlotLayout/Bottom");
            
            _contentTop = FindChildComponent<RectTransform>("ContentLayout/Up");
            _contentBottom = FindChildComponent<RectTransform>("ContentLayout/Down");
            _contentLeft = FindChildComponent<RectTransform>("ContentLayout/Left");
            _contentRight = FindChildComponent<RectTransform>("ContentLayout/Right");
            _canvas = _slotCenter.GetComponentInParent<Canvas>().rootCanvas;
        }

        /// <summary>
        /// 执行 Layout：将 UI 坐标转为世界坐标，通过事件发送 SlotViewLayoutData 与 ContentViewLayoutData。
        /// Content 四点定义 CharacterRoot 的可用区域：上/下限制高，左/右限制宽。
        /// </summary>
        public void Activate()
        {
            _uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : GameModule.UI.UICamera;
            _gameCamera = Camera.main;
            if (_gameCamera == null) return;
            Canvas.ForceUpdateCanvases();

            SlotViewLayoutData layoutData = new SlotViewLayoutData
            {
                Center = UIPointToWorld(_slotCenter.position),
                Left = UIPointToWorld(_slotLeft.position),
                Right = UIPointToWorld(_slotRight.position),
                Top = UIPointToWorld(_slotTop.position),
                Bottom = UIPointToWorld(_slotBottom.position),
            };

            GameEvent.Send(EventDefine.Event_SlotLayoutUpdate, layoutData);

            Vector3 cTop = UIPointToWorld(_contentTop.position);
            Vector3 cBottom = UIPointToWorld(_contentBottom.position);
            Vector3 cLeft = UIPointToWorld(_contentLeft.position);
            Vector3 cRight = UIPointToWorld(_contentRight.position);

            ContentViewLayoutData contentLayout = new ContentViewLayoutData
            {
                Top = cTop,
                Bottom = cBottom,
                Left = cLeft,
                Right = cRight,
                AvailableWidth = Mathf.Max(0f, cRight.x - cLeft.x),
                AvailableHeight = Mathf.Max(0f, cTop.y - cBottom.y),
            };

            GameEvent.Send(EventDefine.Event_CharacterLayoutUpdate, contentLayout);
        }

        /// <summary>
        /// 先投影到屏幕，再和游戏平面求交。两台相机各自的深度不能互用。
        /// </summary>
        private Vector3 UIPointToWorld(Vector3 uiWorld)
        {
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(_uiCamera, uiWorld);
            Ray ray = _gameCamera.ScreenPointToRay(screenPos);
            return GamePlane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : Vector3.zero;
        }
    }
}
