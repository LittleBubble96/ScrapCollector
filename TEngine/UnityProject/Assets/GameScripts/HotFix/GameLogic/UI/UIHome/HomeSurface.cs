using System;
using K = GameLogic.Localization.LanguageKey;
using System.Linq;
using DG.Tweening;
using GameConfig;
using GameConfig.gallery;
using GameLogic.Data;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    // 坐标基准 900 x 1600，中心定位，Y 向下。静态控件在预制体内，列表与陈列按存档复用。
    internal sealed partial class HomeSurface : ClayWidget
    {
        private RectTransform _curtain;
        private TMP_Text _toastLabel, _playLabel, _reselectLabel;
        private RectTransform _root, _viewport, _panel, _home, _albumRoot, _modal, _nav, _decor, _headerRoot, _play, _reselect;
        private RectTransform _sceneRoot, _plate;
        private UnityEngine.UI.RawImage _sky, _yard, _ground;
        private Platform.Adapter.OffsetMaxAdapter _safeAdapter;
        private HomeSceneWidget _scene;
        private HomeHeaderWidget _header;
        internal RectTransform EnergyRoot => _header.EnergyRoot;

        private Tables _tables;
        private GameCacheData _data;
        CollectionData Bag => _data.collection;

        Rule Rules => _tables.TbRule.Get(1);

        public Action<int> StartOrder;
        public Action ResumeGame;
        public Action Save, Settings, Energy;
        private readonly System.Random _random = new System.Random();
        private static readonly string[] Tints =
        {
            "B5E681",
            "8DD4FF",
            "D7B1FF",
            "FFD067",
            "FF9385"
        };
        private static readonly string[] Inks =
        {
            "406419",
            "245C94",
            "783CA5",
            "9B4C0A",
            "B6382B"
        };
        private HomeNavigationWidget _navigation;
        private HomeAlbumWidget _album;
        private HomeWarehouseWidget _warehouse;
        private int _active;
        private float _toastTime;
        private RectTransform _toast;
        private Vector2 _lastSize, _lastViewportSize, _lastViewportPosition;
        private float _widgetScale = 1;
        private Rect _safe;

        protected override void OnCreate()
        {
            base.OnCreate();
            _root = rectTransform;
            _tables = ConfigSystem.Instance.Tables;
            _data = GameManager.Instance.CacheManager.CacheData;
            var library = FindChild("m_ArtRoot");
            LoadArt(library);
            font = library.GetComponent<TMP_Text>().font;
            // 直接使用预制体的拉伸层，不经过会重置锚点的 Node / Place。
            _viewport = FindChildComponent<RectTransform>(_root, "m_ViewportRoot");
            _safeAdapter = _viewport.GetComponent<Platform.Adapter.OffsetMaxAdapter>();
            _panel = FindChildComponent<RectTransform>(_viewport, "m_DesignRoot");
            BindScene();
            BindStaticControls();
            BindTips();
            BindPages(library);
        }

        private void BindScene()
        {
            _home = FindChildComponent<RectTransform>(_panel, "m_HomeRoot");
            _sceneRoot = FindChildComponent<RectTransform>(_home, "m_SceneRoot");
            _decor = FindChildComponent<RectTransform>(_sceneRoot, "m_DisplayRoot");
            _sky = FindChildComponent<UnityEngine.UI.RawImage>(_sceneRoot, "m_Sky");
            _yard = FindChildComponent<UnityEngine.UI.RawImage>(_sceneRoot, "m_Yard");
            _ground = FindChildComponent<UnityEngine.UI.RawImage>(_sceneRoot, "m_Ground");
            _sky.texture = _yard.texture = _ground.texture = art["home-yard"].texture;
            _sky.raycastTarget = _yard.raycastTarget = _ground.raycastTarget = false;
        }

        private void BindStaticControls()
        {
            _headerRoot = FindChildComponent<RectTransform>(_panel, "m_HeaderRoot");
            _play = FindChildComponent<RectTransform>(_home, "m_OrderRoot");
            _reselect = FindChildComponent<RectTransform>(_home, "m_ReselectRoot");
            CreateWidget<XYButton>(_play.gameObject).OnAddListener(OpenOrders);
            CreateWidget<XYButton>(_reselect.gameObject, false).OnAddListener(ShowOrders);
            _albumRoot = FindChildComponent<RectTransform>(_panel, "m_AlbumRoot");
            _nav = FindChildComponent<RectTransform>(_panel, "m_NavRoot");
            _plate = FindChildComponent<RectTransform>(_nav, "m_Bar");
            _modal = FindChildComponent<RectTransform>(_panel, "m_PopupRoot");
            _toast = FindChildComponent<RectTransform>(_panel, "m_ToastRoot");
            _toastLabel = FindChildComponent<TMP_Text>(_toast, "m_Label");
            _toastLabel.color = ColorOf("FFF4D4");
            _playLabel = FindChildComponent<TMP_Text>(_play, "m_Label");
            _reselectLabel = FindChildComponent<TMP_Text>(_reselect, "m_Label");
            _toast.gameObject.SetActive(false);
            _modal.gameObject.SetActive(false);
            _curtain = FindChildComponent<RectTransform>(_modal, "m_Shade");
            _curtain.SetAsFirstSibling();
            CreateWidget<XYButton>(_curtain.gameObject, false).OnAddListener(HideTips);
            _selection = FindChildComponent<RectTransform>(_panel, "m_Selected");
            _warehouseRoot = FindChildComponent<RectTransform>(_panel, "m_WarehouseRoot");
            _warehouseRoot.SetSiblingIndex(_albumRoot.GetSiblingIndex() + 1);
            _warehouseRoot.gameObject.SetActive(false);
        }

        private void BindTips()
        {
            _warehouseTips = FindChildComponent<RectTransform>(_panel, "UIWarehouseTips");
            _collectibleTips = FindChildComponent<RectTransform>(_panel, "UICollectibleTips");
            _warehouseTips.gameObject.SetActive(false);
            _collectibleTips.gameObject.SetActive(false);
            _boxName = FindChildComponent<TMP_Text>(_warehouseTips, "m_Name");
            _boxDescription = FindChildComponent<TMP_Text>(_warehouseTips, "m_Description");
            _itemName = FindChildComponent<TMP_Text>(_collectibleTips, "m_Name");
            _itemValue = FindChildComponent<TMP_Text>(_collectibleTips, "m_Value");
            _itemProgress = FindChildComponent<TMP_Text>(_collectibleTips, "m_Progress");
            _detailLabel = FindChildComponent<TMP_Text>(_collectibleTips, "m_Detail/m_Caption");
            _openLabel = FindChildComponent<TMP_Text>(_warehouseTips, "m_Open/m_Caption");
            CreateWidget<XYButton>(_warehouseTips, "m_Open").OnAddListener(OpenSelectedBox);
            CreateWidget<XYButton>(_collectibleTips, "m_Detail").OnAddListener(() => Detail(_selectedItem));
            CreateWidget<XYButton>(_warehouseRoot, "m_Dismiss").OnAddListener(HideTips);
            CreateWidget<XYButton>(_albumRoot.gameObject, false).OnAddListener(HideTips);
            CreateWidget<XYButton>(_decor.gameObject).OnAddListener(HideTips);
        }

        private void BindPages(Transform library)
        {
            _scene = CreateWidget<HomeSceneWidget>(_decor.gameObject);
            _scene.SetGlow(art["detail-rays"]);
            _scene.Selected = ShowCollectibleTip;
            _scene.SelectedSlot = () => _selectedSlot;
            _warehouse = CreateWidget<HomeWarehouseWidget>(_warehouseRoot.gameObject, false);
            _warehouse.Selected = ShowWarehouseTip;
            _warehouse.Dismiss = HideTips;
            _album = CreateWidget<HomeAlbumWidget>(_albumRoot.gameObject, false);
            _album.Selected = ShowCollectibleTip;
            _album.RefreshRequested = ChangeAlbum;
            BindOrders();
            BindSummary();
            BindHeader();
            BuildTabs();
            BuildPages(library);
            _albumRoot.gameObject.SetActive(false);
            Resize();
        }

        public void Resize()
        {
            StopPageMotion();
            _lastSize = _root.rect.size;
            _safe = Screen.safeArea;
            if (_lastSize.x < 1 || _lastSize.y < 1)
                return;
            if (_safeAdapter && _safeAdapter.isActiveAndEnabled)
                _safeAdapter.Apply();
            _lastViewportSize = _viewport.rect.size;
            _lastViewportPosition = _viewport.anchoredPosition;
            var size = _home.rect.size;
            if (size.x <= 0 || size.y <= 0)
                return;
            // 仅对按原画坐标排布的控件换算尺寸，三层全屏容器始终保持单位缩放。
            float scale = _widgetScale = Mathf.Min(size.x / 900f, size.y / 1600f);
            float top = Mathf.Max(0, -_viewport.offsetMax.y);
            float bottom = Mathf.Max(0, _viewport.offsetMin.y);
            float extra = Mathf.Max(0, size.y / scale - 1600) * .5f;
            float totalH = _lastSize.y / scale, totalW = (_lastSize.x + 2 * Mathf.Abs(_lastViewportPosition.x)) / scale;
            _header.Resize(scale);
            _nav.sizeDelta = new Vector2(0, 240 * scale);
            // 导航内容在安全区内，九宫底板覆盖至屏幕底边。
            _nav.anchoredPosition = Vector2.zero;
            _plate.offsetMin = new Vector2(-_viewport.offsetMin.x, -bottom);
            _plate.offsetMax = new Vector2(-_viewport.offsetMax.x, -40 * scale);
            _navigation.LayoutTabs();
            LayoutActions();
            CenterCard(_modal);
            CenterCard(_toast, -380);
            if (_deliveryRoot)
                CenterCard(_deliveryRoot);
            _tipMotion.Resize(scale);
            LayoutScene(size, top, bottom);
            ResizePages(totalW, totalH, extra);
            _curtain.sizeDelta = new Vector2(totalW + 10, totalH * 2);
        }

        private void LayoutScene(Vector2 size, float top, float bottom)
        {
            // 保留藏品使用的 941×1672 画布。扩图只增加横向画面，不改变摆放坐标。
            const float roof = 115f, steps = 1315f, skyEnd = 64f, grassStart = 1324f;
            var artSize = _sceneRoot.rect.size;
            float upper = _headerRoot.rect.height;
            float lower = size.y - _play.anchoredPosition.y - _play.rect.height * _widgetScale * .5f;
            float fit = .95f * Mathf.Min(size.x / artSize.x, (lower - upper) / (steps - roof));
            if (fit <= 0)
                return;
            float origin = (upper + lower - (roof + steps) * fit) * .5f;
            _sceneRoot.localScale = Vector3.one * fit;
            _sceneRoot.anchoredPosition = Vector2.up * (size.y * .5f - origin - artSize.y * fit * .5f);
            // 以原画高度换算扩图宽度，居中裁切左右环境。超宽窗口由纹理 U 轴镜像补景。
            float textureWidth = artSize.y * _yard.texture.width / _yard.texture.height;
            float width = (_lastSize.x + 2 * Mathf.Abs(_lastViewportPosition.x) + 2) / fit;
            float uWidth = width / textureWidth;
            float start = Mathf.Min(0, (-top - origin - 1) / fit);
            float end = Mathf.Max(artSize.y, (size.y + bottom - origin + 1) / fit);
            void Strip(UnityEngine.UI.RawImage image, float from, float to, float sourceTop, float sourceBottom)
            {
                var rect = image.rectTransform;
                rect.sizeDelta = new Vector2(width, to - from);
                rect.anchoredPosition = Vector2.up * ((artSize.y - from - to) * .5f);
                image.uvRect = new Rect((1 - uWidth) * .5f, 1 - sourceBottom / artSize.y, uWidth, (sourceBottom - sourceTop) / artSize.y);
            }

            // 只有桅杆上方的蓝天、台阶下方的草地吸收额外高度。
            Strip(_sky, start, skyEnd, 0, skyEnd);
            Strip(_yard, skyEnd, grassStart, skyEnd, grassStart);
            Strip(_ground, grassStart, end, grassStart, artSize.y);
        }

        private void CenterCard(RectTransform card, float y = 0)
        {
            card.anchorMin = card.anchorMax = Vector2.one * .5f;
            card.anchoredPosition = Vector2.up * (y * _widgetScale);
            card.localScale = Vector3.one * _widgetScale;
        }

        private void LayoutActions()
        {
            _play.anchorMin = _play.anchorMax = _reselect.anchorMin = _reselect.anchorMax = new Vector2(.5f, 0);
            _play.localScale = _reselect.localScale = Vector3.one * _widgetScale;
            float y = _nav.rect.height + (20 + _play.rect.height * .5f) * _widgetScale;
            _play.anchoredPosition = new Vector2(Bag.activeOrder > 0 ? -190 * _widgetScale : 0, y);
            _reselect.anchoredPosition = new Vector2(215 * _widgetScale, y);
        }

        private void BuildTabs()
        {
            _plate.GetComponent<Image>().type = Image.Type.Sliced;
            _navigation = CreateWidget<HomeNavigationWidget>(_nav.gameObject);
            _navigation.Selected = Switch;
            _warehouseDot = FindChild(_navigation.Icon(2), "m_Unread").gameObject;
        }

        private void Switch(int tab)
        {
            HideTips();
            if (tab == _active)
                return;
            StopPageMotion();
            CancelFlights();
            if (_active == 4) _shop.StopFocus();
            _shopRoot.gameObject.SetActive(tab == 4);
            _navigation.Select(tab);
            _active = tab;
            _home.gameObject.SetActive(tab == 0);
            _pageBase.gameObject.SetActive(tab != 0);
            _sheet.gameObject.SetActive(tab != 4);
            _tasks.gameObject.SetActive(tab == 1);
            if (tab == 1)
            {
                _signing = false;
                DrawTasks();
            }

            _play.gameObject.SetActive(tab == 0);
            _reselect.gameObject.SetActive(tab == 0 && Bag.activeOrder > 0);
            _decor.gameObject.SetActive(tab == 0);
            _warehouseRoot.gameObject.SetActive(tab == 2);
            _albumRoot.gameObject.SetActive(tab == 3);
            if (tab == 0)
                RefreshHome();
            if (tab == 2)
                DrawWarehouse();
            if (tab == 3)
                DrawAlbum();
            if (tab == 4)
                DrawShop();
            PresentPage();
        }

        private bool IsCurrent(int version) => _root && OwnerWindow is { IsOpen: true } window && window.OpenVersion == version;
        protected override void OnClose()
        {
            StopPageMotion();
            StopDialogMotion();
            CancelFlights();

            if (gameObject)
                CloseOverlays();
            _watching = false;
            _toastTime = 0;
            if (_toast)
                _toast.gameObject.SetActive(false);
            base.OnClose();
        }

        protected override void OnUpdate()
        {
            if (_lastSize != _root.rect.size || _safe != Screen.safeArea || _lastViewportSize != _viewport.rect.size || _lastViewportPosition != _viewport.anchoredPosition)
                Resize();
            if (_toastTime > 0 && (_toastTime -= Time.unscaledDeltaTime) <= 0)
                _toast.gameObject.SetActive(false);
            TickDaily();
            TickReveal();
            Accent();
        }

        public void Toast(string message)
        {
            _toast.gameObject.SetActive(true);
            _toastLabel.text = message;
            _toastTime = 1.7f;
        }

        private void BindHeader()
        {
            _header = CreateWidget<HomeHeaderWidget>(_headerRoot.gameObject);
            _header.Settings = () => Settings?.Invoke();
            _header.Energy = () => Energy?.Invoke();
            _header.Shop = () =>
            {
                Switch(4);
                _shop.FocusCoins();
            };
        }

        public void RefreshWallet() => _header.RefreshWallet(_data.gamePropData.coinCount);
        public void RefreshInventory()
        {
            if (_active == 2)
                DrawWarehouse();
            else
                _warehouseDot.SetActive(Bag.unreadBoxes);
        }

        public void NavigateFromGm(bool select)
        {
            if (Bag.HasRewards)
                return;
            CloseOverlays();
            Switch(0);
            if (select)
                ShowOrders();
        }

        public void RefreshHome()
        {
            StopPageMotion();
            if (_active == 1)
                DrawTasks();
            else
                RefreshDaily();
            _warehouseDot.SetActive(Bag.unreadBoxes);
            RefreshWallet();
            bool resume = Bag.activeOrder > 0;
            _reselect.gameObject.SetActive(_active == 0 && resume);
            float width = resume ? 400 : 512;
            _play.sizeDelta = new Vector2(width, 134);
            LayoutActions();
            _playLabel.font = _reselectLabel.font = _localeFont;
            _playLabel.text = L(resume ? K.order_resume : K.orders_accept);
            _playLabel.fontSizeMax = 51;
            Place(_playLabel.rectTransform, width / 2, 59, width - 50, 79);
            _reselectLabel.text = L(K.revive_orders);
            if (_active == 0)
                _scene.RenderDisplay(Bag, Rules);
        }

        // 两套提示各自绑定预制体里的字段，文字和按钮位置由各自的预制体决定。
        private RectTransform _warehouseRoot, _warehouseTips, _collectibleTips;
        private TMP_Text _boxName, _boxDescription, _itemName, _itemValue, _itemProgress;
        private RectTransform _selection, _selectedSlot;
        private GameObject _warehouseDot;
        private TMP_Text _detailLabel, _openLabel;
        private Collectible _selectedItem;
        private int _selectedBox;
        private static string BoxIcon(int id) => id switch
        {
            1 => "parcel-large",
            2 => "safe-small",
            _ => "safe-large"
        };
        internal static string BoxName(Box box) => box.Id switch
        {
            1 => "大快递盒",
            2 => "小保险箱",
            3 => "大保险箱",
            _ => box.Title
        };
        private readonly PopupMotion _tipMotion = new PopupMotion();
        private void HideTips()
        {
            _selectedSlot = null;
            _tipMotion.Close();
            if (_selection)
                _selection.gameObject.SetActive(false);
        }

        // 使用视口坐标，靠近左右边缘时只移动气泡，箭头始终对准选中格。
        private bool SelectSlot(RectTransform slot, RectTransform bubble)
        {
            StopPageMotion();
            bool same = _selectedSlot == slot;
            HideTips();
            if (same)
                return false;
            _tipMotion.Reset();
            _selectedSlot = slot;
            Vector2 center = (Vector2)_panel.InverseTransformPoint(slot.position) / _widgetScale;
            Vector2 size = slot.rect.size;
            if (slot.parent == _decor)
                size *= _sceneRoot.localScale.x / _widgetScale;
            _selection.gameObject.SetActive(true);
            // 开箱页与藏品屋复用同一气泡，选框与气泡都要高于开箱遮罩。
            _selection.SetAsLastSibling();
            bubble.SetAsLastSibling();
            _selection.anchorMin = _selection.anchorMax = Vector2.one * .5f;
            _selection.anchoredPosition = center * _widgetScale;
            _selection.sizeDelta = (size + Vector2.one * 6) * _widgetScale;
            float half = bubble.rect.width / 2;
            float x = Mathf.Clamp(center.x, half - 428, 428 - half);
            float height = bubble.rect.height;
            float direction = center.y - size.y / 2 - height - 26 < -590 ? 1 : -1;
            bubble.anchoredPosition = new Vector2(x, center.y + direction * (size.y / 2 + 26 + height / 2)) * _widgetScale;
            var tail = FindChildComponent<RectTransform>(bubble, "m_Tail");
            tail.anchoredPosition = new Vector2(center.x - x, -direction * (height / 2 + 8));
            tail.localScale = new Vector3(1, -direction, 1);
            _tipMotion.Open(bubble, bubble, center * _widgetScale);
            return true;
        }

        private void ShowCollectibleTip(RectTransform slot, Collectible item)
        {
            if (!SelectSlot(slot, _collectibleTips))
                return;
            _itemName.font = _itemValue.font = _itemProgress.font = _localeFont;
            var detail = _detailLabel;
            detail.font = _localeFont;
            detail.text = L(K.recycle_view);
            _itemName.text = L(filters[item.Quality + 1]) + "  " + ItemTitle(item);
            _itemName.color = ColorOf(Inks[item.Quality]);
            _itemValue.text = Format(K.recycle_value, item.Price.ToString("N0"));
            var relic = Relic.Find(item.Id);
            if (relic != null)
            {
                _itemName.text = ItemTitle(item);
                _itemValue.text = RelicEffect(relic);
                _itemProgress.text = RelicState(item.Id);
                _selectedItem = item;
                return;
            }
            int level = Bag.Level(item.Id, Rules);
            int target = Rules.Thresholds[Math.Min(level, Rules.Thresholds.Count - 1)];
            _itemProgress.text = (level == Rules.Thresholds.Count ? L(K.recycle_full) : Format(K.recycle_level, level)) + "    " + Format(K.recycle_count, Bag.Count(item.Id), target);
            _selectedItem = item;
        }

        private void ShowWarehouseTip(RectTransform slot, Box box)
        {
            if (!SelectSlot(slot, _warehouseTips))
                return;
            _selectedBox = box.Id;
            _boxName.font = _boxDescription.font = _localeFont;
            _boxName.text = L(boxLabels[box.Id - 1]);
            var caption = _openLabel;
            caption.font = _localeFont;
            caption.text = L(K.recycle_start);
            _boxDescription.text = box.Id switch
            {
                2 => L(K.recycle_rare),
                3 => L(K.recycle_epic),
                _ => Format(K.recycle_range, box.Minimum, box.Maximum)
            };
        }

        private void OpenSelectedBox()
        {
            var result = Bag.OpenBox(_selectedBox, _tables, _data.gamePropData, _random);
            if (result == null)
                return;
            // 先同时保存库存、奖励及回执，重进时只重播搜寻。
            Save?.Invoke();
            GameFeedback.Unlock();
            ShowContents(result);
        }

        private void DrawWarehouse(int restoreBox = 0)
        {
            _pageIntro.Stop();
            HideTips();
            if (Bag.unreadBoxes)
            {
                Bag.unreadBoxes = false;
                Save?.Invoke();
            }

            _warehouseDot.SetActive(false);
            PageTitle(_warehouseRoot, "nav-warehouse", L(K.recycle_stock));
            SpaceRows();
            _warehouse.RefreshStock(Bag, _tables, GetBoxSprite, restoreBox);
        }

        private Sprite GetBoxSprite(int id) => art[BoxIcon(id)];
        private void DrawAlbumCard(RectTransform slot, Collectible item) => Card(slot, item);
        private void DrawAlbum()
        {
            _pageIntro.Stop();
            HideTips();
            PageTitle(_albumRoot, "nav-book", L(K.recycle_album));
            int filter = _album.Filter;
            var items = _tables.TbCollectible.DataList;
            int xp = items.Sum(i => Bag.Level(i.Id, Rules)), step = Rules.LevelStep;
            bool full = xp >= items.Sum(i => Relic.Find(i.Id) == null ? Rules.Thresholds.Count : 1);
            Local(_albumRoot, "Rank", Format(K.recycle_rank, 1 + xp / step), 185, 288, 207, 38);
            Progress(_albumRoot, 299, 288, 388, full ? 1 : xp % step / (float)step);
            Local(_albumRoot, "Experience", full ? L(K.recycle_full) : (xp % step) + " / " + step, 754, 289, 129, 33);
            Pic(_albumRoot, "Stats", "clay-stat", 450, 365, 738, 71, true, "FFE2A8");
            Local(_albumRoot, "Lit", Format(K.recycle_lit, items.Count(i => Bag.Count(i.Id) > 0), items.Count), 244, 361, 310, 32);
            Local(_albumRoot, "Value", Format(K.recycle_worth, items.Sum(i => (long)Bag.Count(i.Id) * i.Price).ToString("N0")), 610, 361, 380, 32);
            for (int j = 0; j < 6; j++)
            {
                int q = j - 1;
                var t = Pic(_albumRoot, "Filter" + j + "Root", filter == q ? "remain-bg" : "clay-stat", 133 + j * 126, 450, 119, 73, true);
                t.raycastTarget = true;
                Local(t.rectTransform, "Name", L(filters[j]), 59, 34, 110, 32, filter == q ? "FFF7C9" : q < 0 ? Brown : Inks[q]);
            }

            _album.Render(items, DrawAlbumCard);
            Resize();
        }

        private void Progress(RectTransform p, float x, float y, float w, float fraction)
        {
            Pic(p, "Meter", "collection-meter", x + w / 2, y, w, 42, true);
            float fill = Mathf.Max(28, (w - 10) * fraction);
            Pic(p, "Fill", "collection-fill", x + 5 + fill / 2, y, fill, 31, true).gameObject.SetActive(fraction > 0);
        }

        private static bool RelicChinese => Localization.GameLocalizationManager.Instance.CurrentLanguageCode == "Ch";

        private static string RelicEffect(Relic relic)
        {
            bool cn = RelicChinese;
            string effect = relic.Bonus switch
            {
                RelicBonus.Order => cn ? "订单金币" : "Order coins",
                RelicBonus.Exchange => cn ? "重复转化金币" : "Duplicate coins",
                RelicBonus.Safe => cn ? "小保险箱出现率" : "Small safe chance",
                RelicBonus.LargeSafe => cn ? "大保险箱出现率" : "Large safe chance",
                _ => cn ? "大木箱出现率" : "Wooden crate chance"
            };
            return effect + " +" + (relic.PerMille / 10m).ToString("0.#") + "%";
        }

        private string RelicState(int id)
        {
            if (Bag.Count(id) == 0) return L(K.recycle_unowned);
            if (Relic.Find(id).Bonus == RelicBonus.Wood)
                return RelicChinese ? "已收藏 · 大木箱开放后生效" : "Owned · Awaiting wooden crates";
            return RelicChinese ? "永久加成已激活" : "Permanent bonus active";
        }

        private void RelicMark(RectTransform slot, float width)
        {
            float x = width - 35;
            Pic(slot, "RelicSeal", "clay-stat", x, 27, 63, 38, true, "B73120");
            Local(slot, "RelicText", RelicChinese ? "文物" : "Relic", x, 26, 60, 22, "FFF2CF");
        }

        private static string ItemTitle(Collectible item)
        {
            var relic = Relic.Find(item.Id);
            if (relic != null) return RelicChinese ? item.Title : relic.English;
            string key = "recycle_item_" + item.Id;
            string value = L(key);
            return value == key ? item.Title : value;
        }

        private void Card(RectTransform slot, Collectible item, string extra = null)
        {
            HideChildren(slot);
            int level = Bag.Level(item.Id, Rules);
            Pic(slot, "Frame", "collection-frame", 116, 117, 232, 234, true, level == 0 ? "DFBE9F" : Tints[item.Quality]);
            Pic(slot, "Icon", "col-" + item.Key, 116, 81, 169, 119, false, level == 0 ? "695147" : "FFFFFF");
            if (level == 0)
                Text(slot, "Unknown", "?", 116, 81, 104, 54, "FFF1BD");
            if (Relic.Find(item.Id) != null)
            {
                RelicMark(slot, 232);
                Local(slot, "Name", ItemTitle(item), 116, 161, 212, 22);
                Local(slot, "Count", level == 0 || Relic.Find(item.Id).Bonus == RelicBonus.Wood
                    ? RelicState(item.Id) : RelicEffect(Relic.Find(item.Id)),
                    116, 201, 212, RelicChinese ? 21 : 16, Inks[item.Quality]);
                return;
            }
            if (item.Exclusive)
                Pic(slot, "Safe", "safe-small", 32, 30, 46, 46);
            Local(slot, "Name", ItemTitle(item), 116, 161, 210, 30);
            if (extra != null || level == 0)
                Local(slot, "Count", extra ?? L(K.recycle_unowned), 116, 201, 211, 25, Inks[item.Quality]);
            else
                Stars(slot, 116, 201, level);
        }

        private void Stars(RectTransform p, float x, float y, int level)
        {
            for (int j = 0; j < 3; j++)
                Pic(p, "Star" + j, "col-star", x + (j - 1) * 45, y, 38, 38, false, j < level ? "FFB522" : "B39881");
        }
    }
}
