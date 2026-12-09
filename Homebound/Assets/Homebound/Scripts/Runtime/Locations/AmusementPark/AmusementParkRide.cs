using System;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園裡會動的東西，和坐觀覽車的那一段。
    /// <list type="bullet">
    /// <item>在廣場上：觀覽車照真的速度轉（一圈 <see cref="AmusementParkSpec.RevolutionSeconds"/> 秒），車廂永遠是正的；鞦韆塔的轉盤一圈 40 秒；
    /// 城市的燈 15 分鐘內從 45% 慢慢亮到 75%。</item>
    /// <item>坐觀覽車：鏡頭在車廂的佈景裡（離 <see cref="AmusementParkSpec.GondolaSetOrigin"/> <see cref="AmusementParkSpec.GondolaViewRadius"/> 公尺內）時，
    /// 整個園區（World 群組）移到車廂外面對的位置：第 0 台車廂在輪子上的位置剛好就是佈景，它在園區的那一份藏起來。
    /// 車廂（和裡面的人）不動，外面的景照觀覽車真的速度動：從最高點前 60 度開始，90 秒到最高點，再慢慢下降，到最低點（回到月台）停下來。
    /// 速度約 0.22 m/s、方向慢慢變，沒有突然的加速（在 VR 裡最不會暈的做法：真的觀覽車本來就這麼慢）。
    /// 爬到最高點的這一段，城市的燈從原本的比例亮到 97%（每一盞有自己的門檻，一盞一盞亮起來）。</item>
    /// <item>流程可以呼叫 <see cref="Begin"/>（重新從最高點前 60 度開始）、調 <see cref="SpeedScale"/>（慢慢變，例如在最高點附近放慢）；
    /// 沒有呼叫的話，鏡頭一進車廂就自動開始，離開車廂就結束（下次再從頭）。到最高點時發出 <see cref="ReachedTop"/>。</item>
    /// </list>
    /// 換位置在每一個遊戲鏡頭開始算圖前做（<see cref="RenderPipelineManager.beginCameraRendering"/>）：測試、截圖的鏡頭也一樣。
    /// 碰撞體（Solids）不跟著動：坐觀覽車時沒有人在廣場上互動。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmusementParkRide : MonoBehaviour
    {
        Transform _world;
        AmusementParkWheel _wheel;
        Transform _swingRotor;
        GameObject _crowd;
        Material _lights;

        float _time;
        bool _riding;
        bool _autoBegun;
        bool _reachedTop;
        float _rideAngle = S.RideStartAngle;
        float _rideStartCoverage;
        float _coverage;
        float _speedScale = 1f;
        float _targetSpeedScale = 1f;
        bool _inGondolaView;
        bool _applied;

        /// <summary>測試用：true 時 Update 不推進時間（用 <see cref="Advance"/> 一步一步推）。</summary>
        public bool ManualTime { get; set; }
        /// <summary>測試、截圖用：指定看廣場（false）或坐觀覽車（true）；null 時照鏡頭的位置自己決定。</summary>
        public bool? ViewOverride { get; set; }

        public bool InGondolaView => _inGondolaView;
        public bool IsRiding => _riding;
        /// <summary>坐的那台車廂在輪子上的角度（度，0 = 最高點，往東、往下為正）。</summary>
        public float RideAngle => _rideAngle;
        /// <summary>在廣場上看到的觀覽車轉了幾度。</summary>
        public float PlazaWheelAngle => Mathf.Repeat(_time * 360f / S.RevolutionSeconds + 3.7f, 360f);
        /// <summary>城市的燈亮了多少（0–1）。</summary>
        public float Coverage => _coverage;
        public float Seconds => _time;
        /// <summary>坐觀覽車時，到最高點還要幾秒（過了最高點是 0）。</summary>
        public float SecondsToTop => _rideAngle >= 0f ? 0f : -_rideAngle / (S.RideDegreesPerSecond * Mathf.Max(_speedScale, 0.05f));
        /// <summary>坐的車廂到最高點時（流程可以在這裡開始「城市的燈一盞一盞亮起來」那一句）。</summary>
        public event Action ReachedTop;

        /// <summary>觀覽車的速度倍數（0–1；慢慢變到這個值，約 4 秒）。0 = 停在現在的位置。</summary>
        public float SpeedScale
        {
            get => _targetSpeedScale;
            set => _targetSpeedScale = Mathf.Clamp01(value);
        }

        public void Setup(Transform world, AmusementParkWheel wheel, Transform swingRotor, GameObject crowd, Material lights)
        {
            _world = world;
            _wheel = wheel;
            _swingRotor = swingRotor;
            _crowd = crowd;
            _lights = lights;
            _coverage = S.LightsOnAtStart;
            if (_lights != null) _lights.SetFloat("_FadeWidth", S.LightFadeWidth);
            ApplyMaterial();
            ApplyView(false, force: true);
        }

        /// <summary>坐上車廂：從最高點前 60 度開始（流程把兩個人帶進車廂時呼叫；沒有呼叫的話鏡頭進車廂時自動開始）。</summary>
        public void Begin()
        {
            _riding = true;
            _autoBegun = false;
            _reachedTop = false;
            _rideAngle = S.RideStartAngle;
            _rideStartCoverage = _coverage;
            _speedScale = _targetSpeedScale = 1f;
            if (_inGondolaView) ApplyView(true, force: true);
        }

        /// <summary>下車（流程把兩個人帶回廣場時呼叫）。</summary>
        public void End()
        {
            _riding = false;
            _autoBegun = false;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        void Update()
        {
            if (!ManualTime) Advance(Time.deltaTime);
        }

        /// <summary>推進時間（秒）：觀覽車、鞦韆塔、燈。</summary>
        public void Advance(float seconds)
        {
            if (seconds <= 0f || _world == null) return;
            _time += seconds;
            if (_riding)
            {
                _speedScale = Mathf.MoveTowards(_speedScale, _targetSpeedScale, seconds / 4f);
                _rideAngle = Mathf.Min(S.RideEndAngle, _rideAngle + S.RideDegreesPerSecond * _speedScale * seconds);
                if (!_reachedTop && _rideAngle >= 0f)
                {
                    _reachedTop = true;
                    ReachedTop?.Invoke();
                }
            }
            UpdateCoverage();
            if (_swingRotor != null) _swingRotor.localRotation = Quaternion.Euler(0f, _time * 360f / S.SwingTowerRevolutionSeconds, 0f);
            ApplyMaterial();
            ApplyView(_inGondolaView, force: true);
        }

        void UpdateCoverage()
        {
            float target = Mathf.Lerp(S.LightsOnAtStart, S.LightsOnAfterWhile, Mathf.SmoothStep(0f, 1f, _time / S.LightsOnDriftSeconds));
            if (_riding)
            {
                // 爬到最高點的這一段亮起來：上車後 15 度開始，最高點後 15 度亮完（最多的燈在最高點前後亮起來）
                float p = Mathf.InverseLerp(S.RideStartAngle + 15f, 15f, _rideAngle);
                target = Mathf.Max(target, Mathf.Lerp(_rideStartCoverage, S.LightsOnAtTop, Mathf.SmoothStep(0f, 1f, p)));
            }
            _coverage = Mathf.Max(_coverage, target);
        }

        void ApplyMaterial()
        {
            if (_lights == null) return;
            _lights.SetFloat("_Coverage", _coverage);
            _lights.SetFloat("_LightTime", _time);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game) return;
            bool gondola = ViewOverride ?? Vector3.Distance(camera.transform.position, S.GondolaSetOrigin) < S.GondolaViewRadius;
            ApplyView(gondola, force: false);
        }

        /// <summary>看廣場（false）或坐觀覽車（true）：觀覽車的角度、藏起來的車廂、整個園區的位置、從上面看的人群。</summary>
        public void ApplyView(bool gondola, bool force)
        {
            if (_world == null) return;
            if (!force && _applied && gondola == _inGondolaView) return;
            bool changed = gondola != _inGondolaView || !_applied;
            _inGondolaView = gondola;
            _applied = true;
            if (changed && gondola && !_riding)
            {
                Begin();
                _autoBegun = true;
            }
            else if (changed && !gondola && _riding && _autoBegun)
            {
                End();
            }
            float wheelAngle = gondola ? _rideAngle - S.RideGondolaIndex * 360f / S.GondolaCount : PlazaWheelAngle;
            SetWheel(wheelAngle, gondola ? S.RideGondolaIndex : -1);
            _world.localPosition = gondola ? S.GondolaSetOrigin - S.GondolaFloorAt(_rideAngle) : Vector3.zero;
            if (_crowd != null && _crowd.activeSelf != gondola) _crowd.SetActive(gondola);
        }

        void SetWheel(float wheelAngle, int hidden)
        {
            if (_wheel == null) return;
            _wheel.Rotor.localRotation = Quaternion.Euler(0f, 0f, -wheelAngle);
            for (int k = 0; k < _wheel.GondolaTransforms.Count; k++)
            {
                _wheel.GondolaTransforms[k].localPosition = S.PivotAt(S.GondolaAngle(k, wheelAngle));
                MeshRenderer renderer = _wheel.GondolaRenderers[k];
                bool show = k != hidden;
                if (renderer.enabled != show) renderer.enabled = show;
            }
        }
    }
}
