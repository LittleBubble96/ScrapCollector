using System;
using GameLogic.Data;
using UnityEngine;

namespace GameLogic
{
    internal sealed class HomeTaskWidget : UIWidget
    {
        internal RectTransform Missions { get; private set; }
        internal RectTransform Calendar { get; private set; }
        internal Action<bool> SelectTab, Sign;
        internal Action<int> Claim;
        private readonly XYButton[] _claimButtons = new XYButton[DailyProgress.FinalReward + 1];
        private XYButton _normal, _double;

        protected override void OnCreate()
        {
            base.OnCreate();
            Missions = FindChildComponent<RectTransform>("m_DailyRoot");
            Calendar = FindChildComponent<RectTransform>("m_CalendarRoot");
            CreateWidget<XYButton>("m_Section0").OnAddListener(() => SelectTab?.Invoke(false));
            CreateWidget<XYButton>("m_Section1").OnAddListener(() => SelectTab?.Invoke(true));
            for (int i = 0; i < DailyProgress.FinalReward; i++)
            {
                int index = i;
                var action = _claimButtons[i] = CreateWidget<XYButton>(Missions, $"m_Mission{i}/m_Action");
                action.OnAddListener(() => Claim?.Invoke(index));
            }

            var prize = _claimButtons[DailyProgress.FinalReward] = CreateWidget<XYButton>(Missions, "m_ProgressRoot/m_Safe");
            prize.OnAddListener(() => Claim?.Invoke(DailyProgress.FinalReward));
            _normal = CreateWidget<XYButton>(Calendar, "m_Normal");
            _double = CreateWidget<XYButton>(Calendar, "m_Double");
            _normal.OnAddListener(() => Sign?.Invoke(false));
            _double.OnAddListener(() => Sign?.Invoke(true));
        }

        internal void SetClaimed(int index, bool claimed) => _claimButtons[index].Interactable = !claimed;

        internal void SetCanSign(bool canSign)
        {
            _normal.Interactable = _double.Interactable = canSign;
        }

        internal void ShowCalendar(bool visible)
        {
            Missions.gameObject.SetActive(!visible);
            Calendar.gameObject.SetActive(visible);
        }
    }
}
