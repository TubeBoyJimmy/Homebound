using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 共用的樹（Locations/Nature/）的數字：預算、季節、和地點有關的高度限制、測試的門檻。各樹種的長法在 <see cref="TreeSpecies"/>。
    /// 來源、量法寫在 E:\Dev\hb\tools-trees\results\reference.md（樹種的尺寸、紅葉的時期）。
    /// </summary>
    public static class TreeSpec
    {
        public const string ShaderName = "Homebound/Tree";
        /// <summary>範本材質（Resources 底下）：建置出來的遊戲一定帶著這個著色器（同 CharacterFade 的做法）。沒有時用 Shader.Find。</summary>
        public const string TemplateResource = "HB_Mat_TreeTemplate";

        // ---- 季節 ----

        /// <summary>
        /// 秋天進行到哪裡（0 = 十月初、1 = 十二月中；推估的對照：東京的銀杏黃葉日平年約 11 月 23 日 ≈ 0.70、
        /// イロハカエデ紅葉日平年約 11 月 28 日 ≈ 0.76，見 reference.md）。0.6 ≈ 11 月中：櫻已經轉紅、開始掉；櫸一半轉黃轉褐；
        /// 銀杏黃綠到黃；楓的外側開始紅；樟、松常綠。這個遊戲從初秋到年底，現在固定用這個值（之後可以照遊戲的日期換）。
        /// </summary>
        public const float AutumnProgress = 0.6f;

        // ---- 高度的限制 ----

        /// <summary>可走範圍（往外 0.35 公尺）上方，樹枝和葉子最低的高度：人行道的建築限界 2.5 公尺（道路構造令第 12 條；見 reference.md）。</summary>
        public const float HeadroomOverWalkable = 2.5f;
        /// <summary>算「上方是不是可走範圍」時往外留的距離（葉叢的角、風吹的幅度）。</summary>
        public const float WalkableMargin = 0.35f;

        // ---- 預算（量過之後定：2026-12-10，公園的 14 棵樹） ----

        /// <summary>近看的一棵樹（detail 2）最多幾個三角形（樹皮＋葉叢）。</summary>
        public const int MaxTrianglesNear = 7500;
        /// <summary>中等（detail 1）、遠景（detail 0）的一棵樹最多幾個三角形。</summary>
        public const int MaxTrianglesMid = 4500;
        public const int MaxTrianglesFar = 2200;
        /// <summary>一棵樹的葉叢卡片的目標數量（detail 2、1、0；照樹的大小再調）。</summary>
        public static readonly int[] CardBudget = { 480, 1100, 1800 };
        /// <summary>sRGB 的顏色轉成線性（和 Unity 的 Color.linear 一樣的公式；這裡自己算，長樹的程式不用叫到引擎）。</summary>
        public static Color Linear(Color srgb)
        {
            return new Color(ToLinear(srgb.r), ToLinear(srgb.g), ToLinear(srgb.b), srgb.a);
        }

        static float ToLinear(float c)
        {
            if (c <= 0.04045f) return c / 12.92f;
            return Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        /// <summary>一個地點的樹、灌木、樹籬、落葉用的材質最多幾個（樹皮、葉叢）。</summary>
        public const int MaxMaterialsPerLocation = 2;
        /// <summary>合併網格的區塊大小（公尺）：同一個區塊、同一種材質合成一個網格（還能被視錐剔除）。</summary>
        public const float ChunkSize = 32f;

        // ---- 測試的門檻（「不是蘑菇」：2026-12-10 量了舊的公園樹（開工前的 ParkParts.Tree 的算法，13 棵）和新的樹（六個樹種 × 七個種子）之後定） ----

        /// <summary>
        /// 樹冠輪廓細的地方的凹凸（<see cref="TreeMetrics.OutlineRoughness"/>：四個方向、40 格的剖面的二階差分的中位數 ÷ 樹冠的大小）。
        /// 舊的「樹幹＋幾顆大球」量到 0.0061–0.0115（平均 0.0078）；新的 0.0163–0.0300（平均 0.0228）。門檻取中間偏舊的上限。
        /// </summary>
        public const float MinSilhouetteIrregularity = 0.014f;
        /// <summary>
        /// 樹冠中心（橢圓球正規化半徑 0.45 內）的葉叢密度 ÷ 外層（0.7–1.15）的密度，要小於這個。
        /// 舊的球（面上取點）量到 1.8–3.8（中間的那顆大球就在樹冠的中心）；新的 0–0.1（裡面只有枝）。
        /// </summary>
        public const float MaxInnerToOuterDensity = 0.35f;
        /// <summary>
        /// 分岔（第一根大枝）以上，看得到的枝（根部半徑 2 公分以上、長 0.6 公尺以上）至少幾根。
        /// 舊的樹是 5–7 根（一團球一根，藏在球裡）；新的 8（松）–43（樟）。
        /// </summary>
        public const int MinVisibleBranches = 8;
    }
}
