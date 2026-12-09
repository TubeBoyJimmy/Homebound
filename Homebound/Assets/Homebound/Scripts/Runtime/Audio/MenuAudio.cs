using UnityEngine;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 選單的聲音（標題、暫停選單、設定；桌面和 VR 共用同一套 <see cref="MenuEvents"/>）：
    /// <list type="bullet">
    /// <item>移動（上下、左右調整、換分頁）：對話前進的短音（ui_advance），小聲一點、音高高一點（×1.12），太快連發時最多每 <see cref="MoveInterval"/> 秒一下。</item>
    /// <item>確認：選項確認的短音（ui_choice）。</item>
    /// <item>返回：同一個短音（ui_advance）低一點（×0.78）——聽起來是「退回去」。</item>
    /// </list>
    /// 都是介面的群組（暫停時照樣響）。不需要新的音檔。
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        public const float MoveInterval = 0.045f;
        public const float MovePitch = 1.12f;
        public const float BackPitch = 0.78f;

        AudioService _audio;
        float _lastMove = -1f;

        public void Init(AudioService audio)
        {
            _audio = audio;
        }

        void OnEnable()
        {
            MenuEvents.Moved += OnMoved;
            MenuEvents.Confirmed += OnConfirmed;
            MenuEvents.Backed += OnBacked;
        }

        void OnDisable()
        {
            MenuEvents.Moved -= OnMoved;
            MenuEvents.Confirmed -= OnConfirmed;
            MenuEvents.Backed -= OnBacked;
        }

        void OnMoved()
        {
            if (_audio == null) return;
            float now = Time.unscaledTime;
            if (_lastMove >= 0f && now - _lastMove < MoveInterval) return;
            _lastMove = now;
            _audio.Play(Sounds.UiAdvance, 0.55f, MovePitch);
        }

        void OnConfirmed()
        {
            if (_audio != null) _audio.Play(Sounds.UiChoice);
        }

        void OnBacked()
        {
            if (_audio != null) _audio.Play(Sounds.UiAdvance, 0.85f, BackPitch);
        }
    }
}
