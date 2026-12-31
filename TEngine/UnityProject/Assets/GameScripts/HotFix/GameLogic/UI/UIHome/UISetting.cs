using System.Collections.Generic;
using GameLogic.Localization;
using RTLTMPro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLogic
{
    [Window(UILayer.UI, location: "UISetting")]
    class UISetting : UIWindow
    {
        internal enum Source
        {
            Game
        }

        private RectTransform _panel;
        private RectTransform _vibrationKnob;
        private XYButton _home;
        private TMP_Text _homeLabel;
        private TMP_Text _communityLabel;
        private RTLTextMeshPro _titleTmp;
        private RTLTextMeshPro _settingMusicTmp;
        private RTLTextMeshPro _settingSfxTmp;
        private RTLTextMeshPro _settingNotificationTmp;
        private RTLTextMeshPro _settingLanguageTmp;
        private RTLTextMeshPro _gameVersionTmp;
        private Slider _musicVolume;
        private Slider _soundVolume;
        private Toggle _vibration;
        private TMP_Dropdown _dropdown;
        private bool _isRefreshingDropdown;
        private string _showAnim = "Ui_SettingShow";
        private string _hideAnim = "Ui_SettingHide";
        private Animation _animation;
        private XYButton _closeBtn;
        private XYButton _bgCloseBtn;

        protected override void OnCreate()
        {
            base.OnCreate();
            _animation = transform.GetComponent<Animation>();
            _titleTmp = FindChildComponent<RTLTextMeshPro>("Panel/TitleBar/Text");
            _settingMusicTmp = FindChildComponent<RTLTextMeshPro>("Panel/Music Txt");
            _settingSfxTmp = FindChildComponent<RTLTextMeshPro>("Panel/Sfx Txt");
            _settingNotificationTmp = FindChildComponent<RTLTextMeshPro>("Panel/Notification Txt");
            _settingLanguageTmp = FindChildComponent<RTLTextMeshPro>("Panel/Language Txt");
            _gameVersionTmp = FindChildComponent<RTLTextMeshPro>("Panel/gameVersionTxt");
            _dropdown = FindChildComponent<TMP_Dropdown>("Panel/Dropdown");
            _musicVolume = FindChildComponent<Slider>("Panel/MusicSlider");
            _soundVolume = FindChildComponent<Slider>("Panel/SfxSlider");
            _panel = FindChildComponent<RectTransform>("Panel");
            _vibration = FindChildComponent<Toggle>("Panel/Toggle Dot Red");
            _vibrationKnob = FindChildComponent<RectTransform>(_vibration.transform, "Knob");
            _home = CreateWidget<XYButton>("Panel/Home");
            _homeLabel = FindChildComponent<TMP_Text>(_home.transform, "Label");
            _home.OnAddListener(ReturnHome);
            var community = CreateWidget<XYButton>("Panel/Community");
            _communityLabel = FindChildComponent<TMP_Text>(community.transform, "Label");
            community.OnAddListener(GameSDK.SDK.OpenGameClub);
            if (_dropdown)
                _dropdown.onValueChanged.AddListener(OnLanguageDropdownChanged);
            _vibration.onValueChanged.AddListener(OnVibrationChanged);
            _bgCloseBtn = CreateWidget<XYButton>("closeBtn");
            _closeBtn = CreateWidget<XYButton>("Panel/Close");
            _musicVolume.onValueChanged.AddListener(OnMusicVolumeChanged);
            _soundVolume.onValueChanged.AddListener(OnSfxVolumeChanged);
            _bgCloseBtn.OnAddListener(Hide);
            _closeBtn.OnAddListener(Hide);
        }

        protected override void OnDestroy()
        {
            if (_dropdown)
                _dropdown.onValueChanged.RemoveListener(OnLanguageDropdownChanged);
            if (_musicVolume)
                _musicVolume.onValueChanged.RemoveListener(OnMusicVolumeChanged);
            if (_soundVolume)
                _soundVolume.onValueChanged.RemoveListener(OnSfxVolumeChanged);
            if (_vibration)
                _vibration.onValueChanged.RemoveListener(OnVibrationChanged);
            base.OnDestroy();
        }

        protected override void OnInAnimation()
        {
            _animation.PlayAnimWithDelayAnimLen(_showAnim, base.OnInAnimation, CloseToken).Forget();
        }

        protected override void OnOutAnimation()
        {
            _animation.PlayAnimWithDelayAnimLen(_hideAnim, base.OnOutAnimation, CloseToken).Forget();
        }

        private void ReturnHome()
        {
            var manager = GameManager.Instance;
            if (!_home.gameObject.activeSelf || manager.CurrentView?.ScrapView?.Busy == true || manager.Collection.pendingSummary || manager.ChangingOrder)
                return;
            _home.Interactable = false;
            Hide();
            manager.ReturnToHome();
        }

        private void RefreshVibration()
        {
            // 开关共用一层九宫格底图，避免切换时两套圆角叠出灰边。
            bool enabled = _vibration.isOn;
            _vibration.targetGraphic.color = enabled ? new Color32(146, 229, 76, 255) : new Color32(166, 160, 157, 255);
            var track = _vibration.targetGraphic.rectTransform;
            float offset = (track.rect.width - track.rect.height) * track.localScale.x * .5f;
            _vibrationKnob.anchoredPosition = new Vector2(enabled ? offset : -offset, 0);
        }

        private void OnVibrationChanged(bool enabled)
        {
            RefreshVibration();
            var cache = GameManager.Instance.CacheManager;
            cache.CacheData.gameSettingsData.vibrationDisabled = !enabled;
            cache.Save();
            if (enabled)
                GameFeedback.Pulse("light");
        }

        private void OnMusicVolumeChanged(float value)
        {
            GameManager.Instance.CacheManager.CacheData.gameSettingsData.SetMusicVolume(value);
            AudioSystem.Instance.SetMusicVolume(value);
        }

        private void OnSfxVolumeChanged(float value)
        {
            GameManager.Instance.CacheManager.CacheData.gameSettingsData.SetSoundVolume(value);
            AudioSystem.Instance.SetSoundVolume(value);
        }

        protected override void OnRefresh()
        {
            base.OnRefresh();
            bool inGame = UserDatas is { Length: > 0 } && UserDatas[0] is Source.Game;
            _home.gameObject.SetActive(inGame);
            _home.Interactable = inGame;
            _panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, inGame ? 1145 : 975);
            var cacheData = GameManager.Instance?.CacheManager?.CacheData?.gameSettingsData;
            if (cacheData != null)
            {
                _musicVolume.value = cacheData.MusicVolume;
                _soundVolume.value = cacheData.SoundVolume;
                _vibration.SetIsOnWithoutNotify(!cacheData.vibrationDisabled);
            }

            RefreshVibration();
            RefreshText();
            RefreshLanguageDropdown();
        }

        internal override void OnLanguageChanged()
        {
            base.OnLanguageChanged();
            RefreshText();
            RefreshLanguageDropdown();
        }

        private void RefreshText()
        {
            _homeLabel.text = LocalizationHelper.GetLocalText(LanguageKey.back_home_btn);
            _titleTmp.text = LocalizationHelper.GetLocalText(LanguageKey.setting_title);
            _settingMusicTmp.text = LocalizationHelper.GetLocalText(LanguageKey.setting_music);
            _settingSfxTmp.text = LocalizationHelper.GetLocalText(LanguageKey.setting_sfx);
            bool chinese = GameLocalizationManager.Instance.CurrentLanguageCode == "Ch";
            _settingNotificationTmp.text = chinese ? "触感" : "Vibration";
            _communityLabel.text = chinese ? "玩家社区" : "Community";
            _settingLanguageTmp.text = LocalizationHelper.GetLocalText(LanguageKey.setting_language);
            _gameVersionTmp.text = string.Format(LocalizationHelper.GetLocalText(LanguageKey.setting_version), GameModule.Resource.ApplicableGameVersion);
        }

        /// <summary>
        /// 刷新语言选择下拉框。
        /// 从 GameLocalizationManager.AvailableLanguages 读取可用语言列表，
        /// 使用本地化名称作为选项文本，并将当前语言设为选中项。
        /// </summary>
        private void RefreshLanguageDropdown()
        {
            if (_dropdown == null)
                return;
            var localization = GameLocalizationManager.Instance;
            var availableLanguages = localization.AvailableLanguages;
            if (availableLanguages == null || availableLanguages.Count == 0)
                return;
            // 防止 set value 触发的 onValueChanged 回调造成循环
            _isRefreshingDropdown = true;
            // 构建选项列表（使用本地化名称）
            var options = new List<TMP_Dropdown.OptionData>();
            int targetIndex = 0;
            for (int i = 0; i < availableLanguages.Count; i++)
            {
                var langCfg = availableLanguages[i];
                string displayText = LocalizationHelper.GetLocalText(langCfg.Name);
                options.Add(new TMP_Dropdown.OptionData(displayText));
                // 找到当前语言的索引
                if (langCfg.LanguageCode.ToString() == localization.CurrentLanguageCode)
                {
                    targetIndex = i;
                }
            }

            _dropdown.ClearOptions();
            _dropdown.AddOptions(options);
            _dropdown.value = targetIndex;
            _isRefreshingDropdown = false;
        }

        /// <summary>下拉框选中项变更回调，切换当前语言</summary>
        private void OnLanguageDropdownChanged(int index)
        {
            if (_isRefreshingDropdown)
                return;
            GameLocalizationManager.Instance.SetLanguageByIndex(index);
        }
    }
}
