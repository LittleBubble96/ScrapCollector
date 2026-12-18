using System.Collections.Generic;
using GameLogic.GamePlay.CorePlay;
using TEngine;
using UnityEngine;

namespace GameLogic
{
    /// <summary>短音效按事件复用。音效跟随音量设置，短震独立开关。</summary>
    internal static class GameFeedback
    {
        private static readonly string[] Rewards = { "sc_paper", "sc_glass", "sc_crystal", "sc_gold", "sc_red" };
        private static readonly float[] Notes = { 1f, 1.12246f, 1.25992f, 1.49831f, 1.68179f, 2f };
        private static readonly Dictionary<string, float> LastPlay = new Dictionary<string, float>();
        private static float _lastPulse = -1f;
        private static float _lastMatch;
        private static int _note;

        public static void Preload()
        {
            GameModule.Audio.PutInAudioPool(new List<string>(Rewards)
            {
                "sc_search", "sc_pick", "sc_slot", "sc_match", "sc_unlock", "sc_remove",
                "sc_pull", "sc_shuffle", "sc_full", "sc_win"
            });
        }

        // 短反馈必须与画面同步。未载入的片段跳过，避免搜寻结束后才响。
        private static void Play(string clip, float gain, float pitch = 1f)
        {
            var audio = GameModule.Audio;
            if (audio.SoundVolume <= .0001f || !audio.AudioClipPool.ContainsKey(clip)) return;
            float now = Time.unscaledTime;
            if (LastPlay.TryGetValue(clip, out float last) && now - last < .075f) return;
            LastPlay[clip] = now;
            AudioSystem.Instance.PlayAudio(clip, gain, pitch);
        }

        public static void Pulse(string strength)
        {
            if (Time.unscaledTime - _lastPulse < .08f ||
                GameManager.Instance.CacheManager.CacheData.gameSettingsData.vibrationDisabled) return;
            _lastPulse = Time.unscaledTime;
            GameSDK.SDK.VibrateShort(strength);
        }

        public static void Pick()
        {
            Play("sc_pick", .41f, Random.Range(.96f, 1.04f));
            Pulse("light");
        }

        public static void Slot() => Play("sc_slot", .27f);
        public static void Search() => Play("sc_search", .14f);
        public static void Coins() => Play("sc_gold", .4f);
        public static void Energy() => Play("sc_crystal", .45f);
        public static void Unlock() => Play("sc_unlock", .44f);
        public static void Upgrade() => Play("sc_win", .39f);

        public static void Reveal(int quality)
        {
            Play(Rewards[quality], .38f + .035f * quality);
            if (quality > 0) Pulse(quality == 4 ? "heavy" : quality == 3 ? "medium" : "light");
        }

        public static void ResetCombo() => _lastMatch = -10f;

        public static void Match()
        {
            float now = Time.unscaledTime;
            _note = now - _lastMatch <= 2.5f ? Mathf.Min(_note + 1, Notes.Length - 1) : 0;
            _lastMatch = now;
            Play("sc_match", .45f, Notes[_note]);
            Pulse("medium");
        }

        public static void Tool(ScrapTool tool)
        {
            switch (tool)
            {
                case ScrapTool.Remove: Play("sc_remove", .38f); break;
                case ScrapTool.Collect: Play("sc_pull", .36f); break;
                case ScrapTool.Shuffle: Play("sc_shuffle", .29f); break;
            }
            Pulse(tool == ScrapTool.Shuffle ? "medium" : "light");
        }

        public static void Finish(bool won)
        {
            Play(won ? "sc_win" : "sc_full", .42f);
            Pulse("medium");
            ResetCombo();
        }
    }
}
