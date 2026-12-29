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
                var action = CreateWidget<XYButton>(Missions, $"m_Mission{i}/m_Action");
                action.OnAddListener(() => Claim?.Invoke(index));
            }

            CreateWidget<XYButton>(Missions, "m_ProgressRoot/m_Safe")
                .OnAddListener(() => Claim?.Invoke(DailyProgress.FinalReward));
            CreateWidget<XYButton>(Calendar, "m_Normal").OnAddListener(() => Sign?.Invoke(false));
            CreateWidget<XYButton>(Calendar, "m_Double").OnAddListener(() => Sign?.Invoke(true));
        }

        internal void ShowCalendar(bool visible)
        {
            Missions.gameObject.SetActive(!visible);
            Calendar.gameObject.SetActive(visible);
        }
    }
}
