using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園（地點 park）的尺寸與配置：住家站附近、住宅區裡的小公園（街區公園），永遠是晚上。兩個主角下班後會來這裡，並肩坐在池邊的長椅上聊天。
    /// 配置（從南邊的入口往北）：入口和小廣場（自動販賣機、飲水台、長椅、告示牌）→ 主園路 → 池邊的園路（約會的長椅、另一張長椅）→ 水池
    /// （四周是石頭的池緣，靠園路那一側有護欄）→ 對岸的園路（長椅、兩盞公園燈）；兩側的園路把池邊和對岸接成一圈。四周是生垣和樹，
    /// 外面是住宅區：南邊隔著道路是獨棟住宅，北邊（坐在約會的長椅上正前方）是一棟中高層公寓。
    /// <para>
    /// 數字後面註明來源（2026-12-09 查的；網址在下面）；「推估」是沒有查到可靠來源的經驗值，「借用」是借其他設施的規定。
    /// 來源標「未查證」的，原文打不開（連結失效、檔案太大、網站拒絕自動讀取），數字是搜尋結果的摘要，沒有核對原文；沒有標的都讀過原文。
    /// [S1] 新宿區的公園整備基準：園路的有效幅 180 cm 以上（車椅子可以互相錯身，「望ましい整備」）。未查證（檔案太大）
    ///      https://www.city.shinjuku.lg.jp/content/000466997.pdf
    /// [W1] 川崎市的整備基準（公園）：出入口的有效幅員 120 cm 以上（不得已時 90 cm）、車止め的間隔至少一處 90 cm 以上；主要的園路
    ///      有效幅員 180 cm 以上（不得已時 120 cm，另外每 50 m 以內留輪椅可以迴轉的地方）；園路的兩側要有防止跌落的構造（柵、側壁或 5 cm 以上的立ち上がり）
    ///      https://www.city.kawasaki.jp/500/cmsfiles/contents/0000104/104452/Fukushi_03-5_kouen.pdf
    /// [K1] 石川縣的無障礙整備指針（公園）：長椅的腰掛け板高度 一般用 40–45 cm、扶手兼作站起來時的扶手；水飲み場的飲み口 70–80 cm，下方留高 65 cm、深 45 cm 的空間。
    ///      未查證（連結 404）https://www.pref.ishikawa.lg.jp/kenju/bf-tebiki/documents/0503.pdf
    /// [Y1] 山口縣的整備水準（休憩設備）：長椅的座面高 40–45 cm 程度；兩端設兼作扶手的大扶手、要有靠背（望ましい配慮）；屋外卓的下方留高 60–65 cm、
    ///      深 45 cm 的空間 https://www.pref.yamaguchi.lg.jp/uploaded/attachment/112527.pdf
    /// [Y2] 山口縣的整備水準（水飲み場、自動販賣機）：飲み口高 70–80 cm 程度；下方留給輪椅腳踏板、高 25 cm 程度的空間；販賣機的投幣口和取り出し口
    ///      離地 45–125 cm 程度 https://www.pref.yamaguchi.lg.jp/uploaded/attachment/112526.pdf
    /// [B1] KOMPAN Agora Steel Bench with Backrest（PAR4054）：長 180 cm、寬 52 cm、高 87 cm https://kompan.com/ja/jp/p/par4054
    /// [B2] 旭興進 背付ベンチ（販售頁）：W1220 × D570 × H840 mm，座面高約 437 mm https://anamall.ana.co.jp/shop/g/g0007-7109728/
    /// [P1] Panasonic 照明設計資料（都市・公園照明）：JIS Z 9126:2021 小規模公園的推奨照度 3 lx；公園的全般照明用 4–10 m 程度的 pole 燈；
    ///      pole 燈的間隔一般是取付高度的 3–4 倍 https://www2.panasonic.biz/jp/lighting/plam/manual/plan/urban/
    /// [T1] 東京都都市整備局「都市計画公園・緑地等の概要」（日文標題）：街區公園以誘致距離 250 m、面積 0.25 ha 為標準 https://www.toshiseibi.metro.tokyo.lg.jp/bunyabetsu/ryokuchi_keikan/ryokuchi_gaiyou.html
    /// [V1] サントリー 自販機（スタンダードタイプ）：高 1830 mm、寬 1027–1335 mm、深 660–868 mm。未查證（網站拒絕自動讀取）
    ///      https://www.suntory.co.jp/softdrink/jihanki/vending-machine/standard/
    /// [V2] サントリー コンビ機（2018 年度富士電機製）：W1181 × D731 × H1830 mm。未查證（同上）https://www.suntory.co.jp/group/sbs/business/vending/combi/
    /// [R1] 沖繩縣土木工事設計要領（防護柵）：步道的轉落防止柵高 1.1 m（路外高低差 30 cm 以上等）；防止橫越的柵高 70–80 cm。
    ///      未查證（連結 404）https://www.pref.okinawa.jp/_res/projects/default_project/_page_/001/013/336/2018-03douro06.pdf
    /// [R2] 吳市的步行者用防護柵等設置基準：防止跌落的步行者用防護柵高 1.1 m 為標準，道路窄等不得已時 0.8 m；要設柵的「路側危險區間」包括
    ///      臨河川、水路且路側高 0.5 m 以上，以及臨海、池而被認定危險的區間 https://www.city.kure.lg.jp/uploaded/attachment/26010.pdf
    /// </para>
    /// 座標：入口（公園和外面道路的地界）的中點是原點，園路的地面 y = 0；+Z 往園內（北），+X 是面向園內時的右手邊（東）。
    /// 家具的佔地同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class ParkSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "park";
        public const string DisplayName = "公園";
        /// <summary>約會那張長椅上她坐的位子（西邊那一格）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>同一張長椅上玩家坐的位子（東邊那一格，離主園路近）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會的長椅旁邊、池邊園路上的站立位置（出生點的 id）。</summary>
        public const string HeroineBenchSpawnId = "heroine_bench";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";
        /// <summary>自動販賣機的三個按鈕（PressButton）的物件名稱。</summary>
        public static readonly string[] VendingButtonNames = { "vending_button_1", "vending_button_2", "vending_button_3" };
        /// <summary>三個按鈕的顯示名稱（和 <see cref="VendingButtonNames"/> 一一對應）。</summary>
        public static readonly string[] VendingButtonLabels = { "罐裝咖啡", "綠茶", "熱可可" };
        /// <summary>取物口的空 Transform：流程在這裡放一罐飲料（開口中央，forward 朝外）。</summary>
        public const string VendingSlotName = "vending_slot";

        // ---- 公園的大小 ----

        /// <summary>
        /// 公園（地界）：東西 38 公尺、南北 37 公尺，約 0.14 ha。街區公園的標準是 0.25 ha [T1]；住宅密集的地方常常比標準小，
        /// 這裡取「池子、四張長椅、一圈園路放得下，走到池邊只要十幾公尺」的大小（推估）。
        /// </summary>
        public const float ParkXMin = -19f;
        public const float ParkXMax = 19f;
        public const float ParkZMax = 37f;
        public static float ParkArea => (ParkXMax - ParkXMin) * ParkZMax;
        /// <summary>街區公園的標準面積 0.25 ha [T1]。</summary>
        public const float StandardParkArea = 2500f;

        // ---- 高度 ----

        /// <summary>草地、植栽帶比園路高 4 公分（推估：邊上有緣石）。可走範圍只在園路上，草地走不到。</summary>
        public const float LawnTop = 0.04f;
        /// <summary>園路和草地交界的緣石：寬 12 公分、頂端高 7 公分（推估）。</summary>
        public const float CurbWidth = 0.12f;
        public const float CurbTop = 0.07f;
        /// <summary>
        /// 池的水面比園路低 25 公分、水深 20 公分（推估）。防止跌落的 1.1 m 柵是給危險的路側用的（臨河川、水路的門檻是路側高 0.5 m [R2]），
        /// 這裡很淺，靠園路那一側的護欄用 0.8 m（<see cref="RailingHeight"/>）。
        /// </summary>
        public const float WaterLevel = -0.25f;
        /// <summary>池壁的底（水面下，看不到）。</summary>
        public const float PondWallBottom = -0.45f;

        // ---- 入口和小廣場 ----

        /// <summary>入口的開口寬 3.0 公尺（推估；出入口的有效幅員要 120 cm 以上 [W1]）。開口兩側是門柱，往外是生垣。</summary>
        public const float EntranceHalfWidth = 1.5f;
        /// <summary>門柱（推估）：0.35 × 0.35、高 0.9 公尺，沒有名牌、沒有字。</summary>
        public const float PillarSize = 0.35f;
        public const float PillarHeight = 0.9f;
        /// <summary>門柱的範圍（Rect 的 x、y 是世界的 x、z）。</summary>
        public static Rect PillarRect(int side) => side < 0
            ? Rect.MinMaxRect(-EntranceHalfWidth - PillarSize, 0f, -EntranceHalfWidth, PillarSize)
            : Rect.MinMaxRect(EntranceHalfWidth, 0f, EntranceHalfWidth + PillarSize, PillarSize);
        /// <summary>
        /// 車止め（擋機車、汽車的柱子；推估：直徑 10 公分、高 85 公分）：開口裡左右各一支，中間 1.9 公尺空著
        /// （車止め的間隔至少一處 90 cm 以上 [W1]；「離開」的按壓目標寬 1.4 公尺，兩支柱子都在它外面）。
        /// </summary>
        public static readonly Vector3[] Bollards = { new Vector3(-0.95f, 0f, 0.15f), new Vector3(0.95f, 0f, 0.15f) };
        public const float BollardRadius = 0.05f;
        public const float BollardHeight = 0.85f;
        /// <summary>沿著地界的植栽帶深 1.0 公尺；生垣高 1.0、厚 0.7 公尺（推估）。</summary>
        public const float BoundaryBedDepth = 1.0f;
        public const float HedgeHeight = 1.0f;
        public const float HedgeDepth = 0.7f;
        /// <summary>入口內側的小廣場（鋪面）：入口那一側的植栽帶到主園路的起點。</summary>
        public static readonly Rect Plaza = Rect.MinMaxRect(-4.5f, BoundaryBedDepth, 4.5f, 6.5f);
        /// <summary>入口的開口（植栽帶斷開、鋪面接到地界）。</summary>
        public static readonly Rect EntranceApron = Rect.MinMaxRect(-EntranceHalfWidth, 0f, EntranceHalfWidth, BoundaryBedDepth);

        // ---- 園路 ----

        /// <summary>池邊的園路（東西向）：南緣、北緣（北緣就是池緣石的外緣）。寬 3.25 公尺。</summary>
        public const float PromenadeSouthZ = 16.5f;
        public const float CopingSouthZ = 19.75f;
        /// <summary>池緣石（花崗岩）寬 0.4 公尺（推估），頂端高 8 公分；內緣就是池的輪廓。</summary>
        public const float CopingWidth = 0.4f;
        public const float CopingTop = 0.08f;
        public const float CopingNorthZ = CopingSouthZ + CopingWidth;
        /// <summary>對岸的園路（東西向）。</summary>
        public const float NorthPathSouthZ = 30.8f;
        public const float NorthPathNorthZ = 33.0f;
        /// <summary>兩側的園路（南北向）的內緣、外緣的 |x|。</summary>
        public const float SidePathInnerX = 10.5f;
        public const float SidePathOuterX = 12.3f;
        /// <summary>
        /// 主園路寬 2.4 公尺；池邊 3.25、對岸 2.2、兩側 1.8 公尺。主要的園路有效幅員 180 cm 以上 [W1][S1]。
        /// </summary>
        public const float MainPathHalfWidth = 1.2f;
        public static readonly Rect MainPath = Rect.MinMaxRect(-MainPathHalfWidth, 6.5f, MainPathHalfWidth, PromenadeSouthZ);
        public static readonly Rect Promenade = Rect.MinMaxRect(-SidePathOuterX, PromenadeSouthZ, SidePathOuterX, CopingSouthZ);
        public static readonly Rect WestPath = Rect.MinMaxRect(-SidePathOuterX, CopingSouthZ, -SidePathInnerX, NorthPathSouthZ);
        public static readonly Rect EastPath = Rect.MinMaxRect(SidePathInnerX, CopingSouthZ, SidePathOuterX, NorthPathSouthZ);
        public static readonly Rect NorthPath = Rect.MinMaxRect(-SidePathOuterX, NorthPathSouthZ, SidePathOuterX, NorthPathNorthZ);

        /// <summary>所有的鋪面（園路、廣場、入口）：x、y 是世界的 x、z。</summary>
        public static IEnumerable<Rect> Paths
        {
            get
            {
                yield return EntranceApron;
                yield return Plaza;
                yield return MainPath;
                yield return Promenade;
                yield return WestPath;
                yield return EastPath;
                yield return NorthPath;
            }
        }

        /// <summary>
        /// 草地（比園路高 <see cref="LawnTop"/>）：地界內扣掉園路、廣場和池的那一塊（池的四周另外是一圈草地，見 <see cref="PondZone"/>）。
        /// 生垣、樹、灌木都種在草地上。
        /// </summary>
        public static IEnumerable<Rect> Lawns
        {
            get
            {
                yield return Rect.MinMaxRect(ParkXMin, 0f, -EntranceHalfWidth, BoundaryBedDepth);
                yield return Rect.MinMaxRect(EntranceHalfWidth, 0f, ParkXMax, BoundaryBedDepth);
                yield return Rect.MinMaxRect(ParkXMin, BoundaryBedDepth, Plaza.xMin, Plaza.yMax);
                yield return Rect.MinMaxRect(Plaza.xMax, BoundaryBedDepth, ParkXMax, Plaza.yMax);
                yield return Rect.MinMaxRect(ParkXMin, Plaza.yMax, -MainPathHalfWidth, PromenadeSouthZ);
                yield return Rect.MinMaxRect(MainPathHalfWidth, Plaza.yMax, ParkXMax, PromenadeSouthZ);
                yield return Rect.MinMaxRect(ParkXMin, PromenadeSouthZ, -SidePathOuterX, NorthPathNorthZ);
                yield return Rect.MinMaxRect(SidePathOuterX, PromenadeSouthZ, ParkXMax, NorthPathNorthZ);
                yield return Rect.MinMaxRect(ParkXMin, NorthPathNorthZ, ParkXMax, ParkZMax);
            }
        }

        // ---- 水池 ----

        /// <summary>
        /// 水池：東西 15、南北約 9 公尺（約 128 m²）的圓角長方形，四個角的半徑 2.6 公尺；北岸、東西兩岸有一點起伏（推估）。
        /// 南緣是直的，貼著池邊園路的池緣石；四周都是花崗岩的池緣石（<see cref="CopingWidth"/>），外面是一圈草地（<see cref="PondZone"/>）。
        /// </summary>
        public static readonly Vector3 PondCenter = new Vector3(0f, 0f, 24.6f);
        public const float PondHalfWidth = 7.5f;
        public const float PondHalfDepth = 4.45f;
        public const float PondCornerRadius = 2.6f;
        /// <summary>水池那一圈草地的外框（兩側園路的內緣、池邊園路的北緣、對岸園路的南緣）。</summary>
        public static readonly Rect PondZone = Rect.MinMaxRect(-SidePathInnerX, CopingSouthZ, SidePathInnerX, NorthPathSouthZ);

        /// <summary>水池的輪廓（池緣石的內緣，y = 0），從上面看逆時針（+X 往 +Z 轉）。</summary>
        public static readonly Vector3[] PondOutline = BuildPondOutline();

        static Vector3[] BuildPondOutline()
        {
            var points = new List<Vector3>();
            float a = PondHalfWidth, b = PondHalfDepth, r = PondCornerRadius;
            Vector3 c = PondCenter;
            // 四個角的圓心（東南、東北、西北、西南），每個角 7 段；角和角之間是直線，約每 1.2 公尺一點
            var corners = new[]
            {
                (new Vector2(a - r, -b + r), -90f), (new Vector2(a - r, b - r), 0f), (new Vector2(-a + r, b - r), 90f), (new Vector2(-a + r, -b + r), 180f),
            };
            for (int k = 0; k < 4; k++)
            {
                (Vector2 center, float startDeg) = corners[k];
                for (int i = 0; i < 7; i++)
                {
                    float angle = (startDeg + 90f * i / 7f) * Mathf.Deg2Rad;
                    points.Add(new Vector3(c.x + center.x + Mathf.Cos(angle) * r, 0f, c.z + center.y + Mathf.Sin(angle) * r));
                }
                // 這個角的終點到下一個角的起點：直線
                float endDeg = (startDeg + 90f) * Mathf.Deg2Rad;
                var from = new Vector2(center.x + Mathf.Cos(endDeg) * r, center.y + Mathf.Sin(endDeg) * r);
                (Vector2 nextCenter, float nextStart) = corners[(k + 1) % 4];
                var to = new Vector2(nextCenter.x + Mathf.Cos(nextStart * Mathf.Deg2Rad) * r, nextCenter.y + Mathf.Sin(nextStart * Mathf.Deg2Rad) * r);
                int steps = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(from, to) / 1.2f));
                for (int i = 0; i < steps; i++)
                {
                    Vector2 p = Vector2.Lerp(from, to, (float)i / steps);
                    points.Add(new Vector3(c.x + p.x, 0f, c.z + p.y));
                }
            }
            // 北岸、東西兩岸的起伏（南緣保持直線：池邊園路的池緣石和護欄是直的）
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                float south = Mathf.InverseLerp(c.z - b + r * 0.6f, c.z - b + r * 1.6f, p.z); // 南邊 0、往北漸漸到 1
                Vector3 outward = new Vector3(p.x - c.x, 0f, (p.z - c.z) * (a / b)).normalized;
                float wave = 0.28f * Mathf.Sin(p.x * 0.55f + 0.6f) + 0.18f * Mathf.Sin(p.z * 0.9f + 1.3f);
                points[i] = p + outward * (wave * south);
            }
            return points.ToArray();
        }

        /// <summary>點（水平）是否在水池的輪廓內（往外擴 margin 公尺）。</summary>
        public static bool InPond(Vector3 p, float margin = 0f)
        {
            Vector3[] outline = PondOutline;
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector3 a = outline[i], b = outline[j];
                if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            if (inside || margin <= 0f) return inside;
            return DistanceToPondEdge(p) < margin;
        }

        /// <summary>點（水平）到水池輪廓的距離。</summary>
        public static float DistanceToPondEdge(Vector3 p)
        {
            Vector3[] outline = PondOutline;
            float best = float.PositiveInfinity;
            var q = new Vector2(p.x, p.z);
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                var a = new Vector2(outline[j].x, outline[j].z);
                var b = new Vector2(outline[i].x, outline[i].z);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        // ---- 護欄 ----

        /// <summary>
        /// 池邊園路靠水池那一側的護欄（擬木柵：做成木頭樣子的混凝土柱和橫木，日本公園的水邊很常見；推估）。
        /// 高 0.80 公尺（借用道路的規定）：步行者用的防護柵標準 1.1 m、不得已時 0.8 m [R2]；1.1 m 是給危險的路側用的，
        /// 這裡水面只低 25 公分、水深 20 公分，用 0.8 m（防止橫越的柵也是 70–80 cm [R1]）。園路的兩側要有防止跌落的構造 [W1]：
        /// 這裡是護欄和池緣石。坐著的眼睛 1.15 公尺，看得到水池。柱子每 1.5 公尺左右一支。
        /// </summary>
        public const float RailingHeight = 0.80f;
        public const float RailingZ = CopingSouthZ + 0.10f;
        public const float RailingFromX = -SidePathInnerX + 0.2f;
        public const float RailingToX = SidePathInnerX - 0.2f;
        public const float RailingPostRadius = 0.055f;
        public const float RailingSpacing = 1.5f;

        // ---- 長椅、座位 ----

        /// <summary>
        /// 座面高 0.46 公尺（合約，和電車長椅一樣：<see cref="TrainCarSpec.SeatSurfaceHeight"/>）。公園長椅的座面一般是 40–45 cm [K1][Y1]、
        /// 市售品約 437 mm [B2]；這裡高 1–2 公分，是因為她和乘客的坐姿照 0.46 調好（座面低了她會懸空、裙裝乘客的 R16 檢查沒過，見 CafeSpec）。
        /// </summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.42 公尺（合約 0.40–0.46；長椅整體深 52–57 cm [B1][B2]，扣掉椅背和後腳；推估）。</summary>
        public const float SeatDepth = 0.42f;
        /// <summary>座板（木條）的厚度（推估）。</summary>
        public const float SeatThickness = 0.04f;
        /// <summary>每人的寬 0.58 公尺：3 人座長 1.80 公尺（W1800 [B1]），2 人座長 1.23 公尺（W1220 [B2]）。</summary>
        public const float SeatPitch = 0.58f;
        /// <summary>座墊方塊的寬（相鄰兩格之間留 4 公釐的縫）。</summary>
        public const float SeatWidth = SeatPitch - 0.004f;
        /// <summary>兩端的鑄鋁側框（含扶手）的厚度（推估）。</summary>
        public const float BenchEndFrame = 0.035f;
        /// <summary>椅背頂端 0.80 公尺（市售品的總高 0.84–0.87 [B1][B2]，扣掉扶手和框；推估）、往後仰 12 度（推估）。</summary>
        public const float BackrestTop = 0.80f;
        public const float BackrestTilt = 12f;
        public const float BackrestThickness = 0.035f;
        /// <summary>扶手頂端（座面上 20 公分，站起來時可以撐；推估）。公園長椅的兩端要有兼作扶手的扶手 [K1][Y1]。</summary>
        public const float ArmrestTop = 0.66f;
        /// <summary>座墊中心往後到長椅最後面（後仰的椅背和後腳）的距離；往前到座墊前緣是 <see cref="SeatDepth"/> ÷ 2。長椅整體深 0.56 公尺（D520–570 [B1][B2]）。</summary>
        public const float BenchBackReach = 0.35f;
        /// <summary>前腳、橫桿比座墊前緣往後縮的距離（合約：座墊前緣的下面不能有更突出的東西）。</summary>
        public const float FrontLegSetback = 0.06f;
        /// <summary>坐姿的髖關節離椅背約 0.13 公尺（同 <see cref="TrainCarSpec.HipsFromBackrest"/>）：臀部位置比座墊中心往後這麼多。</summary>
        public const float HipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿（髖到膝）長 0.362 公尺；膝蓋要在座墊前緣前面至少 3 公分（DESIGN.md §5 M5 第五批 C）。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        /// <summary>站起來時往前離開座位的距離（落在長椅前面的園路上）。</summary>
        public const float StandOffset = 0.55f;
        /// <summary>
        /// date_seat_player 站起來時另外往右手邊（東，主園路那一側）移的距離：離 heroine_bench 遠一點，她站在那裡時你照樣能坐下、站起。
        /// </summary>
        public const float PlayerDateStandSide = 0.25f;
        /// <summary>可走範圍和家具（長椅、販賣機、飲水台、告示牌）之間留的距離：頭的半徑 0.12 公尺再加 3 公分（同 CafeSpec）。</summary>
        public const float FurnitureClearance = 0.15f;

        /// <summary>一張長椅：座位那一排的中心（地面）、面向（yaw，90 的倍數）、幾格、是不是約會的那一張。</summary>
        public readonly struct Bench
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Yaw;
            public readonly int Seats;
            public readonly bool IsDate;

            public Bench(string name, Vector3 center, float yaw, int seats, bool isDate)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                Yaw = yaw;
                Seats = seats;
                IsDate = isDate;
            }

            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            /// <summary>座位面向的方向（水平）。</summary>
            public Vector3 Facing => Rotation * Vector3.forward;
            /// <summary>座位的右手邊（同 SeatSpot.RightDirection）。</summary>
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            /// <summary>長椅的全長（含兩端的側框）。</summary>
            public float Length => Seats * SeatPitch + 2f * BenchEndFrame;
            /// <summary>第 i 格座墊中心正下方的地面（i = 0 在左手邊）。</summary>
            public Vector3 SeatCenter(int i) => Center + Right * ((i - (Seats - 1) / 2f) * SeatPitch);
            /// <summary>長椅自己的座標：原點在座位那一排的中心（地面），+Z 是面向，+X 是右手邊。</summary>
            public Matrix4x4 Frame => Matrix4x4.TRS(Center, Rotation, Vector3.one);

            /// <summary>長椅佔的地（x、y 是世界的 x、z）：左右到兩端的側框，前到座墊前緣，後到椅背和後腳。</summary>
            public Rect Footprint
            {
                get
                {
                    Matrix4x4 f = Frame;
                    Vector3 a = f.MultiplyPoint3x4(new Vector3(-Length / 2f, 0f, -BenchBackReach));
                    Vector3 b = f.MultiplyPoint3x4(new Vector3(Length / 2f, 0f, SeatDepth / 2f));
                    return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
                }
            }

            /// <summary>可走範圍要扣掉的長方形（往外加上 <see cref="FurnitureClearance"/>）。</summary>
            public Rect Blocked
            {
                get
                {
                    Rect r = Footprint;
                    return Rect.MinMaxRect(r.xMin - FurnitureClearance, r.yMin - FurnitureClearance, r.xMax + FurnitureClearance, r.yMax + FurnitureClearance);
                }
            }
        }

        /// <summary>
        /// 四張長椅（都是木條座板、鑄鋁側框、背付）：
        /// <list type="bullet">
        /// <item>約會的長椅（2 人座）：池邊園路的南緣、主園路西邊 2.4 公尺，面向水池（北）。旁邊（東端）有一盞公園燈。</item>
        /// <item>池邊的長椅（3 人座）：主園路東邊，面向水池。</item>
        /// <item>廣場的長椅（3 人座）：入口廣場的西側，面向東（自動販賣機那一側）。</item>
        /// <item>對岸的長椅（3 人座）：對岸園路的北緣，面向水池（南）。</item>
        /// </list>
        /// 第一張一定是約會的長椅。
        /// </summary>
        public static readonly Bench[] Benches =
        {
            new Bench("約會的長椅", new Vector3(-3.6f, 0f, 16.95f), 0f, 2, true),
            new Bench("池邊的長椅", new Vector3(5.6f, 0f, 16.95f), 0f, 3, false),
            new Bench("廣場的長椅", new Vector3(-4.12f, 0f, 3.2f), 90f, 3, false),
            new Bench("對岸的長椅", new Vector3(3.2f, 0f, 32.62f), 180f, 3, false),
        };

        public static Bench DateBench => Benches[0];

        /// <summary>一個座位（<c>SeatSpot.Configure</c> 的三個參數，加上位置和面向）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly string BenchName;
            /// <summary>座墊中心正下方的地面（y = 0）：就是 SeatSpot.SitPosition。</summary>
            public readonly Vector3 Center;
            public readonly Vector3 Facing;
            public readonly float StandOffset;
            public readonly float StandSideOffset;
            public readonly bool IsDate;

            public Seat(string name, string benchName, Vector3 center, Vector3 facing, float standOffset, float standSideOffset, bool isDate)
            {
                Name = name;
                BenchName = benchName;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing;
                StandOffset = standOffset;
                StandSideOffset = standSideOffset;
                IsDate = isDate;
            }

            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            /// <summary>站起來之後站的位置（同 SeatSpot.StandPosition）。</summary>
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            /// <summary>座墊（方塊）的中心：頂面就是座面（<see cref="SeatSurfaceHeight"/>）。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SeatSurfaceHeight - SeatThickness / 2f, Center.z);
            /// <summary>坐姿的臀部位置（水平，同 SeatSpot.HipsPoint 的 x、z）。</summary>
            public Vector3 HipsPoint => Center - Facing * HipsBackOffset;
        }

        /// <summary>全部 11 個座位（每張長椅從左手邊數過來）。約會的長椅：左邊（西）是她、右邊（東）是玩家。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            foreach (Bench bench in Benches)
            {
                for (int i = 0; i < bench.Seats; i++)
                {
                    string name = SeatObjectName;
                    float side = 0f;
                    if (bench.IsDate)
                    {
                        name = i == 0 ? HeroineDateSeatName : PlayerDateSeatName;
                        if (i == 1) side = PlayerDateStandSide;
                    }
                    list.Add(new Seat(name, bench.Name, bench.SeatCenter(i), bench.Facing, StandOffset, side, bench.IsDate));
                }
            }
            return list.ToArray();
        }

        public static Seat HeroineDateSeat => FindSeat(HeroineDateSeatName);
        public static Seat PlayerDateSeat => FindSeat(PlayerDateSeatName);

        static Seat FindSeat(string name)
        {
            foreach (Seat s in Seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        // ---- 自動販賣機、回收箱、飲水台、告示牌 ----

        /// <summary>
        /// 飲料自動販賣機：高 1.83、寬 1.03、深 0.73 公尺（高 1830 mm、寬 1027–1335、深 660–868 [V1]；W1181 × D731 × H1830 [V2]）。
        /// 放在入口廣場的東側、背靠草地，面向西（廣場）。沒有任何字和商標，商品是純色的罐子。
        /// </summary>
        public const float VendingWidth = 1.03f;
        public const float VendingDepth = 0.73f;
        public const float VendingHeight = 1.83f;
        public static readonly Vector3 VendingCenter = new Vector3(Plaza.xMax - 0.05f - VendingDepth / 2f, 0f, 5.0f);
        public const float VendingYaw = -90f;
        /// <summary>販賣機自己的座標：原點在佔地中心（地面），+Z 是正面朝外的方向，+X 是機器自己的右手邊（從正面看是左邊）。</summary>
        public static Matrix4x4 VendingFrame => Matrix4x4.TRS(VendingCenter, Quaternion.Euler(0f, VendingYaw, 0f), Vector3.one);
        public static Vector3 VendingFacing => Quaternion.Euler(0f, VendingYaw, 0f) * Vector3.forward;
        public static Rect VendingFootprint => RotatedFootprint(VendingCenter, VendingYaw, VendingWidth, VendingDepth);
        /// <summary>三個按鈕（推估）：中心高 1.00 公尺，橫排、間隔 0.18 公尺，每個 14 × 9 公分、凸出 1.5 公分。</summary>
        public const float VendingButtonHeight = 1.00f;
        public const float VendingButtonSpacing = 0.18f;
        public static readonly Vector3 VendingButtonSize = new Vector3(0.14f, 0.09f, 0.03f);
        /// <summary>
        /// 取物口（推估）：開口中心高 0.30、寬 0.56、高 0.16 公尺，在正面中央偏左（從正面看）。一般機型的取物口在下面；
        /// 無障礙的機型是離地 45–125 cm [Y2]，這裡做一般機型。
        /// </summary>
        public const float VendingSlotHeight = 0.30f;
        public const float VendingSlotWidth = 0.56f;
        public const float VendingSlotOpening = 0.16f;
        public const float VendingSlotSide = 0.08f;

        /// <summary>空罐回收箱（推估：寬 0.45、深 0.40、高 0.90 公尺）：販賣機的南邊，一樣面向西。</summary>
        public const float RecycleWidth = 0.45f;
        public const float RecycleDepth = 0.40f;
        public const float RecycleHeight = 0.90f;
        public static readonly Vector3 RecycleCenter = new Vector3(Plaza.xMax - 0.05f - RecycleDepth / 2f, 0f, 3.95f);
        public static Rect RecycleFootprint => RotatedFootprint(RecycleCenter, VendingYaw, RecycleWidth, RecycleDepth);

        /// <summary>
        /// 飲水台：飲み口高 0.75 公尺（70–80 cm [Y2][K1]），石材的台座在後面、水盤往前伸出，下方空著給輪椅的膝蓋和腳踏板
        /// （腳踏板要高 25 cm 程度的空間 [Y2]）。
        /// 廣場的西北角，面向東。佔地 0.5 × 0.55 公尺（推估）。
        /// </summary>
        public const float FountainHeight = 0.75f;
        /// <summary>
        /// 水盤的下緣（輪椅的膝蓋從這裡下面伸進去）：高 65 公分（推估：[K1] 的 65 cm 未查證；讀過原文的是山口縣屋外卓的下方空間，
        /// 高 60–65、深 45 cm [Y1]）。
        /// </summary>
        public const float FountainBasinBottom = 0.65f;
        public static readonly Vector3 FountainCenter = new Vector3(-3.95f, 0f, 5.2f);
        public const float FountainYaw = 90f;
        public const float FountainWidth = 0.50f;
        public const float FountainDepth = 0.55f;
        public static Rect FountainFootprint => RotatedFootprint(FountainCenter, FountainYaw, FountainWidth, FountainDepth);

        /// <summary>
        /// 入口旁的告示牌（利用案內）：只有抽象的圖形（公園的平面圖：綠色的草地、藍色的池、灰色的園路），沒有任何字。
        /// 板面寬 1.0、高 0.7，下緣 0.95 公尺（推估）；廣場的西南角，面向東（入口進來的人看得到）。
        /// </summary>
        public static readonly Vector3 BoardCenter = new Vector3(-2.7f, 0f, 1.65f);
        public const float BoardYaw = 90f;
        public const float BoardWidth = 1.0f;
        public const float BoardHeight = 0.7f;
        public const float BoardBottom = 0.95f;
        public const float BoardThickness = 0.12f;
        public static Rect BoardFootprint => RotatedFootprint(BoardCenter, BoardYaw, BoardWidth, BoardThickness);

        /// <summary>面向 yaw（90 的倍數）、寬 width（左右）、深 depth（前後）的東西佔的地（x、y 是世界的 x、z）。</summary>
        public static Rect RotatedFootprint(Vector3 center, float yaw, float width, float depth)
        {
            bool turned = Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;
            float sx = turned ? depth : width, sz = turned ? width : depth;
            return Rect.MinMaxRect(center.x - sx / 2f, center.z - sz / 2f, center.x + sx / 2f, center.z + sz / 2f);
        }

        // ---- 公園燈 ----

        /// <summary>
        /// 公園燈（post-top 型的庭園燈）：燈具中心高 4.0 公尺（公園的全般照明用 4–10 m [P1]，小公園取最低的 4 m），
        /// 間隔不超過取付高度的 4 倍（3–4 倍 [P1]）。光色是暖白色（溫白色 3500 K 左右；推估）。
        /// 會投影子的只有兩盞：入口廣場、約會的長椅旁（見 <see cref="Lamps"/>）。
        /// </summary>
        public const float LampHeight = 4.0f;
        public const float LampSpacingFactor = 4f;
        public const float LampPoleRadius = 0.065f;
        public static readonly Color LampColor = new Color(1f, 0.86f, 0.70f);

        public readonly struct Lamp
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly bool Shadows;

            public Lamp(string name, Vector3 position, bool shadows)
            {
                Name = name;
                Position = new Vector3(position.x, 0f, position.z);
                Shadows = shadows;
            }
        }

        public const string PlazaLampName = "公園燈（廣場）";
        public const string BenchLampName = "公園燈（約會的長椅旁）";

        /// <summary>
        /// 七盞公園燈：廣場、主園路、約會的長椅旁（東端，照得到兩個人的臉）、池邊的長椅旁、西側園路的轉角、對岸兩盞（坐在約會的長椅上看得到）。
        /// </summary>
        public static readonly Lamp[] Lamps =
        {
            new Lamp(PlazaLampName, new Vector3(-2.8f, 0f, 6.15f), true),
            new Lamp("公園燈（主園路）", new Vector3(1.75f, 0f, 11.5f), false),
            new Lamp(BenchLampName, new Vector3(-2.55f, 0f, 16.80f), true),
            new Lamp("公園燈（池邊的長椅旁）", new Vector3(8.6f, 0f, 16.80f), false),
            new Lamp("公園燈（西側園路）", new Vector3(-12.75f, 0f, 18.2f), false),
            new Lamp("公園燈（對岸・西）", new Vector3(-5.5f, 0f, 33.4f), false),
            new Lamp("公園燈（對岸・東）", new Vector3(5.5f, 0f, 33.4f), false),
        };

        // ---- 出生點 ----

        /// <summary>start：入口內側 1.0 公尺、開口的正中間，面向園內（+Z，背對入口）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(0f, 0f, 1.0f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_bench 在她的座位前方多遠、往玩家那一格偏多少。</summary>
        public const float HeroineBenchForward = 0.78f;
        public const float HeroineBenchSideways = 0.06f;
        /// <summary>
        /// heroine_bench：約會的長椅前面、她那一格（西）的前方 0.78 公尺（池邊的園路上），面向長椅（南）。
        /// 兩個約會座位離它都在 1.0 公尺內（乘客系統不會把人放在 heroine_* 出生點 1.2 公尺內的座位，所以這張長椅一定空著）；
        /// 玩家從主園路（東邊）走過來，不用經過她；玩家的座位和站起來的位置離它都超過 0.75 公尺（她站著時的範圍是 0.6）；
        /// 她坐下之後，這個位置也在她膝蓋的範圍（0.35）外面。
        /// </summary>
        public static Vector3 HeroineBenchSpot => DateBench.SeatCenter(0) + DateBench.Facing * HeroineBenchForward + DateBench.Right * HeroineBenchSideways;
        public const float HeroineBenchYaw = 180f;

        // ---- 背景人物（乘客系統）站的位置 ----

        /// <summary>
        /// 站著的人：販賣機旁（等著買）、池邊的護欄旁（東段，看著水池）、對岸的路燈下（看著水池）。
        /// 都不在約會的長椅和水池之間，也不在「離開」的視線上。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            (new Vector3(3.2f, 0f, 3.75f), 25f, "販賣機旁"),
            (new Vector3(7.2f, 0f, 19.2f), 0f, "池邊的護欄旁"),
            (new Vector3(-5.5f, 0f, 32.3f), 180f, "對岸的路燈下"),
        };

        /// <summary>
        /// 白天多出來的、站著的人（第八批 W4-F：星期六下午的公園，人比晚上多一點；晚上不放）：池子兩側的園路、廣場東側、對岸園路的東段。
        /// 都在可走範圍裡、彼此和原本的位置隔 1.0 公尺以上、離 heroine_bench 和散步的活動點 2 公尺以上，
        /// 不在約會的長椅和水池之間、不在從長椅看「離開」的視線上、不在從 start 走到長椅的路上（PlayMode 的 DaytimePlayTests 檢查）。
        /// 實際有幾個人站著照流程給的人數（DateSpots 的密度）決定，這裡只多給幾個位置。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] DaytimePassengerSpots =
        {
            (new Vector3(11.6f, 0f, 25.0f), 270f, "東側園路（看著水池）"),
            (new Vector3(-11.6f, 0f, 23.5f), 90f, "西側園路（看著水池）"),
            (new Vector3(2.9f, 0f, 5.8f), 330f, "廣場的東側"),
            (new Vector3(6.8f, 0f, 32.0f), 180f, "對岸園路的東段（看著水池）"),
        };

        // ---- 可走範圍 ----

        /// <summary>玩家中心和園路邊緣（緣石、草地）保持的距離。</summary>
        public const float PathEdgeMargin = 0.2f;
        /// <summary>玩家中心和生垣、門柱、護欄、燈柱、車止め保持的距離。</summary>
        public const float WallMargin = 0.3f;
        /// <summary>玩家中心和地界保持的距離：「離開」的按壓目標從地界往園內伸 0.2 公尺，鏡頭不能進到它裡面（同 CafeSpec.DoorWallMargin）。</summary>
        public const float ExitClearZ = 0.35f;
        /// <summary>相鄰的長方形重疊這麼多，接縫不會卡住。</summary>
        const float Overlap = 0.1f;

        /// <summary>入口的開口、廣場、主園路、池邊、兩側、對岸的園路裡可以走的長方形（還沒扣掉家具）。</summary>
        public static IEnumerable<Rect> WalkRects
        {
            get
            {
                float hedgeEdge = BoundaryBedDepth + PathEdgeMargin;
                yield return Rect.MinMaxRect(-EntranceHalfWidth + WallMargin, ExitClearZ, EntranceHalfWidth - WallMargin, hedgeEdge + Overlap);
                yield return Rect.MinMaxRect(Plaza.xMin + PathEdgeMargin, hedgeEdge, Plaza.xMax - PathEdgeMargin, Plaza.yMax - PathEdgeMargin);
                yield return Rect.MinMaxRect(MainPath.xMin + PathEdgeMargin, Plaza.yMax - PathEdgeMargin - Overlap, MainPath.xMax - PathEdgeMargin, PromenadeSouthZ + PathEdgeMargin + Overlap);
                yield return Rect.MinMaxRect(Promenade.xMin + PathEdgeMargin, PromenadeSouthZ + PathEdgeMargin, Promenade.xMax - PathEdgeMargin, RailingZ - WallMargin);
                yield return Rect.MinMaxRect(WestPath.xMin + PathEdgeMargin, RailingZ - WallMargin - Overlap, WestPath.xMax - PathEdgeMargin, NorthPathSouthZ + PathEdgeMargin + Overlap);
                yield return Rect.MinMaxRect(EastPath.xMin + PathEdgeMargin, RailingZ - WallMargin - Overlap, EastPath.xMax - PathEdgeMargin, NorthPathSouthZ + PathEdgeMargin + Overlap);
                yield return Rect.MinMaxRect(NorthPath.xMin + PathEdgeMargin, NorthPathSouthZ + PathEdgeMargin, NorthPath.xMax - PathEdgeMargin, NorthPathNorthZ - PathEdgeMargin);
            }
        }

        /// <summary>可走範圍要扣掉的長方形：長椅、販賣機、回收箱、飲水台、告示牌（加上 <see cref="FurnitureClearance"/>）、門柱（加上 <see cref="WallMargin"/>）。</summary>
        public static IEnumerable<(string name, Rect blocked)> BlockedRects
        {
            get
            {
                foreach (Bench b in Benches) yield return (b.Name, b.Blocked);
                yield return ("自動販賣機", Grow(VendingFootprint, FurnitureClearance));
                yield return ("回收箱", Grow(RecycleFootprint, FurnitureClearance));
                yield return ("飲水台", Grow(FountainFootprint, FurnitureClearance));
                yield return ("告示牌", Grow(BoardFootprint, FurnitureClearance));
                yield return ("門柱", Grow(PillarRect(-1), WallMargin));
                yield return ("門柱", Grow(PillarRect(1), WallMargin));
            }
        }

        /// <summary>可走範圍要扣掉的圓：公園燈的燈柱、車止め（加上 <see cref="WallMargin"/>）。</summary>
        public static IEnumerable<(string name, Vector3 center, float radius)> BlockedCircles
        {
            get
            {
                foreach (Lamp lamp in Lamps) yield return (lamp.Name, lamp.Position, LampPoleRadius + WallMargin);
                foreach (Vector3 b in Bollards) yield return ("車止め", b, BollardRadius + WallMargin);
            }
        }

        public static Rect Grow(Rect r, float margin) => Rect.MinMaxRect(r.xMin - margin, r.yMin - margin, r.xMax + margin, r.yMax + margin);

        /// <summary>
        /// 可走範圍：入口的開口、廣場、主園路、池邊、兩側和對岸的園路（離園路的邊緣 <see cref="PathEdgeMargin"/>、離護欄 <see cref="WallMargin"/>），
        /// 扣掉家具、燈柱、車止め、門柱。草地、植栽、水池都走不到。地面是平的（y = 0）。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea();
            foreach (Rect r in WalkRects) area.AddArea(r.xMin, r.xMax, r.yMin, r.yMax);
            foreach ((string _, Rect b) in BlockedRects) area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            foreach ((string _, Vector3 center, float radius) in BlockedCircles) area.BlockCircle(center, radius);
            return area;
        }

        /// <summary>從 start 走到 heroine_bench 的路線（轉角的點）：主園路 → 池邊的園路往西 → 約會的長椅前面。</summary>
        public static Vector3[] PathToHeroineBench => new[]
        {
            StartSpot, new Vector3(0f, 0f, 16.9f), new Vector3(-2.0f, 0f, 18.3f), HeroineBenchSpot,
        };

        // ---- 預算（和住家街道同一個等級：街道是 Renderer 約 290 個、三角形約 18 萬、即時燈 15 盞） ----

        /// <summary>即時燈的上限（公園燈 7、販賣機 1、路燈 1、月光 1）。</summary>
        public const int MaxRealtimeLights = 12;
        /// <summary>會投影子的即時燈的上限（交辦：2 盞以內）。</summary>
        public const int MaxShadowedLights = 2;
        public const int MaxRenderers = 160;
        public const int MaxTriangles = 150000;
    }
}
