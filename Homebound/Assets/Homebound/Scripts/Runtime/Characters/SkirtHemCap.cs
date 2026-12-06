using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 裙襬封口（R16，公共場合的端莊模式，2026-12-06）：用一片深色、兩面都畫的薄片把裙子下襬的開口封起來（略往內縮），
    /// 從下面往上看只看得到深色（像裙子內側的陰影），看不到裙子裡面。
    /// <list type="bullet">
    /// <item>為什麼要有它：VR 可以蹲低、趴下，從低角度往上看；坐下、站起的途中大腿抬 30–55 度時，原本的深色布料還沒出現
    /// （它在 62 度以下會從窄裙正面穿出來）。2026-12-06 的低角度逐幀檢查（AgentScripts/LowAngleModestyProbe.cs）在這些角度看得到。</item>
    /// <item>怎麼做：一開始從裙子的網格找出最低的那一圈邊界（下襬），每一幀用目前的骨頭（含裙子的彈簧骨頭）算出那一圈現在的位置，
    /// 以中心點做成扇形的薄片。只算那一圈的頂點（約一百個），不重算整個身體。</item>
    /// <item>排在 UniVRM（執行順序 11000，套用姿勢和彈簧骨頭）之後算，才跟得上裙子的擺動。</item>
    /// <item>封口的邊緣（往內縮、往腰抬高的那一圈）再用一圈帶子接回真正的下襬，中間沒有縫（2026-12-06：只有內縮時，貼地往上看還漏 1–2 個像素）。</item>
    /// <item>掛在她身上（頂點用她的座標系）：她不在場（物件停用）時一起消失。端莊模式關掉時（你的 Private 地點）不顯示。</item>
    /// <item>下襬的中心和平均半徑也給她的身體形狀用（<see cref="CharacterBodyVolume"/> 的裙子那一段：VR 的變黑保護、R13 碰到裙子）。</item>
    /// </list>
    /// 換模型時要重跑低角度檢查：找裙子用的是材質名稱（含 Bottoms 或 Skirt）。
    /// </summary>
    [DefaultExecutionOrder(12000)]
    public sealed class SkirtHemCap : MonoBehaviour
    {
        /// <summary>封口往裙子中心縮的比例（留在裙子裡面，不會從裙襬露出來）。</summary>
        public const float Inset = 0.005f;
        /// <summary>封口往腰的方向抬高的距離（公尺）。</summary>
        public const float Raise = 0.01f;
        static readonly Color ShadeColor = new Color(0.05f, 0.05f, 0.06f);

        CharacterBody _body;
        Transform _hips;
        Transform[] _bones;
        Matrix4x4[] _bindposes;
        // 下襬那一圈：每個點的模型座標和骨頭權重
        Vector3[] _loopVertices;
        BoneWeight[] _loopWeights;
        Vector3[] _skinned;
        Vector3[] _capVertices;
        Mesh _capMesh;
        GameObject _cap;
        static Material s_Material;

        /// <summary>下襬那一圈有幾個點（0 代表沒找到裙子，沒有封口）。</summary>
        public int LoopCount => _loopVertices != null ? _loopVertices.Length : 0;
        /// <summary>封口現在有沒有顯示。</summary>
        public bool Visible => _cap != null && _cap.activeInHierarchy;
        /// <summary>封口的網格（測試、檢查用；頂點是她的座標系）。</summary>
        public Mesh CapMesh => _capMesh;
        /// <summary>算過下襬的位置了沒（<see cref="HemCentre"/>、<see cref="HemRadius"/> 有值）。</summary>
        public bool HasShape { get; private set; }
        /// <summary>下襬那一圈的中心（世界座標，每一幀更新；端莊模式關掉時也照樣算）。</summary>
        public Vector3 HemCentre { get; private set; }
        /// <summary>下襬那一圈到中心的平均距離（公尺）。</summary>
        public float HemRadius { get; private set; }

        /// <summary>在角色身上找裙子；找到就加上封口並回傳，找不到回傳 null（並在 Console 說明）。</summary>
        public static SkirtHemCap TryAttach(GameObject character, CharacterBody body, Animator animator)
        {
            foreach (SkinnedMeshRenderer renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name : string.Empty;
                    if (name.IndexOf("Bottoms", System.StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("Skirt", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Mesh mesh = renderer.sharedMesh;
                    if (mesh == null || !mesh.isReadable || i >= mesh.subMeshCount)
                    {
                        Debug.LogWarning($"[R16] {character.name}：找到裙子（{name}）但網格不能讀，沒有裙襬封口");
                        return null;
                    }
                    var cap = character.AddComponent<SkirtHemCap>();
                    if (cap.Init(body, animator, renderer, mesh, i)) return cap;
                    Destroy(cap);
                    Debug.LogWarning($"[R16] {character.name}：裙子（{name}）找不到下襬的邊界，沒有裙襬封口");
                    return null;
                }
            }
            Debug.LogWarning($"[R16] {character.name}：找不到裙子的材質（名稱含 Bottoms 或 Skirt），沒有裙襬封口；換了服裝要重跑低角度檢查");
            return null;
        }

        bool Init(CharacterBody body, Animator animator, SkinnedMeshRenderer renderer, Mesh mesh, int submesh)
        {
            _body = body;
            _hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            _bones = renderer.bones;
            _bindposes = mesh.bindposes;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            if (_bones == null || _bones.Length == 0 || weights == null || weights.Length != vertices.Length) return false;
            List<int> loop = FindLowestBoundaryLoop(vertices, mesh.GetTriangles(submesh));
            if (loop == null || loop.Count < 8) return false;
            _loopVertices = loop.Select(i => vertices[i]).ToArray();
            _loopWeights = loop.Select(i => weights[i]).ToArray();
            _skinned = new Vector3[loop.Count];
            // 頂點：0 是中心；1..n 是封口的邊緣（往內縮、往腰抬高）；n+1..2n 是真正的下襬（接縫的帶子）
            int n = loop.Count;
            _capVertices = new Vector3[1 + n * 2];
            var triangles = new int[n * 3 + n * 6];
            for (int k = 0; k < n; k++)
            {
                int rim = 1 + k, rimNext = 1 + (k + 1) % n;
                int hem = 1 + n + k, hemNext = 1 + n + (k + 1) % n;
                triangles[k * 3] = 0;
                triangles[k * 3 + 1] = rim;
                triangles[k * 3 + 2] = rimNext;
                int s = n * 3 + k * 6;
                triangles[s] = rim;
                triangles[s + 1] = hem;
                triangles[s + 2] = hemNext;
                triangles[s + 3] = rim;
                triangles[s + 4] = hemNext;
                triangles[s + 5] = rimNext;
            }
            _capMesh = new Mesh { name = "SkirtHemCap" };
            _capMesh.MarkDynamic();
            _capMesh.vertices = _capVertices;
            _capMesh.triangles = triangles;
            _cap = new GameObject("SkirtHemCap");
            // 掛在她身上（頂點用她的座標系）：她不在場、物件停用時一起消失
            _cap.transform.SetParent(transform, false);
            _cap.AddComponent<MeshFilter>().sharedMesh = _capMesh;
            var meshRenderer = _cap.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = CapMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            _cap.SetActive(false);
            return true;
        }

        static Material CapMaterial
        {
            get
            {
                if (s_Material == null)
                {
                    s_Material = new Material(Locations.CarMeshes.DefaultMaterial) { name = "SkirtHemCap" };
                    s_Material.SetColor("_BaseColor", ShadeColor);
                    s_Material.SetFloat("_Smoothness", 0.05f);
                    s_Material.SetFloat("_Cull", (float)CullMode.Off);
                }
                return s_Material;
            }
        }

        /// <summary>
        /// 裙子的網格裡最低的那一圈邊界（只被一個三角形用到的邊）。UV 接縫會把同一個位置拆成好幾個頂點，先依位置合併（0.1 mm）再找邊界。
        /// 回傳那一圈依序的頂點編號（每個位置挑一個原本的頂點）。
        /// </summary>
        static List<int> FindLowestBoundaryLoop(Vector3[] vertices, int[] triangles)
        {
            var weldOf = new Dictionary<int, int>();
            var keyToWeld = new Dictionary<Vector3Int, int>();
            var representative = new List<int>();
            int Weld(int i)
            {
                if (weldOf.TryGetValue(i, out int w)) return w;
                Vector3Int key = Vector3Int.RoundToInt(vertices[i] * 10000f);
                if (!keyToWeld.TryGetValue(key, out w))
                {
                    w = representative.Count;
                    keyToWeld[key] = w;
                    representative.Add(i);
                }
                weldOf[i] = w;
                return w;
            }
            var edgeCount = new Dictionary<(int, int), int>();
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = Weld(triangles[t]), b = Weld(triangles[t + 1]), c = Weld(triangles[t + 2]);
                AddEdge(edgeCount, a, b);
                AddEdge(edgeCount, b, c);
                AddEdge(edgeCount, c, a);
            }
            var neighbours = new Dictionary<int, List<int>>();
            foreach (var kv in edgeCount)
            {
                if (kv.Value != 1) continue;
                (int a, int b) = kv.Key;
                if (!neighbours.TryGetValue(a, out var la)) neighbours[a] = la = new List<int>();
                if (!neighbours.TryGetValue(b, out var lb)) neighbours[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            var visited = new HashSet<int>();
            List<int> best = null;
            float bestHeight = float.MaxValue;
            foreach (int start in neighbours.Keys)
            {
                if (visited.Contains(start)) continue;
                var loop = new List<int>();
                int previous = -1, current = start;
                while (current >= 0 && visited.Add(current))
                {
                    loop.Add(current);
                    int next = -1;
                    foreach (int n in neighbours[current])
                        if (n != previous && !visited.Contains(n)) { next = n; break; }
                    previous = current;
                    current = next;
                }
                if (loop.Count < 8) continue;
                float height = loop.Average(w => vertices[representative[w]].y);
                if (height < bestHeight)
                {
                    bestHeight = height;
                    best = loop;
                }
            }
            return best?.Select(w => representative[w]).ToList();
        }

        static void AddEdge(Dictionary<(int, int), int> edges, int a, int b)
        {
            if (a == b) return;
            var key = a < b ? (a, b) : (b, a);
            edges.TryGetValue(key, out int n);
            edges[key] = n + 1;
        }

        void LateUpdate()
        {
            if (_loopVertices == null) return;
            bool show = _body != null && _body.PublicModesty;
            if (_cap != null && _cap.activeSelf != show) _cap.SetActive(show);
            // 下襬的位置每一幀都算（身體形狀要用）；網格只在顯示時更新
            Rebuild(show);
        }

        void OnDestroy()
        {
            if (_cap != null) Destroy(_cap);
            if (_capMesh != null) Destroy(_capMesh);
        }

        /// <summary>
        /// 照目前的骨頭算出下襬那一圈的位置（更新 <see cref="HemCentre"/>、<see cref="HemRadius"/>）；
        /// updateMesh 時做成往內縮、往腰抬高一點的扇形薄片，再用一圈帶子接回真正的下襬。頂點用她的座標系。
        /// </summary>
        public void Rebuild(bool updateMesh = true)
        {
            Vector3 centre = Vector3.zero;
            for (int k = 0; k < _loopVertices.Length; k++)
            {
                _skinned[k] = Skin(_loopVertices[k], _loopWeights[k]);
                centre += _skinned[k];
            }
            centre /= _loopVertices.Length;
            float radius = 0f;
            for (int k = 0; k < _skinned.Length; k++) radius += Vector3.Distance(_skinned[k], centre);
            HemCentre = centre;
            HemRadius = radius / _skinned.Length;
            HasShape = true;
            if (!updateMesh) return;
            Vector3 up = _hips != null ? (_hips.position - centre) : Vector3.up;
            up = up.sqrMagnitude > 1e-6f ? up.normalized : Vector3.up;
            Vector3 lift = up * Raise;
            int n = _skinned.Length;
            Transform root = transform;
            _capVertices[0] = root.InverseTransformPoint(centre + lift);
            for (int k = 0; k < n; k++)
            {
                _capVertices[1 + k] = root.InverseTransformPoint(Vector3.Lerp(_skinned[k], centre, Inset) + lift);
                _capVertices[1 + n + k] = root.InverseTransformPoint(_skinned[k]);
            }
            _capMesh.vertices = _capVertices;
            _capMesh.RecalculateNormals();
            _capMesh.RecalculateBounds();
        }

        Vector3 Skin(Vector3 v, BoneWeight w)
        {
            Vector3 p = Vector3.zero;
            if (w.weight0 > 0f) p += Bone(w.boneIndex0).MultiplyPoint3x4(v) * w.weight0;
            if (w.weight1 > 0f) p += Bone(w.boneIndex1).MultiplyPoint3x4(v) * w.weight1;
            if (w.weight2 > 0f) p += Bone(w.boneIndex2).MultiplyPoint3x4(v) * w.weight2;
            if (w.weight3 > 0f) p += Bone(w.boneIndex3).MultiplyPoint3x4(v) * w.weight3;
            return p;
        }

        Matrix4x4 Bone(int index)
        {
            Transform bone = index >= 0 && index < _bones.Length ? _bones[index] : null;
            return bone != null ? bone.localToWorldMatrix * _bindposes[index] : Matrix4x4.identity;
        }
    }
}
