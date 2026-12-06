using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電扶梯踏板前緣（段鼻，踏面靠下坡那一邊的邊）走的路線：下端水平段 → 圓弧 → 斜段 → 圓弧 → 上端水平段，
    /// 用沿路線的距離 s（公尺）當參數。路線在 (z, y) 平面上，往 +Z 爬升；s = 0 在下端水平段的 <see cref="StartZ"/>，往上 s 增加，
    /// 兩端的水平段可以一直延伸（s 小於 0 或超過上端圓弧都還是水平的）。
    /// <para>
    /// 踏板（<see cref="StationEscalator"/>）、裙板、內側蓋板、玻璃和扶手帶（<see cref="PlatformEscalator"/>）都沿這條路線建，彼此才對得上。
    /// 只有計算、沒有配置記憶體（每幀算 40 幾次）。
    /// </para>
    /// </summary>
    public readonly struct EscalatorPath
    {
        /// <summary>s = 0 的 z（在下端水平段上）。</summary>
        public readonly float StartZ;
        /// <summary>下端水平段的高度（踏面）。</summary>
        public readonly float LowY;
        /// <summary>上端水平段的高度（踏面）。</summary>
        public readonly float HighY;
        public readonly float LowerRadius;
        public readonly float UpperRadius;
        /// <summary>斜段的角度（弧度）。</summary>
        public readonly float Angle;

        /// <summary>下端圓弧開始、斜段開始、上端圓弧開始、上端水平段開始的 s。</summary>
        public readonly float LowerArcStart;
        public readonly float InclineStart;
        public readonly float UpperArcStart;
        public readonly float UpperFlatStart;

        readonly float _sin;
        readonly float _cos;
        readonly float _lowerArcZ;   // 下端圓弧開始的 z（圓心正下方）
        readonly float _upperArcZ;   // 上端圓弧結束的 z（圓心正上方）
        readonly float _inclineZ0;   // 斜段起點
        readonly float _inclineY0;
        readonly float _inclineZ1;   // 斜段終點的 z

        /// <param name="startZ">s = 0 的 z（下端水平段上）。</param>
        /// <param name="lowY">下端水平段的高度。</param>
        /// <param name="highY">上端水平段的高度。</param>
        /// <param name="lowerCornerZ">下端水平段和斜段延長線的交點（沒有圓弧時的轉折點）的 z。</param>
        /// <param name="angleDegrees">斜段的角度。</param>
        /// <param name="lowerRadius">下端過渡圓弧的半徑（凹的，從水平彎上去）。</param>
        /// <param name="upperRadius">上端過渡圓弧的半徑（凸的，從斜段彎回水平）。</param>
        public EscalatorPath(float startZ, float lowY, float highY, float lowerCornerZ, float angleDegrees, float lowerRadius, float upperRadius)
        {
            StartZ = startZ;
            LowY = lowY;
            HighY = highY;
            LowerRadius = lowerRadius;
            UpperRadius = upperRadius;
            Angle = angleDegrees * Mathf.Deg2Rad;
            _sin = Mathf.Sin(Angle);
            _cos = Mathf.Cos(Angle);
            // 圓弧和兩條直線相切：切點離轉折點 R × tan(角度 / 2)
            float halfTan = Mathf.Tan(Angle / 2f);
            float upperCornerZ = lowerCornerZ + (highY - lowY) / Mathf.Tan(Angle);
            _lowerArcZ = lowerCornerZ - lowerRadius * halfTan;
            _upperArcZ = upperCornerZ + upperRadius * halfTan;
            _inclineZ0 = _lowerArcZ + lowerRadius * _sin;
            _inclineY0 = lowY + lowerRadius * (1f - _cos);
            _inclineZ1 = _upperArcZ - upperRadius * _sin;
            LowerArcStart = _lowerArcZ - startZ;
            InclineStart = LowerArcStart + lowerRadius * Angle;
            UpperArcStart = InclineStart + (_inclineZ1 - _inclineZ0) / _cos;
            UpperFlatStart = UpperArcStart + upperRadius * Angle;
        }

        /// <summary>路線上 s 的位置（x = 0）。</summary>
        public Vector3 PositionAt(float s)
        {
            if (s <= LowerArcStart) return new Vector3(0f, LowY, StartZ + s);
            if (s <= InclineStart)
            {
                float phi = (s - LowerArcStart) / LowerRadius;
                return new Vector3(0f, LowY + LowerRadius * (1f - Mathf.Cos(phi)), _lowerArcZ + LowerRadius * Mathf.Sin(phi));
            }
            if (s <= UpperArcStart)
            {
                float d = s - InclineStart;
                return new Vector3(0f, _inclineY0 + d * _sin, _inclineZ0 + d * _cos);
            }
            if (s <= UpperFlatStart)
            {
                float phi = Angle - (s - UpperArcStart) / UpperRadius;
                return new Vector3(0f, HighY - UpperRadius * (1f - Mathf.Cos(phi)), _upperArcZ - UpperRadius * Mathf.Sin(phi));
            }
            return new Vector3(0f, HighY, _upperArcZ + (s - UpperFlatStart));
        }

        /// <summary>路線在 s 的前進方向（單位向量，在 (z, y) 平面上，往上爬的方向）。</summary>
        public Vector3 TangentAt(float s)
        {
            float phi;
            if (s <= LowerArcStart) phi = 0f;
            else if (s <= InclineStart) phi = (s - LowerArcStart) / LowerRadius;
            else if (s <= UpperArcStart) phi = Angle;
            else if (s <= UpperFlatStart) phi = Angle - (s - UpperArcStart) / UpperRadius;
            else phi = 0f;
            return new Vector3(0f, Mathf.Sin(phi), Mathf.Cos(phi));
        }

        /// <summary>前緣在 z 時的 s（<see cref="PositionAt"/> 的反函數；z 沿路線一直增加，所以一定找得到）。</summary>
        public float DistanceAt(float z)
        {
            if (z <= _lowerArcZ) return z - StartZ;
            if (z <= _inclineZ0) return LowerArcStart + LowerRadius * Mathf.Asin(Mathf.Clamp((z - _lowerArcZ) / LowerRadius, -1f, 1f));
            if (z <= _inclineZ1) return InclineStart + (z - _inclineZ0) / _cos;
            if (z <= _upperArcZ) return UpperArcStart + UpperRadius * (Angle - Mathf.Asin(Mathf.Clamp((_upperArcZ - z) / UpperRadius, -1f, 1f)));
            return UpperFlatStart + (z - _upperArcZ);
        }

        /// <summary>前緣線在 z 的高度。</summary>
        public float HeightAt(float z)
        {
            return PositionAt(DistanceAt(z)).y;
        }

        /// <summary>
        /// 建靜態零件用的取樣點：z0 到 z1 之間，直線段只取端點，圓弧每 maxDegrees 度一點（相鄰兩點之間當成直線）。
        /// 會配置一個 List（只在建地點時用）。
        /// </summary>
        public List<float> SampleZ(float z0, float z1, float maxDegrees = 5f)
        {
            var zs = new List<float> { z0 };
            int lower = Mathf.Max(1, Mathf.CeilToInt(Angle * Mathf.Rad2Deg / maxDegrees));
            for (int i = 0; i <= lower; i++) AddIfInside(zs, PositionAt(LowerArcStart + (InclineStart - LowerArcStart) * i / lower).z, z0, z1);
            int upper = Mathf.Max(1, Mathf.CeilToInt(Angle * Mathf.Rad2Deg / maxDegrees));
            for (int i = 0; i <= upper; i++) AddIfInside(zs, PositionAt(UpperArcStart + (UpperFlatStart - UpperArcStart) * i / upper).z, z0, z1);
            zs.Add(z1);
            return zs;
        }

        static void AddIfInside(List<float> zs, float z, float z0, float z1)
        {
            if (z > z0 + 1e-4f && z < z1 - 1e-4f) zs.Add(z);
        }
    }
}
