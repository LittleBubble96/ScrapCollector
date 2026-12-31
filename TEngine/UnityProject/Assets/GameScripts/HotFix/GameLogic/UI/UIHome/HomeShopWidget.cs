using System;
using DG.Tweening;
using K = GameLogic.Localization.LanguageKey;
using GameLogic.Localization;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace GameLogic
{
    internal sealed class HomeShopWidget : ClayWidget
    {
        private sealed class Product
        {
            internal RectTransform Root;
            internal Image Icon;
            internal TMP_Text Title, Remaining, VideoLabel, Taken;
            internal XYButton Video;
        }

        private readonly Product[] _products = new Product[3];
        private readonly RectTransform[] _lines = new RectTransform[4];
        private RectTransform _sheet, _awning;
        private TMP_Text _title, _reset, _cost;
        private Product _coins, _energy;
        private Image _highlight;
        private Sequence _focus;
        internal RectTransform CoinOrigin => _coins.Icon.rectTransform;
        internal Action Buy, WatchEnergy, WatchCoins;
        internal Action<int> WatchBox;

        protected override void OnCreate()
        {
            base.OnCreate();
            _awning = FindChildComponent<RectTransform>("m_AwningRoot");
            _sheet = FindChildComponent<RectTransform>("m_SheetRoot");
            _title = FindChildComponent<TMP_Text>("m_AwningRoot/m_Title");
            _reset = FindChildComponent<TMP_Text>("m_Reset");
            _cost = FindChildComponent<TMP_Text>("m_EnergyRoot/m_Buy/m_Label");
            _coins = BindProduct("m_CoinsRoot");
            _coins.Video.OnAddListener(() => WatchCoins?.Invoke());
            _highlight = FindChildComponent<Image>(_coins.Root, "m_Highlight");
            _energy = BindProduct("m_EnergyRoot");
            CreateWidget<XYButton>("m_EnergyRoot/m_Buy").OnAddListener(() => Buy?.Invoke());
            _energy.Video.OnAddListener(() => WatchEnergy?.Invoke());
            for (int i = 0; i < _lines.Length; i++)
                _lines[i] = FindChildComponent<RectTransform>("m_Divider" + i);
            for (int i = 0; i < _products.Length; i++)
            {
                int index = i;
                var product = _products[i] = BindProduct("m_Product" + i + "Root");
                product.Video.OnAddListener(() => WatchBox?.Invoke(index));
            }
        }

        private Product BindProduct(string path)
        {
            var node = FindChildComponent<RectTransform>(path);
            return new Product
            {
                Root = node,
                Icon = FindChildComponent<Image>(node, "m_Icon"),
                Title = FindChildComponent<TMP_Text>(node, "m_Title"),
                Remaining = FindChildComponent<TMP_Text>(node, "m_Left"),
                Taken = FindChildComponent<TMP_Text>(node, "m_Taken"),
                VideoLabel = FindChildComponent<TMP_Text>(node, "m_Video/m_Label"),
                Video = CreateWidget<XYButton>(node, "m_Video")
            };
        }

        internal void SetIcon(int index, Sprite sprite) => _products[index].Icon.sprite = sprite;
        internal RectTransform RewardOrigin(int index) =>
            (index < 0 ? _energy : _products[index]).Icon.rectTransform;

        internal void Present(UIAnimation animation)
        {
            animation.Slide(_awning, Vector2.up * 68, .04f, .29f);
            animation.Slide(_coins.Root, Vector2.down * 24, .04f, .32f);
            animation.Slide(_energy.Root, Vector2.down * 24, .08f, .32f);
            for (int i = 0; i < _products.Length; i++)
                animation.Slide(_products[i].Root, Vector2.down * 24, .12f + i * .04f, .32f);
        }

        internal void Accent(UIAnimation animation)
        {
            for (int i = 0; i < _products.Length; i++)
            {
                var product = _products[i];
                if (!product.Video.Visible) continue;
                animation.Hop(product.Icon.rectTransform, 9f, i * .18f, 1.1f);
            }
        }

        internal void Resize(float extra)
        {
            Place(_sheet, 450, 886 + extra * .5f, 850, 1104 + extra);
            // 体力行放两个按钮，其余四行均分可用高度。
            float row = 164f + extra * .25f;
            float y = 468f;
            Place(_coins.Root, 450, y + row * .5f, 900, 230);
            y += row;
            Place(_lines[0], 450, y, 796, 4);
            Place(_energy.Root, 450, y + 110, 900, 230);
            y += 220;
            for (int i = 0; i < _products.Length; i++)
            {
                Place(_lines[i + 1], 450, y, 796, 4);
                Place(_products[i].Root, 450, y + row * .5f, 900, 230);
                y += row;
            }
        }

        internal void FocusCoins()
        {
            StopFocus();
            _focus = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _focus.Append(_highlight.DOFade(.32f, .32f)).AppendInterval(.35f)
                .Append(_highlight.DOFade(0, .65f)).OnKill(() => _focus = null);
        }

        internal void StopFocus()
        {
            _focus?.Kill();
            _highlight.color = new Color(1f, .8f, .22f, 0f);
        }

        protected override void OnClose() => StopFocus();

        internal void RenderCoins(string title, int left) => Render(_coins, title, "", left);

        internal void SetTitle(string title, string reset)
        {
            _title.text = title;
            _reset.text = reset;
        }

        internal void RenderEnergy(int cost, string title, string limit, int left)
        {
            _cost.text = cost.ToString();
            Render(_energy, title, limit, left);
        }

        internal void RenderBox(int index, string title, string limit, int left) => Render(_products[index], title, limit, left);
        private static void Render(Product product, string title, string limit, int left)
        {
            product.Title.text = title;
            product.Remaining.text = limit;
            product.Video.Visible = left > 0;
            product.VideoLabel.text = LocalizationHelper.GetLocalText(K.shop_watch_claim);
            product.Taken.gameObject.SetActive(left <= 0);
            product.Taken.text = LocalizationHelper.GetLocalText(K.shop_limit);
        }
    }
}
