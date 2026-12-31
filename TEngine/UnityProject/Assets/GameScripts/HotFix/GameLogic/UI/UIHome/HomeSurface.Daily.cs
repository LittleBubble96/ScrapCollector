using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using GameLogic.Data;
using GameLogic.Localization;
using TMPro;
using UnityEngine;
using K = GameLogic.Localization.LanguageKey;

namespace GameLogic
{
    internal sealed partial class HomeSurface
    {
        private static readonly string[] navKeys =
        {
            K.recycle_home,
            K.recycle_tasks,
            K.recycle_stock,
            K.recycle_album,
            K.recycle_shop
        };
        private static readonly string[] filters =
        {
            K.recycle_all,
            K.recycle_green,
            K.recycle_blue,
            K.recycle_purple,
            K.recycle_gold,
            K.recycle_red
        };
        private static readonly string[] boxLabels =
        {
            K.recycle_parcel,
            K.recycle_small,
            K.recycle_large
        };
        private static readonly string[] objectives =
        {
            K.recycle_one,
            K.recycle_match,
            K.recycle_collect,
            K.recycle_open,
            K.recycle_three
        };
        // 奖励为 (资源, 数量)。箱子使用仓库配置 ID，金币和体力使用独立枚举。
        enum Gift
        {
            Coins,
            Parcel,
            Small,
            Large,
            Energy
        }

        private static readonly (Gift kind, int count)[] weekly =
        {
            (Gift.Coins, 100),
            (Gift.Energy, 1),
            (Gift.Coins, 200),
            (Gift.Parcel, 1),
            (Gift.Energy, 2),
            (Gift.Coins, 300),
            (Gift.Large, 1)
        };
        private static readonly (Gift kind, int count)[] rewards =
        {
            (Gift.Coins, 50),
            (Gift.Coins, 100),
            (Gift.Coins, 100),
            (Gift.Energy, 1),
            (Gift.Coins, 150),
            (Gift.Small, 1)
        };
        private static string Icon(Gift kind) => kind switch
        {
            Gift.Coins => "clay-coin",
            Gift.Energy => "clay-energy",
            _ => BoxIcon((int)kind)
        };
        private HomeTaskWidget _taskPanel;
        private RectTransform _tasks, _pageBase, _sheet, _wallpaper;
        private readonly RectTransform[] _rewardOrigins = new RectTransform[6];
        private readonly RectTransform[] _checkInOrigins = new RectTransform[7];
        private readonly string[] _taskIcons =
        {
            "nav-task",
            "can-red",
            "nav-warehouse",
            "parcel-large",
            "nav-task"
        };
        private readonly RectTransform[] _flights = new RectTransform[8];
        private TMP_FontAsset _localeFont;
        private TMP_Text _countdown;
        private GameObject _dailyDot;
        private bool _signing, _watching;
        private float _rowSpace;
        private long _tick;
        DailyProgress Daily => Bag.daily;

        private static string L(string key) => LocalizationHelper.GetLocalText(key);
        private static string Format(string key, params object[] args) => string.Format(L(key), args);
        private TMP_Text Local(RectTransform p, string name, string value, float x, float y, float w, float size, string tint = Brown)
        {
            var label = Text(p, name, value, x, y, w, size, tint);
            label.font = _localeFont;
            return label;
        }

        private void BuildPages(Transform library)
        {
            _localeFont = FindChildComponent<TMP_Text>(library, "m_LocaleFont").font;
            _shopRoot = FindChildComponent<RectTransform>(_panel, "m_ShopRoot");
            BindShop();
            _shopRoot.gameObject.SetActive(false);
            _tasks = FindChildComponent<RectTransform>(_panel, "m_TaskRoot");
            _taskPanel = CreateWidget<HomeTaskWidget>(_tasks.gameObject, false);
            _taskPanel.SelectTab = ChangeTaskTab;
            _taskPanel.Claim = ClaimTask;
            _taskPanel.Sign = doubled => Sign(doubled).Forget();
            // 二级页面共用背景。资源栏和底部导航始终在内容上方。
            _pageBase = FindChildComponent<RectTransform>(_panel, "m_PageBaseRoot");
            _pageBase.SetAsFirstSibling();
            var pattern = FindChildComponent<UnityEngine.UI.Image>(_pageBase, "m_Wallpaper");
            pattern.type = UnityEngine.UI.Image.Type.Tiled;
            _wallpaper = pattern.rectTransform;
            _sheet = FindChildComponent<RectTransform>(_pageBase, "m_Sheet");
            _pageBase.gameObject.SetActive(false);
            _headerRoot.SetSiblingIndex(_nav.GetSiblingIndex());
            _dailyDot = FindChild(_navigation.Icon(1), "m_Unread").gameObject;
            RefreshLanguage();
        }

