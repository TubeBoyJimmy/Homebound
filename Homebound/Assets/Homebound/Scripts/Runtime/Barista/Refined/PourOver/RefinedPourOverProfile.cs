using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 輪廓線的小工具（手沖這一半的精修外觀用；DESIGN.md §5 M5 第五批）：一條（半徑或偏移, 高度）的折線，用直線和圓弧一段一段接起來，
    /// 交給 <see cref="RefinedPourOverMesh.Lathe"/>、<see cref="RefinedPourOverMesh.Loft"/> 用。
    /// </summary>
    public sealed class RefinedPourOverProfile
    {
        public readonly List<Vector2> Points = new List<Vector2>();

        /// <summary>加一個點（x 是半徑或往外的偏移，y 是高度）。</summary>
        public RefinedPourOverProfile To(float x, float y)
        {
            Points.Add(new Vector2(x, y));
            return this;
        }

        /// <summary>
        /// 加一段圓弧（圓心、半徑；角度以度計，0 度是 +x、90 度是 +y），分 steps 段，不含起點（起點通常就是上一個點）。
        /// </summary>
        public RefinedPourOverProfile Arc(float centreX, float centreY, float radius, float fromDegrees, float toDegrees, int steps)
        {
            for (int s = 1; s <= steps; s++)
            {
                float angle = Mathf.Lerp(fromDegrees, toDegrees, (float)s / steps) * Mathf.Deg2Rad;
                Points.Add(new Vector2(centreX + Mathf.Cos(angle) * radius, centreY + Mathf.Sin(angle) * radius));
            }
            return this;
        }
    }
}
