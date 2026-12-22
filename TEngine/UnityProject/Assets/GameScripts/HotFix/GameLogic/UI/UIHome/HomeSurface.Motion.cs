using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using GameLogic.Data;
using UnityEngine;
using UnityEngine.UI;
using Placement = GameConfig.gallery.Display;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        readonly List<(Placement row, RectTransform group, RectTransform piece, Image glow)> moving = new();
        Sequence delivery;
        RectTransform deliveryRoot;

        void PrepareMotion(Placement row, RectTransform group)
        {
            Bind(group,()=>ShowCollectibleTip(group,tables.TbCollectible.Get(row.CollectibleId)));
            var image=displaySlots[group].Image;
            if(row.Motion=="spin")
            {
                image.GetComponent<Shadow>().enabled=false;
                Component<HomePinwheel>(image.rectTransform).Init(row.Primary?row.Level-1:3,row.Speed*row.Amplitude);
                return;
            }
            if(row.Motion=="none")return;
            Image light=null;
            if(row.Motion=="glow")
            {
                light=Pic(group,"LampGlow","detail-rays",row.W*.5f,row.H*.6f,row.W*1.4f,row.W*1.4f,false,"FFE182");
            }
            moving.Add((row,group,image.rectTransform,light));
        }

        void AnimateHome()
        {
            if(active!=0 || !home.gameObject.activeInHierarchy)return;
            float time=Time.unscaledTime;
            foreach(var (row,group,piece,glow) in moving)
            {
                if(!group.gameObject.activeSelf)continue;
                float wave=Mathf.Sin(time*row.Speed*2*Mathf.PI+row.Id*1.37f)*row.Amplitude;
                if(glow)
                {
                    glow.color=new Color(1,.78f,.26f,.48f+wave);
                    continue;
                }
                if(row.Motion=="float")
                {
                    group.anchoredPosition=new Vector2(row.X*900f/941-450,-(row.Y-row.H*.5f)*1600f/1672+wave);
                    piece.localEulerAngles=Vector3.forward*(row.Angle+.36f*wave);
                }
                if(row.Motion=="swing")
                {
                    float angle=group==selectedSlot?0:wave;
                    var pivot=new Vector2(row.HookX-row.X,row.Y-row.H*.5f-row.HookY)*(900f/941);
                    var turn=Quaternion.Euler(0,0,angle);
                    group.localRotation=turn;
                    group.anchoredPosition=new Vector2(row.X*900f/941-450,-(row.Y-row.H*.5f)*1600f/1672)
                        +pivot-(Vector2)(turn*pivot);
                }
            }
        }

        // 回执已经结算。这里只读进度，跳过和正常结束共用同一套清理。
        readonly List<RectTransform> deliveryTargets = new();
        readonly List<RectTransform> previousLooks = new();

        void StopDelivery()
        {
            delivery?.Kill();
            delivery=null;
            if(deliveryRoot)deliveryRoot.gameObject.SetActive(false);
            foreach(var target in deliveryTargets)
                if(target) target.localScale=Vector3.one*(900f/941);
            deliveryTargets.Clear();
            foreach(var old in previousLooks)
            {
                if(displaySlots.ContainsKey(old))ReleaseSlot(old);
                if(old)old.gameObject.SetActive(false);
            }
            previousLooks.Clear();
        }

        void Deliver(BoxReceipt receipt)
        {
            StopDelivery();
            Switch(0);
            deliveryRoot=Node(panel,"DeliveryRoot",450,800,900,1600);
            deliveryRoot.SetAsLastSibling();
            HideChildren(deliveryRoot);
            var skip=Node(deliveryRoot,"SkipDeliveryRoot",450,800,4000,6000);
            Bind(skip,StopDelivery);
            var banner=Pic(deliveryRoot,"Banner","collection-panel",450,1298,770,156,true).rectTransform;
            var label=Local(banner,"Status","",385,51,725,39);
            bool chinese=Localization.GameLocalizationManager.Instance.CurrentLanguageCode=="Ch";
            Local(banner,"Skip",chinese?"点击跳过":"Tap to skip",385,111,380,29,"966036");
            delivery=DOTween.Sequence().SetUpdate(true).SetLink(panel.gameObject);
            int number=0;
            foreach(int id in receipt.ids.Distinct())
            {
                var item=tables.TbCollectible.Get(id);
                int before=receipt.previous[System.Array.IndexOf(receipt.ids,id)];
                int old=Rules.Thresholds.Count(n=>n<=before);
                int level=Bag.Level(id,Rules);
                if(before==Bag.Count(id))continue;
                var rows=tables.TbDisplay.DataList.Where(r=>r.CollectibleId==id && r.Level==level)
                    .OrderByDescending(r=>r.Primary).ToArray();
                if(rows.Length==0)continue;
                var target=decor.Find("m_Display"+rows[0].Id+"Root") as RectTransform;
                if(!target)continue;
                Vector2 end=deliveryRoot.InverseTransformPoint(target.position);
                float start=delivery.Duration();
                var flight=Pic(deliveryRoot,"Flight"+number,"col-"+item.Key,450,1050,185,185).rectTransform;
                flight.localScale=Vector3.zero;
                int goal=Rules.Thresholds[Mathf.Min(level,Rules.Thresholds.Count-1)];
                string name=ItemTitle(item);
                string info=old==0?(chinese?"新藏品":"New"):level>old?(chinese?"藏品升级":"Level up"):"";
                int after=Bag.Count(id);
                string prefix=info+"  "+name+"   ";
                delivery.AppendCallback(()=>label.text=prefix+before+" / "+goal);

                delivery.Append(flight.DOScale(1,.18f).SetEase(Ease.OutBack));
                delivery.Append(flight.DOAnchorPos(end-Vector2.up*800,.48f).SetEase(Ease.InOutSine));
                delivery.Join(flight.DOScale(.42f,.48f));
                delivery.Append(flight.DOScale(0,.1f));
                delivery.InsertCallback(start+.64f,()=>label.text=prefix+after+" / "+goal);
                if(level>old)
                {
                    if(old>0)
                    {
                        var previous=tables.TbDisplay.DataList.Find(r=>r.CollectibleId==id && r.Level==old && r.Primary);
                        if(previous!=null)
                        {
                            var look=Node(decor,"Previous"+number+"Root",previous.X*900f/941,
                                (previous.Y-previous.H*.5f)*1600f/1672,previous.W,previous.H);
                            look.localScale=Vector3.one*(900f/941);
                            ShowPiece(look,previous,true);
                            previousLooks.Add(look);
                            delivery.Insert(start+.49f,look.DOScale(0,.18f).SetEase(Ease.InBack));
                        }
                        delivery.InsertCallback(start+.65f,GameFeedback.Upgrade);
                    }
                    foreach(var row in rows)
                    {
                        var node=decor.Find("m_Display"+row.Id+"Root") as RectTransform;
                        if(!node)continue;
                        deliveryTargets.Add(node);
                        node.localScale=Vector3.zero;
                        delivery.Insert(start+.66f,node.DOScale(900f/941,.38f).SetEase(Ease.OutBack));
                    }
                }
                else
                {
                    deliveryTargets.Add(target);
                    delivery.Insert(start+.66f,target.DOPunchScale(Vector3.one*.22f,.32f,3));
                    delivery.InsertCallback(start+.7f,GameFeedback.Pick);
                }
                var burst=Pic(deliveryRoot,"Burst"+number,"detail-rays",450+end.x,800-end.y,250,250,false,"FFEF90");
                burst.rectTransform.SetAsFirstSibling();
                burst.rectTransform.localScale=Vector3.zero;
                delivery.Insert(start+.59f,burst.rectTransform.DOScale(1,.22f));
                delivery.Insert(start+.76f,burst.DOFade(0,.34f));
                number++;
            }
            int coins=receipt.converted?.Sum()??0;
            if(coins>0)
            {
                Vector2 end=deliveryRoot.InverseTransformPoint(header.Find("m_CoinsRoot/m_Icon").position);
                float start=delivery.Duration();
                delivery.AppendCallback(()=>label.text=(chinese?"满级奖励  金币  +":"Converted to coins  +")+coins);
                for(int j=0;j<4;j++)
                {
                    var coin=Pic(deliveryRoot,"Coin"+j,"clay-coin",375+j*50,920,83,83).rectTransform;
                    coin.localScale=Vector3.zero;
                    delivery.Insert(start+.07f*j,coin.DOScale(1,.16f).SetEase(Ease.OutBack));
                    delivery.Insert(start+.16f+.07f*j,coin.DOAnchorPos(end-Vector2.up*800,.5f).SetEase(Ease.InQuad));
                    delivery.Insert(start+.55f+.07f*j,coin.DOScale(0,.14f));
                }
                delivery.AppendCallback(GameFeedback.Coins);
            }
            delivery.AppendInterval(.12f);
            delivery.OnComplete(()=>{delivery=null;StopDelivery();});
        }
    }
}
