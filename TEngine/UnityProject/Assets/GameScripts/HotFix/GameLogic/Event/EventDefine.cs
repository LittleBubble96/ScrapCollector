using System.Collections.Generic;

namespace GameLogic
{
    public static class EventDefine
    {
        public const string GameStartSuccessEvent = "GameStartSuccessEvent";

        //转hash
        public static int Event_ScrapTip = "Event_ScrapTip".GetHashCode();
        public static int Event_LevelCompleted = "Event_LevelCompleted".GetHashCode();

        /// <summary>Slot 布局数据更新事件，携带 SlotViewLayoutData</summary>
        public static int Event_SlotLayoutUpdate = "Event_SlotLayoutUpdate".GetHashCode();

        /// <summary>Character 渲染区布局数据更新事件，携带 ContentViewLayoutData（可用宽高，世界坐标）</summary>
        public static int Event_CharacterLayoutUpdate = "Event_CharacterLayoutUpdate".GetHashCode();
        public static int Event_ContainerPickup = "Event_ContainerPickup".GetHashCode();
        public static int Event_ScrapRoundChanged = "Event_ScrapRoundChanged".GetHashCode();
        public static int Event_EnergyChanged = "Event_EnergyChanged".GetHashCode();

        /// <summary>道具数量变化事件，携带 PropType 和 int（新数量）</summary>
        public static int Event_PropCountChanged = "Event_PropCountChanged".GetHashCode();
    }
}
