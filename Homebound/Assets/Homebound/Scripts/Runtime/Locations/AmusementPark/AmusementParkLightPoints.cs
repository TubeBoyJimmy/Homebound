using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 收集燈點（<c>Homebound/Amusement Lights</c> 著色器）：燈串的燈泡、觀覽車的輪廓燈、路燈、城市的窗。
    /// 每一盞燈是四個頂點（位置都是燈的中心，uv 是方塊的角；著色器把它轉成朝鏡頭的小圓點），一組燈合成一個網格、一個 Renderer。
    /// <list type="bullet">
    /// <item>threshold：開燈的門檻（0 = 一直亮著；0–1 = 城市的燈，開燈的比例跨過它才慢慢亮起來）。</item>
    /// <item>radius：燈的半徑（公尺）。遠處的燈著色器會放大到至少一兩個像素，再照面積調暗。</item>
    /// <item>intensity：亮度（線性，乘上顏色）；wave：亮度慢慢起伏的幅度（0 = 不起伏）。</item>
    /// </list>
    /// </summary>
    public sealed class AmusementParkLightPoints
    {
        readonly List<Vector3> _positions = new List<Vector3>();
        readonly List<Vector2> _corners = new List<Vector2>();
        readonly List<Vector4> _params = new List<Vector4>();
        readonly List<Vector2> _intensity = new List<Vector2>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();
        float _maxRadius;

        public int Count => _positions.Count / 4;

        static readonly Vector2[] Corners = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };

        public void Add(Vector3 position, Color color, float radius, float intensity, float threshold = 0f, float phase = 0f, float wave = 0f) =>
            Add(position, color, radius, intensity, threshold, phase, wave, false);

        /// <summary>
        /// 平放在地上的一圈光暈（路燈照在地上的那一圈；半徑幾公尺、很淡）：從觀覽車上往下看，園區的步道才看得出來。
        /// 放在地面上一點點（避免和地面重疊閃爍）。
        /// </summary>
        public void AddPool(Vector3 groundPoint, Color color, float radius, float intensity, float threshold = 0f) =>
            Add(groundPoint + Vector3.up * 0.03f, color, radius, intensity, threshold, 0f, 0f, true);

        void Add(Vector3 position, Color color, float radius, float intensity, float threshold, float phase, float wave, bool flat)
        {
            int start = _positions.Count;
            var p = new Vector4(threshold, radius, phase, wave);
            for (int k = 0; k < 4; k++)
            {
                _positions.Add(position);
                _corners.Add(Corners[k]);
                _params.Add(p);
                _intensity.Add(new Vector2(intensity, flat ? 1f : 0f));
                _colors.Add(color);
            }
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 1);
            _triangles.Add(start);
            _triangles.Add(start + 3);
            _triangles.Add(start + 2);
            _maxRadius = Mathf.Max(_maxRadius, radius);
        }

        /// <summary>
        /// 一串燈泡：從 a 到 b、中間往下垂 sag 公尺（拋物線近似懸鏈線），每 spacing 公尺一顆（兩端各留半個間隔）。
        /// </summary>
        public int AddString(Vector3 a, Vector3 b, float sag, float spacing, Color color, float radius, float intensity, float wave = 0f, float phase = 0f)
        {
            float length = Vector3.Distance(a, b);
            int count = Mathf.Max(1, Mathf.FloorToInt(length / spacing));
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                Add(p, color, radius, intensity, 0f, phase + i * 0.037f, wave);
            }
            return count;
        }

        /// <summary>
        /// 建成網格（加進 generated）。燈點的實際位置是在著色器裡往外擴的：邊界框往外加 maxDrawRadius 公尺（遠處的燈會放大到幾公尺），
        /// 才不會在畫面邊緣被提早剔除。
        /// </summary>
        public Mesh Build(string name, List<Object> generated, float maxDrawRadius = 4f)
        {
            var mesh = new Mesh { name = name };
            if (_positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_positions);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _corners);
            mesh.SetUVs(1, _params);
            mesh.SetUVs(2, _intensity);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(2f * (Mathf.Max(_maxRadius, 0f) + maxDrawRadius));
            mesh.bounds = bounds;
            generated?.Add(mesh);
            return mesh;
        }
    }
}
