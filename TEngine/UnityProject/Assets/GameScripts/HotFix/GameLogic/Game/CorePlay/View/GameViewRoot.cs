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

        [SerializeField] private TextAsset scrapMasks;
        internal TextAsset ScrapMasks => scrapMasks;

        [SerializeField]
        private Sprite[] scrapShadows = System.Array.Empty<Sprite>();

        public Sprite FindScrapShadow(string spriteName)
        {
            string shadowName = spriteName + "-shadow";
            foreach (var shadow in scrapShadows)
                if (shadow != null && shadow.name == shadowName) return shadow;
            return null;
        }

        private readonly SpriteRenderer[] _slotFrames = new SpriteRenderer[ScrapRound.SlotCount];
        private readonly Color[] _slotColors = new Color[ScrapRound.SlotCount];
        private int _warningStart = ScrapRound.SlotCount;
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
        public Vector2 ScrapArea => GetScrapArea(_inside.size);
        public int ScrapSortingLayer => _inside.sortingLayerID;
        internal void UpdateSlotWarning(int occupied)
        {
            int start = occupied >= _slots.Length - 2 && occupied < _slots.Length ? occupied : _slots.Length;
            for (int i = _warningStart; i < start; i++)
                if (_slotFrames[i]) _slotFrames[i].color = _slotColors[i];
            _warningStart = start;
            if (start == _slots.Length) return;

            float amount = .4f + .25f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = start; i < _slots.Length; i++)
            {
                var color = _slotColors[i];
                _slotFrames[i].color = Color.Lerp(color, new Color(1f, .55f, .27f, color.a), amount);
            }
        }

        public Vector3 SlotCenter(int index) => _slotCenters[index];
        public float SlotIconSize => _slotSize * slotRoot.lossyScale.x * 0.81f;

        [System.Serializable]
        private struct LayerSettings
        {
            [InspectorName("宽度比例"), Range(.1f, 1f)] public float width;
            [InspectorName("高度比例"), Range(.1f, 1f)] public float height;
            [InspectorName("Y 轴偏移"), Tooltip("相对最大生成高度，负值向下。例如 -0.1 下移 10%，不自动限制偏移。")]
            public float offsetY;
            [InspectorName("物品缩放"), Range(.5f, 1.2f)] public float scale;

            public LayerSettings(float width, float height, float offsetY, float scale)
            {
                this.width = width;
                this.height = height;
                this.offsetY = offsetY;
                this.scale = scale;
            }
        }

        [Header("垃圾分层配置（从桶口到桶底）")]
        [SerializeField, Min(.1f), Tooltip("最大生成宽度相对桶内宽度的比例，1 表示 100%。")]
        private float maxWidthRatio = .9f;
        [SerializeField, Min(.1f), Tooltip("最大生成高度相对桶内高度的比例，1 表示 100%。")]
        private float maxHeightRatio = .9f;
        [SerializeField, InspectorName("显示分层区域")] private bool showLayerAreas = true;
        [SerializeField, InspectorName("预览层数"), Range(1, 8)] private int previewLayers = 8;
        [SerializeField, InspectorName("各层参数"), Tooltip("第 0 项是表层，最后一项是桶底。实际层数不同时按深度插值。")]
        private LayerSettings[] scrapLayers =
        {
            new LayerSettings(1f, 1f, 0f, 1f),
            new LayerSettings(0.95f, 0.94f, -0.02f, 0.99f),
            new LayerSettings(0.89f, 0.87f, -0.04f, 0.98f),
            new LayerSettings(0.83f, 0.8f, -0.06f, 0.97f),
            new LayerSettings(0.76f, 0.73f, -0.08f, 0.96f),
            new LayerSettings(0.69f, 0.66f, -0.1f, 0.95f),
            new LayerSettings(0.62f, 0.59f, -0.12f, 0.94f),
            new LayerSettings(0.55f, 0.52f, -0.14f, 0.93f),
        };

        [Header("垃圾下沉配置")]
        [SerializeField, Range(.01f, .2f), Tooltip("低于此支撑比例时下沉")] private float dropSupport = .05f;
        [SerializeField, Range(.05f, .6f), Tooltip("开局最低支撑比例，局内低于此值允许滑动")] private float minSupport = .2f;
        [SerializeField, Range(.1f, 1f), Tooltip("达到此比例时保持静止")] private float stableSupport = .4f;
        [SerializeField, Range(0f, .3f), Tooltip("相对物品长边的最大主动滑移")] private float maxShift = .1f;
        [SerializeField, Range(0f, 12f)] private float maxTurn = 4f;
        [SerializeField, Range(.1f, .4f)] private float fallDuration = .2f;
        [SerializeField, Range(0f, .06f)] private float landingBounce = .02f;
        [SerializeField, Range(0f, .07f)] private float chainDelay = .03f;
        [SerializeField, Tooltip("运行时在 Scene 显示支撑连线")] private bool showSupports;

        internal float DropSupport => dropSupport;
        internal float MinSupport => Mathf.Max(dropSupport, minSupport);
        internal float StableSupport => Mathf.Max(MinSupport, stableSupport);
        internal float MaxShift => maxShift;
        internal float MaxTurn => maxTurn;
        internal float FallDuration => fallDuration;
        internal float LandingBounce => landingBounce;
        internal float ChainDelay => chainDelay;
        internal bool ShowSupports => showSupports;

        private Vector2 GetScrapArea(Vector2 insideSize) =>
            new Vector2(insideSize.x * maxWidthRatio, insideSize.y * maxHeightRatio);

        // 生成和预览共用同一套局部坐标，满高的层也允许移动。
        internal (Rect area, float scale) GetLayerLayout(Vector2 mouth, int layer, int count)
        {
            if (scrapLayers.Length == 0) return (new Rect(-mouth * .5f, mouth), 1f);
            float x = count <= 1 ? 0f : layer * (scrapLayers.Length - 1f) / (count - 1);
            int index = Mathf.FloorToInt(x);
            var a = scrapLayers[index];
            var b = scrapLayers[Mathf.Min(index + 1, scrapLayers.Length - 1)];
            float t = x - index;
            var size = new Vector2(mouth.x * Mathf.Lerp(a.width, b.width, t),
                                   mouth.y * Mathf.Lerp(a.height, b.height, t));
            float y = mouth.y * Mathf.Lerp(a.offsetY, b.offsetY, t);
            return (new Rect(new Vector2(0f, y) - size * .5f, size), Mathf.Lerp(a.scale, b.scale, t));
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!showLayerAreas || !characterIkRoot) return;
            var content = characterIkRoot.Find("Content");
            var inside = characterIkRoot.Find("Bg")?.GetComponent<SpriteRenderer>();
            if (!content || !inside) return;

            var matrix = Gizmos.matrix;
            var color = Gizmos.color;
            Gizmos.matrix = content.localToWorldMatrix;
            var mouth = GetScrapArea(inside.size);
            for (int i = 0; i < previewLayers; i++)
            {
                var rect = GetLayerLayout(mouth, i, previewLayers).area;
                // 越过内壁矩形时只提示，不改动配置或生成位置。
                bool outside = rect.width > inside.size.x ||
                    Mathf.Abs(rect.center.y) + rect.height * .5f > inside.size.y * .5f;
                float depth = i / (float)Mathf.Max(1, previewLayers - 1);
                Gizmos.color = outside ? Color.red : Color.HSVToRGB(.55f - .44f * depth, .9f, 1f);
                Gizmos.DrawWireCube(rect.center, rect.size);
                Gizmos.DrawSphere(rect.center, .018f);
            }
            Gizmos.matrix = matrix;
            Gizmos.color = color;
        }
#endif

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
                var frame = slot.GetComponentInChildren<SpriteRenderer>();
                frame.sortingOrder = 601;
                _slotFrames[i] = frame;
                _slotColors[i] = frame.color;
                _slots[i] = slot;
            }
            _rack.sortingOrder = 600;
            _inside.sortingOrder = 10;
            // 桶身上缘延伸到圆角背后，最前面的桶沿负责包边和接触阴影。
            _front.sortingOrder = 500;
            _rim.sortingOrder = 501;
            backGround.gameObject.SetActive(false);
            SetScrapVisible(false, false, false);
        }

        public void SetScrapVisible(bool slots, bool bin, bool pieces)
        {
            // 生成中的废品只隐藏 Content，桶、槽和砖墙无需等待堆叠计算。
            ScrapContent.gameObject.SetActive(pieces);
            slotRoot.gameObject.SetActive(slots);
            characterIkRoot.gameObject.SetActive(bin);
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
            bg.color = backGround.color = Color.white;
            backGround.gameObject.SetActive(true);
        }

        public void OnEndGameAnim()
        {
            backGround.gameObject.SetActive(false);
            bg.color = Color.clear;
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
