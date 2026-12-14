using DG.Tweening;
using UnityEngine;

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

        [SerializeField]
        private Sprite[] scrapShadows = System.Array.Empty<Sprite>();

        public Sprite FindScrapShadow(string spriteName)
        {
            string shadowName = spriteName + "-shadow";
            foreach (var shadow in scrapShadows)
                if (shadow != null && shadow.name == shadowName) return shadow;
            return null;
        }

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
        public Vector2 ScrapArea => _inside.size * 0.90f;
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
            // 槽间隔为槽宽的 9%，底托前壁占用下方空间。
            const float gapRatio = 0.09f;
            _slotSize = _rackSize.x * 0.94f / (_slots.Length + (_slots.Length - 1) * gapRatio);

            Transform slotContent = _rack.transform;
            Transform template = slotContent.Find("SlotItem");
            SpriteRenderer templateBg = template.GetComponentInChildren<SpriteRenderer>();
            Vector3 artSize = templateBg.bounds.size;
            float artSide = Mathf.Max(artSize.x, artSize.y);
            float slotPitch = _slotSize * (1f + gapRatio) / slotContent.lossyScale.x;
            float slotY = _rackSize.y * 0.045f / slotContent.lossyScale.y;
            for (int i = 0; i < _slots.Length; i++)
            {
                Transform slot = i == 0 ? template : Instantiate(template, slotContent, false);
                slot.localPosition = new Vector3((i - (_slots.Length - 1) * 0.5f) * slotPitch, slotY, 0f);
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
            backGround.gameObject.SetActive(visible);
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
            BgAdapter();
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
            Camera camera = Camera.main;
            if (camera == null) return;

            // 一张无缝贴图横向包含两块砖，按屏宽等比平铺。
            const float bricksAcross = 6f;
            float height = camera.orthographicSize * 2f;
            float width = height * camera.aspect;
            float scale = width * 2f / (bricksAcross * backGround.sprite.bounds.size.x);
            backGround.transform.localScale = new Vector3(scale, scale, 1f);
            backGround.size = new Vector2(width, height) / scale;
            Vector3 center = camera.transform.position;
            center.z = backGround.transform.position.z;
            backGround.transform.position = center;
        }
    }
}
