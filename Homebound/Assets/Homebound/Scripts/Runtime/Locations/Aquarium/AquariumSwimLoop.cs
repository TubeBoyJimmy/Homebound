using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 大的動物（鯊魚、魟魚、海龜）游的封閉路線：水平的橢圓（中心、東西向半徑、南北向半徑），加上慢慢的上下起伏。
    /// 位置和方向只看時間（沒有狀態）：FishMarker、測試、截圖都用同一個式子，每幀只要算幾個三角函數。
    /// </summary>
    public readonly struct AquariumSwimLoop
    {
        public readonly Vector3 Center;
        public readonly float RadiusX;
        public readonly float RadiusZ;
        /// <summary>上下起伏的振幅（公尺）。</summary>
        public readonly float Bob;
        /// <summary>繞一圈上下起伏幾次。</summary>
        public readonly float BobCycles;
        /// <summary>游速（公尺／秒）。</summary>
        public readonly float Speed;
        /// <summary>+1：從上往下看是逆時針；−1：順時針。</summary>
        public readonly float Direction;
        /// <summary>起始的角度（弧度）。</summary>
        public readonly float Phase;
        /// <summary>轉彎時身體往內側（橢圓的中心）傾斜的角度（度）；負的是往外側傾。</summary>
        public readonly float Bank;

        public AquariumSwimLoop(Vector3 center, float radiusX, float radiusZ, float bob, float bobCycles, float speed, float direction, float phase, float bank)
        {
            Center = center;
            RadiusX = radiusX;
            RadiusZ = radiusZ;
            Bob = bob;
            BobCycles = bobCycles;
            Speed = speed;
            Direction = direction >= 0f ? 1f : -1f;
            Phase = phase;
            Bank = bank;
        }

        /// <summary>繞圈的角速度（弧度／秒）：用兩個半徑的平均當半徑算，橢圓上的速度會有一點快慢，看不出來。</summary>
        public float AngularSpeed => Speed / Mathf.Max(0.1f, (RadiusX + RadiusZ) / 2f);

        /// <summary>繞一圈要幾秒。</summary>
        public float Period => 2f * Mathf.PI / Mathf.Max(1e-4f, AngularSpeed);

        public float AngleAt(float t) => Phase + Direction * AngularSpeed * t;

        public Vector3 PositionAt(float t)
        {
            float a = AngleAt(t);
            return Center + new Vector3(RadiusX * Mathf.Cos(a), Bob * Mathf.Sin(BobCycles * a), RadiusZ * Mathf.Sin(a));
        }

        /// <summary>游的方向（路線的切線，單位向量）。</summary>
        public Vector3 TangentAt(float t)
        {
            float a = AngleAt(t);
            Vector3 d = new Vector3(-RadiusX * Mathf.Sin(a), Bob * BobCycles * Mathf.Cos(BobCycles * a), RadiusZ * Mathf.Cos(a)) * Direction;
            return d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.forward;
        }

        /// <summary>身體的方向：頭朝游的方向，轉彎時往橢圓的中心傾斜 <see cref="Bank"/> 度。</summary>
        public Quaternion RotationAt(float t)
        {
            Vector3 forward = TangentAt(t);
            Vector3 position = PositionAt(t);
            Vector3 inward = Center - position;
            inward.y = 0f;
            inward = inward.sqrMagnitude > 1e-8f ? inward.normalized : Vector3.zero;
            Vector3 up = (Vector3.up + inward * Mathf.Tan(Bank * Mathf.Deg2Rad)).normalized;
            return Quaternion.LookRotation(forward, up);
        }
    }
}
