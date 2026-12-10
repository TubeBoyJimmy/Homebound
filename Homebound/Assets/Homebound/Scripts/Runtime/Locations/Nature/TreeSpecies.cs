using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>日本郊區的公園、行道樹、庭院常見的樹種（見 <see cref="TreeSpecies"/>）。</summary>
    public enum TreeKind
    {
        /// <summary>ケヤキ（櫸）：樹幹在不高的地方分成好幾根往上斜的大枝，整體像倒過來的掃把。</summary>
        Keyaki,
        /// <summary>ソメイヨシノ（染井吉野櫻）：低處分岔，大枝往斜上再往橫，樹冠是寬的傘形；秋天最早轉紅、掉葉。</summary>
        Sakura,
        /// <summary>イチョウ（銀杏）：主幹一直到樹頂，側枝一層一層，樹冠圓錐形到卵形；十一月下旬金黃。</summary>
        Ichou,
        /// <summary>クスノキ（樟）：常綠，大枝多，樹冠是寬的圓頂，葉子密。</summary>
        Kusunoki,
        /// <summary>イロハモミジ（楓）：小喬木，低處就分成幾根，枝一層一層橫著長，葉子是細緻的掌狀；十一月下旬紅。</summary>
        Momiji,
        /// <summary>クロマツ（黑松）：樹幹斜、彎，枝橫著長，針葉一團一團像雲。</summary>
        Kuromatsu,
    }

    /// <summary>
    /// 一個樹種的長法（<see cref="TreeBuilder"/> 照這些數字長出骨架和葉叢）。尺寸是日本的公園、行道樹常見的中年樹（不是最大可以長到多大）：
    /// 種的地方會再給實際的高度和樹冠半徑。來源寫在 reference.md；沒有讀過原文的寫「推估」。
    /// <para>
    /// 樹冠的外形（包絡）：從樹冠下緣（0）到樹頂（1）每個高度的半徑比例，<see cref="EnvelopeBottom"/>、<see cref="EnvelopePeak"/>、<see cref="EnvelopeTop"/>
    /// 三個數字決定；再加上隨方向起伏的凹凸（<see cref="Lumpiness"/>）。枝條往這個外形長，葉叢掛在枝條的末端：輪廓是枝條撐出來的，不是一顆球。
    /// </para>
    /// </summary>
    public sealed class TreeSpecies
    {
        public TreeKind Kind;
        public string Name;

        // ---- 大小 ----
        /// <summary>典型的樹高、樹冠半徑（公尺）。</summary>
        public float Height, CrownRadius;
        /// <summary>樹冠下緣（最低的葉子）的高度 ÷ 樹高。</summary>
        public float CrownBase;
        /// <summary>樹幹分岔（或第一根側枝）的高度 ÷ 樹高。</summary>
        public float Fork;
        /// <summary>胸高（1.3 公尺）的樹幹半徑 ÷ 樹高。</summary>
        public float TrunkRadius;
        /// <summary>樹幹的傾斜（公尺／每公尺高，水平方向隨機；松樹另外指定方向）。</summary>
        public float Lean;

        // ---- 樹冠的外形 ----
        public float EnvelopeBottom = 0.5f;
        public float EnvelopePeak = 0.5f;
        /// <summary>上半部的圓的程度（0.5 圓、1 尖一點、0.3 扁平）。</summary>
        public float EnvelopeTop = 0.5f;
        /// <summary>輪廓隨方向的凹凸（0.15–0.35）。</summary>
        public float Lumpiness = 0.22f;

        // ---- 大枝（第一層） ----
        /// <summary>true：主幹一直到樹頂，側枝沿著主幹長（銀杏、松）；false：在分岔處分成幾根大枝（櫸、櫻、樟、楓）。</summary>
        public bool Excurrent;
        public int Limbs;
        /// <summary>大枝出來時和水平的角度、末端的角度（度）。</summary>
        public float LimbElevation, LimbEndElevation;
        /// <summary>大枝末端離中心軸的距離 ÷ 那個高度的樹冠半徑；末端在樹冠裡的高度（0–1）。</summary>
        public float LimbReach = 0.7f, LimbTop = 0.6f;

        // ---- 次級枝、小枝 ----
        public int BranchesPerLimb;
        /// <summary>次級枝從大枝的哪裡開始長（0 根部、1 末端）。</summary>
        public float BranchStart = 0.3f;
        /// <summary>次級枝和母枝的夾角（度）。</summary>
        public float BranchAngle = 45f;
        /// <summary>次級枝伸到樹冠外緣的比例（大於 1 會伸出去一點，輪廓更碎）。</summary>
        public float BranchReach = 0.95f;
        /// <summary>枝的末端往上彎（櫸）、往下垂（櫻、松）的程度。</summary>
        public float UpCurve, Droop;
        /// <summary>每根次級枝（長 1.6 公尺時）的小枝數。</summary>
        public float TwigsPerBranch;
        public float TwigLength = 0.7f;

        // ---- 葉叢 ----
        /// <summary>圖集裡這個樹種的格子（<see cref="TreeTextures"/>：4 × 4 格，從左下數）。</summary>
        public int LeafCell, LeafCellCount = 2;
        /// <summary>一張葉叢卡片的邊長（公尺）、一簇的半徑（公尺）、一簇的卡片數。</summary>
        public float CardSize = 0.6f, ClumpRadius = 0.55f;
        public int CardsPerClump = 10;
        /// <summary>一簇在上下方向的扁平程度（1 圓、0.5 扁：楓、松一層一層的）。</summary>
        public float ClumpFlatten = 0.8f;
        /// <summary>卡片朝上的傾向（0–1；楓、松的葉子是平的一片一片）。</summary>
        public float CardUpBias = 0.15f;
        /// <summary>樹冠裡面的葉子暗多少（最暗的倍數）。</summary>
        public float InnerShade = 0.55f;
        /// <summary>樹冠裡面沒有葉子的範圍（正規化半徑；往外 0.25 慢慢變多）：落葉樹的裡面照不到光、空的；常綠樹密一點。</summary>
        public float InnerHollow = 0.4f;

        // ---- 顏色（sRGB；用的時候轉成線性） ----
        public Color[] Greens;
        public Color[] Autumn;
        /// <summary>轉色從季節的哪裡開始、到哪裡全部轉完（<see cref="TreeSpec.AutumnProgress"/> 的範圍）；常綠樹 <see cref="TurnMax"/> 很小。</summary>
        public float TurnStart, TurnEnd, TurnMax = 1f;
        /// <summary>落葉：從季節的哪裡開始變稀、到哪裡最稀；最稀時剩下多少（0–1）。</summary>
        public float DropStart = 0.8f, DropEnd = 1.1f, DropMin = 0.4f;

        public Color Bark;
        /// <summary>樹皮的紋路（0 縱裂、1 橫的皮目、2 斑駁）、一張樹皮貼圖代表幾公尺。</summary>
        public int BarkPattern;
        public float BarkTile = 0.8f;

        /// <summary>現在的季節，這個樹種有多少葉子轉色（0–1）。</summary>
        public float TurnedFraction(float autumn) => TurnMax * Smooth(TurnStart, TurnEnd, autumn);

        /// <summary>現在的季節，葉子還剩多少（1 全部、DropMin 最稀）。</summary>
        public float FoliageLeft(float autumn) => Mathf.Lerp(1f, DropMin, Smooth(DropStart, DropEnd, autumn));

        static float Smooth(float a, float b, float x)
        {
            if (b <= a) return x >= a ? 1f : 0f;
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>樹冠在相對高度 h（0 下緣、1 樹頂）的半徑比例（0–1；不含凹凸）。</summary>
        public float EnvelopeAt(float h)
        {
            h = Mathf.Clamp01(h);
            if (h < EnvelopePeak)
            {
                float t = EnvelopePeak <= 0f ? 1f : h / EnvelopePeak;
                t = t * t * (3f - 2f * t);
                return Mathf.Lerp(EnvelopeBottom, 1f, Mathf.Pow(t, 0.7f));
            }
            float u = (h - EnvelopePeak) / Mathf.Max(1e-3f, 1f - EnvelopePeak);
            return Mathf.Pow(Mathf.Max(0f, 1f - u * u), EnvelopeTop);
        }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        // ---- 樹種表 ----

        /// <summary>
        /// ケヤキ：落葉高木，大的到 20–30 公尺；樹形是往上開的掃把形（在來種的枝張開約 50°，鈍角分岔；埼玉縣花と緑の振興センター）；
        /// 葉 3–12 × 1–4 公分；秋天金黃、古銅到深紅，常常是淡黃和赤褐混在一起（Trees and Shrubs Online）；樹皮灰到沙色，細細地剝落出黃到紅褐的斑（同）。
        /// 公園裡的中年樹用 11 公尺、樹冠半徑 5 公尺；分岔約 3 公尺（推估）。
        /// </summary>
        public static readonly TreeSpecies Keyaki = new TreeSpecies
        {
            Kind = TreeKind.Keyaki, Name = "櫸",
            Height = 11f, CrownRadius = 5f, CrownBase = 0.30f, Fork = 0.27f, TrunkRadius = 0.017f, Lean = 0.03f,
            EnvelopeBottom = 0.42f, EnvelopePeak = 0.66f, EnvelopeTop = 0.55f, Lumpiness = 0.24f,
            Excurrent = false, Limbs = 5, LimbElevation = 62f, LimbEndElevation = 52f, LimbReach = 0.62f, LimbTop = 0.72f,
            BranchesPerLimb = 7, BranchStart = 0.32f, BranchAngle = 38f, BranchReach = 1.0f, UpCurve = 0.25f, Droop = 0.05f,
            TwigsPerBranch = 3, TwigLength = 0.7f,
            LeafCell = 0, LeafCellCount = 2, CardSize = 0.72f, ClumpRadius = 0.62f, CardsPerClump = 9, ClumpFlatten = 0.75f, CardUpBias = 0.1f, InnerShade = 0.55f, InnerHollow = 0.38f,
            Greens = new[] { C(0.40f, 0.52f, 0.22f), C(0.35f, 0.47f, 0.19f), C(0.45f, 0.55f, 0.25f) },
            Autumn = new[] { C(0.86f, 0.64f, 0.22f), C(0.79f, 0.44f, 0.17f), C(0.64f, 0.30f, 0.15f), C(0.86f, 0.74f, 0.32f) },
            TurnStart = 0.30f, TurnEnd = 0.80f, DropStart = 0.70f, DropEnd = 1.0f, DropMin = 0.35f,
            Bark = C(0.52f, 0.48f, 0.42f), BarkPattern = 2, BarkTile = 0.9f,
        };

        /// <summary>
        /// ソメイヨシノ：樹高約 10 公尺（北九州市）、傘形（熊本市）；年輕時往上、老了以後枝變橫，樹冠寬、頂上平（Virginia Tech 等）；
        /// 樹皮平滑、紅灰色、有大的橫向皮目（Virginia Tech）。秋天：櫻是最早轉色、最早掉葉的（推估：十月就開始，十一月中已經稀了）。
        /// 公園裡用 8 公尺、樹冠半徑 5 公尺（比高還寬）；分岔約 2 公尺。
        /// </summary>
        public static readonly TreeSpecies Sakura = new TreeSpecies
        {
            Kind = TreeKind.Sakura, Name = "櫻",
            Height = 8f, CrownRadius = 5f, CrownBase = 0.32f, Fork = 0.24f, TrunkRadius = 0.024f, Lean = 0.05f,
            EnvelopeBottom = 0.70f, EnvelopePeak = 0.38f, EnvelopeTop = 0.42f, Lumpiness = 0.26f,
            Excurrent = false, Limbs = 4, LimbElevation = 42f, LimbEndElevation = 14f, LimbReach = 0.72f, LimbTop = 0.52f,
            BranchesPerLimb = 7, BranchStart = 0.28f, BranchAngle = 46f, BranchReach = 1.02f, UpCurve = 0.05f, Droop = 0.28f,
            TwigsPerBranch = 3, TwigLength = 0.75f,
            LeafCell = 2, LeafCellCount = 2, CardSize = 0.7f, ClumpRadius = 0.56f, CardsPerClump = 8, ClumpFlatten = 0.6f, CardUpBias = 0.25f, InnerShade = 0.6f, InnerHollow = 0.4f,
            Greens = new[] { C(0.34f, 0.45f, 0.20f), C(0.38f, 0.47f, 0.22f) },
            Autumn = new[] { C(0.74f, 0.20f, 0.12f), C(0.86f, 0.46f, 0.16f), C(0.88f, 0.63f, 0.23f), C(0.58f, 0.32f, 0.17f) },
            TurnStart = 0.0f, TurnEnd = 0.45f, DropStart = 0.35f, DropEnd = 0.85f, DropMin = 0.3f,
            Bark = C(0.38f, 0.31f, 0.28f), BarkPattern = 1, BarkTile = 0.7f,
        };

        /// <summary>
        /// イチョウ：年輕時圓錐形，老了不規則（RHS）；年輕的樹很空、之後才變密（UF/IFAS）；葉身長 2–3 英吋（UF/IFAS）、扇形；
        /// 東京的黃葉日平年約 11 月 23 日（氣象廳北の丸公園的標本木；見 reference.md）。行道樹、公園的中年樹用 13 公尺、樹冠半徑 3.5 公尺。
        /// </summary>
        public static readonly TreeSpecies Ichou = new TreeSpecies
        {
            Kind = TreeKind.Ichou, Name = "銀杏",
            Height = 13f, CrownRadius = 3.6f, CrownBase = 0.22f, Fork = 0.2f, TrunkRadius = 0.016f, Lean = 0.015f,
            EnvelopeBottom = 0.75f, EnvelopePeak = 0.26f, EnvelopeTop = 0.85f, Lumpiness = 0.2f,
            Excurrent = true, Limbs = 15, LimbElevation = 42f, LimbEndElevation = 35f, LimbReach = 0.9f, LimbTop = 0.6f,
            BranchesPerLimb = 4, BranchStart = 0.3f, BranchAngle = 40f, BranchReach = 0.95f, UpCurve = 0.18f, Droop = 0.05f,
            TwigsPerBranch = 3, TwigLength = 0.45f,
            LeafCell = 4, LeafCellCount = 2, CardSize = 0.56f, ClumpRadius = 0.5f, CardsPerClump = 8, ClumpFlatten = 0.8f, CardUpBias = 0.1f, InnerShade = 0.6f, InnerHollow = 0.35f,
            Greens = new[] { C(0.50f, 0.62f, 0.25f), C(0.56f, 0.65f, 0.27f) },
            Autumn = new[] { C(0.96f, 0.80f, 0.22f), C(0.92f, 0.73f, 0.17f), C(0.82f, 0.78f, 0.30f) },
            TurnStart = 0.42f, TurnEnd = 0.74f, DropStart = 0.78f, DropEnd = 1.05f, DropMin = 0.3f,
            Bark = C(0.46f, 0.42f, 0.36f), BarkPattern = 0, BarkTile = 0.9f,
        };

        /// <summary>
        /// クスノキ：常綠，樹冠圓而密（UF/IFAS：高 40–50 英尺、寬 50–70 英尺；Hawaii：密的圓冠）；葉革質有光澤、三出脈（同）。
        /// 公園裡用 10 公尺、樹冠半徑 5 公尺。秋天大致是綠的（推估：只有少數老葉轉紅）。
        /// </summary>
        public static readonly TreeSpecies Kusunoki = new TreeSpecies
        {
            Kind = TreeKind.Kusunoki, Name = "樟",
            Height = 10f, CrownRadius = 5f, CrownBase = 0.26f, Fork = 0.24f, TrunkRadius = 0.022f, Lean = 0.03f,
            EnvelopeBottom = 0.72f, EnvelopePeak = 0.36f, EnvelopeTop = 0.5f, Lumpiness = 0.2f,
            Excurrent = false, Limbs = 5, LimbElevation = 48f, LimbEndElevation = 32f, LimbReach = 0.68f, LimbTop = 0.6f,
            BranchesPerLimb = 8, BranchStart = 0.3f, BranchAngle = 44f, BranchReach = 0.98f, UpCurve = 0.12f, Droop = 0.12f,
            TwigsPerBranch = 3, TwigLength = 0.6f,
            LeafCell = 6, LeafCellCount = 2, CardSize = 0.8f, ClumpRadius = 0.66f, CardsPerClump = 12, ClumpFlatten = 0.8f, CardUpBias = 0.12f, InnerShade = 0.5f, InnerHollow = 0.3f,
            Greens = new[] { C(0.30f, 0.45f, 0.20f), C(0.36f, 0.50f, 0.22f), C(0.27f, 0.40f, 0.18f) },
            Autumn = new[] { C(0.70f, 0.26f, 0.15f), C(0.62f, 0.52f, 0.20f) },
            TurnStart = 0.0f, TurnEnd = 0.6f, TurnMax = 0.06f, DropStart = 2f, DropEnd = 3f, DropMin = 1f,
            Bark = C(0.42f, 0.35f, 0.28f), BarkPattern = 0, BarkTile = 0.8f,
        };

        /// <summary>
        /// イロハモミジ：小喬木（約 3–8 公尺；NC State、UF/IFAS），枝一層一層、優雅（同）；葉寬 4–7 公分、5–7 裂（Wikipedia）；
        /// 秋天深紅、橘、金（同）；東京的紅葉日平年約 11 月 28 日（氣象廳；見 reference.md）。公園裡用 6.5 公尺、樹冠半徑 3.5 公尺。
        /// </summary>
        public static readonly TreeSpecies Momiji = new TreeSpecies
        {
            Kind = TreeKind.Momiji, Name = "楓",
            Height = 6.5f, CrownRadius = 3.6f, CrownBase = 0.30f, Fork = 0.2f, TrunkRadius = 0.022f, Lean = 0.06f,
            EnvelopeBottom = 0.72f, EnvelopePeak = 0.42f, EnvelopeTop = 0.38f, Lumpiness = 0.28f,
            Excurrent = false, Limbs = 4, LimbElevation = 40f, LimbEndElevation = 12f, LimbReach = 0.72f, LimbTop = 0.55f,
            BranchesPerLimb = 6, BranchStart = 0.25f, BranchAngle = 50f, BranchReach = 1.0f, UpCurve = 0.08f, Droop = 0.12f,
            TwigsPerBranch = 3, TwigLength = 0.55f,
            LeafCell = 8, LeafCellCount = 2, CardSize = 0.66f, ClumpRadius = 0.52f, CardsPerClump = 8, ClumpFlatten = 0.5f, CardUpBias = 0.45f, InnerShade = 0.6f, InnerHollow = 0.36f,
            Greens = new[] { C(0.40f, 0.55f, 0.22f), C(0.46f, 0.58f, 0.25f) },
            Autumn = new[] { C(0.78f, 0.12f, 0.08f), C(0.88f, 0.30f, 0.10f), C(0.92f, 0.50f, 0.13f), C(0.92f, 0.73f, 0.25f) },
            TurnStart = 0.45f, TurnEnd = 0.85f, DropStart = 0.85f, DropEnd = 1.1f, DropMin = 0.35f,
            Bark = C(0.45f, 0.43f, 0.37f), BarkPattern = 2, BarkTile = 0.6f,
        };

        /// <summary>
        /// クロマツ：海岸的樹，耐鹽（KPU）；老了不規則、被風吹斜（Virginia Tech、Purdue）；針葉兩根一束、長 7–12 公分（Earle）。
        /// 公園的水邊用 6 公尺、往水面斜的樹幹，枝橫著長，末端一團一團的針葉（日本庭園的手入れ；推估）。
        /// </summary>
        public static readonly TreeSpecies Kuromatsu = new TreeSpecies
        {
            Kind = TreeKind.Kuromatsu, Name = "黑松",
            Height = 6f, CrownRadius = 2.8f, CrownBase = 0.4f, Fork = 0.35f, TrunkRadius = 0.028f, Lean = 0.2f,
            EnvelopeBottom = 0.85f, EnvelopePeak = 0.3f, EnvelopeTop = 0.6f, Lumpiness = 0.32f,
            Excurrent = true, Limbs = 10, LimbElevation = 8f, LimbEndElevation = 14f, LimbReach = 0.95f, LimbTop = 0.5f,
            BranchesPerLimb = 3, BranchStart = 0.45f, BranchAngle = 40f, BranchReach = 0.9f, UpCurve = 0.2f, Droop = 0.1f,
            TwigsPerBranch = 2, TwigLength = 0.4f,
            LeafCell = 10, LeafCellCount = 2, CardSize = 0.64f, ClumpRadius = 0.6f, CardsPerClump = 12, ClumpFlatten = 0.42f, CardUpBias = 0.55f, InnerShade = 0.5f, InnerHollow = 0.3f,
            Greens = new[] { C(0.20f, 0.31f, 0.16f), C(0.23f, 0.35f, 0.18f) },
            Autumn = new[] { C(0.45f, 0.40f, 0.20f) },
            TurnStart = 0f, TurnEnd = 1f, TurnMax = 0.03f, DropStart = 2f, DropEnd = 3f, DropMin = 1f,
            Bark = C(0.33f, 0.29f, 0.27f), BarkPattern = 0, BarkTile = 0.6f,
        };

        public static TreeSpecies For(TreeKind kind)
        {
            switch (kind)
            {
                case TreeKind.Sakura: return Sakura;
                case TreeKind.Ichou: return Ichou;
                case TreeKind.Kusunoki: return Kusunoki;
                case TreeKind.Momiji: return Momiji;
                case TreeKind.Kuromatsu: return Kuromatsu;
                default: return Keyaki;
            }
        }

        public static readonly TreeKind[] All = { TreeKind.Keyaki, TreeKind.Sakura, TreeKind.Ichou, TreeKind.Kusunoki, TreeKind.Momiji, TreeKind.Kuromatsu };
    }
}
