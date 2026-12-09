using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊（地點 beach）的尺寸與配置：秋天星期六的傍晚，海邊公園的木棧道（濱海步道），太陽在海平面上方不高的地方。
    /// 兩個人搭電車到海邊，沿著步道散步、在展望台的欄杆邊看太陽沉進海裡、到步道盡頭的沙灘上撿貝殼。
    /// <para>
    /// 配置（座標見下面）：玩家從防風林（黑松）中間的小路走出來（start），前面就是沿著海岸的木棧道（東西向，寬 3.6 公尺），
    /// 靠海那一側是 1.1 公尺的欄杆，欄杆外面往下是石砌的護岸和沙灘、海。步道內側（陸地那一側）是一條種著芒草的植栽帶、三張面海的長椅、
    /// 路燈和黑松林。步道中段往海那一側伸出一座小的展望台（看夕陽的地方）；步道的西端接到一片和步道一樣高的沙地（被風吹上來的砂丘頂，
    /// 前緣是颱風季被浪削出來的小濱崖），撿貝殼在那裡；東端用一段橫過步道的欄杆收起來（盡頭）。
    /// </para>
    /// <para>
    /// 數字後面註明來源（2026-12-10 查的；網址在下面）；「推估」是沒有查到可靠來源的經驗值，「借用」是借其他設施的規定。
    /// 「查過」的都讀過原文（WebFetch 讀頁面、PDF 用自己寫的小工具抽文字）；「未查證」是只看到搜尋結果的摘要，沒有讀到原文。
    /// [R1] 吳市「步行者用防護柵等設置基準」：步行者用防護柵（防止跌落）的高度從路面到柵的上端以 1.1 m 為標準，不得已時 0.8 m；
    ///      臨海、臨池、被認定危險的區間要設。查過 https://www.city.kure.lg.jp/uploaded/attachment/26010.pdf
    /// [R2] 維基百科「防護柵 (道路)」：步行者自轉車用柵，防止跌落的從路面到上端 1.1 m（以成人的重心高度決定），為了不顯得壓迫，除了特別的情況以 1.2 m 以下為宜；
    ///      人會聚集、停留的區間用強度較高的 SP 種。查過 https://ja.wikipedia.org/wiki/防護柵_(道路)
    /// [D1] 樂天市場 ecoloquia 的烏木（ボルネオアイアンウッド）床板：斷面 20×90、20×105、20×120、30×105 mm，長 1–4 m；說明寫著耐鹽害、用在海岸的木棧道。
    ///      查過 https://item.rakuten.co.jp/ecoloquia/c/0000000118/
    /// [D2] 硬木床板的施工說明：板和板之間留 5 mm 以上的縫（天然木會伸縮）。未查證（PDF，只看到搜尋摘要）https://www.advan.co.jp/download/wooddeck_sekou.pdf
    /// [P1] Panasonic 照明設計資料（都市・公園照明）：公園的全般照明用 4–10 m 程度的燈柱；廣場的燈柱間隔約取付高度的 3–4 倍。查過
    ///      https://www2.panasonic.biz/jp/lighting/plam/manual/plan/urban/
    /// [B1] 山口縣的整備水準（休憩設備）：長椅的座面高 40–45 cm 程度。借用 ParkSpec 的 [Y1]（前一位幫手讀過原文，我沒有重讀）。
    /// [K1] 維基百科「クロマツ」（黑松）：樹高 20–40 m，樹皮灰黑、厚、縱向裂開，老木呈龜甲狀剝落；針葉長 6–18 cm；種在海岸當防風、防潮林。查過
    ///      https://ja.wikipedia.org/wiki/クロマツ
    /// [G1] 維基百科「ススキ」（芒草）：日本本土高 1–2 m；花穗長 20–30 cm、分成十幾支，起初偏紅、結種後長出白毛整支變白；夏到秋。查過
    ///      https://ja.wikipedia.org/wiki/ススキ
    /// [S1] 維基百科「サクラガイ」（櫻花貝）：殼長 20 mm、殼表桃色，殼常被打上沙灘。查過 https://ja.wikipedia.org/wiki/サクラガイ
    /// [A1] 維基百科「Angular diameter」：從地球看太陽的視直徑 31′27″–32′32″（約 0.53 度）。查過 https://en.wikipedia.org/wiki/Angular_diameter
    /// [L1] 海上保安廳的資料：防波堤的先端標示，進港時左側（左げん）是綠、右側（右げん）是紅；碼頭的先端可以用白色。未查證（PDF，只看到搜尋摘要）
    ///      https://www6.kaiho.mlit.go.jp/01kanku/kushiro/info/index_kouro-hyoushiki_kanihyoushiki/secchi_jirei.pdf
    /// [F1] 新潟港海岸的養濱報告（日本海一側、看得到夕陽沉進海裡的海岸）：陸側的前濱坡度約 1/12.5、海側的外濱坡度約 1/30。未查證（PDF 有加密，只看到搜尋摘要）
    ///      https://pwrc.or.jp/s-pdf/1009-p056-059.pdf
    /// </para>
    /// 座標：入口小路和步道交會的地方（步道陸地那一側的邊）是原點，步道的地面 y = 0；+Z 往海，+X 是面向海時的右手邊（步道往東）。
    /// 家具的佔地同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class BeachSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "beach";
        public const string DisplayName = "海邊";
        /// <summary>她的出生點：start 旁邊（並肩，相距 0.8 公尺、面向同一邊；兩個人是一起到的）。</summary>
        public const string HeroineStartSpawnId = "heroine_start";
        /// <summary>座位（長椅的每一格）的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        /// <summary>活動點的 id（STORY-DATA.md 第 9 節的表，一個字都不能改）和給人看的名稱。</summary>
        public const string BoardwalkActivityId = "boardwalk";
        public const string BoardwalkActivityName = "步道散步";
        public const string SunsetActivityId = "sunset";
        public const string SunsetActivityName = "看夕陽";
        public const string ShellsActivityId = "shells";
        public const string ShellsActivityName = "撿貝殼";

        /// <summary>貝殼的群組（之後的任務會讓玩家撿起來：每個貝殼是這個群組底下的一個物件，名稱見 <see cref="Shells"/>）。</summary>
        public const string ShellsGroupName = "shells";

        // ---- 高度 ----

        /// <summary>步道（木棧道）的地面。可走範圍全部是平的（y = 0）：步道、入口的小路、西端的沙地。</summary>
        public const float DeckTop = 0f;
        /// <summary>床板的厚度 3 公分（烏木床板 20–30 mm [D1]）。</summary>
        public const float DeckBoardThickness = 0.03f;
        /// <summary>步道邊緣的封邊板（遮住根太）從地面往下 0.22 公尺（推估）。</summary>
        public const float DeckFasciaDepth = 0.22f;
        /// <summary>步道陸地那一側的地面（黑松林的林床）：比步道低 15 公分（推估：木棧道架在林床上）。</summary>
        public const float LandGround = -0.15f;
        /// <summary>
        /// 現在（傍晚的潮位）的海面：比步道低 2.4 公尺（推估）。站著的眼睛離海面約 3.9 公尺，海平線只比水平低 0.06 度。
        /// </summary>
        public const float SeaLevel = -2.40f;
        /// <summary>護岸腳下的沙灘：比步道低 1.3 公尺（推估：護岸前面的沙灘被浪掏低了一些，這是有護岸的海岸常見的樣子）。</summary>
        public const float SeawallToeHeight = -1.30f;
        /// <summary>石砌護岸的斜度：每往下 1 公尺，往海那一側出去 0.3 公尺（推估）。</summary>
        public const float SeawallBatter = 0.30f;

        // ---- 步道 ----

        /// <summary>步道（木棧道）的西端、東端：長 51.6 公尺（交辦：50–60 公尺）。西端接到沙地，東端用一段橫過步道的欄杆收起來。</summary>
        public const float PromenadeWestX = -25.6f;
        public const float PromenadeEastX = 26.0f;
        public static float PromenadeLength => PromenadeEastX - PromenadeWestX;
        /// <summary>步道陸地那一側的邊、靠海那一側的邊（護岸的頂）：寬 3.62 公尺（交辦：3–4 公尺）。</summary>
        public const float PromenadeLandZ = 0f;
        public const float PromenadeSeaZ = 3.62f;
        public static float PromenadeWidth => PromenadeSeaZ - PromenadeLandZ;
        /// <summary>
        /// 床板：寬 12 公分（20×120 [D1]）、板縫 5 公釐（[D2]），橫鋪（板子的長邊和步道的方向垂直，走起來一片一片地過）。
        /// 貼圖一張 = 1.25 公尺（10 片板子）。
        /// </summary>
        public const float DeckBoardWidth = 0.12f;
        public const float DeckBoardGap = 0.005f;
        public const float DeckBoardPitch = DeckBoardWidth + DeckBoardGap;

        // ---- 欄杆 ----

        /// <summary>
        /// 欄杆高 1.10 公尺（防止跌落的步行者用防護柵：從路面到上端 1.1 m [R1][R2]；這裡臨海、下面是 1.3 公尺高的護岸，屬於要設柵的區間 [R1]）。
        /// 扶手是一片寬 14 公分的木頭（可以把手肘靠在上面），下面是不鏽鋼的直欄（間隔 12 公分），木頭的柱子每 2 公尺一支。
        /// </summary>
        public const float RailingHeight = 1.10f;
        public const float HandrailWidth = 0.14f;
        public const float HandrailThickness = 0.05f;
        /// <summary>欄杆的中心線（靠海那一側的邊往內 17 公分）。</summary>
        public const float RailingZ = PromenadeSeaZ - 0.17f;
        public const float RailPostSize = 0.12f;
        public const float RailPostSpacing = 2.0f;
        public const float BalusterSpacing = 0.12f;
        public const float BalusterRadius = 0.0095f;
        /// <summary>下橫木（直欄的下端）離地 8 公分。</summary>
        public const float BottomRailHeight = 0.08f;
        /// <summary>欄杆從西端的柱子開始（步道的西端往東 0.1 公尺）。西端外面是砂丘的斜面，那裡的落差小於 0.3 公尺，欄杆到這裡為止。</summary>
        public const float RailingWestX = PromenadeWestX + 0.1f;
        /// <summary>東端的欄杆（橫過整個步道）。</summary>
        public const float EndRailingX = PromenadeEastX - 0.07f;

        // ---- 展望台（看夕陽） ----

        /// <summary>
        /// 展望台：步道往海那一側伸出去的木平台（6.0 × 2.78 公尺，和步道一樣高），用四支木樁架在沙灘上，三面是同樣的欄杆（推估：海濱步道常見的展望空間）。
        /// </summary>
        public const float LookoutXMin = -16.5f;
        public const float LookoutXMax = -10.5f;
        public const float LookoutSeaZ = 6.40f;
        /// <summary>展望台的前欄杆、兩側欄杆的中心線。</summary>
        public const float LookoutRailZ = LookoutSeaZ - 0.15f;
        public const float LookoutWestRailX = LookoutXMin + 0.15f;
        public const float LookoutEastRailX = LookoutXMax - 0.15f;
        public static float LookoutCenterX => (LookoutXMin + LookoutXMax) / 2f;

        // ---- 入口的小路 ----

        /// <summary>入口的小路（木棧道，寬 3.2 公尺）從步道往陸地穿過黑松林；可走到 start 後面一點，再往後是回車站的路（看得到、走不到）。</summary>
        public const float EntryHalfWidth = 1.6f;
        /// <summary>小路在畫面上一直延伸到這裡（林子裡），之後被樹擋住。</summary>
        public const float EntryFarZ = -32f;

        // ---- 出生點 ----

        /// <summary>start：小路的中間偏左、離「出入口」1.0 公尺（步道往陸地 8 公尺，兩邊是黑松），面向海（+Z，背對來的方向）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(-0.4f, 0f, -8.0f);
        public const float StartYaw = 0f;
        /// <summary>heroine_start：start 的右手邊 0.8 公尺（並肩、面向同一邊）。</summary>
        public static readonly Vector3 HeroineStartSpot = new Vector3(0.4f, 0f, -8.0f);
        public const float HeroineStartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        // ---- 西端的沙地（撿貝殼） ----

        /// <summary>
        /// 西端的沙地：被風吹上來的砂丘頂，和步道一樣高（y = 0）、大致是平的。從步道的西端直接走上去（木棧道的盡頭接在沙上）。
        /// 西邊、陸地那一側是防風林和防砂的竹籬，海那一側的邊（<see cref="ScarpZ"/>）是颱風季被浪削出來的小濱崖（高 0.8 公尺），下面是前濱和海。
        /// </summary>
        public const float PlateauWestX = -38.6f;
        public const float PlateauLandZ = -2.6f;
        /// <summary>濱崖的頂（沙地往海那一側的邊）、崖腳、崖高。</summary>
        public const float ScarpZ = 8.0f;
        public const float ScarpFootZ = 8.5f;
        public const float ScarpHeight = 0.80f;
        /// <summary>砂丘往東落到護岸前的沙灘的斜面：從步道的西端到這裡（3 公尺）。</summary>
        public const float DuneFlankEastX = -22.6f;

        // ---- 沙灘和海的斷面（推估；坡度參考 [F1]） ----

        /// <summary>護岸前：腳下 1/30 的後濱 9 公尺，再往海是 1/10 的前濱（[F1] 是 1/12.5，這裡的沙比較粗、稍陡），水邊離護岸約 17 公尺。水裡 8 公尺之後是 1/30 的外濱 [F1]。</summary>
        public const float BackshoreSlope = 1f / 30f;
        public const float BackshoreWidth = 9f;
        public const float ForeshoreSlope = 1f / 10f;
        public const float NearshoreWidth = 8f;
        public const float OffshoreSlope = 1f / 30f;
        /// <summary>護岸的腳（石砌護岸的下緣）。</summary>
        public static float SeawallToeZ => PromenadeSeaZ + SeawallBatter * -SeawallToeHeight;

        /// <summary>護岸的東端（步道的東端外面 8 公尺）；再往東是自然的砂丘。</summary>
        public const float SeawallEastX = PromenadeEastX + 8f;

        /// <summary>
        /// 地面（沙灘、水裡的海底、陸地的林床）在 (x, z) 的高度。步道、展望台下面的地面比步道低（不會穿出來）；
        /// 護岸後面（步道下面）是填土，護岸前面是沙灘：兩者在護岸的面（z = <see cref="PromenadeSeaZ"/>）上差一個台階，被石砌的面擋住。
        /// </summary>
        public static float GroundHeight(float x, float z)
        {
            float h = SeawallProfile(x, z);
            if (x < DuneFlankEastX)
            {
                float w = Smooth01((x - DuneFlankEastX) / (PromenadeWestX - DuneFlankEastX)); // 東邊 0（護岸前）、西邊 1（砂丘）
                h = Mathf.Lerp(h, PlateauProfile(x, z), w);
            }
            if (x > SeawallEastX - 1f)
            {
                float w = Smooth01((x - (SeawallEastX - 1f)) / 3f); // 護岸的東端外面：自然的砂丘
                h = Mathf.Lerp(h, EastDuneProfile(x, z), w);
            }
            // 步道、展望台的下面：一定比床板低
            bool underDeck = x > PromenadeWestX - 1e-3f && x < PromenadeEastX + 0.2f && z < PromenadeSeaZ && z > PromenadeLandZ - 1.4f;
            if (underDeck) h = Mathf.Min(h, DeckTop - 0.08f);
            return h;
        }

        /// <summary>護岸那一段的斷面：陸地那一側是林床，護岸後面是填土，護岸前是 1/30 的後濱、1/10 的前濱，水裡再往外是外濱。</summary>
        static float SeawallProfile(float x, float z)
        {
            if (z < PromenadeLandZ) return LandProfile(x, z);
            if (z < PromenadeSeaZ + 0.02f) return LandGround + 0.03f;
            float toe = SeawallToeZ;
            if (z <= toe) return SeawallToeHeight;
            float back = Mathf.Min(z - toe, BackshoreWidth);
            float h = SeawallToeHeight - back * BackshoreSlope;
            float fore = z - toe - BackshoreWidth;
            return fore > 0f ? Shoreface(h, fore, ForeshoreSlope) : h;
        }

        /// <summary>
        /// 西端沙地那一段的斷面：平的砂丘頂、0.8 公尺的濱崖、崖腳往海是比較陡的前濱（1/8：被浪削過的海灘比較陡），
        /// 水邊和護岸前的水邊在同一條線上（海岸線是直的，浪也是平行的）。
        /// </summary>
        static float PlateauProfile(float x, float z)
        {
            // 陸地那一側：砂丘的背面慢慢高起來（防風林種在上面）
            if (z < PlateauLandZ) return DeckTop + DuneRipple(x, z) + Mathf.Min((PlateauLandZ - z) * 0.06f, 0.6f);
            if (z <= ScarpZ) return DeckTop + DuneRipple(x, z);
            if (z < ScarpFootZ)
            {
                // 崖頂圓一點、崖面很陡（中間約 65 度）、崖腳緩一點
                float t = (z - ScarpZ) / (ScarpFootZ - ScarpZ);
                return DeckTop + DuneRipple(x, ScarpZ) * (1f - t) - ScarpHeight * Smooth01(t);
            }
            return Shoreface(DeckTop - ScarpHeight, z - ScarpFootZ, PlateauBeachSlope);
        }

        /// <summary>濱崖腳下往海的前濱坡度（推估：1/8，比護岸前的 1/10 陡；水邊落在同一條線上）。</summary>
        public const float PlateauBeachSlope = 1f / 8f;

        /// <summary>護岸東端外面的自然海岸：林床 → 砂丘的前坡（約 1:3）→ 和護岸前一樣的沙灘（往海多 1 公尺）。</summary>
        static float EastDuneProfile(float x, float z)
        {
            const float crestZ = 0.5f, footZ = 5.0f;
            if (z < crestZ) return LandProfile(x, z) + 0.2f;
            if (z < footZ)
            {
                float t = (z - crestZ) / (footZ - crestZ);
                return Mathf.Lerp(LandGround + 0.2f, SeawallToeHeight, Smooth01(t));
            }
            return SeawallProfile(x, z - (footZ - SeawallToeZ));
        }

        /// <summary>從高度 top 開始往海：坡度 slope 的前濱一路到水裡 <see cref="NearshoreWidth"/> 公尺，之後是 1/30 的外濱。</summary>
        static float Shoreface(float top, float distance, float slope)
        {
            float toWater = (top - SeaLevel) / slope; // 從 top 走到水邊的水平距離
            float steep = toWater + NearshoreWidth;
            if (distance <= steep) return top - distance * slope;
            return top - steep * slope - (distance - steep) * OffshoreSlope;
        }

        /// <summary>陸地（防風林）的林床：靠步道 −0.15，往裡面慢慢高起來（砂丘的後面），最高 +0.6。</summary>
        static float LandProfile(float x, float z)
        {
            float inland = Mathf.Clamp01(-z / 25f);
            return LandGround + inland * 0.75f + 0.08f * Mathf.Sin(x * 0.21f + 1.3f) * inland;
        }

        /// <summary>砂丘頂很淡的起伏（±1.5 公分，撿貝殼的地方看得出不是一片平板；站的高度不受影響）。</summary>
        static float DuneRipple(float x, float z)
        {
            return 0.010f * Mathf.Sin(x * 1.7f + z * 0.6f) + 0.006f * Mathf.Sin(x * 0.45f - z * 1.9f + 0.7f);
        }

        static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>這個 x 的水邊（沙灘的高度剛好等於海面）在哪裡（z）。</summary>
        public static float WaterlineZ(float x)
        {
            float lo = 0f, hi = 80f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) / 2f;
                if (GroundHeight(x, mid) > SeaLevel) lo = mid;
                else hi = mid;
            }
            return (lo + hi) / 2f;
        }

        /// <summary>
        /// 拍到最遠的浪打上來的地方（濕的沙和乾的沙的分界）比水邊高多少：0.32 公尺（推估：秋天的小浪，溯上的高度約是浪高的一半）。
        /// 在 1/10 的前濱上，濕的沙是水邊往陸地 3.2 公尺寬的一條。
        /// </summary>
        public const float WetSandRise = 0.32f;

        // ---- 海浪（推估：秋天傍晚、風不大的小湧浪） ----

        /// <summary>湧浪的週期 9 秒、在碎浪帶的波長 24 公尺、外海的振幅 0.18 公尺（浪高約 0.35 公尺）。</summary>
        public const float SwellPeriod = 9f;
        public const float SwellWavelength = 24f;
        public const float SwellAmplitude = 0.18f;
        /// <summary>碎浪帶：浪在離水邊約 16 公尺的地方碎開，白浪一路推到沙灘上。</summary>
        public const float BreakDistance = 16f;
        /// <summary>水邊的上下（溯上）：海面在水邊附近上下 ±0.16 公尺，沿著 1/10 的前濱前後 ±1.6 公尺。</summary>
        public const float SwashAmplitude = 0.16f;

        // ---- 長椅、座位（和公園一樣的長椅） ----

        /// <summary>座面高 0.46 公尺（合約：<see cref="TrainCarSpec.SeatSurfaceHeight"/>）。公園長椅一般 40–45 cm [B1]，她的坐姿照 0.46 調的。</summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.42 公尺（合約 0.40–0.46；同公園的長椅）。</summary>
        public const float SeatDepth = 0.42f;
        public const float SeatThickness = 0.04f;
        /// <summary>每人寬 0.58 公尺；兩人座長 1.23 公尺（同公園）。</summary>
        public const float SeatPitch = 0.58f;
        public const float SeatWidth = SeatPitch - 0.004f;
        public const float BenchEndFrame = 0.035f;
        public const float BackrestTop = 0.80f;
        public const float BackrestTilt = 12f;
        public const float BackrestThickness = 0.035f;
        public const float ArmrestTop = 0.66f;
        public const float BenchBackReach = 0.35f;
        public const float FrontLegSetback = 0.06f;
        /// <summary>hipsBackOffset = 座墊深 ÷ 2 − 0.13（合約）。</summary>
        public const float HipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        /// <summary>站起來時往前離開座位的距離（落在長椅前面的步道上）。</summary>
        public const float StandOffset = 0.55f;
        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（同公園）。</summary>
        public const float FurnitureClearance = 0.15f;

        /// <summary>長椅放在步道陸地那一側的凹處（木棧道往陸地多鋪 1.3 公尺），面向海。</summary>
        public const float AlcoveDepth = 1.3f;
        public const float AlcoveHalfWidth = 1.1f;
        /// <summary>座位那一排的中心離步道陸地那一側的邊多遠（往陸地）。</summary>
        public const float BenchRowZ = -0.73f;

        public readonly struct Bench
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Yaw;
            public readonly int Seats;

            public Bench(string name, float x, int seats)
            {
                Name = name;
                Center = new Vector3(x, 0f, BenchRowZ);
                Yaw = 0f;
                Seats = seats;
            }

            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            public Vector3 Facing => Rotation * Vector3.forward;
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public float Length => Seats * SeatPitch + 2f * BenchEndFrame;
            public Vector3 SeatCenter(int i) => Center + Right * ((i - (Seats - 1) / 2f) * SeatPitch);
            public Matrix4x4 Frame => Matrix4x4.TRS(Center, Rotation, Vector3.one);

            /// <summary>長椅佔的地：左右到兩端的側框，前到座墊前緣，後到椅背和後腳。</summary>
            public Rect Footprint => Rect.MinMaxRect(Center.x - Length / 2f, Center.z - BenchBackReach, Center.x + Length / 2f, Center.z + SeatDepth / 2f);
            public Rect Blocked => Grow(Footprint, FurnitureClearance);
            /// <summary>長椅所在的凹處（木棧道往陸地多鋪的那一塊）。</summary>
            public Rect Alcove => Rect.MinMaxRect(Center.x - AlcoveHalfWidth, PromenadeLandZ - AlcoveDepth, Center.x + AlcoveHalfWidth, PromenadeLandZ);
        }

        /// <summary>三張兩人座的長椅（面向海）：入口東邊兩張、展望台西邊一張。都不在活動點和入口的視線上。</summary>
        public static readonly Bench[] Benches =
        {
            new Bench("東邊的長椅", 4.6f, 2),
            new Bench("東端的長椅", 15.8f, 2),
            new Bench("西邊的長椅", -20.2f, 2),
        };

        public readonly struct Seat
        {
            public readonly string Name;
            public readonly string BenchName;
            public readonly Vector3 Center;
            public readonly Vector3 Facing;

            public Seat(string name, string benchName, Vector3 center, Vector3 facing)
            {
                Name = name;
                BenchName = benchName;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing;
            }

            public Vector3 SitPosition => Center;
            public Vector3 StandPosition => Center + Facing * StandOffset;
            public Vector3 CushionCenter => new Vector3(Center.x, SeatSurfaceHeight - SeatThickness / 2f, Center.z);
            public Vector3 HipsPoint => Center - Facing * HipsBackOffset;
        }

        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            foreach (Bench bench in Benches)
                for (int i = 0; i < bench.Seats; i++)
                    list.Add(new Seat(SeatObjectName, bench.Name, bench.SeatCenter(i), bench.Facing));
            return list.ToArray();
        }

        // ---- 路燈 ----

        /// <summary>
        /// 步道的路燈（燈柱型）：燈具高 4.5 公尺（公園的燈柱 4–10 m [P1]），間隔 15–17 公尺（取付高度的 3.3–3.7 倍；廣場的燈柱是 3–4 倍 [P1]）。
        /// 種在植栽帶裡（步道陸地那一側的邊往陸地 0.45 公尺）。傍晚太陽還沒下山，燈還沒亮（日落之後的那一組再打開）。
        /// </summary>
        public const float LampHeight = 4.5f;
        public const float LampPoleRadius = 0.07f;
        public const float LampZ = PromenadeLandZ - 0.45f;
        public static readonly float[] LampXs = { -23.6f, -8.6f, 8.2f, 23.4f };

        // ---- 活動點 ----

        /// <summary>
        /// 步道散步：步道中段（入口和展望台之間），兩個人並肩（她在靠海那一側）、面向西（步道延伸、展望台和沙地的方向）。
        /// 拍照的鏡頭在他們前面 2.6 公尺回頭拍：背景是往東延伸的步道和左手邊的海，太陽從鏡頭的左後方照著兩個人的臉。
        /// </summary>
        public static readonly Vector3 BoardwalkPlayer = new Vector3(-5.0f, 0f, 1.25f);
        public static readonly Vector3 BoardwalkHeroine = new Vector3(-5.0f, 0f, 2.05f);
        public const float BoardwalkYaw = -90f;
        public static readonly Vector3 BoardwalkLookTarget = new Vector3(-25.0f, 1.45f, 1.65f);
        public static readonly Vector3 BoardwalkPhoto = new Vector3(-7.6f, 1.45f, 1.35f);

        /// <summary>
        /// 看夕陽：展望台的前欄杆邊，兩個人並肩面向太陽（她在東邊、離欄杆 0.40 公尺，玩家離欄杆 0.56 公尺）。
        /// 拍照的鏡頭在她的右後方 2.6 公尺：她和玩家的剪影、她右邊的太陽和海面上的反光帶都在畫面裡。
        /// </summary>
        public static readonly Vector3 SunsetPlayer = new Vector3(-13.89f, 0f, 5.67f);
        public static readonly Vector3 SunsetHeroine = new Vector3(-13.11f, 0f, 5.83f);
        public static readonly Vector3 SunsetPhoto = new Vector3(-11.35f, 1.45f, 3.85f);
        /// <summary>兩個人看的東西：從他們中間往太陽的方向 200 公尺（太陽本身在無限遠，這裡取一個點讓流程知道往哪裡看）。</summary>
        public static Vector3 SunsetLookTarget(BeachTimeOfDay time)
        {
            Vector3 mid = (SunsetPlayer + SunsetHeroine) / 2f + Vector3.up * 1.45f;
            return mid + time.SunDirection * 200f;
        }

        /// <summary>撿貝殼：西端沙地的海那一側，貝殼散在濱崖前面的一小塊沙上，兩個人站在它們後面低頭看。</summary>
        public static readonly Vector3 ShellsCenter = new Vector3(-31.6f, 0f, 6.55f);
        public static readonly Vector3 ShellsPlayer = new Vector3(-32.05f, 0f, 5.72f);
        public static readonly Vector3 ShellsHeroine = new Vector3(-31.25f, 0f, 5.72f);
        public static readonly Vector3 ShellsPhoto = new Vector3(-29.75f, 1.40f, 4.35f);

        /// <summary>兩個人面向某一點的 yaw（度）。</summary>
        public static float YawToward(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        // ---- 貝殼 ----

        public enum ShellKind
        {
            /// <summary>櫻花貝：殼長 2 公分的桃色薄殼 [S1]。</summary>
            Sakura,
            /// <summary>文蛤（推估：殼長 5–6 公分，淡褐色、帶一點花紋）。</summary>
            Clam,
            /// <summary>扇貝的半片（推估：殼長 5 公分，放射狀的肋，橘褐色）。</summary>
            Scallop,
            /// <summary>玉螺（推估：直徑 3 公分，灰褐色的圓螺）。</summary>
            MoonSnail,
            /// <summary>細長的錐螺（推估：長 3.5 公分，深褐色）。</summary>
            Auger,
        }

        public readonly struct Shell
        {
            public readonly string Name;
            public readonly ShellKind Kind;
            /// <summary>在沙上的位置（y 由沙的高度決定）。</summary>
            public readonly Vector3 Position;
            public readonly float Yaw;
            /// <summary>殼長（公尺）。</summary>
            public readonly float Size;
            /// <summary>給人看的名稱。</summary>
            public readonly string DisplayName;

            public Shell(string name, ShellKind kind, float dx, float dz, float yaw, float size, string displayName)
            {
                Name = name;
                Kind = kind;
                Position = new Vector3(ShellsCenter.x + dx, 0f, ShellsCenter.z + dz);
                Yaw = yaw;
                Size = size;
                DisplayName = displayName;
            }
        }

        /// <summary>九個貝殼（散在約 0.8 × 0.6 公尺的一塊沙上；兩個櫻花貝靠在一起）。</summary>
        public static readonly Shell[] Shells =
        {
            new Shell("shell_01", ShellKind.Sakura, -0.10f, 0.04f, 25f, 0.024f, "櫻花貝"),
            new Shell("shell_02", ShellKind.Sakura, -0.03f, 0.09f, 140f, 0.021f, "櫻花貝"),
            new Shell("shell_03", ShellKind.Clam, 0.22f, -0.08f, 70f, 0.058f, "文蛤"),
            new Shell("shell_04", ShellKind.Scallop, -0.32f, -0.10f, -20f, 0.055f, "扇貝"),
            new Shell("shell_05", ShellKind.MoonSnail, 0.10f, 0.21f, 0f, 0.032f, "玉螺"),
            new Shell("shell_06", ShellKind.Clam, -0.24f, 0.20f, 200f, 0.045f, "文蛤"),
            new Shell("shell_07", ShellKind.Auger, 0.34f, 0.14f, 115f, 0.038f, "錐螺"),
            new Shell("shell_08", ShellKind.Scallop, 0.05f, -0.22f, 160f, 0.042f, "扇貝"),
            new Shell("shell_09", ShellKind.Sakura, 0.29f, 0.27f, 80f, 0.020f, "櫻花貝"),
        };

        // ---- 背景人物站的位置 ----

        /// <summary>
        /// 站著的人（8 個位置；「有空位」時大約一個人站、四個人坐在長椅上）：欄杆邊看海的、東端的盡頭、西端沙地上看海的、林子邊的。
        /// 都離活動點、入口、她的出生點夠遠，不擋步道（步道淨寬留 2 公尺以上）。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            (new Vector3(2.7f, 0f, 2.80f), 8f, "入口東邊的欄杆邊"),
            (new Vector3(7.0f, 0f, 2.80f), -6f, "東邊的欄杆邊"),
            (new Vector3(12.4f, 0f, 2.75f), -12f, "東邊的欄杆邊"),
            (new Vector3(19.6f, 0f, 2.80f), 4f, "東邊的欄杆邊"),
            (new Vector3(24.6f, 0f, 2.75f), -20f, "東端的盡頭（欄杆的角）"),
            (new Vector3(-21.4f, 0f, 2.80f), -14f, "展望台西邊的欄杆邊"),
            (new Vector3(-36.8f, 0f, 5.40f), -25f, "西端沙地的海邊"),
            (new Vector3(-35.2f, 0f, -0.90f), 15f, "西端沙地的林子邊"),
        };

        // ---- 可走範圍 ----

        /// <summary>玩家中心和步道的邊（往下 15 公分的林床、植栽）保持的距離。</summary>
        public const float EdgeMargin = 0.2f;
        /// <summary>玩家中心和欄杆、燈柱、樹幹保持的距離。</summary>
        public const float WallMargin = 0.3f;
        /// <summary>入口的小路：「離開」的按壓目標的前緣再往前 0.15 公尺（鏡頭不能進到它裡面）。</summary>
        public static float EntryWalkMinZ => ExitCenter.z + ExitSize.z / 2f + FurnitureClearance;
        /// <summary>沙地往海那一側能走到哪裡：濱崖的頂往後 0.55 公尺。</summary>
        public const float PlateauWalkSeaZ = ScarpZ - 0.55f;
        const float Overlap = 0.1f;

        public static float RailingInnerZ => RailingZ - HandrailWidth / 2f;
        public static float LookoutRailInnerZ => LookoutRailZ - HandrailWidth / 2f;

        public static IEnumerable<Rect> WalkRects
        {
            get
            {
                float seaSide = RailingInnerZ - WallMargin;
                // 步道（西端接沙地，東端到盡頭的欄杆前）
                yield return Rect.MinMaxRect(PromenadeWestX - 0.5f, PromenadeLandZ + EdgeMargin, EndRailingX - HandrailWidth / 2f - WallMargin, seaSide);
                // 展望台
                yield return Rect.MinMaxRect(LookoutWestRailX + HandrailWidth / 2f + WallMargin, seaSide - Overlap,
                    LookoutEastRailX - HandrailWidth / 2f - WallMargin, LookoutRailInnerZ - WallMargin);
                // 入口的小路
                yield return Rect.MinMaxRect(-EntryHalfWidth + WallMargin, EntryWalkMinZ, EntryHalfWidth - WallMargin, PromenadeLandZ + EdgeMargin + Overlap);
                // 長椅前面（凹處）
                foreach (Bench b in Benches)
                {
                    Rect alcove = b.Alcove;
                    yield return Rect.MinMaxRect(alcove.xMin + EdgeMargin, b.Blocked.yMax, alcove.xMax - EdgeMargin, PromenadeLandZ + EdgeMargin + Overlap);
                }
                // 西端的沙地（東緣離砂丘的斜面 0.4 公尺；和步道重疊的那一條另外接）
                yield return Rect.MinMaxRect(PlateauWestX + 0.3f, PlateauLandZ + 0.3f, PromenadeWestX - 0.4f, PlateauWalkSeaZ);
            }
        }

        /// <summary>可走範圍要扣掉的長方形：長椅（加上 <see cref="FurnitureClearance"/>）。</summary>
        public static IEnumerable<(string name, Rect blocked)> BlockedRects
        {
            get
            {
                foreach (Bench b in Benches) yield return (b.Name, b.Blocked);
            }
        }

        /// <summary>可走範圍要扣掉的圓：沙地上的流木、步道西端的欄杆柱（加上 <see cref="WallMargin"/>）。</summary>
        public static IEnumerable<(string name, Vector3 center, float radius)> BlockedCircles
        {
            get
            {
                yield return ("欄杆的西端", new Vector3(RailingWestX, 0f, RailingZ), RailPostSize * 0.75f + WallMargin);
                yield return ("流木", DriftwoodCenter, DriftwoodRadius + WallMargin);
            }
        }

        /// <summary>沙地上的一根流木（坐的高度，沒有當座位）：佔地用一個圓算。</summary>
        public static readonly Vector3 DriftwoodCenter = new Vector3(-36.4f, 0f, 2.2f);
        public const float DriftwoodRadius = 0.85f;

        public static Rect Grow(Rect r, float margin) => Rect.MinMaxRect(r.xMin - margin, r.yMin - margin, r.xMax + margin, r.yMax + margin);

        /// <summary>
        /// 可走範圍：步道、展望台、入口的小路、長椅前面、西端的沙地（地面都是 y = 0）。欄杆、步道的邊、濱崖都走不出去。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea();
            foreach (Rect r in WalkRects) area.AddArea(r.xMin, r.xMax, r.yMin, r.yMax);
            foreach ((string _, Rect b) in BlockedRects) area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            foreach ((string _, Vector3 center, float radius) in BlockedCircles) area.BlockCircle(center, radius);
            return area;
        }

        /// <summary>從 start 走到每個活動點的路線（轉角的點）。</summary>
        public static Vector3[] PathToBoardwalk => new[] { StartSpot, new Vector3(-0.4f, 0f, 1.2f), BoardwalkPlayer };
        public static Vector3[] PathToSunset => new[] { StartSpot, new Vector3(-0.4f, 0f, 1.6f), new Vector3(-13.5f, 0f, 2.6f), SunsetPlayer };
        public static Vector3[] PathToShells => new[] { StartSpot, new Vector3(-0.4f, 0f, 1.6f), new Vector3(-25.0f, 0f, 1.6f), new Vector3(-27.5f, 0f, 3.0f), ShellsPlayer };

        public static float PathLength(IReadOnlyList<Vector3> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary>從 start 到最遠的活動點，路程的上限（交辦 VENUE8：60 公尺）。</summary>
        public const float MaxPathToActivity = 60f;

        // ---- 預算（交辦 VENUE8：MeshRenderer ≤ 220、三角形 ≤ 25 萬；即時燈 ≤ 12、會投影子的 ≤ 2） ----

        public const int MaxRealtimeLights = 12;
        public const int MaxShadowedLights = 2;
        public const int MaxRenderers = 220;
        public const int MaxTriangles = 250000;

        // ---- 遠景（推估） ----

        /// <summary>天空的球（半徑）：比遠景、海的最外圈遠，比鏡頭的遠裁切面（1500 公尺）近。</summary>
        public const float SkyRadius = 1440f;
        /// <summary>海面最外圈的半徑（以原點為中心）。</summary>
        public const float SeaRadius = 1380f;
        /// <summary>東邊的防波堤（漁港）：從海岸往海伸出去，先端有一座紅色的燈塔（進港時在右側 [L1]），高 12 公尺。</summary>
        public static readonly Vector3 BreakwaterRoot = new Vector3(285f, 0f, 30f);
        public static readonly Vector3 BreakwaterTip = new Vector3(345f, 0f, 255f);
        public const float LighthouseHeight = 12f;
        /// <summary>太陽的視直徑：實際 0.53 度 [A1]，畫面上放大到 1.0 度（地平線附近的太陽看起來比較大的錯覺、動畫背景的慣例；推估）。</summary>
        public const float SunDiscDiameter = 1.0f;
        public const float RealSunDiameter = 0.53f;

        // ---- 救生員高台（收起來的） ----

        /// <summary>護岸前的沙灘上一座木造的救生員高台（夏天用的，現在收起來了：椅子空著、梯子用鏈子拴著）。平台高 1.8 公尺（推估）。</summary>
        public static readonly Vector3 LifeguardStand = new Vector3(13.5f, 0f, 10.5f);
        public const float LifeguardPlatformHeight = 1.8f;
    }
}
