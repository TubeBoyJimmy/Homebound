using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳窗外的夜景（靜態，不會動，也走不出去）：店在街角，南邊是有人行道的街（店面），西邊是住宅區的小巷。
    /// 只做從店裡看得到的部分：人行道、緣石、柏油路和白線；對街幾棟暗暗的樓（幾間亮著燈的店面、拉下來的鐵捲門、兩台自動販賣機）；
    /// 巷子對面的圍牆、兩棟住宅、一台自動販賣機（在約會桌的窗外）；一支路燈、一支電線桿和防犯燈。
    /// 自動販賣機沒有品牌，店面沒有招牌，沒有任何文字。
    /// 全部合併成每種材質一個網格；沒有碰撞體、不投射陰影。外牆的底色很暗：室內的環境光是全域的，也會照到這裡。
    /// <para>
    /// 尺寸：人行道寬 2.0 公尺（道路構造令第 11 條：人行道 2 m 以上）、緣石高 15 公分（國土交通省的人行道構造基準）、
    /// 巷子寬 4.6 公尺（建築基準法第 42 條：道路寬 4 m 以上）；店面那條街的車道寬 6 公尺、樓房的大小是推估。
    /// </para>
    /// </summary>
    public static class CafeStreetView
    {
        /// <summary>人行道比店裡的地板低 12 公分（門口一階，推估）；車道再低一個緣石的高度。</summary>
        public const float SidewalkY = -0.12f;
        public const float CurbHeight = 0.15f;
        public const float RoadY = SidewalkY - CurbHeight;
        public const float SidewalkWidth = 2.0f;
        public const float RoadWidth = 6.0f;
        public const float LaneWidth = 4.6f;
        /// <summary>西牆外側沿著巷子的一條水泥收邊（寬 0.6 公尺）。</summary>
        public const float LaneApron = 0.6f;

        const float CurbWidth = 0.15f;
        /// <summary>店面外牆的外側（z）、西牆的外側（x）。</summary>
        const float FrontLine = -S.OuterWallThickness;
        const float SideLine = -S.HalfWidth - S.OuterWallThickness;
        /// <summary>店面那條街：近側緣石、對面緣石、對面建築線的 z。</summary>
        const float NearCurbZ = FrontLine - SidewalkWidth;
        const float FarCurbZ = NearCurbZ - CurbWidth - RoadWidth;
        const float FarBuildingZ = FarCurbZ - CurbWidth - SidewalkWidth;
        /// <summary>巷子：近側（店這一邊）的邊緣、對面圍牆的 x。</summary>
        const float LaneNearX = SideLine - LaneApron;
        const float LaneFarX = LaneNearX - LaneWidth;

        public const string StreetLampLightName = "CafeStreetLampLight";
        public const string LaneLampLightName = "CafeLaneLampLight";

        /// <summary>店面前的路燈：燈頭的位置（在車道上方）。</summary>
        static readonly Vector3 StreetLampHead = new Vector3(1.30f, 5.0f, NearCurbZ - 1.0f);
        /// <summary>巷子裡電線桿上的防犯燈：燈頭的位置（在西牆第三、四格窗之間的柱子外面）。</summary>
        static readonly Vector3 LaneLampHead = new Vector3(LaneNearX - 1.0f, 4.4f, 6.25f);

        /// <summary>
        /// 建窗外的街。daytime（第八批 W4-F：白天建的咖啡廳）：拉下鐵捲門的店有一半開門了（鐵捲門拉起來、看得到店裡）；
        /// 其他都一樣，亂數的用法也一樣（街的樣子和晚上同一條）。晚上照原本的做法建（daytime = false）。
        /// </summary>
        public static void Build(Transform exterior, ApartmentOwnedAssets owned, CafeMaterials m, System.Random random, bool daytime = false)
        {
            var parts = new ApartmentParts(owned);
            BuildGround(parts, m);
            BuildFrontStreet(parts, m, random, daytime);
            BuildLane(parts, m);
            Transform group = parts.Flush(exterior, "Street");
            // 窗外的東西不投射陰影（省效能）；照樣接受陰影，室內的燈才不會穿過牆照到街上
            foreach (MeshRenderer renderer in group.GetComponentsInChildren<MeshRenderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;

            // 兩盞路燈的光（冷白色的 LED，不投影子）：店面前的路燈、巷子裡電線桿上的防犯燈
            var cool = new Color(0.84f, 0.92f, 1f);
            ApartmentLighting.Point(exterior, StreetLampLightName, StreetLampHead + Vector3.down * 0.25f, cool, 2.6f, 12f, LightShadows.None);
            ApartmentLighting.Point(exterior, LaneLampLightName, LaneLampHead + Vector3.down * 0.25f, cool, 2.2f, 10f, LightShadows.None);
        }

        // ---- 地面 ----

        static void BuildGround(ApartmentParts parts, CafeMaterials m)
        {
            // 柏油路（整片），上面再疊人行道
            parts.Box(m.Asphalt, new Vector3(0f, RoadY - 0.05f, -5f), new Vector3(140f, 0.1f, 90f));
            // 店面前的人行道和緣石（從巷口到東邊）
            const float walkTop = SidewalkY;
            parts.Box(m.Sidewalk, new Vector3((LaneNearX + 60f) / 2f, (RoadY + walkTop) / 2f, (NearCurbZ + FrontLine) / 2f),
                new Vector3(60f - LaneNearX, walkTop - RoadY, FrontLine - NearCurbZ));
            parts.Box(m.Curb, new Vector3((LaneNearX + 60f) / 2f, (RoadY + walkTop) / 2f, NearCurbZ - CurbWidth / 2f),
                new Vector3(60f - LaneNearX, walkTop - RoadY, CurbWidth));
            // 西牆外沿著巷子的水泥收邊
            parts.Box(m.Curb, new Vector3((LaneNearX + SideLine) / 2f, (RoadY + walkTop) / 2f, (FrontLine + 40f) / 2f),
                new Vector3(SideLine - LaneNearX, walkTop - RoadY, 40f - FrontLine));
            // 對街的人行道和緣石
            parts.Box(m.Sidewalk, new Vector3(0f, (RoadY + walkTop) / 2f, (FarBuildingZ + FarCurbZ - CurbWidth) / 2f),
                new Vector3(130f, walkTop - RoadY, FarCurbZ - CurbWidth - FarBuildingZ));
            parts.Box(m.Curb, new Vector3(0f, (RoadY + walkTop) / 2f, FarCurbZ - CurbWidth / 2f), new Vector3(130f, walkTop - RoadY, CurbWidth));
            // 車道的白線：兩側的邊線、中間的虛線
            const float lineY = RoadY + 0.003f;
            parts.Box(m.RoadLine, new Vector3(0f, lineY, NearCurbZ - CurbWidth - 0.35f), new Vector3(120f, 0.006f, 0.12f));
            parts.Box(m.RoadLine, new Vector3(0f, lineY, FarCurbZ + 0.35f), new Vector3(120f, 0.006f, 0.12f));
            const float centerZ = (NearCurbZ - CurbWidth + FarCurbZ) / 2f;
            for (float x = -57f; x < 58f; x += 6f)
                parts.Box(m.RoadLine, new Vector3(x, lineY, centerZ), new Vector3(3f, 0.006f, 0.12f));
            // 巷子兩側的白線
            parts.Box(m.RoadLine, new Vector3(LaneNearX - 0.30f, lineY, (FrontLine + 40f) / 2f), new Vector3(0.12f, 0.006f, 40f - FrontLine));
            parts.Box(m.RoadLine, new Vector3(LaneFarX + 0.30f, lineY, (FrontLine + 40f) / 2f), new Vector3(0.12f, 0.006f, 40f - FrontLine));
        }

        // ---- 店面那條街：對街的樓、路燈 ----

        static void BuildFrontStreet(ApartmentParts parts, CafeMaterials m, System.Random random, bool daytime)
        {
            // 對街的一排樓（3–5 層；窗戶用立面貼圖，一格 3 公尺）：左右延伸到看不到的地方
            const float uv = 1f / (CafeMaterials.FacadeCellSize * CafeMaterials.FacadeCells);
            float x = -58f;
            int index = 0;
            while (x < 58f)
            {
                float width = 7f + (float)random.NextDouble() * 6f;
                float height = CafeMaterials.FacadeCellSize * (3 + random.Next(0, 3));
                float depth = 9f + (float)random.NextDouble() * 4f;
                float setback = (float)random.NextDouble() * 0.8f;
                float front = FarBuildingZ - setback;
                var center = new Vector3(x + width / 2f, RoadY + height / 2f, front - depth / 2f);
                parts.For(m.Facade).AddBox(center, Quaternion.identity, new Vector3(width, height, depth), uv);
                parts.Box(m.HouseRoof, center + Vector3.up * (height / 2f + 0.15f), new Vector3(width + 0.3f, 0.3f, depth + 0.3f));
                // 一樓：亮著燈的店面（玻璃、直框、下面一截腰牆），或拉下來的鐵捲門；都沒有招牌、沒有字
                float shopWidth = Mathf.Min(width - 1.6f, 4.2f);
                var shop = new Vector3(center.x, SidewalkY + 1.35f, front + 0.03f);
                parts.Box(m.Dark, shop + new Vector3(0f, 0.05f, -0.01f), new Vector3(shopWidth + 0.2f, 2.8f, 0.04f));
                // 白天：晚上拉下鐵捲門的店，一半開門了（照樣沒有招牌、沒有字）
                bool open = index % 2 == 0 || (daytime && index % 4 == 1);
                if (open)
                {
                    parts.Box(index % 4 == 0 || index % 2 == 1 ? m.WindowWarm : m.WindowCool, shop + Vector3.up * 0.25f, new Vector3(shopWidth, 1.7f, 0.05f));
                    for (int k = 0; k <= 3; k++)
                        parts.Box(m.Dark, shop + new Vector3(Mathf.Lerp(-shopWidth / 2f, shopWidth / 2f, k / 3f), 0.25f, 0.03f), new Vector3(0.06f, 1.7f, 0.02f));
                }
                else
                {
                    parts.Box(m.Shutter, shop, new Vector3(shopWidth, 2.5f, 0.05f));
                }
                // 雨遮
                parts.Box(m.HouseRoof, shop + new Vector3(0f, 1.50f, 0.45f), new Vector3(shopWidth + 0.5f, 0.08f, 0.9f));
                x += width + 0.3f + (float)random.NextDouble() * 1.2f;
                index++;
            }

            // 對街人行道上的兩台自動販賣機（正對店門，從店裡的走道看得到）
            VendingMachine(parts, m, new Vector3(-1.55f, SidewalkY, FarBuildingZ + 0.85f), Vector3.forward);
            VendingMachine(parts, m, new Vector3(-0.45f, SidewalkY, FarBuildingZ + 0.85f), Vector3.forward);

            // 店面前人行道上的路燈：燈桿、伸向車道的燈臂、燈頭
            var foot = new Vector3(StreetLampHead.x, SidewalkY, NearCurbZ + 0.35f);
            parts.Rod(m.Pole, foot, new Vector3(foot.x, StreetLampHead.y + 0.15f, foot.z), 0.07f, 12);
            parts.Rod(m.Pole, new Vector3(foot.x, StreetLampHead.y + 0.10f, foot.z), StreetLampHead + Vector3.up * 0.10f, 0.04f, 8);
            parts.Box(m.Pole, StreetLampHead + Vector3.up * 0.05f, new Vector3(0.22f, 0.10f, 0.62f));
            parts.Box(m.StreetLamp, StreetLampHead - Vector3.up * 0.01f, new Vector3(0.16f, 0.03f, 0.50f));
            // 人行道邊的護欄（兩段，門口那一段留空）
            foreach ((float from, float to) in new[] { (LaneNearX + 0.6f, -1.6f), (2.4f, 9f) })
            {
                const float z = NearCurbZ + 0.12f;
                parts.Rod(m.Pole, new Vector3(from, SidewalkY + 0.75f, z), new Vector3(to, SidewalkY + 0.75f, z), 0.025f, 8);
                parts.Rod(m.Pole, new Vector3(from, SidewalkY + 0.42f, z), new Vector3(to, SidewalkY + 0.42f, z), 0.02f, 8);
                int posts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 1.5f));
                for (int k = 0; k <= posts; k++)
                {
                    float px = Mathf.Lerp(from, to, (float)k / posts);
                    parts.Rod(m.Pole, new Vector3(px, SidewalkY, z), new Vector3(px, SidewalkY + 0.78f, z), 0.03f, 8);
                }
            }
        }

        // ---- 西邊的小巷：圍牆、兩棟住宅、自動販賣機、電線桿 ----

        static void BuildLane(ApartmentParts parts, CafeMaterials m)
        {
            // 巷子對面：水泥磚的圍牆（高 1.3 公尺），在約會桌對面留一個缺口（放自動販賣機）
            const float gapFrom = 6.35f, gapTo = 8.55f;
            const float wallTop = RoadY + 1.30f;
            foreach ((float from, float to) in new[] { (FrontLine - 1.0f, gapFrom), (gapTo, 40f) })
            {
                parts.Box(m.Curb, new Vector3(LaneFarX - 0.075f, (RoadY + wallTop) / 2f, (from + to) / 2f), new Vector3(0.15f, wallTop - RoadY, to - from));
                parts.Box(m.Sidewalk, new Vector3(LaneFarX - 0.075f, wallTop + 0.03f, (from + to) / 2f), new Vector3(0.21f, 0.06f, to - from));
            }

            // 住宅 A（缺口南邊）、住宅 B（缺口北邊）、更遠的一棟：兩層樓，幾扇亮著的窗
            House(parts, m, LaneFarX - 0.9f, FrontLine - 1.2f, gapFrom - 0.4f, 6.2f,
                new[] { (1.9f, 0.55f, 1.6f, 1.25f, 1), (4.3f, 3.25f, 1.5f, 1.15f, 2), (0.4f, 3.25f, 1.5f, 1.15f, 0) });
            House(parts, m, LaneFarX - 1.3f, gapTo + 0.4f, gapTo + 8.2f, 6.6f,
                new[] { (0.7f, 1.45f, 1.5f, 0.95f, 1), (2.6f, 3.35f, 1.6f, 1.15f, 1), (5.6f, 0.60f, 1.4f, 1.20f, 0), (5.6f, 3.35f, 1.4f, 1.15f, 0) });
            House(parts, m, LaneFarX - 0.8f, gapTo + 9.4f, 40f, 6.0f, new[] { (3.0f, 3.2f, 1.6f, 1.15f, 2) });
            // 缺口後面（兩棟住宅之間）暗暗的一道牆，不然會看到空的
            parts.Box(m.HouseWall, new Vector3(LaneFarX - 3.2f, RoadY + 1.6f, (gapFrom + gapTo) / 2f), new Vector3(0.2f, 3.2f, gapTo - gapFrom + 1.0f));

            // 自動販賣機：在缺口裡、正面朝巷子（+X），就在約會桌的窗外
            VendingMachine(parts, m, new Vector3(LaneFarX + 0.02f, RoadY, S.DateTable.TableCenter.z + 0.05f), Vector3.right);

            // 店這一側的電線桿（在西牆第三、四格窗之間的柱子外面）和防犯燈
            var pole = new Vector3(LaneNearX + 0.22f, SidewalkY, LaneLampHead.z);
            parts.Rod(m.Pole, pole, new Vector3(pole.x, 8.5f, pole.z), 0.15f, 14);
            parts.Rod(m.Pole, new Vector3(pole.x, LaneLampHead.y + 0.12f, pole.z), LaneLampHead + Vector3.up * 0.10f, 0.03f, 8);
            parts.Box(m.Pole, LaneLampHead + Vector3.up * 0.05f, new Vector3(0.46f, 0.09f, 0.18f));
            parts.Box(m.StreetLamp, LaneLampHead - Vector3.up * 0.005f, new Vector3(0.36f, 0.03f, 0.12f));
            // 電線桿上的變壓器、橫擔（夜裡只是輪廓）
            parts.Rod(m.Pole, new Vector3(pole.x - 0.9f, 7.6f, pole.z), new Vector3(pole.x + 0.9f, 7.6f, pole.z), 0.05f, 8);
            parts.Rod(m.Pole, new Vector3(pole.x + 0.32f, 6.3f, pole.z), new Vector3(pole.x + 0.32f, 6.95f, pole.z), 0.20f, 12);

            // 店後面（北邊）隔壁的樓：沿著巷子的那一面牆，從約會桌的窗斜著看得到
            const float back = S.Depth + S.OuterWallThickness;
            parts.Box(m.HouseWall, new Vector3((SideLine + S.HalfWidth + 6f) / 2f, RoadY + 3.6f, back + 7f), new Vector3(S.HalfWidth + 6f - SideLine, 7.2f, 14f));
            parts.Box(m.WindowWarm, new Vector3(SideLine - 0.02f, 4.1f, back + 3.4f), new Vector3(0.04f, 1.1f, 1.5f));
            parts.Box(m.Dark, new Vector3(SideLine - 0.015f, 4.1f, back + 3.4f), new Vector3(0.03f, 1.22f, 1.62f));
        }

        /// <summary>
        /// 巷子對面的一棟兩層住宅：東面（朝巷子）在 x = face，z 從 from 到 to，高 height；屋頂的板、一樓和二樓之間的線。
        /// windows 是（離 from 多遠, 下緣的高度, 寬, 高, 燈：0 = 沒開燈、1 = 暖色、2 = 冷色的電視光）。
        /// </summary>
        static void House(ApartmentParts parts, CafeMaterials m, float face, float from, float to, float height,
            (float offset, float bottom, float width, float height, int light)[] windows)
        {
            const float depth = 8f;
            var center = new Vector3(face - depth / 2f, RoadY + height / 2f, (from + to) / 2f);
            parts.Box(m.HouseWall, center, new Vector3(depth, height, to - from));
            parts.Box(m.HouseRoof, center + Vector3.up * (height / 2f + 0.12f), new Vector3(depth + 0.8f, 0.24f, to - from + 0.8f));
            parts.Box(m.Curb, new Vector3(face + 0.02f, RoadY + 2.95f, (from + to) / 2f), new Vector3(0.04f, 0.10f, to - from));
            foreach ((float offset, float bottom, float width, float h, int light) in windows)
            {
                var c = new Vector3(face + 0.02f, RoadY + bottom + h / 2f, from + offset + width / 2f);
                parts.Box(m.Dark, c - Vector3.right * 0.005f, new Vector3(0.03f, h + 0.12f, width + 0.12f));
                Material glass = light == 1 ? m.WindowWarm : light == 2 ? m.WindowCool : m.Black;
                parts.Box(glass, c + Vector3.right * 0.012f, new Vector3(0.02f, h, width));
                // 窗框：中間的直框和橫框
                parts.Box(m.Dark, c + Vector3.right * 0.024f, new Vector3(0.012f, h, 0.04f));
                parts.Box(m.Dark, c + Vector3.right * 0.024f, new Vector3(0.012f, 0.04f, width));
            }
        }

        /// <summary>
        /// 一台自動販賣機（沒有品牌、沒有文字）：機身、發光的燈箱（三排小色塊代表樣品）、取物口、上緣的燈條。
        /// foot 是正面底邊的中心（地面上），facing 是正面朝的方向（和座標軸平行）。
        /// </summary>
        static void VendingMachine(ApartmentParts parts, CafeMaterials m, Vector3 foot, Vector3 facing)
        {
            const float depth = 0.70f, width = 1.00f, height = 1.83f;
            bool facesX = Mathf.Abs(facing.x) > 0.5f;
            Vector3 side = Vector3.Cross(Vector3.up, facing);
            Vector3 Size(float d, float h, float w) => facesX ? new Vector3(d, h, w) : new Vector3(w, h, d);
            Vector3 middle = foot - facing * (depth / 2f);
            parts.Box(m.VendingBody, middle + Vector3.up * (0.04f + height / 2f), Size(depth, height, width));
            parts.Box(m.Dark, middle + Vector3.up * 0.02f, Size(depth - 0.04f, 0.04f, width - 0.04f));
            parts.Quad(m.VendingGlow, foot + facing * 0.002f + Vector3.up * 1.22f - side * 0.05f, facing, new Vector2(0.78f, 1.04f), new Rect(0f, 0f, 1f, 1f));
            parts.Box(m.Dark, foot + facing * 0.002f + Vector3.up * 0.36f - side * 0.05f, Size(0.004f, 0.20f, 0.60f));
            parts.Box(m.StreetLamp, foot + facing * 0.004f + Vector3.up * 1.80f, Size(0.008f, 0.03f, width - 0.08f));
        }
    }
}
