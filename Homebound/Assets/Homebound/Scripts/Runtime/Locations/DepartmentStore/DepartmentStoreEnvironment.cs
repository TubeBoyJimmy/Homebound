using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層進來時改了全域的環境光、霧、天空（RenderSettings）；這個元件在改之前記下原本的值，地點刪掉時還原（VENUE8.md：離開時還原）。
    /// 下一個地點本來就會設定自己的值；為了不蓋掉它，還原之前先確認現在的值還是這個地點設的（如果別的地點已經改過了，就不動）。
    /// </summary>
    public sealed class DepartmentStoreEnvironment : MonoBehaviour
    {
        Material _skybox;
        AmbientMode _ambientMode;
        Color _sky, _equator, _ground, _ambientLight;
        float _ambientIntensity;
        bool _fog;
        FogMode _fogMode;
        Color _fogColor;
        float _fogStart, _fogEnd, _fogDensity;

        // 這個地點設的值（還原之前比對用）
        Color _mySky;
        bool _myFog;
        bool _applied;

        /// <summary>記下現在的全域設定（在改之前呼叫）。</summary>
        public void Capture()
        {
            _skybox = RenderSettings.skybox;
            _ambientMode = RenderSettings.ambientMode;
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
            _ambientLight = RenderSettings.ambientLight;
            _ambientIntensity = RenderSettings.ambientIntensity;
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _fogDensity = RenderSettings.fogDensity;
        }

        /// <summary>這個地點的設定已經套用了（記下來，還原之前比對）。</summary>
        public void MarkApplied()
        {
            _mySky = RenderSettings.ambientSkyColor;
            _myFog = RenderSettings.fog;
            _applied = true;
        }

        /// <summary>現在的全域設定還是這個地點設的嗎（沒有被別的地點改過）。</summary>
        public bool StillOurs => _applied && RenderSettings.ambientSkyColor == _mySky && RenderSettings.fog == _myFog && RenderSettings.ambientMode == AmbientMode.Trilight;

        void OnDestroy()
        {
            if (!StillOurs) return;
            RenderSettings.skybox = _skybox;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _sky;
            RenderSettings.ambientEquatorColor = _equator;
            RenderSettings.ambientGroundColor = _ground;
            if (_ambientMode != AmbientMode.Trilight) RenderSettings.ambientLight = _ambientLight;
            RenderSettings.ambientIntensity = _ambientIntensity;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.fogDensity = _fogDensity;
            _applied = false;
        }
    }
}
