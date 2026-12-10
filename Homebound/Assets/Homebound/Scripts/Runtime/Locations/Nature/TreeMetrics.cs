using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 「是不是蘑菇」的量法（測試、量測工具用；不影響遊戲）：
    /// <list type="bullet">
    /// <item><see cref="OutlineRoughness"/>：從四個方向看樹冠的外形，切成 40 個高度、40 個水平位置，每個高度的左右寬度、每個水平位置的頂的高度，
    /// 這兩種剖面細的地方有多凹凸（相鄰三格的二階差分的中位數 ÷ 樹冠的大小）。一顆球（或幾顆大球拼起來的蘑菇頭）的剖面是一段一段平滑的弧線，
    /// 中位數很小；枝條各自撐出去的一叢一叢，剖面幾乎每一格都在跳。最上面、最下面四格（球的剖面本來就陡）不算。
    /// 點要夠密（舊的球用網格的面上取點，新的用卡片的角、邊的中點、中心）。</item>
    /// <item><see cref="InnerToOuterDensity"/>：樹冠中心（正規化半徑 0.45 以內）和外層（0.7–1.15）每單位體積的葉叢卡片數的比。</item>
    /// </list>
    /// </summary>
    public static class TreeMetrics
    {
        const int Bands = 40;
        const int Skip = 4;

        /// <summary>四個方向（0、45、90、135 度）的平均凹凸程度；points 是葉子的幾何（世界座標），trunk 是樹幹的位置。</summary>
        public static float OutlineRoughness(IReadOnlyList<Vector3> points, Vector3 trunk, out string detail)
        {
            var parts = new List<string>();
            float sum = 0f;
            int views = 0;
            foreach (float degrees in new[] { 0f, 45f, 90f, 135f })
            {
                float a = degrees * Mathf.Deg2Rad;
                var right = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = ViewRoughness(points, trunk, right);
                if (r < 0f) continue;
                parts.Add($"{degrees:F0}°:{r:F3}");
                sum += r;
                views++;
            }
            detail = string.Join(" ", parts);
            return views > 0 ? sum / views : 0f;
        }

        static float ViewRoughness(IReadOnlyList<Vector3> points, Vector3 trunk, Vector3 right)
        {
            if (points.Count < 20) return -1f;
            float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
            var u = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                u[i] = Vector3.Dot(points[i] - trunk, right);
                uMin = Mathf.Min(uMin, u[i]);
                uMax = Mathf.Max(uMax, u[i]);
                vMin = Mathf.Min(vMin, points[i].y);
                vMax = Mathf.Max(vMax, points[i].y);
            }
            float size = Mathf.Max(uMax - uMin, vMax - vMin);
            if (size < 0.5f) return -1f;
            var left = new float[Bands];
            var rightEdge = new float[Bands];
            var top = new float[Bands];
            var hasBand = new bool[Bands];
            var hasColumn = new bool[Bands];
            for (int i = 0; i < Bands; i++)
            {
                left[i] = float.MaxValue;
                rightEdge[i] = float.MinValue;
                top[i] = float.MinValue;
            }
            for (int i = 0; i < points.Count; i++)
            {
                int band = Mathf.Clamp(Mathf.FloorToInt((points[i].y - vMin) / (vMax - vMin + 1e-5f) * Bands), 0, Bands - 1);
                left[band] = Mathf.Min(left[band], u[i]);
                rightEdge[band] = Mathf.Max(rightEdge[band], u[i]);
                hasBand[band] = true;
                int column = Mathf.Clamp(Mathf.FloorToInt((u[i] - uMin) / (uMax - uMin + 1e-5f) * Bands), 0, Bands - 1);
                top[column] = Mathf.Max(top[column], points[i].y);
                hasColumn[column] = true;
            }
            float a = SecondDifference(left, hasBand), b = SecondDifference(rightEdge, hasBand), c = SecondDifference(top, hasColumn);
            return (a + b + c) / 3f / size;
        }

        /// <summary>
        /// 剖面相鄰三格的二階差分的中位數（前後各 <see cref="Skip"/> 格不算；沒有點的格子跳過）。
        /// 用中位數：幾顆大球拼成的樹冠，大部分的格子都在某一顆球的平滑弧線上，只有球和球的交界跳一下——中位數很小；
        /// 一叢一叢的葉子，幾乎每一格都在跳。
        /// </summary>
        static float SecondDifference(float[] profile, bool[] has)
        {
            var values = new List<float>();
            for (int i = Skip + 1; i < profile.Length - Skip - 1; i++)
            {
                if (!has[i - 1] || !has[i] || !has[i + 1]) continue;
                values.Add(Mathf.Abs(profile[i - 1] - 2f * profile[i] + profile[i + 1]));
            }
            if (values.Count == 0) return 0f;
            values.Sort();
            return values[values.Count / 2];
        }

        /// <summary>葉叢卡片的外形的點（每張卡片的四個角、四個邊的中點、中心）：<see cref="OutlineRoughness"/> 用。</summary>
        public static List<Vector3> CardOutlinePoints(TreeResult tree)
        {
            var points = new List<Vector3>(tree.CardCenters);
            for (int c = 0; c + 3 < tree.CardCorners.Count; c += 4)
            {
                for (int e = 0; e < 4; e++)
                {
                    Vector3 a = tree.CardCorners[c + e], b = tree.CardCorners[c + (e + 1) % 4];
                    points.Add(a);
                    points.Add((a + b) * 0.5f);
                }
            }
            return points;
        }

        /// <summary>樹冠中心（正規化半徑 &lt; 0.45）的葉叢密度 ÷ 外層（0.7–1.15）的密度（每單位體積的卡片數）。外層沒有卡片時回傳無限大。</summary>
        public static float InnerToOuterDensity(IReadOnlyList<Vector3> cardCenters, Vector3 center, Vector3 radii)
        {
            int inner = 0, outer = 0;
            foreach (Vector3 p in cardCenters)
            {
                var q = new Vector3((p.x - center.x) / radii.x, (p.y - center.y) / radii.y, (p.z - center.z) / radii.z);
                float d = q.magnitude;
                if (d < 0.45f) inner++;
                else if (d >= 0.7f && d <= 1.15f) outer++;
            }
            const float innerVolume = 0.45f * 0.45f * 0.45f;
            const float outerVolume = 1.15f * 1.15f * 1.15f - 0.7f * 0.7f * 0.7f;
            if (outer == 0) return float.PositiveInfinity;
            return inner / innerVolume / (outer / outerVolume);
        }
    }
}
