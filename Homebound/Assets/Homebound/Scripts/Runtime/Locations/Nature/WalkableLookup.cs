using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// <see cref="RectWalkableArea.Contains"/>（固定一個邊距）的快速版，結果完全相同：種樹時每張葉片卡片的四個角都要問一次
    /// 「這裡是不是可走範圍（往外加邊距）」，一個地點幾萬次。先把長方形、圓照 1 公尺的格子分好，每次只看那一格裡的幾個。
    /// 不是 <see cref="RectWalkableArea"/> 的可走範圍就直接問它（<see cref="For"/>）。
    /// </summary>
    public sealed class WalkableLookup
    {
        const float Bucket = 1f;

        readonly float _tolerance;
        readonly float _x0, _z0;
        readonly int _nx, _nz;
        readonly Rect[] _areas;
        readonly Rect[] _blocked;
        readonly (Vector2 center, float radius)[] _circles;
        readonly int[][] _areaIndex;
        readonly int[][] _blockedIndex;
        readonly int[][] _circleIndex;

        public WalkableLookup(RectWalkableArea area, float tolerance)
        {
            _tolerance = tolerance;
            _areas = ToArray(area.Areas);
            _blocked = ToArray(area.BlockedRects);
            _circles = new (Vector2, float)[area.BlockedCircles.Count];
            for (int i = 0; i < _circles.Length; i++) _circles[i] = area.BlockedCircles[i];

            // 格子蓋住所有（往外加邊距的）可走長方形；格子外面一定不在可走範圍裡
            float xMin = float.PositiveInfinity, xMax = float.NegativeInfinity, zMin = float.PositiveInfinity, zMax = float.NegativeInfinity;
            foreach (Rect a in _areas)
            {
                xMin = Mathf.Min(xMin, a.xMin - tolerance);
                xMax = Mathf.Max(xMax, a.xMax + tolerance);
                zMin = Mathf.Min(zMin, a.yMin - tolerance);
                zMax = Mathf.Max(zMax, a.yMax + tolerance);
            }
            if (_areas.Length == 0)
            {
                xMin = xMax = zMin = zMax = 0f;
            }
            _x0 = xMin - Bucket;
            _z0 = zMin - Bucket;
            _nx = Mathf.Max(1, Mathf.CeilToInt((xMax - _x0) / Bucket) + 2);
            _nz = Mathf.Max(1, Mathf.CeilToInt((zMax - _z0) / Bucket) + 2);

            var areaLists = NewLists();
            var blockedLists = NewLists();
            var circleLists = NewLists();
            for (int i = 0; i < _areas.Length; i++)
            {
                Rect a = _areas[i];
                Add(areaLists, i, a.xMin - tolerance, a.xMax + tolerance, a.yMin - tolerance, a.yMax + tolerance);
            }
            for (int i = 0; i < _blocked.Length; i++)
            {
                Rect b = _blocked[i];
                Add(blockedLists, i, b.xMin + tolerance, b.xMax - tolerance, b.yMin + tolerance, b.yMax - tolerance);
            }
            for (int i = 0; i < _circles.Length; i++)
            {
                float r = _circles[i].radius - tolerance;
                if (r <= 0f) continue;
                Vector2 c = _circles[i].center;
                Add(circleLists, i, c.x - r, c.x + r, c.y - r, c.y + r);
            }
            _areaIndex = Freeze(areaLists);
            _blockedIndex = Freeze(blockedLists);
            _circleIndex = Freeze(circleLists);
        }

        /// <summary>可走範圍（往外加 tolerance）的判斷：RectWalkableArea 用快速版，其他的直接問它。</summary>
        public static System.Func<Vector3, bool> For(IWalkableArea walkable, float tolerance)
        {
            if (walkable == null) return p => false;
            if (walkable is RectWalkableArea rect)
            {
                var lookup = new WalkableLookup(rect, tolerance);
                return p => lookup.Contains(p.x, p.z);
            }
            return p => walkable.Contains(new Vector3(p.x, 0f, p.z), tolerance);
        }

        /// <summary>同 <see cref="RectWalkableArea.Contains"/>(new Vector3(x, 0, z), tolerance)。</summary>
        public bool Contains(float x, float z)
        {
            int bx = Mathf.FloorToInt((x - _x0) / Bucket), bz = Mathf.FloorToInt((z - _z0) / Bucket);
            if (bx < 0 || bz < 0 || bx >= _nx || bz >= _nz) return false;
            int cell = bz * _nx + bx;
            float t = _tolerance;
            bool inArea = false;
            foreach (int i in _areaIndex[cell])
            {
                Rect a = _areas[i];
                if (x >= a.xMin - t && x <= a.xMax + t && z >= a.yMin - t && z <= a.yMax + t)
                {
                    inArea = true;
                    break;
                }
            }
            if (!inArea) return false;
            foreach (int i in _blockedIndex[cell])
            {
                Rect b = _blocked[i];
                if (x > b.xMin + t && x < b.xMax - t && z > b.yMin + t && z < b.yMax - t) return false;
            }
            foreach (int i in _circleIndex[cell])
            {
                float r = _circles[i].radius - t;
                float dx = x - _circles[i].center.x, dz = z - _circles[i].center.y;
                if (r > 0f && dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }

        static Rect[] ToArray(IReadOnlyList<Rect> list)
        {
            var array = new Rect[list.Count];
            for (int i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
        }

        List<int>[] NewLists()
        {
            var lists = new List<int>[_nx * _nz];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
            return lists;
        }

        /// <summary>把第 index 個形狀（範圍 x0–x1、z0–z1）放進它碰到的每一格（邊上的格子也放，寧可多放）。</summary>
        void Add(List<int>[] lists, int index, float x0, float x1, float z0, float z1)
        {
            if (x1 < x0 || z1 < z0) return;
            int bx0 = Mathf.Clamp(Mathf.FloorToInt((x0 - _x0) / Bucket) - 1, 0, _nx - 1);
            int bx1 = Mathf.Clamp(Mathf.FloorToInt((x1 - _x0) / Bucket) + 1, 0, _nx - 1);
            int bz0 = Mathf.Clamp(Mathf.FloorToInt((z0 - _z0) / Bucket) - 1, 0, _nz - 1);
            int bz1 = Mathf.Clamp(Mathf.FloorToInt((z1 - _z0) / Bucket) + 1, 0, _nz - 1);
            for (int bz = bz0; bz <= bz1; bz++)
                for (int bx = bx0; bx <= bx1; bx++)
                    lists[bz * _nx + bx].Add(index);
        }

        static int[][] Freeze(List<int>[] lists)
        {
            var result = new int[lists.Length][];
            for (int i = 0; i < lists.Length; i++) result[i] = lists[i].ToArray();
            return result;
        }
    }
}
