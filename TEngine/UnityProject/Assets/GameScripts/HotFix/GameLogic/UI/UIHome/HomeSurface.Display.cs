using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using GameConfig.gallery;
using TEngine;
using UnityEngine;
using UnityEngine.UI;
using Placement = GameConfig.gallery.Display;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        // 只持有本窗口当前使用的资源。窗口关闭或复用槽位后，迟到的加载结果立即归还。
        sealed class DisplaySlot
        {
            public Image Image;
            public string Address;
            public bool Preview;
        }

        readonly Dictionary<RectTransform, DisplaySlot> displaySlots = new Dictionary<RectTransform, DisplaySlot>();

        void ReleaseSlot(RectTransform node)
        {
            var image = displaySlots[node].Image;
            displaySlots.Remove(node);
            if (!image) return;
            var sprite = image.sprite;
            image.enabled = false;
            image.sprite = null;
            if (sprite) GameModule.Resource.UnloadAsset(sprite);
        }

        public void ReleaseDisplay()
        {
            foreach (var node in displaySlots.Keys.ToArray()) ReleaseSlot(node);
        }

        void RenderDisplay()
        {
            if (active != 0) return;
            moving.Clear();
            HideChildren(decor);
            var rules = Rules;
            foreach (var row in tables.TbDisplay.DataList.OrderBy(r => r.Layer).ThenBy(r => r.Id))
            {
                if (Bag.Level(row.CollectibleId, rules) != row.Level) continue;
                var node = Node(decor, "Display" + row.Id + "Root", row.X * 900f/941,
                    (row.Y - row.H*.5f) * 1600f/1672, row.W, row.H);
                node.localScale = Vector3.one * (900f/941);
                node.SetAsLastSibling();
                if (row.HookX != 0)
                {
                    var delta = new Vector2(row.HookX-row.X, row.HookY-row.Y+row.H*.5f);
                    var cord = Pic(node,"Cord",null,(row.W+delta.x)*.5f,(row.H+delta.y)*.5f,
                        3,delta.magnitude,false,"B57836");
                    cord.rectTransform.localEulerAngles = Vector3.forward * Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg;
                }
                ShowPiece(node,row,false);
                PrepareMotion(row,node);
            }
            foreach (var pair in displaySlots.ToArray())
                if (!pair.Value.Preview && !pair.Key.gameObject.activeSelf) ReleaseSlot(pair.Key);
        }

        void ShowPiece(RectTransform group, Placement row, bool preview)
        {
            var size = group.sizeDelta;
            float scale = preview ? .91f + .03f*row.Level : 1f;
            var rect = Node(group,"Piece",size.x*.5f,size.y*.5f,size.x*scale,size.y*scale);
            rect.localEulerAngles = Vector3.forward * row.Angle;
            if (displaySlots.TryGetValue(group,out var old))
            {
                if (old.Address == row.Sprite) return;
                ReleaseSlot(group);
            }
            var image = Component<Image>(rect);
            image.raycastTarget = false;
            image.preserveAspect = true;
            image.enabled = false;
            var shadow = Component<Shadow>(rect);
            shadow.effectColor = new Color(.21f,.07f,.01f,.26f);
            shadow.effectDistance = new Vector2(1,-4);
            var slot = new DisplaySlot { Image=image, Address=row.Sprite, Preview=preview };
            displaySlots.Add(group,slot);
            LoadPiece(group,slot).Forget();
        }

        async UniTask LoadPiece(RectTransform group, DisplaySlot slot)
        {
            Sprite sprite = null;
            try
            {
                sprite = await GameModule.Resource.LoadAssetAsync<Sprite>(slot.Address);
                if (!sprite || !group || !displaySlots.TryGetValue(group,out var current) || current != slot)
                {
                    if (sprite) GameModule.Resource.UnloadAsset(sprite);
                    return;
                }
                slot.Image.sprite = sprite;
                slot.Image.enabled = true;
                if (!slot.Preview)
                {
                    var rect = slot.Image.rectTransform;
                    float h = Mathf.Min(rect.sizeDelta.y,rect.sizeDelta.x*sprite.rect.height/sprite.rect.width);
                    rect.anchoredPosition = new Vector2(0,h*.5f-group.sizeDelta.y);
                }
            }
            finally
            {
                if (!sprite && displaySlots.TryGetValue(group,out var current) && current == slot)
                    displaySlots.Remove(group);
            }
        }
    }
}

