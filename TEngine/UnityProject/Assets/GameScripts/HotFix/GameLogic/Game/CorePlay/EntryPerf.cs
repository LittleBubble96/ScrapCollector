using UnityEngine;
using Unity.Profiling;
using TEngine;

namespace GameLogic
{
    // 每次只有一单在进入。Sample 仅用于同步代码段，不跨 await。
    internal static class EntryPerf
    {
        internal enum Stage
        {
            EnergySync, Preload, InitView, Charge, GenerateRound, RollBoxes, Snapshot, BIReport,
            StartRound, ReplaceOrder, SaveGame, OpenUI, CreatePieces, PlaceBoxes, RestoreLayout,
            PrepareBodies, ArrangePile, Occlusion, SaveBoard, Intro, WarmUI, BindUI, Ads, Props, Layout, Hud
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static readonly string[] Names = System.Enum.GetNames(typeof(Stage));
        private static readonly ProfilerMarker[] Markers = System.Array.ConvertAll(Names, n => new ProfilerMarker("Scrap." + n));
        private static readonly double[] Elapsed = new double[Names.Length];
        private static int _frame;
        private static string _entry;
        private static double _start, _intro, _end;
        internal static double BeforeBoard, ViewWait, UIWait, Masks, Sprites;
        internal static int CreateYields, PileYields, PoolHits, Created;

        internal static void Begin(string entry, double start)
        {
            System.Array.Clear(Elapsed, 0, Elapsed.Length);
            _entry = entry;
            _start = start;
            _frame = Time.frameCount;
            _intro = _end = BeforeBoard = ViewWait = UIWait = Masks = Sprites = 0;
            CreateYields = PileYields = PoolHits = Created = 0;
        }

        internal static void IntroStarted() => _intro = Time.realtimeSinceStartupAsDouble;
        internal static void IntroEnded() => _end = Time.realtimeSinceStartupAsDouble;

        internal static void Report(int count)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            double end = _end > 0 ? _end : _intro;
            var text = new System.Text.StringBuilder(512);
            text.Append($"[ScrapEntry] {_entry} pieces={count} pooled={PoolHits} new={Created} frames={Time.frameCount-_frame} ");
            text.Append($"inputMs={(now-_start)*1000:F1} beforeBoardMs={BeforeBoard*1000:F1} readyMs={(_intro-_start)*1000:F1} introMs={(end-_intro)*1000:F1} afterIntroMs={(now-end)*1000:F1} ");
            text.Append($"yields(create/pile)={CreateYields}/{PileYields} wallMs(view/masks/sprites/ui)={ViewWait*1000:F1}/{Masks*1000:F1}/{Sprites*1000:F1}/{UIWait*1000:F1} syncMs");
            for (int i = 0; i < Names.Length; i++)
                if (Elapsed[i] > 0) text.Append($" {Names[i]}={Elapsed[i]*1000:F2}");
            Log.Info(text.ToString());
        }
#endif

        internal static Scope Sample(Stage stage) => new Scope(stage);

        internal readonly struct Scope : System.IDisposable
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            private readonly int _index;
            private readonly double _startTime;
#endif
            internal Scope(Stage stage)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _index = (int)stage;
                Markers[_index].Begin();
                _startTime = Time.realtimeSinceStartupAsDouble;
#endif
            }

            public void Dispose()
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Elapsed[_index] += Time.realtimeSinceStartupAsDouble - _startTime;
                Markers[_index].End();
#endif
            }
        }
    }
}
