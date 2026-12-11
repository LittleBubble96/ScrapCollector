using DG.Tweening;
using UnityEngine;
using WeChatWASM;

namespace GameLogic.GamePlay.CorePlay.View
{
    public class GameViewRoot : MonoBehaviour
    {
        [SerializeField]
        private SpriteRenderer backGround;
        
        [SerializeField]
        private SpriteRenderer bg;

        [SerializeField]
        private Transform characterRoot;

        [SerializeField]
        private Transform characterIkRoot;
        
        [SerializeField]
        private Transform slotRoot;

        private Sequence _rootSeq;
        private readonly Transform[] _slots = new Transform[ScrapRound.SlotCount];
        private readonly Vector3[] _slotCenters = new Vector3[ScrapRound.SlotCount];
        private SpriteRenderer _rack;
        private SpriteRenderer _rim;
        private SpriteRenderer _front;
        private SpriteRenderer _inside;
        private Bounds _binBounds;
        private Vector2 _rackSize;
        private float _slotSize;
        
        public Transform CharacterRoot => characterRoot;

        public Transform CharacterIkRoot => characterIkRoot;

        public Transform SlotRoot => slotRoot;

        public Transform ScrapContent { get; private set; }
        public Vector2 ScrapArea => _inside.size * 0.79f;
        public int ScrapSortingLayer => _inside.sortingLayerID;
        public Vector3 SlotCenter(int index) => _slotCenters[index];
        public float SlotIconSize => _slotSize * slotRoot.lossyScale.x * 0.81f;

        public void Init()
        {
            ScrapContent = characterIkRoot.Find("Content");
            _rim = characterIkRoot.Find("UpBoard").GetComponent<SpriteRenderer>();
            _front = characterIkRoot.Find("UpBottom").GetComponent<SpriteRenderer>();
            _inside = characterIkRoot.Find("Bg").GetComponent<SpriteRenderer>();

            // 先缓存 prefab 的尺寸与桶口、桶身的相对关系，之后只变换父节点。
            _binBounds = _inside.bounds;
            _binBounds.Encapsulate(_rim.bounds);
            _binBounds.Encapsulate(_front.bounds);
            _binBounds.center = characterIkRoot.InverseTransformPoint(_binBounds.center);
            _rack = slotRoot.Find("Bg").GetComponent<SpriteRenderer>();
            _rackSize = _rack.bounds.size;
            _slotSize = _rackSize.y * 0.76f;

            Transform slotContent = _rack.transform;
            Transform template = slotContent.Find("SlotItem");
            SpriteRenderer templateBg = template.GetComponentInChildren<SpriteRenderer>();
            Vector3 artSize = templateBg.bounds.size;
            float artSide = Mathf.Max(artSize.x, artSize.y);
            float slotPitch = (_rackSize.x * 0.94f - _slotSize) / (_slots.Length - 1) / slotContent.lossyScale.x;
            for (int i = 0; i < _slots.Length; i++)
            {
                Transform slot = i == 0 ? template : Instantiate(template, slotContent, false);
                slot.localPosition = Vector3.right * ((i - (_slots.Length - 1) * 0.5f) * slotPitch);
                slot.localScale = Vector3.one * (_slotSize / artSide);
                slot.GetComponentInChildren<SpriteRenderer>().sortingOrder = 601;
                _slots[i] = slot;
            }
            _rack.sortingOrder = 600;
            _inside.sortingOrder = 10;
            _rim.sortingOrder = 500;
            _front.sortingOrder = 501;
            SetScrapVisible(false);
        }

        public void SetScrapVisible(bool visible)
        {
            slotRoot.gameObject.SetActive(visible);
            characterIkRoot.gameObject.SetActive(visible);
        }

        public void LayoutScrapSlots(SlotViewLayoutData layout)
        {
            float scale = Mathf.Min((layout.Right.x - layout.Left.x) / _rackSize.x,
                (layout.Top.y - layout.Bottom.y) / _rackSize.y);
            slotRoot.localScale = Vector3.one * scale;
            slotRoot.position = layout.Center - _rack.transform.localPosition * scale;
            for (int i = 0; i < _slots.Length; i++) _slotCenters[i] = _slots[i].position;
        }

        public void LayoutScrapBin(ContentViewLayoutData layout)
        {
            float scale = Mathf.Min(layout.AvailableWidth / _binBounds.size.x,
                layout.AvailableHeight / _binBounds.size.y);
            var center = new Vector3((layout.Left.x + layout.Right.x) * 0.5f,
                (layout.Top.y + layout.Bottom.y) * 0.5f, 0f);
            characterIkRoot.localScale = Vector3.one * scale;
            characterIkRoot.position = center - _binBounds.center * scale;
        }

        public void OnEnterGameAnim()
        {
            BgAdapter();
            bg.color = new Color(1, 1, 1, 0);
            backGround.color = new Color(1, 1, 1, 0);
            _rootSeq?.Kill();
            _rootSeq = DOTween.Sequence();
            _rootSeq.Append(bg.DOFade(1, 0.5f));
            _rootSeq.Join(backGround.DOFade(1, 0.5f));
        }

        public void OnEndGameAnim()
        {
            _rootSeq?.Kill();
            _rootSeq = DOTween.Sequence();
            _rootSeq.Append(bg.DOFade(0, 0.5f));
            _rootSeq.Append(backGround.DOFade(0, 0.5f));
        }

        private void BgAdapter()
        {
            float scaleNormal = 1920f / 1080f;
            float currentScale = GetScreenHeight() / (float)GetScreenWidth();
            if (scaleNormal > currentScale)
            {
                backGround.transform.localScale = (scaleNormal / currentScale) * Vector3.one * 0.68f;
            }
            else
            {
                backGround.transform.localScale = (currentScale / scaleNormal) * Vector3.one * 0.68f;
            }
        }
        
        
        private int GetScreenWidth()
        {
#if UNITY_EDITOR
            return Screen.width;
#else
            WindowInfo windowInfo = WX.GetWindowInfo();
            return (int)windowInfo.screenWidth;
#endif
        }

        private int GetScreenHeight()
        {
#if UNITY_EDITOR
            return Screen.height;
#else
            WindowInfo windowInfo = WX.GetWindowInfo();
            return (int)windowInfo.screenHeight;
#endif
        }
    }
}
