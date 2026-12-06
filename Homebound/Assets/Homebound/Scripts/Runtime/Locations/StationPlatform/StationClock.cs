using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台的時鐘：轉動每一面的時針和分針。有遊戲（GameRoot）時顯示遊戲時鐘的時間，
    /// 沒有時（測試直接建地點）停在 <see cref="DefaultMinuteOfDay"/>。
    /// 指針是獨立的物件（繞鐘面的法線轉），從鐘面那一側看是順時針。
    /// </summary>
    public sealed class StationClock : MonoBehaviour
    {
        /// <summary>沒有遊戲時鐘時顯示的時刻：18:40（遊戲開始的時刻，準時下班的第一班車）。</summary>
        public const int DefaultMinuteOfDay = 18 * 60 + 40;

        [SerializeField] int minuteOfDay = DefaultMinuteOfDay;

        readonly List<(Transform hour, Transform minute, int face)> _faces = new List<(Transform, Transform, int)>();
        GameRoot _game;
        bool _searched;

        public int MinuteOfDay => minuteOfDay;

        /// <summary>加一面鐘面的指針：face = -1 是朝 -Z 的那一面，+1 是朝 +Z 的那一面。</summary>
        public void AddFace(Transform hour, Transform minute, int face)
        {
            _faces.Add((hour, minute, face));
        }

        public void SetTime(int minuteOfTheDay)
        {
            minuteOfDay = ((minuteOfTheDay % 1440) + 1440) % 1440;
            Apply();
        }

        /// <summary>
        /// 依時間轉動指針。從朝 -Z 的鐘面看（看向 +Z），繞 Z 軸的正角度是逆時針，所以那一面要轉負的角度；另一面相反。
        /// </summary>
        public void Apply()
        {
            float minuteAngle = minuteOfDay % 60 * 6f;
            float hourAngle = minuteOfDay % 720 / 60f * 30f;
            foreach ((Transform hour, Transform minute, int face) in _faces)
            {
                if (hour != null) hour.localRotation = Quaternion.Euler(0f, 0f, face * hourAngle);
                if (minute != null) minute.localRotation = Quaternion.Euler(0f, 0f, face * minuteAngle);
            }
        }

        void Update()
        {
            if (!_searched)
            {
                _game = FindAnyObjectByType<GameRoot>();
                _searched = true;
            }
            if (_game == null || _game.State == null) return;
            int now = _game.State.Clock.MinuteOfDay;
            if (now != minuteOfDay) SetTime(now);
        }
    }
}
