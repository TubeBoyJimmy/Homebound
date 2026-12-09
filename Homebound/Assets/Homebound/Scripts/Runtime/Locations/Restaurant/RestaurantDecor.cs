using UnityEngine;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳牆上和天花板的東西：抽象的掛畫、裝飾盤、壁燈、每張桌子上方的吊燈（深綠色琺瑯的燈罩）、天花板的兩盞吸頂燈和幾盞崁燈，
    /// 以及兩樣自己一個物件的東西：東牆的菜單板（<see cref="RestaurantSpec.MenuBoardName"/>）、出菜口上方的招牌（<see cref="RestaurantSpec.SignboardName"/>）。
    /// 菜單板和招牌上只有色塊和簡單的圖形（盤子、刀叉的輪廓），沒有任何文字、數字；掛畫是幾何圖形，沒有人物。
    /// 燈具本身只是外觀（發光的材質）；即時光源在 <see cref="RestaurantLocation"/> 裡加。
    /// </summary>
    public static class RestaurantDecor
    {
        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float PassZ = S.DiningDepth;

        public static void Build(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform interior, ApartmentOwnedAssets owned)
        {
            BuildWalls(parts, lathe, m);
            BuildLamps(parts, lathe, m);
            BuildMenuBoard(parts, m, interior, owned);
            BuildSignboard(parts, m, interior, owned);
        }

        // ---- 牆上：掛畫、裝飾盤、壁燈 ----

        static void BuildWalls(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m)
        {
            // 東牆：沙發座上方，每張桌子上面一張掛畫，桌子和桌子之間一盞壁燈
            int[] pictures = { 1, 2, 0 };
            for (int i = 0; i < S.SofaTablesZ.Length; i++)
                Picture(parts, m, new Vector3(HW, 1.58f, S.SofaTablesZ[i]), Vector3.left, 0.36f, 0.48f, pictures[i]);
            for (int i = 0; i + 1 < S.SofaTablesZ.Length; i++)
                Sconce(parts, lathe, m, new Vector3(HW, 1.62f, (S.SofaTablesZ[i] + S.SofaTablesZ[i + 1]) / 2f), Vector3.left);

            // 隔牆（她那張長椅的上方）：三個裝飾盤排成三角形、一盞壁燈、一張掛畫
            DecoPlate(parts, m, new Vector3(-3.58f, 1.62f, PassZ), Vector3.back, 0.12f, 0);
            DecoPlate(parts, m, new Vector3(-3.28f, 1.62f, PassZ), Vector3.back, 0.12f, 1);
            DecoPlate(parts, m, new Vector3(-3.43f, 1.92f, PassZ), Vector3.back, 0.12f, 2);
            Sconce(parts, lathe, m, new Vector3(-2.90f, 1.75f, PassZ), Vector3.back);
            Picture(parts, m, new Vector3(-2.35f, 1.55f, PassZ), Vector3.back, 0.40f, 0.53f, 2);

            // 西牆：窗和窗之間的柱子上的壁燈
            for (int i = 0; i + 1 < S.SideWindowBays.Length; i++)
                Sconce(parts, lathe, m, new Vector3(-HW, 1.75f, (S.SideWindowBays[i].to + S.SideWindowBays[i + 1].from) / 2f), Vector3.right);

            // 南牆（室內那一面）：門的兩側各一盞壁燈，櫃檯上方兩個裝飾盤
            Sconce(parts, lathe, m, new Vector3((S.FrontWindowToX + S.DoorLeftX) / 2f, 1.85f, 0f), Vector3.forward);
            Sconce(parts, lathe, m, new Vector3(S.DoorRightX + 0.25f, 1.85f, 0f), Vector3.forward);
            DecoPlate(parts, m, new Vector3(2.32f, 1.72f, 0f), Vector3.forward, 0.11f, 2);
            DecoPlate(parts, m, new Vector3(2.78f, 1.72f, 0f), Vector3.forward, 0.11f, 0);
        }

        /// <summary>牆上的一張掛畫：深色的木框和畫（<see cref="RestaurantTextures.PictureUv"/> 的第 index 張）。wallPoint 在牆面上，normal 朝室內。</summary>
        static void Picture(ApartmentParts parts, RestaurantMaterials m, Vector3 wallPoint, Vector3 normal, float width, float height, int index)
        {
            bool onXWall = Mathf.Abs(normal.x) > 0.5f;
            Vector3 size = onXWall ? new Vector3(0.03f, height + 0.07f, width + 0.07f) : new Vector3(width + 0.07f, height + 0.07f, 0.03f);
            parts.Box(m.PictureFrame, wallPoint + normal * 0.015f, size);
            parts.Quad(m.Picture, wallPoint + normal * 0.0305f, normal, new Vector2(width, height), RestaurantTextures.PictureUv(index));
        }

        /// <summary>牆上的裝飾盤：白瓷的圓盤、前面一層花紋（裁切的材質，圓形）。</summary>
        static void DecoPlate(ApartmentParts parts, RestaurantMaterials m, Vector3 wallPoint, Vector3 normal, float radius, int index)
        {
            parts.Disc(m.Ceramic, wallPoint + normal * 0.012f, normal, radius, 0.016f, 28);
            parts.Quad(m.DecoPlate, wallPoint + normal * 0.0205f, normal, new Vector2(2f * radius * 0.97f, 2f * radius * 0.97f), RestaurantTextures.DecoPlateUv(index));
        }

        /// <summary>壁燈：黃銅的底座和短臂、往上開口的乳白燈罩（發光）。wallPoint 在牆面上，normal 朝室內。</summary>
        static void Sconce(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 wallPoint, Vector3 normal)
        {
            parts.Disc(m.Brass, wallPoint + normal * 0.008f, normal, 0.05f, 0.016f, 16);
            Vector3 arm = wallPoint + normal * 0.10f;
            parts.Rod(m.Brass, wallPoint + normal * 0.016f, arm, 0.009f, 8);
            parts.Rod(m.Brass, arm + Vector3.down * 0.02f, arm + Vector3.up * 0.03f, 0.014f, 10);
            lathe.Add(m.Sconce, arm + Vector3.up * 0.03f, new[] { new Vector2(0.035f, 0f), new Vector2(0.062f, 0.10f), new Vector2(0.068f, 0.13f) }, 16,
                inside: true, capBottom: true);
        }

        // ---- 天花板：吊燈、吸頂燈、崁燈 ----

        static void BuildLamps(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m)
        {
            foreach (S.Table t in S.Tables)
                Pendant(parts, lathe, m, new Vector3(t.Center.x, S.PendantBottom, t.Center.z), PendantScale(t));
            foreach (Vector3 lamp in new[] { S.MainLightPosition, S.WestLightPosition }) CeilingLamp(parts, lathe, m, lamp);
            foreach (Vector3 d in Downlights)
            {
                parts.Disc(m.Ceiling, new Vector3(d.x, H - 0.003f, d.z), Vector3.up, 0.060f, 0.006f, 20);
                parts.Disc(m.Downlight, new Vector3(d.x, H - 0.007f, d.z), Vector3.up, 0.046f, 0.006f, 20);
            }
        }

        /// <summary>吊燈燈罩的大小（1 = 直徑 0.32 公尺）：四人桌大一點、沙發座前的小桌子小一點。</summary>
        public static float PendantScale(S.Table t) => t.SizeZ > 1f ? 1.15f : t.SizeX < 0.65f && t.SeatsAlongX ? 0.85f : 1f;

        /// <summary>崁燈的位置（天花板上；避開木樑、吊燈和吸頂燈）：入口、主走道、西走道、出菜檯前面。</summary>
        public static readonly Vector3[] Downlights =
        {
            new Vector3(S.DoorCenterX, 0f, 0.65f), new Vector3(-2.30f, 0f, 0.80f), new Vector3(2.55f, 0f, 0.70f),
            new Vector3(S.DoorCenterX, 0f, 4.55f), new Vector3(S.DoorCenterX, 0f, 5.85f), new Vector3(-2.30f, 0f, 1.95f), new Vector3(-1.10f, 0f, 5.85f),
        };

        /// <summary>
        /// 一盞吊燈：天花板上的吊盒、黑色的電線、黃銅的燈頭、深綠色琺瑯的燈罩（裡面是白色的）、燈罩裡發光的燈面和燈泡。
        /// bottom 是燈罩下緣的中心；scale 是燈罩的大小。
        /// </summary>
        static void Pendant(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 bottom, float scale)
        {
            float shadeHeight = 0.17f * scale;
            parts.Disc(m.Brass, new Vector3(bottom.x, H - 0.010f, bottom.z), Vector3.up, 0.055f, 0.02f, 16);
            parts.Rod(m.Dark, new Vector3(bottom.x, H, bottom.z), bottom + Vector3.up * (shadeHeight + 0.05f), 0.004f, 6);
            parts.Rod(m.Brass, bottom + Vector3.up * (shadeHeight - 0.02f), bottom + Vector3.up * (shadeHeight + 0.055f), 0.022f * Mathf.Max(scale, 0.85f), 12);
            Vector2[] outer =
            {
                new Vector2(0.160f, 0f), new Vector2(0.156f, 0.012f), new Vector2(0.118f, 0.060f), new Vector2(0.060f, 0.130f), new Vector2(0.030f, 0.170f),
            };
            var shade = new Vector2[outer.Length];
            var inner = new Vector2[outer.Length];
            for (int i = 0; i < outer.Length; i++)
            {
                shade[i] = outer[i] * scale;
                inner[i] = new Vector2(outer[i].x * 0.965f, outer[i].y + 0.004f) * scale;
            }
            lathe.Add(m.LampShade, bottom, shade, 24);
            lathe.Add(m.Ceramic, bottom, inner, 24, inside: true);
            parts.Disc(m.LampGlow, bottom + Vector3.up * (0.07f * scale), Vector3.up, 0.10f * scale, 0.006f, 20);
            parts.Rod(m.LampGlow, bottom + Vector3.up * (0.035f * scale), bottom + Vector3.up * (0.11f * scale), 0.026f * scale, 12);
        }

        /// <summary>天花板的吸頂燈（會投影子的兩盞燈的燈具）：黃銅的圈、乳白玻璃的半球（發光）。position 是光源的位置。</summary>
        static void CeilingLamp(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 position)
        {
            parts.Disc(m.Brass, new Vector3(position.x, H - 0.012f, position.z), Vector3.up, 0.20f, 0.024f, 28);
            lathe.Add(m.CeilingLamp, new Vector3(position.x, H - 0.14f, position.z), new[]
            {
                new Vector2(0f, 0f), new Vector2(0.08f, 0.012f), new Vector2(0.14f, 0.050f), new Vector2(0.17f, 0.100f), new Vector2(0.172f, 0.116f),
            }, 28, capTop: true);
        }

        // ---- 菜單板、招牌（自己一個物件） ----

        /// <summary>
        /// 東牆靠入口的菜單板（黑板，寬 0.72、高 0.48）：深色的木框（合併），板子本身是自己一個物件（名字「菜單板」），只有色塊和盤子、刀叉的輪廓。
        /// </summary>
        static void BuildMenuBoard(ApartmentParts parts, RestaurantMaterials m, Transform interior, ApartmentOwnedAssets owned)
        {
            var center = new Vector3(HW, 1.70f, 0.85f);
            var size = new Vector2(0.72f, 0.48f);
            parts.Box(m.PictureFrame, center + Vector3.left * 0.0125f, new Vector3(0.025f, size.y + 0.07f, size.x + 0.07f));
            parts.Box(m.Brass, center + new Vector3(-0.03f, -size.y / 2f - 0.05f, 0f), new Vector3(0.04f, 0.012f, size.x * 0.8f));
            OwnQuad(interior, owned, S.MenuBoardName, "RestaurantMenuBoardQuad", center + Vector3.left * 0.0255f, Vector3.left, size, m.MenuBoard);
        }

        /// <summary>出菜口上方的招牌（橫的木板，寬 0.84、高 0.28）：後面一塊深色的木板（合併），招牌本身是自己一個物件（名字「招牌」），只有圖案沒有字。</summary>
        static void BuildSignboard(ApartmentParts parts, RestaurantMaterials m, Transform interior, ApartmentOwnedAssets owned)
        {
            var center = new Vector3((S.PassFromX + S.PassToX) / 2f, 2.36f, PassZ);
            var size = new Vector2(0.84f, 0.28f);
            parts.Box(m.PictureFrame, center + Vector3.back * 0.0125f, new Vector3(size.x + 0.06f, size.y + 0.06f, 0.025f));
            OwnQuad(interior, owned, S.SignboardName, "RestaurantSignboardQuad", center + Vector3.back * 0.0255f, Vector3.back, size, m.Signboard);
        }

        /// <summary>自己一個物件的四邊形（整張貼圖剛好貼滿）：網格登記給 owned，地點刪掉時一起釋放。</summary>
        static GameObject OwnQuad(Transform parent, ApartmentOwnedAssets owned, string name, string meshName, Vector3 center, Vector3 normal, Vector2 size, Material material)
        {
            var builder = new ApartmentMeshBuilder();
            builder.AddQuad(Vector3.zero, normal, size, new Rect(0f, 0f, 1f, 1f));
            Mesh mesh = owned.Add(builder.Build(meshName));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
