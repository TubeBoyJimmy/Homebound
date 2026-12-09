using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所裡會動的東西（之後要在 VR 頭盔裡看：全部很慢、很柔，不閃、不忽明忽暗）：
    /// <list type="bullet">
    /// <item>霓虹燈條（四種顏色的共用材質）：亮度在 1 ± <see cref="NeonAmplitude"/> 之間慢慢起伏，週期 <see cref="NeonPeriod"/> 秒，四種顏色錯開。</item>
    /// <item>音樂遊戲的螢幕（三台共用一個材質）：貼圖往下流（每秒 <see cref="ScreenScrollPerSecond"/> 張的 v），一個光條從螢幕上緣流到下緣約 9 秒；
    /// 畫面的平均亮度不變（貼圖本身上下可以無縫重複）。</item>
    /// <item>螢幕照到兩個人臉上的燈：顏色在 <see cref="ArcadeLighting.ScreenLightA"/>、<see cref="ArcadeLighting.ScreenLightB"/> 之間慢慢變，週期 <see cref="ScreenLightPeriod"/> 秒，強度不變。</item>
    /// </list>
    /// 這個元件沒有自己的著色器（都是 URP Lit 的材質，只改材質的顏色和貼圖的位移），所以不用另外寫移動向量。
    /// 時間用遊戲的時間（暫停時停住）；同一個時間永遠是同一個畫面（測試直接呼叫 <see cref="Advance"/>）。
    /// </summary>
    public sealed class ArcadeMotion : MonoBehaviour
    {
        public const float NeonPeriod = 11f;
        public const float NeonAmplitude = 0.10f;
        public const float ScreenScrollPerSecond = 0.055f;
        public const float ScreenLightPeriod = 16f;

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        readonly List<(Material material, Color baseEmission, float phase)> _neons = new List<(Material, Color, float)>();
        Material _screen;
        Light _screenLight;
        float _time;

        /// <summary>現在的時間（秒）。</summary>
        public float MotionTime => _time;
        public int NeonCount => _neons.Count;
        public Light ScreenLight => _screenLight;

        public void Setup(ArcadeMaterials m, Light screenLight)
        {
            _neons.Clear();
            Material[] neons = { m.NeonPink, m.NeonCyan, m.NeonViolet, m.NeonAmber };
            for (int i = 0; i < neons.Length; i++)
                _neons.Add((neons[i], neons[i].GetColor(EmissionColorId), i * 1.57f));
            _screen = m.RhythmScreen;
            _screenLight = screenLight;
            Advance(0f);
        }

        /// <summary>霓虹燈條在時間 t 的亮度倍數。</summary>
        public static float NeonFactor(float time, float phase)
        {
            return 1f + NeonAmplitude * Mathf.Sin(time * (2f * Mathf.PI / NeonPeriod) + phase);
        }

        /// <summary>螢幕的光在時間 t 的顏色（兩個顏色之間）。</summary>
        public static Color ScreenLightColor(float time)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(time * (2f * Mathf.PI / ScreenLightPeriod));
            return Color.Lerp(ArcadeLighting.ScreenLightA, ArcadeLighting.ScreenLightB, k);
        }

        /// <summary>螢幕貼圖在時間 t 的位移（v，0–1）。</summary>
        public static float ScreenOffset(float time)
        {
            return Mathf.Repeat(time * ScreenScrollPerSecond, 1f);
        }

        /// <summary>把會動的東西放到時間 time（秒）。</summary>
        public void Advance(float time)
        {
            _time = time;
            foreach ((Material material, Color baseEmission, float phase) in _neons)
                if (material != null) material.SetColor(EmissionColorId, baseEmission * NeonFactor(time, phase));
            if (_screen != null) _screen.SetTextureOffset(BaseMapId, new Vector2(0f, ScreenOffset(time)));
            if (_screenLight != null) _screenLight.color = ScreenLightColor(time);
        }

        void Update()
        {
            Advance(_time + Time.deltaTime);
        }
    }
}
