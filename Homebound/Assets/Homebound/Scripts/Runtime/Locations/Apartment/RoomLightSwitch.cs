using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處主房間的電燈開關（和 PressButton 掛在同一個物件上）：按一下關燈、再按一下開燈。
    /// 開關一次會改：天花板燈的即時光源、燈罩的發光材質、環境光（RenderSettings；同一時間只有一個地點，所以可以直接改），
    /// 並重拍房間的反射探針（不然關燈後，亮面的家具還反射著開燈時的房間）。走廊的燈不受影響。
    /// </summary>
    [RequireComponent(typeof(PressButton))]
    public sealed class RoomLightSwitch : MonoBehaviour
    {
        /// <summary>三色環境光的一組設定（天花板方向、水平、地板方向）。</summary>
        public readonly struct AmbientColors
        {
            public readonly Color Sky;
            public readonly Color Equator;
            public readonly Color Ground;

            public AmbientColors(Color sky, Color equator, Color ground)
            {
                Sky = sky;
                Equator = equator;
                Ground = ground;
            }

            public void Apply()
            {
                RenderSettings.ambientSkyColor = Sky;
                RenderSettings.ambientEquatorColor = Equator;
                RenderSettings.ambientGroundColor = Ground;
            }
        }

        PressButton _button;
        Light _light;
        Renderer _shade;
        Material _shadeOn;
        Material _shadeOff;
        AmbientColors _ambientOn;
        AmbientColors _ambientOff;
        ReflectionProbe _probe;

        public bool IsOn { get; private set; } = true;

        public void Init(Light roomLight, Renderer shade, Material shadeOn, Material shadeOff,
            AmbientColors ambientOn, AmbientColors ambientOff, ReflectionProbe probe)
        {
            _light = roomLight;
            _shade = shade;
            _shadeOn = shadeOn;
            _shadeOff = shadeOff;
            _ambientOn = ambientOn;
            _ambientOff = ambientOff;
            _probe = probe;
            if (_button == null)
            {
                _button = GetComponent<PressButton>();
                _button.Pressed += Toggle;
            }
            // 建地點時：反射探針等整個地點建好之後才由建造器拍
            Apply(true, renderProbe: false);
        }

        public void Toggle()
        {
            SetOn(!IsOn);
        }

        public void SetOn(bool on)
        {
            Apply(on, renderProbe: true);
        }

        void Apply(bool on, bool renderProbe)
        {
            IsOn = on;
            if (_light != null) _light.enabled = on;
            if (_shade != null) _shade.sharedMaterial = on ? _shadeOn : _shadeOff;
            (on ? _ambientOn : _ambientOff).Apply();
            // 翹板開關壓下去的那一側跟著換（看得出現在是開還是關）
            transform.localRotation = Quaternion.Euler(on ? -6f : 6f, 0f, 0f);
            if (renderProbe && _probe != null && _probe.isActiveAndEnabled) _probe.RenderProbe();
        }

        void OnDestroy()
        {
            if (_button != null) _button.Pressed -= Toggle;
        }
    }
}
