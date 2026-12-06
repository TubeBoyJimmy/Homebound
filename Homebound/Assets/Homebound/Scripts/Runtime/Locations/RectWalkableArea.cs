using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 一般地點用的可走範圍：幾個長方形（和 X、Z 軸對齊）聯集起來，再扣掉擋路的長方形和圓（柱子、長椅、自動販賣機）。
    /// 長方形可以重疊，所以 L 形、T 形的走道都能拼出來。
    /// 例：月台 = 一個長方形（月台邊緣往內 0.8 m 到牆），扣掉每根柱子（圓）和每張長椅（長方形）。
    /// 走的時候碰到邊界會沿著邊界滑動，不會被卡住，也不會穿過去。
    /// </summary>
    public sealed class RectWalkableArea : IWalkableArea
    {
        /// <summary>沿著一步的路線檢查時，每次最多前進多少（公尺）。每幀的一步只有 2–3 公分，所以通常只檢查 1–2 次。</summary>
        const float StepLength = 0.02f;
        /// <summary>推出障礙物時，多留的一點距離（公尺），避免剛好停在邊界上。</summary>
        const float PushMargin = 0.002f;

        readonly List<Rect> _areas = new List<Rect>();
        readonly List<Rect> _blockedRects = new List<Rect>();
        readonly List<(Vector2 center, float radius)> _blockedCircles = new List<(Vector2, float)>();

        /// <summary>可以走的長方形（x、y 分別是世界座標的 x、z）。</summary>
        public IReadOnlyList<Rect> Areas => _areas;
        /// <summary>擋路的長方形（x、y 分別是世界座標的 x、z）。</summary>
        public IReadOnlyList<Rect> BlockedRects => _blockedRects;
        public IReadOnlyList<(Vector2 center, float radius)> BlockedCircles => _blockedCircles;

        /// <summary>加一塊可以走的長方形（世界座標的 x、z 範圍）。</summary>
        public RectWalkableArea AddArea(float xMin, float xMax, float zMin, float zMax)
        {
            _areas.Add(MakeRect(xMin, xMax, zMin, zMax));
            return this;
        }

        /// <summary>加一塊可以走的長方形：中心和 x、z 方向的總長。</summary>
        public RectWalkableArea AddAreaCentered(Vector3 center, float sizeX, float sizeZ)
        {
            return AddArea(center.x - sizeX / 2f, center.x + sizeX / 2f, center.z - sizeZ / 2f, center.z + sizeZ / 2f);
        }

        /// <summary>扣掉一塊擋路的長方形（例如長椅、自動販賣機、樓梯開口）。</summary>
        public RectWalkableArea Block(float xMin, float xMax, float zMin, float zMax)
        {
            _blockedRects.Add(MakeRect(xMin, xMax, zMin, zMax));
            return this;
        }

        /// <summary>扣掉一塊擋路的長方形：中心和 x、z 方向的總長。</summary>
        public RectWalkableArea BlockCentered(Vector3 center, float sizeX, float sizeZ)
        {
            return Block(center.x - sizeX / 2f, center.x + sizeX / 2f, center.z - sizeZ / 2f, center.z + sizeZ / 2f);
        }

        /// <summary>扣掉一個擋路的圓（例如柱子；半徑記得加上玩家和柱子之間要留的距離）。</summary>
        public RectWalkableArea BlockCircle(Vector3 center, float radius)
        {
            _blockedCircles.Add((new Vector2(center.x, center.z), Mathf.Max(0f, radius)));
            return this;
        }

        public bool Contains(Vector3 position, float tolerance = 1e-4f)
        {
            var q = new Vector2(position.x, position.z);
            bool inArea = false;
            foreach (Rect a in _areas)
            {
                if (q.x >= a.xMin - tolerance && q.x <= a.xMax + tolerance && q.y >= a.yMin - tolerance && q.y <= a.yMax + tolerance)
                {
                    inArea = true;
                    break;
                }
            }
            if (!inArea) return false;
            foreach (Rect b in _blockedRects)
                if (q.x > b.xMin + tolerance && q.x < b.xMax - tolerance && q.y > b.yMin + tolerance && q.y < b.yMax - tolerance)
                    return false;
            foreach ((Vector2 center, float radius) in _blockedCircles)
            {
                float r = radius - tolerance;
                if (r > 0f && (q - center).sqrMagnitude < r * r) return false;
            }
            return true;
        }

        public Vector3 Clamp(Vector3 position)
        {
            position.y = 0f;
            if (Contains(position)) return position;

            Vector3 best = position;
            float bestDistance = float.PositiveInfinity;
            foreach (Rect a in _areas)
            {
                Vector3 candidate = new Vector3(Mathf.Clamp(position.x, a.xMin, a.xMax), 0f, Mathf.Clamp(position.z, a.yMin, a.yMax));
                candidate = PushOutOfObstacles(candidate, a);
                if (!Contains(candidate)) continue;
                float d = (candidate - position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = candidate;
                }
            }
            if (!float.IsPositiveInfinity(bestDistance)) return best;

            // 每個長方形裡離它最近的點都被擋住（很少見）：退而求其次，找任何一個長方形的中心
            foreach (Rect a in _areas)
            {
                var center = new Vector3(a.center.x, 0f, a.center.y);
                if (Contains(center)) return center;
            }
            return position;
        }

        public Vector3 Clamp(Vector3 from, Vector3 to)
        {
            from.y = 0f;
            to.y = 0f;
            if (!Contains(from)) from = Clamp(from);

            Vector3 delta = to - from;
            if (delta.sqrMagnitude < 1e-12f) return from;

            Vector3 straight = FarthestAlong(from, to);
            if ((straight - to).sqrMagnitude < 1e-10f) return to;

            // 碰到邊界：分別試只沿 x、只沿 z 前進（從起點、從碰到邊界的地方各試一次），取前進最多的
            Vector3 best = straight;
            float bestProgress = Vector3.Dot(straight - from, delta);
            Vector3 remaining = to - straight;
            // 碰到圓形的柱子：沿著圓的切線滑過去（正面撞上時切線方向沒有分量，就停在柱子前面）
            Vector3 alongPillar = straight + TangentAlongBlockingCircle(straight, remaining);
            Vector3[] starts = { from, from, straight, straight, straight };
            Vector3[] targets =
            {
                from + new Vector3(delta.x, 0f, 0f),
                from + new Vector3(0f, 0f, delta.z),
                straight + new Vector3(remaining.x, 0f, 0f),
                straight + new Vector3(0f, 0f, remaining.z),
                alongPillar,
            };
            for (int i = 0; i < starts.Length; i++)
            {
                Vector3 candidate = FarthestAlong(starts[i], targets[i]);
                float progress = Vector3.Dot(candidate - from, delta);
                if (progress > bestProgress + 1e-7f)
                {
                    bestProgress = progress;
                    best = candidate;
                }
            }
            return best;
        }

        /// <summary>p 貼著某個圓形障礙物時，remaining 沿著那個圓的切線的分量；沒有貼著圓就回傳零。</summary>
        Vector3 TangentAlongBlockingCircle(Vector3 p, Vector3 remaining)
        {
            var q = new Vector2(p.x, p.z);
            foreach ((Vector2 center, float radius) in _blockedCircles)
            {
                Vector2 offset = q - center;
                if (offset.sqrMagnitude > (radius + 0.01f) * (radius + 0.01f) || offset.sqrMagnitude < 1e-10f) continue;
                Vector2 normal = offset.normalized;
                var r = new Vector2(remaining.x, remaining.z);
                Vector2 tangential = r - normal * Vector2.Dot(r, normal);
                return new Vector3(tangential.x, 0f, tangential.y);
            }
            return Vector3.zero;
        }

        /// <summary>從 from（在範圍內）沿直線走向 to，在離開範圍之前能走到的最遠點。</summary>
        Vector3 FarthestAlong(Vector3 from, Vector3 to)
        {
            float length = (to - from).magnitude;
            if (length < 1e-6f) return from;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / StepLength));
            float lastInside = 0f;
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                if (Contains(Vector3.Lerp(from, to, t)))
                {
                    lastInside = t;
                    continue;
                }
                float lo = lastInside;
                float hi = t;
                for (int k = 0; k < 14; k++)
                {
                    float mid = (lo + hi) / 2f;
                    if (Contains(Vector3.Lerp(from, to, mid))) lo = mid;
                    else hi = mid;
                }
                return Vector3.Lerp(from, to, lo);
            }
            return to;
        }

        /// <summary>把一個點推出它所在的障礙物（推到最近的邊），推完仍限制在 area 裡。</summary>
        Vector3 PushOutOfObstacles(Vector3 p, Rect area)
        {
            for (int iteration = 0; iteration < 4; iteration++)
            {
                bool moved = false;
                var q = new Vector2(p.x, p.z);
                foreach (Rect b in _blockedRects)
                {
                    if (!(q.x > b.xMin && q.x < b.xMax && q.y > b.yMin && q.y < b.yMax)) continue;
                    float left = q.x - b.xMin, right = b.xMax - q.x, down = q.y - b.yMin, up = b.yMax - q.y;
                    float m = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                    if (m == left) q.x = b.xMin - PushMargin;
                    else if (m == right) q.x = b.xMax + PushMargin;
                    else if (m == down) q.y = b.yMin - PushMargin;
                    else q.y = b.yMax + PushMargin;
                    moved = true;
                }
                foreach ((Vector2 center, float radius) in _blockedCircles)
                {
                    Vector2 offset = q - center;
                    if (offset.sqrMagnitude >= radius * radius) continue;
                    Vector2 dir = offset.sqrMagnitude > 1e-10f ? offset.normalized : Vector2.right;
                    q = center + dir * (radius + PushMargin);
                    moved = true;
                }
                q.x = Mathf.Clamp(q.x, area.xMin, area.xMax);
                q.y = Mathf.Clamp(q.y, area.yMin, area.yMax);
                p = new Vector3(q.x, 0f, q.y);
                if (!moved) break;
            }
            return p;
        }

        static Rect MakeRect(float xMin, float xMax, float zMin, float zMax)
        {
            if (xMax < xMin) (xMin, xMax) = (xMax, xMin);
            if (zMax < zMin) (zMin, zMax) = (zMax, zMin);
            return Rect.MinMaxRect(xMin, zMin, xMax, zMax);
        }
    }
}
