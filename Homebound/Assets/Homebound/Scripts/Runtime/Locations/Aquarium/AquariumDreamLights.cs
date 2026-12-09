using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 夢幻感的光（第二版，2026-12-09）：全部是加亮的面片（水的光的著色器 <see cref="AquariumMaterials.GlowShaderName"/>），
    /// 每一種一個 Renderer、一次繪製，不投影子、不用即時燈、不用後製。會動的部分都在著色器裡用游動的時間算，都很慢（週期 10 秒以上），不閃。
    /// <list type="bullet">
    /// <item>天花板的水波光：大水槽廳的天花板上會流動的水紋光（和地上的水波光同一個圖樣），越靠水槽越亮；
    /// 第三版：入口通道的天花板也有（像水族館入口投影的水波光，越往裡越亮，把人帶進去）。</item>
    /// <item>牆上的水波光：大水槽廳東西兩面牆靠水槽那一段，一樣的水紋，越靠水槽越亮、上下淡掉；入口通道兩側的牆也有（開口那一段不做）。</item>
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
        public const string CorridorCeilingRipplesName = "入口通道天花板的水波光";
        public const string CorridorWallRipplesName = "入口通道牆上的水波光";
        public const string MotesName = "漂浮的光點";
        public const string BeamsName = "窗口落下的光柱";

        /// <summary>光點的數量：大水槽廳的空氣裡、水槽的水裡（廳和水槽都變大了，跟著加）。</summary>
        public const int HallMoteCount = 90;
        public const int TankMoteCount = 110;
        /// <summary>光點（含飄動的範圍）離約會座位上的眼睛至少多遠（公尺）。</summary>
        public const float MoteClearanceFromSeatedEyes = 0.9f;
        /// <summary>光點飄動的範圍（公尺，同材質的 _Sway）。</summary>
        public const float MoteSway = 0.30f;
        /// <summary>大水槽廳天花板的水波光從哪裡開始（z，往水槽越來越亮）。</summary>
        public const float CeilingRipplesFromZ = 15.0f;
        /// <summary>大水槽廳牆上的水波光從哪裡開始（z）。</summary>
        public const float WallRipplesFromZ = 17.0f;
        /// <summary>入口通道的水波光：從 start 的頭頂開始，到通道的盡頭（越往裡越亮）。</summary>
        public const float CorridorRipplesFromZ = 0.3f;

        /// <summary>光柱：窗口那一端的中心（在壓克力前面一點）、落地那一端的中心、兩端的半徑、相位。避開約會長凳往前看的正中間。</summary>
        public static readonly (Vector3 Top, Vector3 Bottom, float TopRadius, float BottomRadius, float Phase)[] Beams =
        {
            (new Vector3(-6.2f, 5.10f, S.Depth - 0.05f), new Vector3(-5.4f, 0.02f, 21.6f), 0.32f, 0.95f, 0.0f),
            (new Vector3(-3.4f, 5.25f, S.Depth - 0.05f), new Vector3(-3.0f, 0.02f, 22.2f), 0.26f, 0.80f, 2.1f),
            (new Vector3(3.3f, 5.20f, S.Depth - 0.05f), new Vector3(2.9f, 0.02f, 22.0f), 0.30f, 0.90f, 4.0f),
            (new Vector3(6.3f, 5.00f, S.Depth - 0.05f), new Vector3(5.6f, 0.02f, 21.5f), 0.30f, 0.90f, 5.3f),
        };

        const int Seed = 20261209;
        const int BeamSegments = 16;

        public static Transform Build(Transform root, ApartmentOwnedAssets owned, AquariumMaterials m)
        {
            Transform group = ApartmentParts.Group(root, GroupName);
            var random = new System.Random(Seed);
            Add(group, CeilingRipplesName, owned.Add(CeilingRipples()), m.CeilingCaustics);
            Add(group, WallRipplesName, owned.Add(WallRipples()), m.WallCaustics);
            Add(group, CorridorCeilingRipplesName, owned.Add(CorridorCeilingRipples()), m.CorridorCeilingCaustics);
            Add(group, CorridorWallRipplesName, owned.Add(CorridorWallRipples()), m.CorridorWallCaustics);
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

        /// <summary>天花板的水波光（大水槽廳）：朝下；uv.y 從遠處（0）到水槽（1）、uv.x 從西到東（兩側淡掉）。</summary>
        static Mesh CeilingRipples()
        {
            var d = new AquariumMeshData();
            CeilingQuad(d, S.CeilingHeight - 0.006f, -S.HalfWidth + 0.3f, S.HalfWidth - 0.3f, CeilingRipplesFromZ, S.Depth - 0.03f, 0f);
            return d.Build("AquariumCeilingRipples");
        }

        /// <summary>入口通道天花板的水波光：從 start 的頭頂到通道的盡頭，uv.y 從 <see cref="CorridorRippleStart"/> 到 1（往裡越來越亮）。</summary>
        static Mesh CorridorCeilingRipples()
        {
            var d = new AquariumMeshData();
            S.Room c = S.Corridor;
            CeilingQuad(d, c.Ceiling - 0.006f, c.XMin + 0.05f, c.XMax - 0.05f, CorridorRipplesFromZ, c.ZMax - 0.05f, CorridorRippleStart);
            return d.Build("AquariumCorridorCeilingRipples");
        }

        static void CeilingQuad(AquariumMeshData d, float y, float x0, float x1, float z0, float z1, float vStart)
        {
            int a = d.Add(new Vector3(x0, y, z0), Vector3.down, Color.white, new Vector2(0f, vStart));
            int b = d.Add(new Vector3(x1, y, z0), Vector3.down, Color.white, new Vector2(1f, vStart));
            int c = d.Add(new Vector3(x1, y, z1), Vector3.down, Color.white, new Vector2(1f, 1f));
            int e = d.Add(new Vector3(x0, y, z1), Vector3.down, Color.white, new Vector2(0f, 1f));
            d.Triangle(a, c, e);
            d.Triangle(a, b, c);
        }

        /// <summary>
        /// 牆上的水波光：大水槽廳東西兩面牆各一片（離牆面 1.5 公分，解說牌在它前面）、入口通道兩側的牆各一片（開口那一段不做），法線朝房間裡。
        /// uv.y 從遠處（0）到水槽、通道的盡頭（1）、uv.x 從下（0）到上（1）（上下淡掉）。
        /// </summary>
        static Mesh WallRipples()
        {
            var d = new AquariumMeshData();
            foreach (float side in new[] { -1f, 1f })
                WallQuad(d, side * (S.HalfWidth - 0.015f), -side, 0.25f, S.CeilingHeight - 0.25f, WallRipplesFromZ, S.Depth - 0.03f, WallRipplesFromZ, S.Depth);
            return d.Build("AquariumWallRipples");
        }

        /// <summary>
        /// 入口通道兩側牆上的水波光（開口那一段不做）：西牆從入口到水母廳的開口、東牆從入口（回到入口的走廊的開口以外）到盡頭。
        /// 從入口就看得到（uv.y 從 <see cref="CorridorRippleStart"/> 開始，往裡越來越亮）。
        /// </summary>
        static Mesh CorridorWallRipples()
        {
            var d = new AquariumMeshData();
            S.Room c = S.Corridor;
            float y0 = 0.25f, y1 = c.Ceiling - 0.04f;
            WallQuad(d, c.XMin + 0.015f, 1f, y0, y1, CorridorRipplesFromZ, S.CorridorToJelly.From - 0.1f, CorridorRipplesFromZ, c.ZMax, CorridorRippleStart);
            WallQuad(d, c.XMax - 0.015f, -1f, y0, y1, CorridorRipplesFromZ, S.FinaleToCorridor.From - 0.1f, CorridorRipplesFromZ, c.ZMax, CorridorRippleStart);
            WallQuad(d, c.XMax - 0.015f, -1f, y0, y1, S.FinaleToCorridor.To + 0.1f, c.ZMax - 0.05f, CorridorRipplesFromZ, c.ZMax, CorridorRippleStart);
            return d.Build("AquariumCorridorWallRipples");
        }

        /// <summary>入口通道的水波光在 start 那一端的亮度（uv.y；1 是最亮）：入口不是一片黑，往裡越來越亮、把人帶進去。</summary>
        public const float CorridorRippleStart = 0.5f;

        /// <summary>
        /// 一片牆上的水波光：x 是牆面、normalX 是法線的 x、y 從 y0 到 y1、z 從 z0 到 z1；
        /// uv.y 照 (z − fadeFrom) ÷ (fadeTo − fadeFrom)，再從 vStart 拉到 1（vStart = 0 就是從暗到亮）。
        /// </summary>
        static void WallQuad(AquariumMeshData d, float x, float normalX, float y0, float y1, float z0, float z1, float fadeFrom, float fadeTo, float vStart = 0f)
        {
            var normal = new Vector3(normalX, 0f, 0f);
            float v0 = Mathf.Lerp(vStart, 1f, Mathf.InverseLerp(fadeFrom, fadeTo, z0)), v1 = Mathf.Lerp(vStart, 1f, Mathf.InverseLerp(fadeFrom, fadeTo, z1));
            int a = d.Add(new Vector3(x, y0, z0), normal, Color.white, new Vector2(0f, v0));
            int b = d.Add(new Vector3(x, y1, z0), normal, Color.white, new Vector2(1f, v0));
            int c = d.Add(new Vector3(x, y1, z1), normal, Color.white, new Vector2(1f, v1));
            int e = d.Add(new Vector3(x, y0, z1), normal, Color.white, new Vector2(0f, v1));
            // 正面朝房間裡（法線那一側）
            Vector3 inside = new Vector3(x + normalX, (y0 + y1) / 2f, (z0 + z1) / 2f);
            AquariumTank.FacingAway(d, a, b, c, inside + normal * -2f);
            AquariumTank.FacingAway(d, a, c, e, inside + normal * -2f);
        }

        /// <summary>大水槽廳裡光點可以在的範圍（中心，不含飄動）。</summary>
        public static Bounds HallMoteArea => new Bounds(new Vector3(0f, 2.6f, 19.2f), new Vector3(22.6f, 4.2f, 12.6f));
        /// <summary>水槽裡光點的起點範圍（往上飄 <see cref="TankMoteRise"/> 公尺）。</summary>
        public static Bounds TankMoteArea => new Bounds(new Vector3(0f, 0.65f, (S.WaterFrontZ + S.TankBackZ) / 2f), new Vector3(16.5f, 0.1f, 8.0f));
        public const float TankMoteRise = 5.0f;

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
            foreach (S.JellyTank t in S.Columns)
                if (new Vector2(p.x - t.Center.x, p.z - t.Center.z).magnitude < t.BaseRadius + 0.3f) return false;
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