        private void ResizePages(float width, float height, float extra)
        {
            Place(_wallpaper, 450, 800, width + 8, height * 2);
            // 底板独立于可滚动内容，下边一直延伸到导航背后。
            Place(_sheet, 450, 190 + height * .5f, 824, height);
            float offset = Mathf.Min(extra * .55f, 150);
            CenterCard(_albumRoot, offset);
            CenterCard(_warehouseRoot, offset);
            CenterCard(_tasks, offset);
            CenterCard(_pageBase, offset);
            CenterCard(_shopRoot, offset);
            // 长屏把额外高度分配给行间距，不拉长格子、图标和字体。
            _rowSpace = Mathf.Min(360, extra + offset);
            _shop.Resize(extra + offset);
            SpaceRows();
        }

        private void SpaceRows()
        {
            void Move(Transform parent, string name, float baseline, float part)
            {
                if (!parent || !(parent.Find("m_" + name) is RectTransform r))
                    return;
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, -baseline - _rowSpace * part);
            }

            for (int i = 0; i < 24; i++)
                Move(_warehouseRoot, "Cell" + i, 373 + i / 4 * 181, (i / 4 + .3f) / 6);
            for (int i = 0; i < 9; i++)
                Move(_albumRoot, "Card" + i + "Root", 622 + i / 3 * 249, (i / 3 + .6f) / 4);
            Move(_albumRoot, "Page", 1289, .9f);
            Move(_albumRoot, "Prev", 1288, .9f);
            Move(_albumRoot, "Next", 1288, .9f);
            var list = _taskPanel.Missions;
            var calendar = _taskPanel.Calendar;
            Move(list, "ProgressRoot", 444, .09f);
            for (int i = 0; i < 5; i++)
                Move(list, "Mission" + i, 657 + 147 * i, (i + 1.3f) / 6);
            for (int i = 0; i < 6; i++)
                Move(calendar, "Day" + i, 522 + i / 3 * 258, .16f + i / 3 * .22f);
            Move(calendar, "Day6", 1050, .62f);
            Move(calendar, "Normal", 1265, .86f);
            Move(calendar, "Double", 1265, .86f);
        }

        public void RefreshLanguage()
        {
            _navigation.RefreshLabels(_localeFont, navKeys);
            if (_active == 1)
                DrawTasks();
            if (_active == 2)
                DrawWarehouse();
            if (_active == 3)
                DrawAlbum();
            if (_active == 4)
                DrawShop();
            if (_active == 0)
            {
                _playLabel.text = L(Bag.activeOrder > 0 ? K.order_resume : K.orders_accept);
                _reselectLabel.text = L(K.revive_orders);
            }

            if (_replaceMotion.Visible)
                RefreshReplaceText();
            RefreshSummary();
            if (OrdersVisible)
                DrawOrders();
        }

        private void PageTitle(RectTransform p, string icon, string value, float y = 188)
        {
            var bar = Pic(p, "PageHeading", "daily-stitched", 450, y, 830, 112, true, "13725A").rectTransform;
            Pic(bar, "Icon", icon, 261, 54, 102, 86);
            Local(bar, "Title", value, 474, 53, 300, 56, "FFF7D9");
        }

        private void RefreshDaily()
        {
            Daily.ResetIfNeeded(DateTime.Now);
            _dailyDot.SetActive(Daily.CanSign || Daily.HasReward);
        }

