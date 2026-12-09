using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 銀幕的光照到觀眾：一盞不投影子的即時燈（銀幕前、朝向觀眾席），顏色和亮度跟著 <see cref="CinemaScreen.AverageColor"/> 變，
    /// 再平滑過（一階低通，時間常數 <see cref="TimeConstant"/> 秒）。放映的光束、放映窗裡的鏡頭也跟著同一個平滑過的亮度慢慢變。
    /// <list type="bullet">
    /// <item>顏色：平滑過的平均顏色，往暖白偏一點（<see cref="CinemaLighting.ScreenLightWhiteMix"/>），臉才不會藍成一片或紅成一片。</item>
    /// <item>亮度：燈實際發出來的光（強度 × 顏色的亮度）= 底 + 倍數 × 平滑過的平均亮度（<see cref="CinemaLighting.ScreenLightFloor"/>、
    /// <see cref="CinemaLighting.ScreenLightGain"/>）。換顏色時強度會補回來，所以光的亮度只跟著銀幕的平均亮度走。</item>
    /// </list>
    /// 在 LateUpdate 跟（銀幕在 Update 算好這一幀的平均顏色之後）；時間用遊戲的時間，暫停時停住。測試可以關掉這個元件，自己呼叫 <see cref="Follow"/>。
    /// </summary>
    public sealed class CinemaScreenLight : MonoBehaviour
    {
        /// <summary>平滑的時間常數（秒；交辦：至少 0.5 秒）。</summary>
        public const float TimeConstant = 0.8f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        CinemaScreen _screen;
        Light _light;
        Material _beam;
        Material _lens;
        Color _smoothed;

        public CinemaScreen Screen => _screen;
        public Light Light => _light;
        /// <summary>平滑過的銀幕平均顏色（線性）。</summary>
        public Color SmoothedLinear => _smoothed;
        /// <summary>燈實際發出來的光的亮度（強度 × 顏色換成線性之後的亮度）：「不能閃」的檢查用這個。</summary>
        public float Output => _light != null ? _light.intensity * CinemaPicture.Luminance(_light.color.linear) : 0f;

        public void Setup(CinemaScreen screen, Light light, Material beam, Material lens)
        {
            _screen = screen;
            _light = light;
            _beam = beam;
            _lens = lens;
            Settle();
        }

        void LateUpdate()
        {
            Follow(Time.deltaTime);
        }

        /// <summary>往前 dt 秒：平滑過的顏色往銀幕現在的平均顏色靠近（1 − e^(−dt/τ)），再套到燈、光束和鏡頭上。</summary>
        public void Follow(float dt)
        {
            if (_screen == null) return;
            if (dt > 0f)
            {
                float k = 1f - Mathf.Exp(-dt / TimeConstant);
                _smoothed = Color.Lerp(_smoothed, _screen.AverageLinear, k);
            }
            Apply();
        }

        /// <summary>不平滑，直接等於銀幕現在的平均顏色（建好的時候、測試跳到某一段之後用）。</summary>
        public void Settle()
        {
            if (_screen == null) return;
            _smoothed = _screen.AverageLinear;
            Apply();
        }

        void Apply()
        {
            float luminance = CinemaPicture.Luminance(_smoothed);
            if (_light != null)
            {
                // 色相：平滑過的顏色換成最亮的那個顏色是 1，再往暖白偏一點
                float peak = Mathf.Max(_smoothed.r, Mathf.Max(_smoothed.g, _smoothed.b));
                Color hue = peak > 1e-5f ? _smoothed / peak : CinemaLighting.ScreenLightWhite;
                hue = Color.Lerp(hue, CinemaLighting.ScreenLightWhite, CinemaLighting.ScreenLightWhiteMix);
                peak = Mathf.Max(hue.r, Mathf.Max(hue.g, hue.b));
                hue /= peak;
                hue.a = 1f;
                // Light.color 是 sRGB（Unity 會換成線性再乘強度）：強度照顏色的亮度補回來，燈發出來的光只跟著平均亮度走
                _light.color = hue.gamma;
                float output = CinemaLighting.ScreenLightFloor + CinemaLighting.ScreenLightGain * luminance;
                _light.intensity = output / Mathf.Max(CinemaPicture.Luminance(hue), 0.05f);
            }
            float glow = Mathf.Clamp01(luminance / CinemaLighting.ScreenReferenceLuminance);
            // 光束的顏色是線性的加亮量（SetVector：不做 sRGB 的換算）
            if (_beam != null) _beam.SetVector(BaseColorId, CinemaLighting.BeamColor * (CinemaLighting.BeamFloor + (1f - CinemaLighting.BeamFloor) * glow));
            if (_lens != null) _lens.SetColor(CinemaLighting.EmissionColorId, CinemaLighting.LensColor * (CinemaLighting.LensFloor + (1f - CinemaLighting.LensFloor) * glow));
        }
    }
}
