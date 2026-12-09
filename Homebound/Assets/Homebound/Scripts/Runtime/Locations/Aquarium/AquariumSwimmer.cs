using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的魚每一幀要在 CPU 上做的事，全部在 <see cref="Advance"/> 這一個入口（測試、量時間、截圖都用它）：
    /// <list type="number">
    /// <item>設定游動的時間（著色器的全域變數 <c>_HbAquaTime</c>：魚群每一條魚、擺尾、擺鰭、水母的開合、光束、水波光影都在著色器裡用它算）。</item>
    /// <item>魚群的中心和形狀（<see cref="AquariumSpec.SchoolCenterAt"/>、<see cref="AquariumSpec.SchoolShapeAt"/>）交給魚群的材質，魚群的 FishMarker 放在中心。</item>
    /// <item>大的動物（5 隻）沿著自己的封閉路線（<see cref="AquariumSwimLoop"/>）：設定位置和方向（FishMarker 在牠們身上，跟著動）。</item>
    /// <item>每個水母水槽的 FishMarker 跟著整群一起上下漂（和著色器同一個式子 <see cref="AquariumSpec.JellyDrift"/>）。</item>
    /// <item>會動的光（<see cref="AquariumLightMotion"/>：水槽的光的水波光影、水母那一側的燈）用同一個時間。</item>
    /// </list>
    /// 不用任何 GPU 緩衝區（ComputeBuffer／GraphicsBuffer）：魚群和水母是合成好的網格，所以也沒有要釋放的緩衝區。
    /// <para>
    /// 移動向量（時間累積的抗鋸齒、放大用，見 <c>UpscalingSettings</c>）：著色器要知道「上一幀」的樣子，所以另外交 <c>_HbAquaTimePrev</c>（上一幀最後的游動時間）
    /// 和魚群上一幀的中心、形狀（<c>_SchoolCenterPrev</c>、<c>_SchoolShapePrev</c>）。只有 MotionVectors pass 讀它們，平常的畫面不受影響。
    /// 同一幀裡 <see cref="Advance"/> 被叫好幾次（測試、截圖）時，「上一幀」一律是上一幀結束時的時間。
    /// </para>
    /// </summary>
    public sealed class AquariumSwimmer : MonoBehaviour
    {
        public static readonly int TimeId = Shader.PropertyToID("_HbAquaTime");
        public static readonly int SchoolCenterId = Shader.PropertyToID("_SchoolCenter");
        public static readonly int SchoolShapeId = Shader.PropertyToID("_SchoolShape");
        /// <summary>上一幀的游動時間（移動向量用）。</summary>
        public static readonly int PrevTimeId = Shader.PropertyToID("_HbAquaTimePrev");
        public static readonly int SchoolCenterPrevId = Shader.PropertyToID("_SchoolCenterPrev");
        public static readonly int SchoolShapePrevId = Shader.PropertyToID("_SchoolShapePrev");

        Material _school;
        Transform _schoolMarker;
        AquariumLightMotion _lights;
        readonly List<(Transform body, AquariumSwimLoop loop)> _animals = new List<(Transform, AquariumSwimLoop)>();
        readonly List<(Transform marker, Vector3 home, float phase)> _jellyGroups = new List<(Transform, Vector3, float)>();
        float _time;
        float _prevTime;
        int _frame = -1;
        bool _advanced;

        /// <summary>上一幀結束時的游動時間（移動向量用；還沒動過時和現在一樣）。</summary>
        public float PreviousSwimTime => _advanced ? _prevTime : _time;

        /// <summary>現在的游動時間（秒）。</summary>
        public float SwimTime => _time;
        public int AnimalCount => _animals.Count;
        public int JellyGroupCount => _jellyGroups.Count;

        public void SetSchool(Material schoolMaterial, Transform marker)
        {
            _school = schoolMaterial;
            _schoolMarker = marker;
        }

        public void AddAnimal(Transform body, AquariumSwimLoop loop)
        {
            _animals.Add((body, loop));
        }

        /// <summary>會動的光：每次 <see cref="Advance"/> 一起推進到同一個時間。</summary>
        public void SetLights(AquariumLightMotion lights)
        {
            _lights = lights;
        }

        /// <summary>水母水槽的標記：home 是整群在不漂的時候的中心。</summary>
        public void AddJellyGroup(Transform marker, Vector3 home, float driftPhase)
        {
            _jellyGroups.Add((marker, home, driftPhase));
        }

        void Update()
        {
            Advance(_time + Time.deltaTime);
        }

        /// <summary>把所有的魚放到時間 time（秒）的位置。只看時間、沒有累積的狀態：同一個時間永遠是同一個畫面。</summary>
        public void Advance(float time)
        {
            // 這一幀第一次推進：上一幀最後的時間就是「上一幀」（第一次推進時沒有上一幀，當成沒有動）
            if (Time.frameCount != _frame)
            {
                _prevTime = _advanced ? _time : time;
                _frame = Time.frameCount;
                _advanced = true;
            }
            _time = time;
            Shader.SetGlobalFloat(TimeId, time);
            Shader.SetGlobalFloat(PrevTimeId, _prevTime);
            if (_school != null)
            {
                Vector3 center = AquariumSpec.SchoolCenterAt(time);
                _school.SetVector(SchoolCenterId, center);
                _school.SetVector(SchoolShapeId, AquariumSpec.SchoolShapeAt(time));
                _school.SetVector(SchoolCenterPrevId, AquariumSpec.SchoolCenterAt(_prevTime));
                _school.SetVector(SchoolShapePrevId, AquariumSpec.SchoolShapeAt(_prevTime));
                if (_schoolMarker != null) _schoolMarker.localPosition = center;
            }
            for (int i = 0; i < _animals.Count; i++)
            {
                (Transform body, AquariumSwimLoop loop) = _animals[i];
                if (body != null) body.SetLocalPositionAndRotation(loop.PositionAt(time), loop.RotationAt(time));
            }
            for (int i = 0; i < _jellyGroups.Count; i++)
            {
                (Transform marker, Vector3 home, float phase) = _jellyGroups[i];
                if (marker != null) marker.localPosition = home + Vector3.up * AquariumSpec.JellyDrift(time, phase);
            }
            if (_lights != null) _lights.Advance(time);
        }
    }
}