        private RectTransform _jackpot, _prizeBox, _taskFill, _signNormal, _signDouble;
        private readonly RectTransform[] _missionRows = new RectTransform[DailyProgress.FinalReward];
        private readonly RectTransform[] _claimLabels = new RectTransform[DailyProgress.FinalReward];
        private readonly RectTransform[] _signTicks = new RectTransform[7];
        private readonly RectTransform[] _sparkles = new RectTransform[4];
        private bool _jackpotReady, _jackpotTaken, _prizeReady;
        private void TickDaily()
        {
            if (_active == 1)
            {
                float t = Time.unscaledTime;
                if (_signing && _jackpot && !_jackpotTaken)
                {
                    _jackpot.localScale = Vector3.one * (_jackpotReady ? 1 + .034f * Mathf.Sin(t * 3.6f) : 1);
                    for (int i = 0; i < _sparkles.Length; i++)
                        _sparkles[i].localScale = Vector3.one * (.66f + .54f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.6f + i * 2)), 4));
                }

                if (!_signing && _prizeReady && _prizeBox)
                {
                    float bounce = Mathf.Max(0, Mathf.Sin(t * 4));
                    _prizeBox.anchoredPosition = new Vector2(_prizeBox.anchoredPosition.x, -99 + 9 * bounce);
                }
            }

            long now = EnergySystem.Now;
            if (_tick == now)
                return;
            _tick = now;
            if (Daily.ResetIfNeeded(DateTime.Now))
            {
                RefreshDaily();
                RefreshSummary();
                if (OrdersVisible)
                    DrawOrders();
                if (_active == 1)
                    DrawTasks();
                if (_active == 4)
                    DrawShop();
            }

            if (_active == 4 && _displayedEnergyLeft != EnergyVideo.Left)
                DrawEnergyProduct();
            if (_active == 1 && !_signing && _countdown)
                _countdown.text = Format(K.recycle_reset, (DateTime.Today.AddDays(1) - DateTime.Now).ToString(@"hh\:mm\:ss"));
        }

        private void DrawTasks()
        {
            StopPageMotion();
            RefreshDaily();
            for (int i = 0; i < 2; i++)
            {
                bool check = i == 1, selected = check == _signing;
                var tab = Pic(_tasks, "Section" + i, "daily-stitched", 244 + i * 412, 218, 414, 122, true, selected ? "116D56" : "C9E7B3").rectTransform;
                Pic(tab, "Icon", check ? "col-clock" : "nav-task", 65, 59, 80, 83);
                Local(tab, "Label", L(check ? K.recycle_sign : K.recycle_daily), 245, 59, 266, 50, selected ? "FFF9DF" : "275338");
                Pic(tab, "Dot", "daily-paper", 376, 29, 21, 21, true, "F34437").gameObject.SetActive(!selected && (check ? Daily.CanSign : Daily.HasReward));
            }

            _taskPanel.ShowCalendar(_signing);
            if (_signing)
                DrawCalendar(_taskPanel.Calendar);
            else
                DrawDaily(_taskPanel.Missions);
            SpaceRows();
        }

        private RectTransform ProgressStrip(RectTransform parent, string name, float left, float y,
            float width, float height, string tint)
        {
            // 先给九宫格留足上下边距，再等比缩回设计尺寸。位置使用父节点坐标。
            const float scale = .25f;
            var strip = Pic(parent, name, "daily-paper", left + width * .5f, y,
                width / scale, height / scale, true, tint).rectTransform;
            strip.localScale = Vector3.one * scale;
            strip.gameObject.SetActive(width > 0);
            return strip;
        }

        private void DrawDaily(RectTransform p)
        {
            int done = Daily.Completed;
            var progress = Pic(p, "ProgressRoot", "daily-paper", 450, 444, 786, 226, true, "E7EDC6").rectTransform;
            Local(progress, "Label", L(K.recycle_progress) + "  " + done + "/5", 225, 49, 427, 42);
            const int total = DailyProgress.FinalReward;
            const float start = 52, step = 127;
            float end = start + total * step;
            ProgressStrip(progress, "Track", start, 123, end - start, 17, "D6BA90");
            _taskFill = ProgressStrip(progress, "Fill", start, 123, done * step, 17, "77B938");
            for (int i = 1; i < total; i++)
            {
                bool complete = i <= done;
                Pic(progress, "Mark" + i, complete ? "daily-tick" : "clay-stat",
                    start + i * step, 123, 42, 42, !complete, complete ? "FFFFFF" : "F2D4AD");
            }
            bool finalTaken = Daily.Taken(total);
            _taskPanel.SetClaimed(total, finalTaken);
            _prizeReady = done == total && !finalTaken;
            Pic(progress, "Halo", "daily-paper", end, 95, 166, 141, true, "FFE593").gameObject.SetActive(_prizeReady);
            _prizeBox = Pic(progress, "Safe", "safe-small", end, 99, 145, 133, false, done == total ? "FFFFFF" : "A6B1B7").rectTransform;
            _prizeBox.SetAsLastSibling();
            var claimed = Pic(progress, "Claimed", "daily-tick", end + 53, 48, 46, 46);
            claimed.transform.SetAsLastSibling();
            claimed.gameObject.SetActive(finalTaken);
            Local(progress, "Action", L(finalTaken ? K.recycle_got : K.recycle_claim), end, 184, 154, 29).gameObject.SetActive(done == total);
            _countdown = Local(progress, "Time", "", 282, 190, 505, 28);
            _tick = -1;
            TickDaily();
            _rewardOrigins[total] = _prizeBox;
            for (int i = 0; i < objectives.Length; i++)
            {
                int value = Daily.Progress(i), goal = DailyProgress.Goals[i];
                bool taken = Daily.Taken(i), ready = Daily.Ready(i);
                _taskPanel.SetClaimed(i, taken);
                var row = _missionRows[i] = Pic(p, "Mission" + i, "daily-paper", 450, 657 + 147 * i, 786, 132, true, "FCE7C0").rectTransform;
                if (i == 1)
                {
                    Pic(row, "CanTop", "can-red", 68, 43, 56, 59);
                    Pic(row, "CanLeft", "can-red", 46, 84, 56, 59);
                    Pic(row, "CanRight", "can-red", 89, 84, 56, 59);
                }
                else
                    Pic(row, "Icon", _taskIcons[i], 68, 66, 105, 103);
                Local(row, "Name", L(objectives[i]), 267, 40, 295, 34);
                ProgressStrip(row, "Track", 129, 90, 192, 18, "D8BB91");
                float w = 192f * value / goal;
                ProgressStrip(row, "Fill", 129, 90, w, 18, "82C539");
                Local(row, "Count", value + "/" + goal, 381, 90, 114, 28);
                _rewardOrigins[i] = Pic(row, "Reward", Icon(rewards[i].kind), 476, 66, 62, 61).rectTransform;
                Local(row, "Amount", "×" + rewards[i].count, 554, 66, 98, 32);
                var btn = Pic(row, "Action", "daily-paper", 693, 66, 155, 73, true, taken ? "CFC6B6" : ready ? "A3D85A" : "8CCDF8").rectTransform;
                _claimLabels[i] = Local(btn, "Label", L(taken ? K.recycle_got : ready ? K.recycle_claim : K.recycle_go), 77, 35, 145, 33).rectTransform;
            }
        }

        private void DrawJackpot(RectTransform card, bool today, bool taken)
        {
            _jackpotReady = today;
            _jackpotTaken = taken;
            card.GetComponent<UnityEngine.UI.Image>().color = ColorOf(taken ? "D4AE6E" : "E68A20");
            Pic(card, "Rim", "daily-paper", 386, 116, 760, 221, true, taken ? "F0D5A3" : "FFF4A5");
            Pic(card, "Gold", "daily-paper", 386, 117, 750, 211, true, taken ? "ECD19D" : "FFCB50");
            var light = Node(card, "Sunburst", 190, 117, 350, 210);
            Component<PrizeGlow>(light).raycastTarget = false;
            light.gameObject.SetActive(!taken);
            for (int j = 0; j < _sparkles.Length; j++)
            {
                var (x, y) = j switch
                {
                    0 => (57, 67),
                    1 => (322, 158),
                    2 => (63, 181),
                    _ => (686, 148)
                };
                _sparkles[j] = Pic(card, "Spark" + j, "col-star", x, y, j % 2 == 0 ? 38 : 28, 38, false, "FFF4AA").rectTransform;
                _sparkles[j].gameObject.SetActive(!taken);
            }

            Pic(card, "Ribbon", "daily-stitched", 517, 42, 236, 61, true, taken ? "B47943" : "CE4C22");
            Local(card, "Jackpot", "七日大奖", 517, 41, 217, 36, "FFF9D6");
        }

        private void DrawCalendar(RectTransform p)
        {
            Local(p, "Note", L(K.recycle_keep), 450, 345, 750, 38);
            int marked = Daily.CanSign ? Daily.nextSign : Daily.nextSign == 0 ? 7 : Daily.nextSign;
            for (int i = 0; i < 7; i++)
            {
                bool last = i == 6, today = Daily.CanSign && i == marked;
                var gift = weekly[i];
                var card = Pic(p, "Day" + i, "daily-paper", last ? 450 : 190 + i % 3 * 260, last ? 1050 : 522 + i / 3 * 258, last ? 772 : 244, 235, true, today ? "FFE49A" : "FCE8C7").rectTransform;
                if (last)
                    DrawJackpot(card, today, i < marked);
                Local(card, "Day", Format(K.recycle_day, i + 1), last ? 517 : 114, last ? 111 : 35, last ? 380 : 178, last ? 46 : 35);
                var icon = Pic(card, "Icon", Icon(gift.kind), last ? 190 : 121, 116, last ? 259 : 138, last ? 211 : 115);
                _checkInOrigins[i] = icon.rectTransform;
                if (last)
                {
                    _jackpot = icon.rectTransform;
                    _jackpot.localScale = Vector3.one;
                    icon.color = i < marked ? ColorOf("D7C6AB") : Color.white;
                    var shadow = Component<UnityEngine.UI.Shadow>(_jackpot);
                    shadow.effectColor = ColorOf("64310055");
                    shadow.effectDistance = new Vector2(3, -6);
                }

                Local(card, "Amount", (last ? L(K.recycle_large) + " " : "") + "×" + gift.count, last ? 517 : 122, last ? 174 : 198, last ? 417 : 208, 36);
                _signTicks[i] = Pic(card, "Tick", "daily-tick", last ? 732 : 212, 32, 42, 42).rectTransform;
                _signTicks[i].gameObject.SetActive(i < marked);
            }

            bool canSign = Daily.CanSign;
            _taskPanel.SetCanSign(canSign);
            var normal = _signNormal = Pic(p, "Normal", canSign ? "clay-green" : "daily-paper", 250, 1265, 367, 105, true,
                canSign ? "FFFFFF" : "CFC6B6").rectTransform;
            Local(normal, "Label", L(canSign ? K.recycle_claim : K.recycle_got), 183, 49, 312, 43);
            var ad = _signDouble = Pic(p, "Double", "collection-action", 649, 1265, 370, 105, true).rectTransform;
            Pic(ad, "Video", "clay-video", 69, 50, 66, 58);
            Local(ad, "Label", L(K.recycle_double), 226, 49, 230, 41);
            ad.gameObject.SetActive(canSign);
            if (!canSign)
                Place(normal, 450, 1265, 367, 105);
        }

        private void Notify(string message)
        {
            Toast(message);
            _toastLabel.font = _localeFont;
        }

        private void ClaimTask(int index)
        {
            if (Daily.ResetIfNeeded(DateTime.Now))
            {
                DrawTasks();
                return;
            }

            if (Daily.Taken(index))
                return;
            if (!Daily.Ready(index))
            {
                if (index == DailyProgress.FinalReward)
                    Notify(L(K.recycle_finish));
                else if (index == 3)
                    Switch(2);
                else if (Bag.activeOrder > 0)
                    ResumeGame?.Invoke();
                else
                    ShowOrders();
                return;
            }

            if (!Grant(rewards[index], 1))
                return;
            Daily.claimed |= 1 << index;
            CommitReward(rewards[index], 1, index, _rewardOrigins[index]);
        }

        private async UniTask Sign(bool doubleReward)
        {
            if (_watching || !Daily.CanSign)
                return;
            if (Daily.ResetIfNeeded(DateTime.Now))
            {
                DrawTasks();
                return;
            }

            long day = Daily.day;
            if (doubleReward)
            {
                if (!AdSystem.IsAdAvailable(AdIds.DoubleReward))
                {
                    AdSystem.Preload(AdIds.DoubleReward);
                    Notify(L(K.recycle_loading));
                    return;
                }

                int version = OwnerWindow.OpenVersion;
                _watching = true;
                try
                {
                    bool earned = await AdSystem.ShowRewardedAdAsync(AdIds.DoubleReward);
                    if (!IsCurrent(version) || !Daily.CanSign)
                        return;
                    if (!earned)
                    {
                        Notify(L(K.recycle_cancel));
                        return;
                    }
                }
                finally
                {
                    if (IsCurrent(version))
                        _watching = false;
                }
            }

            Daily.ResetIfNeeded(DateTime.Now);
            if (day != Daily.day)
            {
                DrawTasks();
                return;
            }

            int slot = Daily.nextSign;
            var gift = weekly[slot];
            int times = doubleReward ? 2 : 1;
            if (!Grant(gift, times))
                return;
            Daily.lastSign = day;
            Daily.nextSign = (Daily.nextSign + 1) % weekly.Length;
            CommitReward(gift, times, 6, _checkInOrigins[slot], slot);
        }

        // 先写钱包和领取标记，再统一保存。容器直接进仓库，不干扰订单结算回执。
        private bool Grant((Gift kind, int count) reward, int times)
        {
            int amount = reward.count * times;
            if (reward.kind == Gift.Energy)
                return EnergySystem.Change(amount, publish: false);
            if (reward.kind == Gift.Coins)
                _data.gamePropData.coinCount += amount;
            else
            {
                for (int i = 0; i < amount; i++)
                    Bag.boxes.Add((int)reward.kind);
                Bag.unreadBoxes = true;
            }

            return true;
        }

        private void CommitReward((Gift kind, int count) reward, int times, int slot, RectTransform origin, int signedDay = -1)
        {
            if (reward.kind == Gift.Energy)
                EnergySystem.Publish();
            else
                Save?.Invoke();
            if (reward.kind == Gift.Coins)
                GameFeedback.Coins();
            else if (reward.kind == Gift.Energy)
                GameFeedback.Energy();
            else
                GameFeedback.Unlock();
            RefreshWallet();
            RefreshInventory();
            RefreshDaily();
            if (_active == 1)
                DrawTasks();
            var key = reward.kind switch
            {
                Gift.Energy => K.recycle_energy,
                Gift.Coins => K.recycle_coins,
                _ => boxLabels[(int)reward.kind - 1]
            };
            Notify(Format(K.recycle_award, L(key), reward.count * times));
            if (_active != 1 || !origin.gameObject.activeInHierarchy) return;
            _rewardFeedback.Stop();
            if (signedDay >= 0)
            {
                var tick = _signTicks[signedDay];
                _rewardFeedback.Pop(tick, 1.85f, .24f, .21f);
                _rewardFeedback.Fade(tick, .32f);
                _rewardFeedback.Pop((RectTransform)origin.parent, .9f, 0, .25f);
            }
            else if (slot < _claimLabels.Length)
            {
                _rewardFeedback.Pop(_claimLabels[slot], 1.38f, .18f, .21f);
                _rewardFeedback.Pop(origin, .7f);
            }
            else _rewardFeedback.Pop((RectTransform)_prizeBox.parent.Find("m_Claimed"), 1.85f, .14f);
            _rewardFeedback.Play();
            FlyGift(reward.kind, slot, origin, times);
        }

        // 奖励已入账，飞行动画仅作反馈。各任务单独复用一个图标，支持连续领取。
        private void FlyGift(Gift kind, int slot, RectTransform origin, int multiplier = 1)
        {
            var target = kind switch
            {
                Gift.Coins => _header.CoinIcon,
                Gift.Energy => _header.EnergyIcon,
                _ => _navigation.Icon(2)
            };
            var icon = _flights[slot];
            if (!icon)
                icon = _flights[slot] = Pic(_panel, "Gift" + slot, null, 450, 800, 82, 82).rectTransform;
            icon.DOKill();
            icon.gameObject.SetActive(true);
            var image = icon.GetComponent<UnityEngine.UI.Image>();
            image.sprite = art[Icon(kind)];
            image.preserveAspect = true;
            icon.localScale = Vector3.one * _widgetScale;
            icon.anchorMin = icon.anchorMax = _panel.pivot;
            icon.position = origin.position;
            icon.SetAsLastSibling();
            var badge = icon.Find("m_Multiple");
            if (multiplier > 1)
                Text(icon, "Multiple", "×" + multiplier, 84, 59, 82, 45, "FFE54F");
            else if (badge) badge.gameObject.SetActive(false);

            var start = icon.anchoredPosition;
            DOVirtual.Float(0, 1, .56f, t =>
            {
                float travel = Mathf.SmoothStep(0, 1, (t - .12f) / .88f);
                var end = (Vector2)_panel.InverseTransformPoint(target.position);
                var point = Vector2.Lerp(start, end, travel);
                point.y += Mathf.Sin(t * Mathf.PI) * 108 * _widgetScale;
                icon.anchoredPosition = point;
                float size = 1 + .28f * Mathf.Sin(Mathf.Min(1, t * 2.5f) * Mathf.PI) - .48f * travel;
                icon.localScale = Vector3.one * (size * _widgetScale);
            }).SetEase(Ease.Linear).SetUpdate(true).SetTarget(icon).SetLink(_root.gameObject)
                .OnComplete(() =>
                {
                    icon.gameObject.SetActive(false);
                    _rewardArrival.Stop();
                    _rewardArrival.Pop((RectTransform)target, 1.28f, 0, .25f);
                    _rewardArrival.Play();
                });
        }
    }
}
