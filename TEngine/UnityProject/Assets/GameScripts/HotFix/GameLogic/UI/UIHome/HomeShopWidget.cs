using System;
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
        private readonly RectTransform[] _lines = new RectTransform[3];
        private RectTransform _sheet, _awning;
        private TMP_Text _title, _reset, _cost;
        private Product _energy;
        internal Action Buy, WatchEnergy;
        internal Action<int> WatchBox;

        protected override void OnCreate()
        {
            base.OnCreate();
            _awning = FindChildComponent<RectTransform>("m_AwningRoot");
            _sheet = FindChildComponent<RectTransform>("m_SheetRoot");
            _title = FindChildComponent<TMP_Text>("m_AwningRoot/m_Title");
            _reset = FindChildComponent<TMP_Text>("m_Reset");
            _cost = FindChildComponent<TMP_Text>("m_EnergyRoot/m_Buy/m_Label");
            _energy = BindProduct("m_EnergyRoot");
            CreateWidget<XYButton>("m_EnergyRoot/m_Buy").OnAddListener(() => Buy?.Invoke());
            _energy.Video.OnAddListener(() => WatchEnergy?.Invoke());
            for (int i = 0; i < _products.Length; i++)
            {
                int index = i;
                _lines[i] = FindChildComponent<RectTransform>("m_Divider" + i);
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
            animation.Slide(_energy.Root, Vector2.down * 54, .05f, .26f);
            for (int i = 0; i < _products.Length; i++)
            {
                float delay = .09f + i * .047f;
                animation.Slide(_products[i].Root, Vector2.down * 70, delay, .24f);
                animation.Pop(RewardOrigin(i), .66f, delay + .04f, .23f);
            }
        }

        internal void Accent(UIAnimation animation)
        {
            for (int i = 0; i < _products.Length; i++)
            {
                var product = _products[i];
                if (!product.Video.Visible) continue;
                animation.Slide(product.Icon.rectTransform, Vector2.up * 9, i * .08f, .45f);
                animation.Pop(product.VideoLabel.rectTransform, 1.08f, i * .08f, .4f);
            }
        }

        internal void Resize(float extra)
        {
            Place(_sheet, 450, 886 + extra * .5f, 850, 1104 + extra);
            for (int i = 0; i < _products.Length; i++)
            {
                Place(_products[i].Root, 450, 840 + i * 198 + extra * (i + 1) / 4, 900, 230);
                Place(_lines[i], 450, 741 + i * 198 + extra * (i + .5f) / 4, 796, 4);
            }
        }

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
