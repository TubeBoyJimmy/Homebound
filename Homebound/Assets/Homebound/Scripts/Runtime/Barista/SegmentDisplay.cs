using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 七段數字顯示（電子秤的克數、碼表）：每一位數是七條小亮條，不用字型——照「場景裡不放文字」的做法，
    /// 也不會像一般的 3D 文字那樣穿過前面的東西顯示出來。能顯示 0–9、小數點、負號、冒號、空白。
    /// 內容變了才重建網格（一個顯示器一個網格、一個材質）。
    /// </summary>
    public sealed class SegmentDisplay : MonoBehaviour
    {
        // 七段：a 上、b 右上、c 右下、d 下、e 左下、f 左上、g 中
        static readonly Dictionary<char, int> Glyphs = new Dictionary<char, int>
        {
            ['0'] = 0b0111111, ['1'] = 0b0000110, ['2'] = 0b1011011, ['3'] = 0b1001111, ['4'] = 0b1100110,
            ['5'] = 0b1101101, ['6'] = 0b1111101, ['7'] = 0b0000111, ['8'] = 0b1111111, ['9'] = 0b1101111,
            ['-'] = 0b1000000, [' '] = 0,
        };

        Mesh _mesh;
        Material _material;
        bool _ownsMaterial;
        float _digitHeight = 0.02f;
        string _text;

        public string Text => _text;

        /// <summary>digitHeight 是一位數的高度（公尺）；數字畫在這個物件的 XY 平面上、面向 −Z（從 −Z 那一側看是正的）。</summary>
        public void Setup(float digitHeight, Color color, Material shared = null)
        {
            _digitHeight = digitHeight;
            _mesh = new Mesh { name = "SegmentDisplay" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var meshRenderer = gameObject.AddComponent<MeshRenderer>();
            if (shared != null)
            {
                _material = shared;
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                _material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { name = "SegmentDisplay" };
                _material.SetColor("_BaseColor", color);
                _material.color = color;
                _ownsMaterial = true;
            }
            meshRenderer.sharedMaterial = _material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        /// <summary>顯示數字，例如 Show(36.4f, 1) → 「36.4」。</summary>
        public void Show(float value, int decimals)
        {
            Show(value.ToString(decimals <= 0 ? "0" : "0." + new string('0', decimals), System.Globalization.CultureInfo.InvariantCulture));
        }

        public void Show(string text)
        {
            text ??= string.Empty;
            if (text == _text || _mesh == null) return;
            _text = text;
            Rebuild();
        }

        void Rebuild()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float h = _digitHeight;
            float w = h * 0.5f;
            float t = h * 0.12f;
            float advance = w + h * 0.22f;
            // 先算總寬，置中
            float total = 0f;
            foreach (char c in _text) total += c == '.' || c == ':' ? t * 2.2f : advance;
            float x = -total / 2f;
            foreach (char c in _text)
            {
                if (c == '.')
                {
                    Quad(vertices, triangles, x + t * 0.6f, 0f, t, t);
                    x += t * 2.2f;
                    continue;
                }
                if (c == ':')
                {
                    Quad(vertices, triangles, x + t * 0.6f, h * 0.25f, t, t);
                    Quad(vertices, triangles, x + t * 0.6f, h * 0.65f, t, t);
                    x += t * 2.2f;
                    continue;
                }
                int mask = Glyphs.TryGetValue(c, out int found) ? found : 0;
                if ((mask & 1) != 0) Quad(vertices, triangles, x + t, h - t, w - 2f * t, t);              // a
                if ((mask & 2) != 0) Quad(vertices, triangles, x + w - t, h / 2f, t, h / 2f - t);         // b
                if ((mask & 4) != 0) Quad(vertices, triangles, x + w - t, t, t, h / 2f - t);              // c
                if ((mask & 8) != 0) Quad(vertices, triangles, x + t, 0f, w - 2f * t, t);                 // d
                if ((mask & 16) != 0) Quad(vertices, triangles, x, t, t, h / 2f - t);                     // e
                if ((mask & 32) != 0) Quad(vertices, triangles, x, h / 2f, t, h / 2f - t);                // f
                if ((mask & 64) != 0) Quad(vertices, triangles, x + t, h / 2f - t / 2f, w - 2f * t, t);   // g
                x += advance;
            }
            _mesh.Clear();
            _mesh.SetVertices(vertices);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
        }

        /// <summary>一個長方形（左下角 x、y，寬、高），面向 −Z。</summary>
        static void Quad(List<Vector3> vertices, List<int> triangles, float x, float y, float width, float height)
        {
            int i = vertices.Count;
            vertices.Add(new Vector3(x, y, 0f));
            vertices.Add(new Vector3(x, y + height, 0f));
            vertices.Add(new Vector3(x + width, y + height, 0f));
            vertices.Add(new Vector3(x + width, y, 0f));
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_ownsMaterial && _material != null) Destroy(_material);
        }
    }
}
