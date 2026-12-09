using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院的銀幕（掛在銀幕的畫面上）：放程式產生的抽象畫面（<see cref="CinemaReel"/>：7 段，照順序循環），
    /// 公開「現在演到哪一段、是什麼氣氛」和換段的事件，給之後的事件用（她照電影演到哪一段小聲說話）。
    /// <list type="bullet">
    /// <item>時間用遊戲的時間（<see cref="Time.deltaTime"/>）：暫停（timeScale = 0）時停住。測試可以關掉這個元件，自己呼叫 <see cref="Advance"/>。</item>
    /// <item>換段（自然換段或 <see cref="JumpTo"/>）用 <see cref="CinemaReel.FadeSeconds"/> 秒的淡入淡出：舊的那段繼續動、慢慢淡掉。
    /// 淡入淡出還沒做完又換段時，畫面最多疊三段（再多就把最淡的那一段拿掉），不會跳。</item>
    /// <item>不能閃：所有亮度的變化都是慢的（整個銀幕的平均亮度一秒內的變化遠小於最大亮度的 25%，CinemaPlayTests 檢查整個循環）。</item>
    /// <item><see cref="AverageColor"/> 是現在畫面的平均顏色（照到觀眾的燈跟著它變，見 <see cref="CinemaScreenLight"/>）。
    /// 每 1/30 秒（遊戲的時間）算一次：37 × 20 個取樣點（1.85:1，正方形的格子），每一點用和著色器同一套數學（<see cref="CinemaPicture"/>）。</item>
    /// </list>
    /// 畫面本身由著色器（Homebound/Cinema Screen）照這裡每一幀交出去的形狀畫（全域的著色器變數；同一時間只有一個電影院）。
    /// </summary>
    public sealed class CinemaScreen : MonoBehaviour
    {
        /// <summary>平均顏色多久算一次（秒，遊戲的時間）。燈本身還會再平滑（時間常數 0.8 秒），所以這個間隔看不出來。</summary>
        public const float AverageInterval = 1f / 30f;

        /// <summary>淡出中的一段：第幾段、它自己的時間、換段開始時的權重（所有淡出中的段落加起來是 1）。</summary>
        struct Fading
        {
            public int Segment;
            public float Time;
            public float StartWeight;
        }

        readonly List<Fading> _fading = new List<Fading>(CinemaPicture.MaxLayers);
        CinemaPicture _picture;
        int _scene;
        float _sceneTime;
        /// <summary>現在的淡入淡出做到哪裡（0–1；1 = 沒有在換段）。</summary>
        float _fade = 1f;
        float _sinceAverage;
        bool _averageDirty = true;

        /// <summary>現在這一段的氣氛。</summary>
        public CinemaMood Mood => CinemaReel.Segments[_scene].Mood;
        /// <summary>現在是第幾段（0 起算）。換段的淡入淡出一開始就算新的一段。</summary>
        public int Scene => _scene;
        public int SceneCount => CinemaReel.Segments.Length;
        /// <summary>這一段演到哪裡（0–1）。</summary>
        public float SceneProgress => Mathf.Clamp01(_sceneTime / CinemaReel.Segments[_scene].Duration);
        /// <summary>換段時（自然換段或 <see cref="JumpTo"/>）通知：新的段落和它的氣氛。</summary>
        public event System.Action<int, CinemaMood> SceneChanged;

        /// <summary>現在畫面的平均顏色（sRGB，和 Light.color、材質的顏色同一個空間）：每一點先換成線性（光的強度）平均，再換回 sRGB。</summary>
        public Color AverageColor { get; private set; }
        /// <summary>現在畫面的平均顏色（線性，光的強度；乘過銀幕的亮度倍數）。</summary>
        public Color AverageLinear { get; private set; }
        /// <summary>現在畫面的平均亮度（線性的 Rec. 709 亮度；「不能閃」的檢查用這個）。</summary>
        public float AverageLuminance { get; private set; }
        /// <summary>這一段的時間（秒）。</summary>
        public float SceneTime => _sceneTime;
        /// <summary>從建好到現在總共放了多久（秒，遊戲的時間）。</summary>
        public float PlayTime { get; private set; }
        /// <summary>正在淡入淡出嗎。</summary>
        public bool IsFading => _fade < 1f;
        /// <summary>這一格的畫面（測試、量平均用）。</summary>
        public CinemaPicture Picture => _picture;
        /// <summary>銀幕的亮度倍數（著色器的 _Gain；平均顏色已經乘上它）。</summary>
        public float Gain { get; private set; } = 1f;

        /// <summary>建地點時設定（銀幕的寬高比、亮度倍數），畫出第一格。</summary>
        public void Setup(float aspect, float gain)
        {
            _picture = new CinemaPicture(aspect);
            Gain = gain;
            _scene = 0;
            _sceneTime = 0f;
            _fade = 1f;
            _fading.Clear();
            PlayTime = 0f;
            Compose(forceAverage: true);
        }

        void Update()
        {
            Advance(Time.deltaTime);
        }

        /// <summary>往前放 dt 秒（遊戲的時間；0 就是暫停）。換段時發出 <see cref="SceneChanged"/>。</summary>
        public void Advance(float dt)
        {
            if (_picture == null) return;
            if (dt < 0f) dt = 0f;
            if (dt > 0f)
            {
                PlayTime += dt;
                _sceneTime += dt;
                for (int i = 0; i < _fading.Count; i++)
                {
                    Fading f = _fading[i];
                    f.Time += dt;
                    _fading[i] = f;
                }
                if (_fade < 1f)
                {
                    _fade = Mathf.Min(1f, _fade + dt / CinemaReel.FadeSeconds);
                    if (_fade >= 1f) _fading.Clear();
                }
                // 自然換段（dt 很大時可能一次換好幾段）
                for (int guard = 0; guard < 16 && _sceneTime >= CinemaReel.Segments[_scene].Duration; guard++)
                {
                    float over = _sceneTime - CinemaReel.Segments[_scene].Duration;
                    BeginTransition((_scene + 1) % SceneCount);
                    _sceneTime = over;
                    _fade = Mathf.Min(1f, over / CinemaReel.FadeSeconds);
                    if (_fade >= 1f) _fading.Clear();
                }
                _sinceAverage += dt;
            }
            Compose(forceAverage: false);
        }

        /// <summary>跳到第 scene 段的開頭（流程和測試用）：用淡入淡出換過去，並發出 <see cref="SceneChanged"/>。超出範圍的數字會被限制在 0 到最後一段。</summary>
        public void JumpTo(int scene)
        {
            if (_picture == null) return;
            BeginTransition(Mathf.Clamp(scene, 0, SceneCount - 1));
            Compose(forceAverage: true);
        }

        /// <summary>
        /// 開始換到 next：現在畫面上每一段的權重記下來（加起來是 1），新的一段從 0 慢慢淡入。
        /// 最多疊三段：超過的話拿掉最淡的那一段，其他的照比例補回來。
        /// </summary>
        void BeginTransition(int next)
        {
            float e = Ease(_fade);
            for (int i = 0; i < _fading.Count; i++)
            {
                Fading f = _fading[i];
                f.StartWeight *= 1f - e;
                _fading[i] = f;
            }
            _fading.Add(new Fading { Segment = _scene, Time = _sceneTime, StartWeight = e });
            _fading.RemoveAll(f => f.StartWeight <= 1e-4f);
            while (_fading.Count > CinemaPicture.MaxLayers - 1)
            {
                int weakest = 0;
                for (int i = 1; i < _fading.Count; i++)
                    if (_fading[i].StartWeight < _fading[weakest].StartWeight) weakest = i;
                _fading.RemoveAt(weakest);
            }
            float sum = 0f;
            foreach (Fading f in _fading) sum += f.StartWeight;
            for (int i = 0; i < _fading.Count; i++)
            {
                Fading f = _fading[i];
                f.StartWeight = sum > 1e-6f ? f.StartWeight / sum : 1f / _fading.Count;
                _fading[i] = f;
            }
            _scene = next;
            _sceneTime = 0f;
            _fade = _fading.Count > 0 ? 0f : 1f;
            _averageDirty = true;
            SceneChanged?.Invoke(_scene, Mood);
        }

        /// <summary>淡入淡出的曲線（smoothstep：開頭和結尾都很慢）。</summary>
        static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>組出這一格（淡出中的段落、現在的段落），交給著色器；到了時間（或剛換段）就重算平均顏色。</summary>
        void Compose(bool forceAverage)
        {
            _picture.Clear();
            float e = Ease(_fade);
            foreach (Fading f in _fading) CinemaReel.Compose(_picture, f.Segment, f.Time, f.StartWeight * (1f - e));
            CinemaReel.Compose(_picture, _scene, _sceneTime, _fading.Count > 0 ? e : 1f);
            _picture.Upload();
            if (forceAverage || _averageDirty || _sinceAverage >= AverageInterval)
            {
                RefreshAverage();
                _sinceAverage = 0f;
                _averageDirty = false;
            }
        }

        /// <summary>重算平均顏色（照現在這一格）。</summary>
        public void RefreshAverage()
        {
            Color linear = _picture.Average() * Gain;
            linear.a = 1f;
            AverageLinear = linear;
            AverageLuminance = CinemaPicture.Luminance(linear);
            Color srgb = linear.gamma;
            srgb.a = 1f;
            AverageColor = srgb;
        }
    }
}
