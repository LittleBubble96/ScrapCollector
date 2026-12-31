using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace GameLogic
{
    // 一次展示只使用一个时钟。布局重算或快速切页前，先还原本轮改过的属性。
    internal sealed class UIAnimation
    {
        private enum Kind { Move, Hop, Scale, Fill, Spin, Alpha }

        private struct Track
        {
            public RectTransform Node;
            public CanvasGroup Group;
            public Kind Property;
            public Vector3 End, Offset;
            public float Start, Duration;

            public void Apply(float time)
            {
                if (!Node) return;
                float t = Mathf.Clamp01((time - Start) / Duration);
                float u = 1f - t;
                // 轻微越过终点，最后 1/3 时间回到布局位置。
                float back = u * u * (2.08f * u - 1.08f);
                switch (Property)
                {
                    case Kind.Move:
                        Node.anchoredPosition = End + Offset * back;
                        break;
                    case Kind.Hop:
                        // 从原位起落，延迟期及收尾都保持静止。
                        float arc = 4f * t * u;
                        Node.anchoredPosition = End + Offset * (arc * arc);
                        break;
                    case Kind.Scale:
                        Node.localScale = End + Offset * back;
                        break;
                    case Kind.Fill:
                        // 宽度是局部尺寸，中心位移换算到父节点坐标，保持左边缘不动。
                        float delta = -End.z * u * u * u;
                        Node.sizeDelta = new Vector2(End.z + delta, Node.sizeDelta.y);
                        Node.anchoredPosition = new Vector2(End.x + delta * Node.localScale.x * .5f, End.y);
                        break;
                    case Kind.Spin:
                        Node.localEulerAngles = End + Offset * u * u;
                        break;
                    case Kind.Alpha:
                        if (Group) Group.alpha = End.x * (1f - u * u);
                        break;
                }
            }
        }

        private readonly List<Track> _tracks = new();
        private float _duration;
        private Tween _clock;

        private void Add(Track track)
        {
            if (!track.Node || !track.Node.gameObject.activeSelf) return;
            _duration = Mathf.Max(_duration, track.Start + track.Duration);
            _tracks.Add(track);
        }

        internal void Slide(RectTransform node, Vector2 offset, float delay = 0, float duration = .3f)
        {
            if (!node) return;
            Add(new Track { Node = node, Property = Kind.Move, End = node.anchoredPosition,
                Offset = offset, Start = delay, Duration = duration });
        }

        internal void Hop(RectTransform node, float height, float delay, float duration)
        {
            if (!node) return;
            Add(new Track { Node = node, Property = Kind.Hop, End = node.anchoredPosition,
                Offset = Vector2.up * height, Start = delay, Duration = duration });
        }

        internal void Pop(RectTransform node, float from = .74f, float delay = 0, float duration = .26f)
        {
            if (!node) return;
            Add(new Track { Node = node, Property = Kind.Scale, End = node.localScale,
                Offset = node.localScale * (from - 1), Start = delay, Duration = duration });
        }

        internal void Fill(RectTransform node, float delay)
        {
            if (!node) return;
            Add(new Track { Node = node, Property = Kind.Fill, Start = delay, Duration = .32f,
                End = new Vector3(node.anchoredPosition.x, node.anchoredPosition.y, node.sizeDelta.x) });
        }

        internal void Spin(RectTransform node, float degrees)
        {
            if (!node) return;
            Add(new Track { Node = node, Property = Kind.Spin, End = node.localEulerAngles,
                Offset = Vector3.forward * degrees, Duration = .32f });
        }

        internal void Fade(RectTransform node, float duration = .16f)
        {
            if (!node.TryGetComponent<CanvasGroup>(out var group))
                group = node.gameObject.AddComponent<CanvasGroup>();
            Add(new Track { Node = node, Property = Kind.Alpha, Group = group,
                End = Vector3.right * group.alpha, Duration = duration });
        }

        internal void Play()
        {
            if (_tracks.Count == 0) return;
            Sample(0);
            _clock = DOVirtual.Float(0, _duration, _duration, Sample)
                .SetEase(Ease.Linear).SetUpdate(true).OnKill(Restore);
        }

        private void Sample(float time)
        {
            for (int i = 0; i < _tracks.Count; i++) _tracks[i].Apply(time);
        }

        private void Restore()
        {
            Sample(float.MaxValue);
            _tracks.Clear();
            _duration = 0;
            _clock = null;
        }

        internal void Stop()
        {
            if (_clock != null) _clock.Kill();
            else if (_tracks.Count != 0) Restore();
        }
    }
}
