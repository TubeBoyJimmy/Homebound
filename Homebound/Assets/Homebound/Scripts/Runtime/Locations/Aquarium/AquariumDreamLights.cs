using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 夢幻感的光（第二版，2026-12-09）：全部是加亮的面片（水的光的著色器 <see cref="AquariumMaterials.GlowShaderName"/>），
    /// 每一種一個 Renderer、一次繪製，不投影子、不用即時燈、不用後製。會動的部分都在著色器裡用游動的時間算，都很慢（週期 10 秒以上），不閃。
    /// <list type="bullet">
    /// <item>天花板的水波光：天花板上會流動的水紋光（和地上的水波光同一個圖樣），越靠水槽越亮。</item>
    /// <item>牆上的水波光：東西兩面牆靠水槽那一段（水槽的光照不到的地方），一樣的水紋，越靠水槽越亮、上下淡掉。</item>
    /// <item>漂浮的光點：展示廳的空氣裡、水槽的水裡很淡、很慢的小光點（水裡的慢慢往上飄）。離約會座位上的眼睛至少
    /// <see cref="MoteClearanceFromSeatedEyes"/> 公尺（VR 裡光點貼在眼前會不舒服）。</item>
    /// <item>窗口落下的光柱：從大水槽的窗口上半斜斜落到觀眾席前面的幾道柔和的光（錐體，正面看最亮、邊緣淡掉，不是真的體積光）。
    /// 避開約會長椅往前看的正中間。</item>
    /// </list>
    /// 網格、材質都登記到 OwnedAssets。
    /// </summary>
    public static class AquariumDreamLights
    {
        public const string GroupName = "DreamLights";
        public const string CeilingRipplesName = "天花板的水波光";
        public const string WallRipplesName = "牆上的水波光";
        public const string MotesName = "漂浮的光點";
        public const string BeamsName = "窗口落下的光柱";

        /// <summary>光點的數量：展示廳的空氣裡、水槽的水裡。</summary>
        public const int HallMoteCount = 48;
        public const int TankMoteCount = 64;
        /// <summary>光點（含飄動的範圍）離約會座位上的眼睛至少多遠（公尺）。</summary>
        public const float MoteClearanceFromSeatedEyes = 0.9f;
        /// <summary>光點飄動的範圍（公尺，同材質的 _Sway）。</summary>
        public const float MoteSway = 0.30f;
        /// <summary>天花板的水波光從哪裡開始（z，往水槽越來越亮）。</summary>
        public const float CeilingRipplesFromZ = 2.8f;
        /// <summary>牆上的水波光從哪裡開始（z；牆面水槽在 z 2.2–3.8，避開它）。</summary>
        public const float WallRipplesFromZ = 4.5f;

        /// <summary>光柱：窗口那一端的中心（在壓克力前面一點）、落地那一端的中心、兩端的半徑、相位。</summary>
        public static readonly (Vector3 Top, Vector3 Bottom, float TopRadius, float BottomRadius, float Phase)[] Beams =
        {
            (new Vector3(-3.05f, 3.55f, S.Depth - 0.05f), new Vector3(-2.55f, 0.02f, 6.95f), 0.28f, 0.80f, 0.0f),
            (new Vector3(-1.25f, 3.70f, S.Depth - 0.05f), new Vector3(-1.55f, 0.02f, 7.35f), 0.24f, 0.70f, 2.1f),
            (new Vector3(2.70f, 3.60f, S.Depth - 0.05f), new Vector3(2.25f, 0.02f, 7.05f), 0.30f, 0.85f, 4.0f),
        };

        const int Seed = 20261209;
        const int BeamSegments = 16;

        public static Transform Build(Transform root, ApartmentOwnedAssets owned, AquariumMaterials m)
        {
            Transform group = ApartmentParts.Group(root, GroupName);
            var random = new System.Random(Seed);
            Add(group, CeilingRipplesName, owned.Add(CeilingRipples()), m.CeilingCaustics);
            Add(group, WallRipplesName, owned.Add(WallRipples()), m.WallCaustics);
            Add(group, MotesName, owned.Add(Motes(random)), m.Motes);
            Add(group, BeamsName, owned.Add(BeamMesh()), m.HallBeams);
            return group;
        }

        static void Add(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
        }

        /// <summary>天花板的水波光：一片朝下的面，uv.y 從廳裡（0）到水槽（1）、uv.x 從西到東（兩側淡掉）。</summary>
        static Mesh CeilingRipples()
        {
            var d = new AquariumMeshData();
            float y = S.CeilingHeight - 0.006f;
            float x0 = -S.HalfWidth + 0.3f, x1 = S.HalfWidth - 0.3f;
            float z0 = CeilingRipplesFromZ, z1 = S.Depth - 0.03f;
            d.Add(new Vector3(x0, y, z0), Vector3.down, Color.white, new Vector2(0f, 0f));
            d.Add(new Vector3(x1, y, z0), Vector3.down, Color.white, new Vector2(1f, 0f));
            d.Add(new Vector3(x1, y, z1), Vector3.down, Color.white, new Vector2(1f, 1f));
            d.Add(new Vector3(x0, y, z1), Vector3.down, Color.white, new Vector2(0f, 1f));
            d.Triangle(0, 2, 3);
            d.Triangle(0, 1, 2);
            return d.Build("AquariumCeilingRipples");
        }

        /// <summary>
        /// 牆上的水波光：東西兩面牆各一片（離牆面 1.5 公分，解說牌、水母圓柱水槽在它前面），法線朝廳內。
        /// uv.y 從廳裡（0）到水槽（1）、uv.x 從下（0）到上（1）（上下淡掉）。
        /// </summary>
        static Mesh WallRipples()
        {
            var d = new AquariumMeshData();
            const float y0 = 0.25f, y1 = S.CeilingHeight - 0.25f;
            float z0 = WallRipplesFromZ, z1 = S.Depth - 0.03f;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (S.HalfWidth - 0.015f);
                var normal = new Vector3(-side, 0f, 0f);
                int a = d.Add(new Vector3(x, y0, z0), normal, Color.white, new Vector2(0f, 0f));
                int b = d.Add(new Vector3(x, y1, z0), normal, Color.white, new Vector2(1f, 0f));
                int c = d.Add(new Vector3(x, y1, z1), normal, Color.white, new Vector2(1f, 1f));
                int e = d.Add(new Vector3(x, y0, z1), normal, Color.white, new Vector2(0f, 1f));
                d.Triangle(a, b, c);
                d.Triangle(a, c, e);
            }
            return d.Build("AquariumWallRipples");
        }

        /// <summary>展示廳裡光點可以在的範圍（中心，不含飄動）。</summary>
        public static Bounds HallMoteArea => new Bounds(new Vector3(0f, 2.15f, 5.15f), new Vector3(10.6f, 3.3f, 7.9f));
        /// <summary>水槽裡光點的起點範圍（往上飄 <see cref="TankMoteRise"/> 公尺）。</summary>
        public static Bounds TankMoteArea => new Bounds(new Vector3(0f, 0.55f, 13.1f), new Vector3(9.2f, 0.1f, 6.2f));
        public const float TankMoteRise = 3.85f;

        /// <summary>
        /// 漂浮的光點：每一個是 4 個頂點都在中心的小方塊（uv0 是方塊的角，著色器把它轉成朝鏡頭）。
        /// uv1：x 相位（0–1）、y 半徑（公尺）、z 1 = 在水槽裡、w 往上飄的範圍（公尺）。頂點色：rgb 顏色、a 亮度。
        /// </summary>
        static Mesh Motes(System.Random random)
        {
            var d = new AquariumMeshData();
            Bounds hall = HallMoteArea;
            int placed = 0;
            for (int guard = 0; placed < HallMoteCount && guard < 5000; guard++)
            {
                Vector3 p = RandomIn(random, hall);
                if (!HallMoteAllowed(p)) continue;
                bool lavender = Mathf.Abs(p.x) > 3.2f && random.NextDouble() < 0.6;
                Color tint = lavender ? new Color(0.88f, 0.76f, 1.00f) : new Color(0.72f, 0.92f, 1.00f);
                tint.a = 0.35f + 0.45f * (float)random.NextDouble();
                Mote(d, p, tint, new Vector4((float)random.NextDouble(), 0.010f + 0.010f * (float)random.NextDouble(), 0f, 0f));
                placed++;
            }
            Bounds tank = TankMoteArea;
            for (int i = 0; i < TankMoteCount; i++)
            {
                Vector3 p = RandomIn(random, tank);
                var tint = new Color(0.78f, 0.94f, 1.00f, 0.45f + 0.55f * (float)random.NextDouble());
                Mote(d, p, tint, new Vector4((float)random.NextDouble(), 0.012f + 0.016f * (float)random.NextDouble(), 1f, TankMoteRise));
            }
            Bounds all = hall;
            all.Encapsulate(new Bounds(tank.center + Vector3.up * TankMoteRise / 2f, tank.size + Vector3.up * TankMoteRise));
            all.Expand(2f * MoteSway + 0.1f);
            return d.Build("AquariumFloatingMotes", all);
        }

        /// <summary>展示廳的光點能不能放在 p：離約會座位上的眼睛、水母圓柱水槽夠遠。</summary>
        public static bool HallMoteAllowed(Vector3 p)
        {
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                Vector3 eye = seat.SitPosition + Vector3.up * 1.15f;
                if (Vector3.Distance(p, eye) < MoteClearanceFromSeatedEyes + MoteSway * 1.2f) return false;
            }
            foreach (Vector3 c in S.JellyColumns)
                if (new Vector2(p.x - c.x, p.z - c.z).magnitude < S.JellyColumnBaseRadius + 0.3f) return false;
            return true;
        }

        static Vector3 RandomIn(System.Random random, Bounds b)
        {
            return new Vector3(
                Mathf.Lerp(b.min.x, b.max.x, (float)random.NextDouble()),
                Mathf.Lerp(b.min.y, b.max.y, (float)random.NextDouble()),
                Mathf.Lerp(b.min.z, b.max.z, (float)random.NextDouble()));
        }

        static void Mote(AquariumMeshData d, Vector3 center, Color tint, Vector4 data)
        {
            int a = d.Add(center, Vector3.back, tint, new Vector2(0f, 0f), data);
            int b = d.Add(center, Vector3.back, tint, new Vector2(1f, 0f), data);
            int c = d.Add(center, Vector3.back, tint, new Vector2(1f, 1f), data);
            int e = d.Add(center, Vector3.back, tint, new Vector2(0f, 1f), data);
            d.Triangle(a, e, c);
            d.Triangle(a, c, b);
        }

        /// <summary>光柱：每一道是一個開口的斜錐（沒有上下蓋），法線朝外；uv.y 從落地那一端（0）到窗口（1）、uv1.x 是相位。</summary>
        static Mesh BeamMesh()
        {
            var d = new AquariumMeshData();
            foreach ((Vector3 top, Vector3 bottom, float r0, float r1, float phase) in Beams)
            {
                Vector3 axis = (top - bottom).normalized;
                Vector3 side = Vector3.Cross(axis, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(axis, Vector3.up).normalized : Vector3.right;
                Vector3 other = Vector3.Cross(side, axis).normalized;
                int start = d.VertexCount;
                for (int k = 0; k <= BeamSegments; k++)
                {
                    float a = k * 2f * Mathf.PI / BeamSegments;
                    Vector3 radial = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    var uv1 = new Vector4(phase, 0f, 0f, 0f);
                    d.Add(bottom + radial * r1, radial, Color.white, new Vector2((float)k / BeamSegments, 0f), uv1);
                    d.Add(top + radial * r0, radial, Color.white, new Vector2((float)k / BeamSegments, 1f), uv1);
                }
                for (int k = 0; k < BeamSegments; k++)
                {
                    int b0 = start + 2 * k, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                    d.Triangle(b0, t0, t1);
                    d.Triangle(b0, t1, b1);
                }
            }
            return d.Build("AquariumHallBeams");
        }
    }
}
