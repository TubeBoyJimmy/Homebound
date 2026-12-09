using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊用的材質。每種材質整個地點共用一份；貼圖全部用程式產生（<see cref="BeachTextures"/>）。
    /// 貼圖的 tiling 設成「一張貼圖的實際大小（公尺）」的倒數，配合 <see cref="HomeStreetMeshBuilder"/> 以公尺計算的 UV。
    /// 天空和海是自己的著色器（Homebound/Beach Sky、Homebound/Beach Sea）：prefab 上的 <see cref="BeachLocation"/> 引用兩個範本材質，
    /// 建置出來的遊戲一定帶著這兩個著色器；沒有範本時（測試直接建地點）用 Shader.Find。
    /// 沒有任何文字、標誌、品牌的配色。建出來的貼圖、材質都加進 generated，地點刪掉時一起刪掉。
    /// </summary>
    public sealed class BeachMaterials
    {
        public const string SkyShaderName = "Homebound/Beach Sky";
        public const string SeaShaderName = "Homebound/Beach Sea";

        // 木棧道、欄杆、護岸
        public Material Deck;
        public Material DeckFascia;
        public Material RailWood;
        public Material PostWood;
        public Material Steel;
        public Material Stone;
        public Material Concrete;
        public Material Pile;

        // 地面
        public Material Sand;
        public Material WetSand;
        public Material ForestFloor;

        // 植物
        public Material Bark;
        public Material Needles;
        public Material NeedlesDark;
        public Material SusukiLeaf;
        public Material SusukiPlume;
        public Material DryGrass;

        // 設施、小東西
        public Material BenchSeat;
        public Material BenchWood;
        public Material BenchFrame;
        public Material LampPole;
        public Material LampGlass;
        public Material Bamboo;
        public Material Rope;
        public Material Driftwood;
        public Material Shells;
        public Material PaintedWood;
        public Material Chain;

        // 遠景
        public Material HillNear;
        public Material HillFar;
        public Material Headland;
        public Material Breakwater;
        public Material Tetrapod;
        public Material LighthouseRed;
        public Material LighthouseWhite;
        public Material TownWall;
        public Material TownRoof;
        public Material Silhouette;
        public Material ForestFar;

        // 自己的著色器
        public Material Sky;
        public Material Sea;

        /// <summary>不投影的材質：地面、海、天空、遠景、很細的東西（省下陽光的陰影貼圖重畫一次的三角形）。</summary>
        public readonly HashSet<Material> NoShadow = new HashSet<Material>();
        /// <summary>有法線貼圖的材質：合併網格時要算切線。</summary>
        public readonly HashSet<Material> NeedsTangents = new HashSet<Material>();

        readonly List<Object> _generated;

        BeachMaterials(List<Object> generated)
        {
            _generated = generated;
        }

        public bool CastsShadows(Material m) => !NoShadow.Contains(m);

        public static BeachMaterials Create(int seed, List<Object> generated, Material skyTemplate, Material seaTemplate)
        {
            var m = new BeachMaterials(generated);

            // ---- 貼圖 ----
            BeachTextures.Deck(seed, 1024, out Color32[] deckAlbedo, out float[] deckHeight);
            Texture2D deck = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachDeckBoards", 1024, 1024), deckAlbedo));
            Texture2D deckNormal = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachDeckNormal", 1024, 1024, linear: true),
                BeachNoise.NormalsFromHeight(deckHeight, 1024, 0.9f)));
            BeachTextures.Sand(seed + 1, 1024, out Color32[] sandAlbedo, out float[] sandHeight);
            Texture2D sand = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachSand", 1024, 1024), sandAlbedo));
            Texture2D sandNormal = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachSandNormal", 1024, 1024, linear: true),
                BeachNoise.NormalsFromHeight(sandHeight, 1024, 0.40f)));
            BeachTextures.Stone(seed + 2, 512, out Color32[] stoneAlbedo, out float[] stoneHeight);
            Texture2D stone = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachSeawallStone", 512, 512), stoneAlbedo));
            Texture2D stoneNormal = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachSeawallNormal", 512, 512, linear: true),
                BeachNoise.NormalsFromHeight(stoneHeight, 512, 2.2f)));
            Texture2D grain = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachWoodGrain", 256, 256), BeachTextures.WoodGrain(seed + 3, 256, false)));
            Texture2D grainV = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachWoodGrainVertical", 256, 256), BeachTextures.WoodGrain(seed + 4, 256, true)));
            BeachTextures.Bark(seed + 5, 256, out Color32[] barkAlbedo, out float[] barkHeight);
            Texture2D bark = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachPineBark", 256, 256), barkAlbedo));
            Texture2D barkNormal = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachPineBarkNormal", 256, 256, linear: true),
                BeachNoise.NormalsFromHeight(barkHeight, 256, 1.6f)));
            Texture2D needles = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachPineNeedles", 256, 256), BeachTextures.Needles(seed + 6, 256)));
            Texture2D forest = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachForestFloor", 512, 512), BeachTextures.ForestFloor(seed + 7, 512)));
            Texture2D ripples = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachSeaRipples", 256, 256, linear: true), BeachTextures.RippleNormals(seed + 8, 256)));
            Texture2D shells = m.Track(BeachNoise.Finish(BeachNoise.NewTexture("BeachShellAtlas", 256, 256), BeachTextures.ShellAtlas(seed + 9)));

            // ---- 木棧道、欄杆、護岸 ----
            // 烏木的床板（風化成灰褐，帶一點紅）：顏色全部在貼圖裡
            m.Deck = m.Lit("BeachDeck", new Color(0.96f, 0.94f, 0.92f), 0.24f, 0f, deck, BeachTextures.DeckTileMeters, deckNormal, 1f);
            m.DeckFascia = m.Lit("BeachDeckFascia", new Color(0.46f, 0.37f, 0.29f), 0.25f, 0f, grain, 1f);
            m.RailWood = m.Lit("BeachRailWood", new Color(0.56f, 0.42f, 0.31f), 0.38f, 0f, grain, 1f);
            m.PostWood = m.Lit("BeachPostWood", new Color(0.50f, 0.38f, 0.28f), 0.32f, 0f, grainV, 1f);
            m.Steel = m.Lit("BeachStainless", new Color(0.74f, 0.75f, 0.76f), 0.62f, 0.85f);
            m.Stone = m.Lit("BeachSeawall", new Color(0.92f, 0.90f, 0.88f), 0.18f, 0f, stone, BeachTextures.StoneTileWidth, stoneNormal, 1f);
            m.Stone.SetTextureScale("_BaseMap", new Vector2(1f / BeachTextures.StoneTileWidth, 1f / BeachTextures.StoneTileHeight));
            m.Concrete = m.Lit("BeachConcrete", new Color(0.66f, 0.65f, 0.62f), 0.2f, 0f, grain, 4f);
            m.Pile = m.Lit("BeachPile", new Color(0.36f, 0.29f, 0.23f), 0.2f, 0f, grainV, 1f);

            // ---- 地面 ----
            m.Sand = m.Lit("BeachSand", new Color(0.97f, 0.95f, 0.93f), 0.12f, 0f, sand, BeachTextures.SandTileMeters, sandNormal, 1f);
            // 濕的沙：暗、光滑（反射天空），法線淡一點（水把風紋抹平了）
            m.WetSand = m.Lit("BeachWetSand", new Color(0.50f, 0.44f, 0.38f), 0.64f, 0f, sand, BeachTextures.SandTileMeters, sandNormal, 0.3f);
            m.ForestFloor = m.Lit("BeachForestFloor", new Color(0.90f, 0.88f, 0.84f), 0.08f, 0f, forest, 2f);

            // ---- 植物 ----
            m.Bark = m.Lit("BeachPineBark", new Color(0.92f, 0.90f, 0.88f), 0.12f, 0f, bark, 1f, barkNormal, 1f);
            m.Needles = m.Lit("BeachPineNeedles", new Color(0.22f, 0.33f, 0.18f), 0.12f, 0f, needles, 0.6f);
            m.NeedlesDark = m.Lit("BeachPineNeedlesDark", new Color(0.14f, 0.23f, 0.14f), 0.10f, 0f, needles, 0.5f);
            // 芒草：秋天的葉子是黃綠到枯黃，穗是銀白帶一點粉（逆光時會發亮：加一點點自發光）
            m.SusukiLeaf = m.Lit("BeachSusukiLeaf", new Color(0.58f, 0.56f, 0.34f), 0.2f);
            m.SusukiPlume = m.Lit("BeachSusukiPlume", new Color(0.88f, 0.84f, 0.76f), 0.25f);
            m.SusukiPlume.EnableKeyword("_EMISSION");
            m.SusukiPlume.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SusukiPlume.SetColor("_EmissionColor", new Color(0.07f, 0.055f, 0.04f));
            m.DryGrass = m.Lit("BeachDryGrass", new Color(0.68f, 0.60f, 0.42f), 0.15f);
            m.DryGrass.EnableKeyword("_EMISSION");
            m.DryGrass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.DryGrass.SetColor("_EmissionColor", new Color(0.07f, 0.05f, 0.03f));

            // ---- 設施、小東西 ----
            m.BenchSeat = m.Lit("BeachBenchSeat", new Color(0.60f, 0.45f, 0.32f), 0.3f, 0f, grain, 0.58f);
            m.BenchWood = m.Lit("BeachBenchWood", new Color(0.58f, 0.43f, 0.30f), 0.3f, 0f, grain, 1f);
            m.BenchFrame = m.Lit("BeachBenchFrame", new Color(0.12f, 0.12f, 0.12f), 0.45f, 0.5f);
            m.LampPole = m.Lit("BeachLampPole", new Color(0.20f, 0.21f, 0.22f), 0.45f, 0.6f);
            m.LampGlass = m.Lit("BeachLampGlass", new Color(0.80f, 0.78f, 0.72f), 0.85f);
            m.Bamboo = m.Lit("BeachBambooFence", new Color(0.62f, 0.55f, 0.40f), 0.25f, 0f, grainV, 0.8f);
            m.Rope = m.Lit("BeachRope", new Color(0.62f, 0.58f, 0.50f), 0.1f);
            m.Driftwood = m.Lit("BeachDriftwood", new Color(0.66f, 0.62f, 0.56f), 0.15f, 0f, grain, 0.9f);
            m.Shells = m.Lit("BeachShells", Color.white, 0.55f, 0f, shells, 1f);
            m.PaintedWood = m.Lit("BeachPaintedWood", new Color(0.78f, 0.76f, 0.70f), 0.25f, 0f, grainV, 1f);
            m.Chain = m.Lit("BeachChain", new Color(0.30f, 0.28f, 0.26f), 0.4f, 0.7f);

            // ---- 遠景（受霧影響，看起來在很遠的地方） ----
            m.HillNear = m.Lit("BeachHillNear", new Color(0.16f, 0.21f, 0.17f), 0.05f, 0f, needles, 6f);
            m.HillFar = m.Lit("BeachHillFar", new Color(0.18f, 0.20f, 0.26f), 0.05f);
            m.Headland = m.Lit("BeachHeadland", new Color(0.15f, 0.17f, 0.20f), 0.05f);
            m.Breakwater = m.Lit("BeachBreakwater", new Color(0.62f, 0.61f, 0.58f), 0.15f);
            m.Tetrapod = m.Lit("BeachBlocks", new Color(0.52f, 0.51f, 0.49f), 0.12f);
            m.LighthouseRed = m.Lit("BeachLighthouseRed", new Color(0.70f, 0.12f, 0.09f), 0.35f);
            m.LighthouseWhite = m.Lit("BeachLighthouseWhite", new Color(0.86f, 0.86f, 0.84f), 0.35f);
            m.TownWall = m.Lit("BeachTownWall", new Color(0.72f, 0.68f, 0.62f), 0.15f);
            m.TownRoof = m.Lit("BeachTownRoof", new Color(0.28f, 0.27f, 0.28f), 0.25f);
            m.Silhouette = m.Lit("BeachSilhouette", new Color(0.05f, 0.05f, 0.06f), 0.1f);
            m.ForestFar = m.Lit("BeachForestFar", new Color(0.12f, 0.17f, 0.12f), 0.05f, 0f, needles, 3f);

            // ---- 天空、海 ----
            m.Sky = m.FromTemplate(skyTemplate, SkyShaderName, "BeachSkyMaterial");
            m.Sea = m.FromTemplate(seaTemplate, SeaShaderName, "BeachSeaMaterial");
            m.Sea.SetTexture("_RippleTex", ripples);

            foreach (Material noShadow in new[]
                     {
                         m.Sand, m.WetSand, m.ForestFloor, m.Sky, m.Sea, m.HillNear, m.HillFar, m.Headland, m.Breakwater, m.Tetrapod,
                         m.LighthouseRed, m.LighthouseWhite, m.TownWall, m.TownRoof, m.Silhouette, m.ForestFar, m.Rope, m.Chain,
                         m.DryGrass, m.Stone,
                     })
                m.NoShadow.Add(noShadow);
            foreach (Material tangents in new[] { m.Deck, m.Sand, m.WetSand, m.Stone, m.Bark }) m.NeedsTangents.Add(tangents);
            return m;
        }

        T Track<T>(T asset) where T : Object
        {
            _generated?.Add(asset);
            return asset;
        }

        /// <summary>URP Lit。texture 一張代表 tileMeters 公尺（UV 以公尺計算時）；normal 是法線貼圖（和底色貼圖共用 tiling）。</summary>
        Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D texture = null, float tileMeters = 1f,
            Texture2D normal = null, float normalScale = 1f)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", Vector2.one / tileMeters);
            }
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            m.enableInstancing = true;
            return Track(m);
        }

        /// <summary>範本複製一份（沒有範本時用 Shader.Find 找同一個著色器）。</summary>
        Material FromTemplate(Material template, string shaderName, string name)
        {
            Material m;
            if (template != null)
            {
                m = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"海邊：找不到著色器 {shaderName}，改用預設材質（天空、海會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else
                {
                    m = new Material(shader);
                }
            }
            m.name = name;
            m.enableInstancing = true;
            return Track(m);
        }
    }
}
