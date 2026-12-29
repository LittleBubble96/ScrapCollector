using System;
using System.Text;
using UnityEngine;

namespace GameLogic
{
    // 手机 Release 也可查看，独立于 Profiler 和日志开关。各段统计实际经过时间。
    internal sealed class BoardLoadStatus
    {
#if SCRAP_PERF
        internal static readonly bool Enabled = true;
#else
        internal static readonly bool Enabled = false;
#endif
        internal enum Step { Setup, Masks, Sprites, Build, Items, Boxes, Restore, Support, Overlap, Save, Layout, Intro, Ready }

        private static readonly string[] Labels =
        {
            "Preparing board", "Mask parse", "Sprite wait", "Shape build", "Creating items",
            "Placing boxes", "Restoring positions", "Supports (AOT)", "Overlaps (AOT)",
            "Saving board", "Waiting for layout", "Playing intro", "Ready"
        };

        private readonly StringBuilder _rows = new StringBuilder(512);
        internal int LineCount { get; private set; }
        private double _start, _since;
        private int _yields;
        internal double InputReady, GridReady, LinksReady;
        private double _waitSeconds;
        internal int SpritesReady, SpriteCount, PoolHits;
        internal double PreloadAge, ViewWait;
        internal bool MaskReady;

        internal void RecordWait(double start)
        {
            if (!Active) return;
            _waitSeconds += Time.realtimeSinceStartupAsDouble - start;
            _yields++;
        }
        internal Step Current { get; private set; }
        internal bool Active { get; private set; }
        internal int Done, Count;
        internal double FinishedAt { get; private set; }
        internal Action Changed;

        internal void Begin(double start)
        {
            if (!Enabled) return;
            _rows.Clear();
            LineCount = 2;
            _start = _since = start;
            Current = Step.Setup;
            Done = Count = 0;
            SpritesReady = SpriteCount = PoolHits = _yields = 0;
            _waitSeconds = 0;
            FinishedAt = 0;
            Active = Enabled;
        }

        internal void Reset()
        {
            Active = false;
            Changed = null;
        }

        internal void Enter(Step step, int count = 0)
        {
            if (!Active || Current == Step.Ready) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (Current == Step.Masks && MaskReady)
                _rows.Append("Mask cached\n");
            else
                _rows.Append(Labels[(int)Current]).Append("   ").Append(Millis(now - _since)).Append(" ms\n");
            LineCount++;
            if (Current == Step.Setup)
            {
                _rows.Append("View wait  ").Append(Millis(ViewWait)).Append(" ms\n");
                _rows.Append("Preload age  ").Append(Millis(PreloadAge)).Append(" ms\n");
                LineCount += 2;
            }
            if (Current == Step.Sprites)
            {
                _rows.Append("Sprites ready  ").Append(SpritesReady).Append('/').Append(SpriteCount).Append('\n');
                LineCount++;
            }
            if (Current == Step.Items || Current == Step.Support)
            {
                _rows.Append("Work ").Append(Millis(now - _since - _waitSeconds)).Append(" ms  Wait ")
                    .Append(Millis(_waitSeconds)).Append(" ms/").Append(_yields).Append("f\n");
                LineCount++;
                if (Current == Step.Items)
                {
                    _rows.Append("Pool hits  ").Append(PoolHits).Append('/').Append(Count).Append('\n');
                    LineCount++;
                }
            }
            if (Current == Step.Overlap)
            {
                _rows.Append("Read ").Append(Millis(InputReady - _since)).Append(" ms  AOT ")
                    .Append(Millis(GridReady - InputReady)).Append(" ms\n");
                _rows.Append("Links ").Append(Millis(LinksReady - GridReady)).Append(" ms  Tint ")
                    .Append(Millis(now - LinksReady)).Append(" ms\n");
                LineCount += 2;
                if (step == Step.Layout)
                {
                    _rows.Append("Save skipped\n");
                    LineCount++;
                }
            }
            _waitSeconds = 0;
            _yields = 0;
            Current = step;
            _since = now;
            Count = count;
            Done = 0;
            // UI polls during loading. Only force a redraw for the persistent final report.
            if (step == Step.Ready)
            {
                FinishedAt = now;
                LineCount--;
                Changed?.Invoke();
            }
        }

        private static int Millis(double seconds) => (int)(seconds * 1000 + .5);

        internal string Describe(double now)
        {
            // 只保留已完成的行。当前进度和总时间刷新时覆盖末尾两行。
            int length = _rows.Length;
            if (Current == Step.Ready)
            {
                now = FinishedAt;
            }
            else
            {
                _rows.Append(Labels[(int)Current]);
                if (Count > 0) _rows.Append("   ").Append(Done).Append('/').Append(Count);
                _rows.Append("   ").Append(Millis(now - _since)).Append(" ms\n");
            }
            _rows.Append("Total   ").Append(Millis(now - _start)).Append(" ms");
            string text = _rows.ToString();
            _rows.Length = length;
            return text;
        }
    }
}
