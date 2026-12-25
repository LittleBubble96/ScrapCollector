using UnityEngine;

namespace GameLogic.GamePlay.CorePlay.View
{
    public struct SlotViewLayoutData
    {
        public Vector3 Center;
        public Vector3 Top;
        public Vector3 Bottom;
        public Vector3 Left;
        public Vector3 Right;
    }

    public struct ContentViewLayoutData
    {
        public Vector3 Top;
        public Vector3 Bottom;
        public Vector3 Left;
        public Vector3 Right;

        /// <summary>可用世界宽度（Right.x - Left.x）</summary>
        public float AvailableWidth;
        /// <summary>可用世界高度（Top.y - Bottom.y）</summary>
        public float AvailableHeight;
    }
}
