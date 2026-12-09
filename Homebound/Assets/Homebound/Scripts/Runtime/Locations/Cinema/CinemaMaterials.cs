using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院的材質，集中在這裡管理。
    /// <list type="bullet">
    /// <item>放映廳（地毯、吸音布板、木板、布幔、座椅、小燈）：用公寓地點的工具從 URP Lit 複製（<see cref="ApartmentMaterials"/>：布紋、木紋、壁紙）。</item>
    /// <item>銀幕的畫面、放映的光束、地上的光暈、燈槽照在牆上的光：這個資料夾自己的著色器（<see cref="ScreenShaderName"/>）。
    /// prefab 上的 <see cref="CinemaLocation"/> 引用一個範本材質（Content/Locations/Cinema/CinemaScreen.mat），建置出來的遊戲一定帶著這個著色器；
    /// 這裡用範本複製四份來改（只登記複本，範本是資產，不能刪）。沒有範本時（測試直接建地點）用 <c>Shader.Find</c> 找同一個著色器。</item>
    /// </list>
    /// 沒有任何文字、標誌、圖片的貼圖（貼圖只有布紋、木紋這種灰階的細節）。建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 顏色是 sRGB（和其他地點一樣，設定時 Unity 會換成線性）；只有自己的著色器的加亮顏色（光束、光暈）是線性的，用 SetVector 設定（不換算）。
    /// 整間是暗的：牆、天花板、地毯的反射率都很低，靠銀幕的光和腳燈看得出輪廓。
    /// </summary>
    public sealed class CinemaMaterials
    {
        public const string ScreenShaderName = "Homebound/Cinema Screen";

        // 外殼
        public Material Carpet, CarpetAisle, Wainscot, WallFabric, WallFabricDark, Trim, Ceiling, Masking, Curtain, StageFabric, SlatWood, CeilingPanel;
        // 座椅
        public Material SeatFabric, SeatShell, ArmrestWood, Standard, Metal, HolderDark, Paper, Popcorn;
        // 出入口、前室、放映室
        public Material DoorTrim, VestibuleWall, BoothDark, Projector, PortGlass, Speaker;
        // 發光的東西
        public Material FootLight, CoveLight, Sconce, ExitGreen, Lens, VestibuleLamp;
        // 自己的著色器：銀幕、光束、地上的光暈、燈槽照在牆上的光
        public Material Screen, Beam, FloorGlow, CoveGlow, VestibuleGlow;

        public static CinemaMaterials Create(ApartmentOwnedAssets owned, System.Random random, Material screenTemplate)
        {
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D plaster = ApartmentMaterials.Wallpaper(owned, random);
            Texture2D walnut = ApartmentMaterials.WoodGrain(owned, "CinemaWalnut", random, 256, 256, 6, 0.6f);
            Texture2D panel = ApartmentMaterials.WoodGrain(owned, "CinemaPanel", random, 256, 512, 9, 0.5f, 0.02f);
            // UV 以公尺計算：tiling = 每公尺幾張貼圖
            var carpetTiling = new Vector2(1f / 0.18f, 1f / 0.18f);
            var fabricTiling = new Vector2(1f / 0.12f, 1f / 0.12f);
            var woodTiling = new Vector2(2f, 2f);
            var panelTiling = new Vector2(1f / 0.4f, 1f / 0.9f);

            var m = new CinemaMaterials
            {
                Carpet = ApartmentMaterials.Lit(owned, "CinemaCarpet", new Color(0.17f, 0.10f, 0.11f), 0.04f, 0f, fabric, carpetTiling),
                CarpetAisle = ApartmentMaterials.Lit(owned, "CinemaCarpetAisle", new Color(0.26f, 0.12f, 0.12f), 0.05f, 0f, fabric, carpetTiling),
                Wainscot = ApartmentMaterials.Lit(owned, "CinemaWainscot", new Color(0.20f, 0.12f, 0.08f), 0.35f, 0f, panel, panelTiling),
                WallFabric = ApartmentMaterials.Lit(owned, "CinemaWallFabric", new Color(0.13f, 0.14f, 0.19f), 0.03f, 0f, fabric, fabricTiling),
                WallFabricDark = ApartmentMaterials.Lit(owned, "CinemaWallFabricDark", new Color(0.09f, 0.095f, 0.13f), 0.03f, 0f, fabric, fabricTiling),
                Trim = ApartmentMaterials.Lit(owned, "CinemaTrim", new Color(0.27f, 0.17f, 0.10f), 0.40f, 0f, walnut, woodTiling),
                Ceiling = ApartmentMaterials.Lit(owned, "CinemaCeiling", new Color(0.05f, 0.05f, 0.055f), 0.02f, 0f, plaster, new Vector2(2f, 2f)),
                CeilingPanel = ApartmentMaterials.Lit(owned, "CinemaCeilingPanel", new Color(0.075f, 0.075f, 0.085f), 0.02f, 0f, fabric, fabricTiling),
                // 銀幕四周的遮幕：黑色的絲絨（幾乎不反光）
                Masking = ApartmentMaterials.Lit(owned, "CinemaMasking", new Color(0.018f, 0.018f, 0.02f), 0f),
                Curtain = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "CinemaCurtain", new Color(0.40f, 0.05f, 0.07f), 0.16f, 0f, fabric, fabricTiling)),
                StageFabric = ApartmentMaterials.Lit(owned, "CinemaStageFabric", new Color(0.035f, 0.035f, 0.04f), 0.02f, 0f, fabric, fabricTiling),
                SlatWood = ApartmentMaterials.Lit(owned, "CinemaSlatWood", new Color(0.30f, 0.19f, 0.12f), 0.35f, 0f, walnut, woodTiling),

                SeatFabric = ApartmentMaterials.Lit(owned, "CinemaSeatFabric", new Color(0.52f, 0.09f, 0.11f), 0.12f, 0f, fabric, fabricTiling),
                SeatShell = ApartmentMaterials.Lit(owned, "CinemaSeatShell", new Color(0.075f, 0.075f, 0.08f), 0.35f),
                ArmrestWood = ApartmentMaterials.Lit(owned, "CinemaArmrestWood", new Color(0.32f, 0.19f, 0.11f), 0.45f, 0f, walnut, woodTiling),
                Standard = ApartmentMaterials.Lit(owned, "CinemaStandard", new Color(0.11f, 0.10f, 0.10f), 0.30f),
                Metal = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "CinemaMetal", new Color(0.30f, 0.30f, 0.31f), 0.55f, 0.8f)),
                HolderDark = ApartmentMaterials.Lit(owned, "CinemaHolderDark", new Color(0.03f, 0.03f, 0.035f), 0.2f),
                // 素色的紙杯、紙桶（沒有圖案、沒有字）和爆米花
                Paper = ApartmentMaterials.Lit(owned, "CinemaPaperCup", new Color(0.88f, 0.86f, 0.81f), 0.2f),
                Popcorn = ApartmentMaterials.Lit(owned, "CinemaPopcorn", new Color(0.95f, 0.86f, 0.58f), 0.1f, 0f, fabric, new Vector2(1f / 0.05f, 1f / 0.05f)),

                DoorTrim = ApartmentMaterials.Lit(owned, "CinemaDoorTrim", new Color(0.18f, 0.12f, 0.08f), 0.35f, 0f, walnut, woodTiling),
                VestibuleWall = ApartmentMaterials.Lit(owned, "CinemaVestibuleWall", new Color(0.12f, 0.12f, 0.14f), 0.05f, 0f, plaster, new Vector2(2f, 2f)),
                BoothDark = ApartmentMaterials.Lit(owned, "CinemaBoothDark", new Color(0.04f, 0.04f, 0.045f), 0.1f),
                Projector = ApartmentMaterials.Lit(owned, "CinemaProjectorBody", new Color(0.12f, 0.12f, 0.13f), 0.45f, 0.4f),
                PortGlass = ApartmentMaterials.Glass(owned, "CinemaPortGlass", new Color(0.04f, 0.05f, 0.06f, 0.12f), 0.92f, reflectEnvironment: false, lightHighlights: false),
                Speaker = ApartmentMaterials.Lit(owned, "CinemaSpeaker", new Color(0.045f, 0.045f, 0.05f), 0.05f, 0f, fabric, fabricTiling),

                // 腳燈（走道邊、後牆、舞台前緣）：小小的暖白光，從入口看得出走道在哪裡
                FootLight = ApartmentMaterials.Emissive(owned, "CinemaFootLight", new Color(1.00f, 0.78f, 0.52f), 1.5f, baseColor: Color.black),
                // 側牆上緣的燈槽、牆上的小壁燈：放映中調得很暗
                CoveLight = ApartmentMaterials.Emissive(owned, "CinemaCoveLight", new Color(1.00f, 0.80f, 0.56f), 0.55f, baseColor: Color.black),
                Sconce = ApartmentMaterials.Emissive(owned, "CinemaSconce", new Color(1.00f, 0.76f, 0.48f), 0.38f, baseColor: Color.black),
                // 出口的指示燈：只是一個發綠光的方塊（沒有字、沒有人形的圖案、沒有貼圖）
                ExitGreen = ApartmentMaterials.Emissive(owned, "CinemaExitGreen", new Color(0.12f, 1.00f, 0.42f), 1.6f, baseColor: new Color(0.05f, 0.30f, 0.12f)),
                // 放映機的鏡頭（亮度由 CinemaScreenLight 跟著銀幕慢慢變）
                Lens = ApartmentMaterials.Emissive(owned, "CinemaProjectorLens", CinemaLighting.LensColor, 1f, baseColor: Color.black),
                VestibuleLamp = ApartmentMaterials.Emissive(owned, "CinemaVestibuleLamp", new Color(1.00f, 0.82f, 0.60f), 1.1f, baseColor: Color.black),
            };

            // 自己的著色器
            m.Screen = FromTemplate(owned, screenTemplate, "CinemaScreenPicture");
            m.Screen.SetFloat("_Mode", 0f);
            m.Screen.SetFloat("_Gain", CinemaLighting.ScreenGain);
            m.Screen.SetFloat("_Aspect", CinemaSpec.ScreenAspect);
            Opaque(m.Screen);

            m.Beam = FromTemplate(owned, screenTemplate, "CinemaProjectorBeam");
            m.Beam.SetFloat("_Mode", 1f);
            m.Beam.SetVector("_BaseColor", CinemaLighting.BeamColor);
            Additive(m.Beam, CullMode.Off, 20);

            m.FloorGlow = FromTemplate(owned, screenTemplate, "CinemaFootLightGlow");
            m.FloorGlow.SetFloat("_Mode", 2f);
            m.FloorGlow.SetVector("_BaseColor", CinemaLighting.FootGlowColor);
            Additive(m.FloorGlow, CullMode.Back, 5);

            m.CoveGlow = FromTemplate(owned, screenTemplate, "CinemaCoveGlow");
            m.CoveGlow.SetFloat("_Mode", 3f);
            m.CoveGlow.SetVector("_BaseColor", CinemaLighting.CoveGlowColor);
            Additive(m.CoveGlow, CullMode.Back, 6);

            m.VestibuleGlow = FromTemplate(owned, screenTemplate, "CinemaVestibuleGlow");
            m.VestibuleGlow.SetFloat("_Mode", 2f);
            m.VestibuleGlow.SetVector("_BaseColor", CinemaLighting.VestibuleGlowColor);
            Additive(m.VestibuleGlow, CullMode.Back, 5);
            return m;
        }

        /// <summary>範本複製一份（沒有範本時用 Shader.Find 找同一個著色器），登記給 OwnedAssets。</summary>
        static Material FromTemplate(ApartmentOwnedAssets owned, Material template, string name)
        {
            Material m;
            if (template != null)
            {
                m = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(ScreenShaderName);
                if (shader == null)
                {
                    Debug.LogError($"電影院：找不到著色器 {ScreenShaderName}，改用預設材質（銀幕和光束會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else
                {
                    m = new Material(shader);
                }
            }
            m.name = name;
            m.enableInstancing = true;
            return owned.Add(m);
        }

        /// <summary>不透明、寫深度（銀幕）。</summary>
        static void Opaque(Material m)
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.renderQueue = (int)RenderQueue.Geometry;
        }

        /// <summary>加亮（One One）、不寫深度、在透明的佇列裡畫（光束、光暈）。</summary>
        static void Additive(Material m, CullMode cull, int queueOffset)
        {
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)cull);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
        }
    }
}
