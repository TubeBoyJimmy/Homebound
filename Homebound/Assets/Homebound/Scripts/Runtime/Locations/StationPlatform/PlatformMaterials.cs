using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台用的材質：每種材質整個地點共用一份，從管線的預設材質（URP Lit）複製（和 CarMaterials 一樣）。
    /// 配色是一般的郊外車站：淺灰的鋼構、灰色水泥地、黃色警示磚；不模仿任何真實業者的配色。
    /// 晚上的室外幾乎沒有光：月台外（軌道、圍牆、街景）的底色都很暗，亮的地方靠燈具的發光材質和少數幾盞即時燈。
    /// 同一個 seed 的材質和貼圖只建一次、之後重複使用（<see cref="Create"/> 有快取）：
    /// 每天都會再進月台一次，不快取的話每次多建約 50 個材質、20 張貼圖（約 6 MB），而且不會被釋放；
    /// 建貼圖也是建月台最花時間的部分（約 0.1 秒）。
    /// 注意：材質在執行時才建立，打包時透明、鏤空和發光的 shader 變體可能被剔除（DESIGN.md §6 U14，和車廂相同）。
    /// </summary>
    public sealed class PlatformMaterials
    {
        // 月台面
        public Material Floor;
        public Material Coping;
        public Material Paint;
        public Material Tactile;
        public Material Marker;
        public Material EdgeFace;
        public Material UnderPlatform;
        // 軌道
        public Material Ballast;
        public Material FarTrackBed;
        public Material Sleeper;
        public Material RailSide;
        public Material RailTop;
        public Material TrackGround;
        public Material Wire;
        public Material Insulator;
        // 鋼構、雨棚
        public Material Steel;
        public Material SteelDark;
        public Material Deck;
        public Material Led;
        // 樓梯、手扶梯、大廳
        public Material ShaftWall;
        public Material StairTread;
        public Material StairNosing;
        public Material Stainless;
        public Material Rubber;
        public Material EscalatorStep;
        public Material EscalatorComb;
        public Material EscalatorFloorPlate;
        public Material EscalatorStop;
        /// <summary>樓梯口前地上的電扶梯進入可否標示（左半：可以進入；右半：不能進入）。</summary>
        public Material EscalatorEntry;
        /// <summary>扶手帶的範本：每台電扶梯複製一份自己捲動（見 <see cref="StationEscalator"/>），這一份本身不拿來畫。</summary>
        public Material HandrailBelt;
        public Material Glass;
        public Material ConcourseWall;
        public Material ConcourseWindow;
        public Material ConcourseLight;
        // 標誌、資訊
        public Material SignExitStairs;
        public Material SignToilet;
        public Material SignTrains;
        public Material NoEntry;
        public Material StationName;
        public Material RouteMap;
        public Material Board;
        public Material ClockFace;
        public Material Dark;
        // 家具
        public Material Seat;
        public Material VendingBody;
        public Material VendingDisplay;
        public Material VendingButton;
        public Material BinLabels;
        // 周圍
        public Material Ad;
        public Material BoundaryWall;
        public Material ChainLink;
        public Material Facade;
        public Material CityGround;
        public Material Road;
        public Material StreetLamp;
        public Material Aviation;
        public Material ShopSign;
        public Material SignalRed;

        /// <summary>長椅塑膠座殼的顏色（之後想換配色改這裡）。</summary>
        public static readonly Color SeatColor = new Color(0.46f, 0.56f, 0.64f);
        /// <summary>雨棚鋼構的顏色（淺灰，不用任何業者的代表色）。</summary>
        public static readonly Color SteelColor = new Color(0.70f, 0.72f, 0.72f);

        static readonly Dictionary<int, PlatformMaterials> Cache = new Dictionary<int, PlatformMaterials>();

        /// <summary>取得這個 seed 的材質（第一次才真的建；離開 Play Mode 後 Unity 會銷毀它們，那時重建）。</summary>
        public static PlatformMaterials Create(int seed)
        {
            if (Cache.TryGetValue(seed, out PlatformMaterials cached) && cached.Floor != null && cached.Facade != null)
                return cached;
            PlatformMaterials created = Build(seed);
            Cache[seed] = created;
            return created;
        }

        static PlatformMaterials Build(int seed)
        {
            Texture2D concrete = PlatformTextures.Concrete(seed, joints: true);
            Texture2D concretePlain = PlatformTextures.Concrete(seed + 1, joints: false);
            PlatformTextures.Facade(seed, out Texture2D facadeAlbedo, out Texture2D facadeLights);

            var m = new PlatformMaterials
            {
                // 顏色都是 sRGB（線性色彩空間會先轉成線性值：0.5 只剩 0.21），水泥月台要用淺一點的灰
                Floor = Lit("Floor", new Color(0.62f, 0.62f, 0.60f), 0.32f, 0f, concrete),
                Coping = Lit("Coping", new Color(0.66f, 0.66f, 0.64f), 0.3f, 0f, concretePlain),
                Paint = Lit("Paint", new Color(0.90f, 0.90f, 0.88f), 0.35f),
                Tactile = Lit("Tactile", new Color(0.96f, 0.74f, 0.08f), 0.38f, 0f, PlatformTextures.Tactile()),
                Marker = Cutout("BoardingMarker", Color.white, 0.35f, PlatformTextures.BoardingMarker()),
                EdgeFace = Lit("EdgeFace", new Color(0.40f, 0.40f, 0.39f), 0.2f, 0f, concretePlain),
                UnderPlatform = Lit("UnderPlatform", new Color(0.10f, 0.10f, 0.10f), 0.1f, 0f, concretePlain),

                Ballast = Lit("Ballast", new Color(0.36f, 0.34f, 0.32f), 0.12f, 0f, PlatformTextures.Ballast(seed)),
                FarTrackBed = Lit("FarTrackBed", new Color(0.34f, 0.33f, 0.31f), 0.1f, 0f, PlatformTextures.FarTrackBed(seed)),
                Sleeper = Lit("Sleeper", new Color(0.52f, 0.51f, 0.49f), 0.2f, 0f, concretePlain),
                RailSide = Lit("RailSide", new Color(0.20f, 0.14f, 0.10f), 0.35f, 0.3f),
                RailTop = Lit("RailTop", new Color(0.78f, 0.78f, 0.80f), 0.85f, 1f),
                TrackGround = Lit("TrackGround", new Color(0.07f, 0.07f, 0.065f), 0.1f, 0f, concretePlain),
                Wire = Lit("Wire", new Color(0.10f, 0.08f, 0.06f), 0.5f, 0.6f),
                Insulator = Lit("Insulator", new Color(0.35f, 0.22f, 0.15f), 0.6f),

                Steel = Lit("Steel", SteelColor, 0.45f, 0.25f),
                SteelDark = Lit("SteelDark", new Color(0.27f, 0.28f, 0.29f), 0.4f, 0.3f),
                Deck = Lit("Deck", new Color(0.80f, 0.81f, 0.81f), 0.3f, 0.1f, PlatformTextures.Corrugated()),
                Led = Emissive("Led", new Color(1f, 0.98f, 0.94f), 3.2f, null),

                ShaftWall = Lit("ShaftWall", new Color(0.84f, 0.82f, 0.77f), 0.3f, 0f, PlatformTextures.Panels()),
                StairTread = Lit("StairTread", new Color(0.42f, 0.42f, 0.43f), 0.25f, 0f, concretePlain),
                StairNosing = Lit("StairNosing", new Color(0.92f, 0.74f, 0.18f), 0.4f),
                Stainless = Lit("Stainless", new Color(0.80f, 0.81f, 0.83f), 0.78f, 1f),
                Rubber = Lit("Rubber", new Color(0.05f, 0.05f, 0.055f), 0.35f),
                EscalatorStep = Lit("EscalatorStep", Color.white, 0.4f, 0.2f, PlatformTextures.EscalatorStep()),
                EscalatorComb = Lit("EscalatorComb", Color.white, 0.4f, 0.2f, PlatformTextures.EscalatorComb()),
                EscalatorFloorPlate = Lit("EscalatorFloorPlate", new Color(0.80f, 0.80f, 0.81f), 0.45f, 0.8f, PlatformTextures.EscalatorFloorPlate()),
                EscalatorStop = Lit("EscalatorStop", new Color(0.80f, 0.06f, 0.05f), 0.6f),
                EscalatorEntry = Cutout("EscalatorEntry", Color.white, 0.35f, PlatformTextures.EscalatorEntryMarks()),
                HandrailBelt = Lit("HandrailBelt", Color.white, 0.42f, 0f, PlatformTextures.HandrailBelt()),
                Glass = Transparent("Glass", new Color(0.55f, 0.65f, 0.65f, 0.18f), 0.9f),
                ConcourseWall = Lit("ConcourseWall", new Color(0.16f, 0.17f, 0.18f), 0.35f, 0.2f, PlatformTextures.Panels()),
                ConcourseWindow = Emissive("ConcourseWindow", Color.white, 1.0f, PlatformTextures.ConcourseWindow()),
                ConcourseLight = Emissive("ConcourseLight", new Color(1f, 0.96f, 0.88f), 1.6f, null),

                SignExitStairs = Emissive("SignExitStairs", Color.white, 1.15f, PlatformTextures.SignExitStairs()),
                SignToilet = Emissive("SignToilet", Color.white, 1.15f, PlatformTextures.SignToilet()),
                SignTrains = Emissive("SignTrains", Color.white, 1.15f, PlatformTextures.SignTrains()),
                NoEntry = Lit("NoEntry", Color.white, 0.4f, 0f, PlatformTextures.NoEntry()),
                StationName = Emissive("StationName", Color.white, 1.1f, PlatformTextures.StationNameBoard()),
                RouteMap = Emissive("RouteMap", Color.white, 0.8f, PlatformTextures.RouteMap()),
                Board = Emissive("DepartureBoard", Color.white, 1.6f, PlatformTextures.DepartureBoard()),
                ClockFace = Cutout("ClockFace", Color.white, 0.4f, PlatformTextures.ClockFace(), emission: 0.55f),
                Dark = Lit("Dark", new Color(0.03f, 0.03f, 0.035f), 0.3f),

                Seat = Lit("Seat", SeatColor, 0.55f),
                VendingBody = Lit("VendingBody", new Color(0.90f, 0.90f, 0.89f), 0.55f, 0.1f),
                VendingDisplay = Emissive("VendingDisplay", Color.white, 1.25f, PlatformTextures.VendingDisplay(seed)),
                VendingButton = Lit("VendingButton", new Color(0.25f, 0.30f, 0.36f), 0.5f),
                BinLabels = Lit("BinLabels", Color.white, 0.4f, 0f, PlatformTextures.BinLabels()),

                Ad = Emissive("Ads", Color.white, 1.0f, PlatformTextures.AdAtlas()),
                BoundaryWall = Lit("BoundaryWall", new Color(0.20f, 0.20f, 0.20f), 0.15f, 0f, PlatformTextures.Panels()),
                ChainLink = Cutout("ChainLink", new Color(0.55f, 0.57f, 0.58f), 0.5f, PlatformTextures.ChainLink()),
                Facade = FacadeMaterial(facadeAlbedo, facadeLights),
                CityGround = Lit("CityGround", new Color(0.012f, 0.013f, 0.014f), 0.05f, 0f, concretePlain),
                Road = Lit("Road", new Color(0.03f, 0.03f, 0.032f), 0.25f, 0f, concretePlain),
                StreetLamp = Emissive("StreetLamp", new Color(1f, 0.78f, 0.5f), 4f, null),
                Aviation = Emissive("Aviation", new Color(1f, 0.12f, 0.06f), 4f, null),
                ShopSign = Emissive("ShopSign", Color.white, 1.6f, PlatformTextures.ShopSignColors()),
                SignalRed = Emissive("SignalRed", new Color(1f, 0.08f, 0.05f), 5f, null),
            };
            return m;
        }

        // ---- 材質 ----

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D texture = null)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null) m.SetTexture("_BaseMap", texture);
            return m;
        }

        static Material Emissive(string name, Color color, float intensity, Texture2D texture)
        {
            Material m = Lit(name, texture != null ? Color.black : color, 0.2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            if (texture != null)
            {
                m.SetTexture("_EmissionMap", texture);
                m.SetTexture("_BaseMap", texture);
            }
            return m;
        }

        /// <summary>鏤空（alpha 小於 0.5 的地方不畫）：圓形的鐘面、圓角的地面標記。可以另外加一點發光（背光的鐘面）。</summary>
        static Material Cutout(string name, Color color, float smoothness, Texture2D texture, float emission = 0f)
        {
            Material m = Lit(name, color, smoothness, 0f, texture);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", texture);
                m.SetColor("_EmissionColor", Color.white * emission);
            }
            return m;
        }

        /// <summary>透明（手扶梯兩側的玻璃）：底色依透明度淡掉，反光保留（和 CarMaterials 的玻璃一樣）。</summary>
        static Material Transparent(string name, Color color, float smoothness)
        {
            Material m = Lit(name, color, smoothness);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        /// <summary>大樓立面：外牆很暗（晚上只靠窗戶的燈），窗戶的燈是發光貼圖；UV 一格 = 一個窗格。</summary>
        static Material FacadeMaterial(Texture2D albedo, Texture2D lights)
        {
            var tiling = new Vector2(1f / PlatformTextures.FacadeCells, 1f / PlatformTextures.FacadeCells);
            Material m = Lit("CityFacade", new Color(0.075f, 0.075f, 0.08f), 0.25f, 0f, albedo);
            m.SetTextureScale("_BaseMap", tiling);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", lights);
            m.SetColor("_EmissionColor", Color.white * 1.1f);
            return m;
        }
    }
}
