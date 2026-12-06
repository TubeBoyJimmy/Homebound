using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>停在住宅區的車的種類（日本住宅區常見的四種）。外形都是虛構的：沒有任何車款的特徵、沒有標誌或文字，車牌是空白的。</summary>
    public enum HomeStreetCarKind
    {
        /// <summary>輕自動車：高頂的箱型車（長 3.4 × 寬 1.48 × 高 2.0 公尺以下，黃色車牌）。</summary>
        KeiWagon,
        /// <summary>小型車：五門掀背（長 4.7 × 寬 1.7 公尺以下的「5 ナンバー」）。</summary>
        Compact,
        /// <summary>廂型車：箱型、側面滑門的家用車（5 ナンバー）。</summary>
        Minivan,
        /// <summary>轎車：三廂式（寬 1.78 公尺，「3 ナンバー」）。</summary>
        Sedan,
    }

    /// <summary>輪圈：鋼圈加全罩式輪蓋（輕自動車常見）或五爪鋁圈。</summary>
    public enum HomeStreetWheelStyle
    {
        Cover,
        Alloy,
    }

    /// <summary>
    /// 一種車的外形（公尺；車子自己的座標：原點在車底中心的地面，+Z 是車頭、+X 是右邊）。
    /// 尺寸是各級距常見的大小（日本的輕自動車、小型車的上限見 <see cref="HomeStreetCars"/>；個別的數字是推估），
    /// 外形用「下半車身」（引擎蓋、車門、保險桿）和「車窗艙」（玻璃、柱子、車頂）兩段曲面組成。
    /// </summary>
    public sealed class HomeStreetCarShape
    {
        public HomeStreetCarKind Kind;
        public float Length, Width, Height;
        /// <summary>輪胎半徑、胎寬、輪圈半徑；軸距、前懸（車頭到前軸）；離地高度（車門下緣）。</summary>
        public float WheelRadius, TireWidth, RimRadius, WheelBase, FrontOverhang, Clearance;
        /// <summary>前後保險桿下緣的高度。</summary>
        public float FrontBumperBottom, RearBumperBottom;
        /// <summary>下半車身的上緣（引擎蓋、腰線、行李廂）：(離車頭的距離, 高度)，由車頭往車尾。</summary>
        public Vector2[] Top;
        /// <summary>車頭、車尾的圓角：俯視的轉角、上緣（引擎蓋前緣）、下緣，都在同一段長度（俯視的半徑）裡收圓。</summary>
        public float FrontPlanR, FrontTopR, FrontBottomR, RearPlanR, RearTopR, RearBottomR;
        /// <summary>下半車身的剖面：肩（上緣）圓角、下緣圓角、側面鼓出、上緣和下緣往內收。</summary>
        public float ShoulderR = 0.065f, RockerR = 0.05f, SideBulge = 0.02f, TopTuck = 0.035f, BottomTuck = 0.035f, TopCrown = 0.015f;
        /// <summary>車窗艙：擋風玻璃下緣、車頂前緣、車頂後緣、後窗下緣的 z（車子座標）。</summary>
        public float GlassFrontZ, RoofFrontZ, RoofRearZ, GlassRearZ;
        /// <summary>擋風玻璃和後窗接車頂的圓角（沿 z 的半長）。</summary>
        public float WindshieldFillet = 0.16f, RearFillet = 0.08f;
        /// <summary>車窗往內傾（上窄下寬）、車頂兩側的圓角、車頂左右的拱、前後的拱。</summary>
        public float Tumblehome, RoofCornerR = 0.1f, RoofCrown = 0.025f, RoofArc = 0.02f;
        /// <summary>B 柱的 z（亮黑飾板）；C 柱（後座車窗和後三角窗之間）的 z 和寬，寬 0 = 沒有；側窗最後面的 z（再後面是車漆）。</summary>
        public float PillarBZ, PillarCZ, PillarCWidth, SideGlassRearZ;
        public bool BlackPillarC;
        /// <summary>下半車身側面的門縫（z）；頂面的縫（轎車的行李廂蓋前緣，z）。</summary>
        public float[] DoorSeams, TopSeams = new float[0];
        /// <summary>頭燈：下半車身剖面的範圍（s，0 = 車底中央、1 = 頂面中央）、從車頭往後的長度；尾燈同。</summary>
        public float HeadS0 = 0.5f, HeadS1 = 0.755f, HeadDepth, TailS0 = 0.45f, TailS1 = 0.71f, TailDepth;
        /// <summary>水箱護罩（車頭端面上的黑色長條）的上下緣；車頭下方進氣口的高度（0 = 沒有）。</summary>
        public float GrilleBottom, GrilleTop, IntakeHeight;
        /// <summary>前後車牌中心的高度。</summary>
        public float FrontPlateY, RearPlateY;
        /// <summary>輕自動車：黃色車牌。</summary>
        public bool KeiPlate;
        /// <summary>尾門（掀背、箱型）：後窗下有雨刷，車尾端面有尾門的縫；頂上有第三煞車燈。</summary>
        public bool Hatch;
        public bool SharkFin;
        public HomeStreetWheelStyle Wheels;
        /// <summary>這種車常見的顏色（隨機挑一個）。</summary>
        public HomeStreetCarPaint[] Paints;

        /// <summary>z = 車頭往後 d 公尺的位置。</summary>
        float F(float d) => Length / 2f - d;
        /// <summary>z = 車尾往前 d 公尺的位置。</summary>
        float R(float d) => -Length / 2f + d;

        public static HomeStreetCarShape For(HomeStreetCarKind kind)
        {
            var s = new HomeStreetCarShape { Kind = kind };
            switch (kind)
            {
                case HomeStreetCarKind.KeiWagon:
                    // 高頂的輕自動車：155/65R14、軸距 2.52 公尺（推估），引擎蓋很短、擋風玻璃很斜、車尾幾乎垂直
                    s.Length = 3.395f; s.Width = 1.475f; s.Height = 1.75f;
                    s.WheelRadius = 0.279f; s.TireWidth = 0.155f; s.RimRadius = 0.178f; s.WheelBase = 2.52f; s.FrontOverhang = 0.44f; s.Clearance = 0.15f;
                    s.FrontBumperBottom = 0.27f; s.RearBumperBottom = 0.30f;
                    s.Top = new[] { V(0f, 0.86f), V(0.10f, 0.91f), V(0.40f, 0.98f), V(0.72f, 1.02f), V(1.3f, 1.02f), V(2.2f, 1.01f), V(3.0f, 1.0f), V(3.395f, 0.99f) };
                    s.FrontPlanR = 0.28f; s.FrontTopR = 0.10f; s.FrontBottomR = 0.08f; s.RearPlanR = 0.16f; s.RearTopR = 0.05f; s.RearBottomR = 0.07f;
                    s.GlassFrontZ = s.F(0.72f); s.RoofFrontZ = s.F(1.40f); s.RoofRearZ = s.R(0.10f); s.GlassRearZ = s.R(0.035f);
                    s.WindshieldFillet = 0.15f; s.RearFillet = 0.05f;
                    s.Tumblehome = 0.09f; s.RoofCornerR = 0.09f; s.RoofCrown = 0.02f; s.RoofArc = 0.015f;
                    s.PillarBZ = s.F(1.70f); s.PillarCZ = s.R(0.62f); s.PillarCWidth = 0.12f; s.SideGlassRearZ = s.R(0.14f);
                    s.DoorSeams = new[] { s.F(0.78f), s.F(1.72f), s.R(0.70f) };
                    s.HeadS0 = 0.5f; s.HeadS1 = 0.755f; s.HeadDepth = 0.36f; s.TailS0 = 0.42f; s.TailS1 = 0.71f; s.TailDepth = 0.2f;
                    s.GrilleBottom = 0.60f; s.GrilleTop = 0.70f; s.IntakeHeight = 0f;
                    s.FrontPlateY = 0.47f; s.RearPlateY = 0.62f;
                    s.KeiPlate = true; s.Hatch = true; s.SharkFin = false;
                    s.Wheels = HomeStreetWheelStyle.Cover;
                    s.Paints = new[]
                    {
                        HomeStreetCarPaint.PearlWhite, HomeStreetCarPaint.White, HomeStreetCarPaint.Black, HomeStreetCarPaint.Silver,
                        HomeStreetCarPaint.Mint, HomeStreetCarPaint.Cream, HomeStreetCarPaint.SkyBlue, HomeStreetCarPaint.Bronze,
                    };
                    break;
                case HomeStreetCarKind.Compact:
                    // 五門掀背：175/65R15、軸距 2.55 公尺（推估）
                    s.Length = 3.995f; s.Width = 1.695f; s.Height = 1.525f;
                    s.WheelRadius = 0.302f; s.TireWidth = 0.175f; s.RimRadius = 0.19f; s.WheelBase = 2.55f; s.FrontOverhang = 0.80f; s.Clearance = 0.145f;
                    s.FrontBumperBottom = 0.22f; s.RearBumperBottom = 0.27f;
                    s.Top = new[] { V(0f, 0.72f), V(0.12f, 0.77f), V(0.5f, 0.85f), V(0.95f, 0.93f), V(1.5f, 0.96f), V(2.5f, 0.99f), V(3.4f, 1.0f), V(3.995f, 0.97f) };
                    s.FrontPlanR = 0.42f; s.FrontTopR = 0.16f; s.FrontBottomR = 0.10f; s.RearPlanR = 0.30f; s.RearTopR = 0.08f; s.RearBottomR = 0.10f;
                    s.GlassFrontZ = s.F(0.95f); s.RoofFrontZ = s.F(1.85f); s.RoofRearZ = s.R(0.55f); s.GlassRearZ = s.R(0.10f);
                    s.WindshieldFillet = 0.18f; s.RearFillet = 0.10f;
                    s.Tumblehome = 0.13f; s.RoofCornerR = 0.10f; s.RoofCrown = 0.025f; s.RoofArc = 0.03f;
                    s.PillarBZ = s.F(2.05f); s.PillarCWidth = 0f; s.SideGlassRearZ = s.R(0.75f);
                    s.DoorSeams = new[] { s.F(0.98f), s.F(2.07f), s.R(0.80f) };
                    s.HeadS0 = 0.5f; s.HeadS1 = 0.755f; s.HeadDepth = 0.55f; s.TailS0 = 0.45f; s.TailS1 = 0.71f; s.TailDepth = 0.36f;
                    s.GrilleBottom = 0.495f; s.GrilleTop = 0.535f; s.IntakeHeight = 0f;
                    s.FrontPlateY = 0.41f; s.RearPlateY = 0.60f;
                    s.KeiPlate = false; s.Hatch = true; s.SharkFin = true;
                    s.Wheels = HomeStreetWheelStyle.Alloy;
                    s.Paints = new[]
                    {
                        HomeStreetCarPaint.White, HomeStreetCarPaint.PearlWhite, HomeStreetCarPaint.Silver, HomeStreetCarPaint.Red,
                        HomeStreetCarPaint.DarkBlue, HomeStreetCarPaint.Black, HomeStreetCarPaint.Gunmetal, HomeStreetCarPaint.SkyBlue,
                    };
                    break;
                case HomeStreetCarKind.Minivan:
                    // 箱型的家用車：195/65R15、軸距 2.85 公尺（推估），側面滑門
                    s.Length = 4.695f; s.Width = 1.695f; s.Height = 1.865f;
                    s.WheelRadius = 0.317f; s.TireWidth = 0.195f; s.RimRadius = 0.19f; s.WheelBase = 2.85f; s.FrontOverhang = 0.88f; s.Clearance = 0.155f;
                    s.FrontBumperBottom = 0.25f; s.RearBumperBottom = 0.32f;
                    s.Top = new[] { V(0f, 0.88f), V(0.12f, 0.94f), V(0.45f, 1.03f), V(0.86f, 1.10f), V(1.5f, 1.09f), V(2.5f, 1.08f), V(3.8f, 1.07f), V(4.695f, 1.05f) };
                    s.FrontPlanR = 0.40f; s.FrontTopR = 0.18f; s.FrontBottomR = 0.10f; s.RearPlanR = 0.20f; s.RearTopR = 0.06f; s.RearBottomR = 0.08f;
                    s.GlassFrontZ = s.F(0.86f); s.RoofFrontZ = s.F(1.72f); s.RoofRearZ = s.R(0.14f); s.GlassRearZ = s.R(0.05f);
                    s.WindshieldFillet = 0.18f; s.RearFillet = 0.06f;
                    s.Tumblehome = 0.10f; s.RoofCornerR = 0.10f; s.RoofCrown = 0.025f; s.RoofArc = 0.02f;
                    s.PillarBZ = s.F(2.0f); s.PillarCZ = s.R(1.25f); s.PillarCWidth = 0.10f; s.BlackPillarC = true; s.SideGlassRearZ = s.R(0.16f);
                    s.DoorSeams = new[] { s.F(0.90f), s.F(2.02f), s.R(1.18f) };
                    s.HeadS0 = 0.5f; s.HeadS1 = 0.755f; s.HeadDepth = 0.56f; s.TailS0 = 0.42f; s.TailS1 = 0.755f; s.TailDepth = 0.24f;
                    s.GrilleBottom = 0.56f; s.GrilleTop = 0.66f; s.IntakeHeight = 0.38f;
                    s.FrontPlateY = 0.46f; s.RearPlateY = 0.72f;
                    s.KeiPlate = false; s.Hatch = true; s.SharkFin = true;
                    s.Wheels = HomeStreetWheelStyle.Alloy;
                    s.Paints = new[]
                    {
                        HomeStreetCarPaint.PearlWhite, HomeStreetCarPaint.White, HomeStreetCarPaint.Black, HomeStreetCarPaint.Silver,
                        HomeStreetCarPaint.Gunmetal, HomeStreetCarPaint.DarkBlue,
                    };
                    break;
                default:
                    // 三廂轎車：215/55R17、軸距 2.75 公尺（推估）
                    s.Length = 4.69f; s.Width = 1.78f; s.Height = 1.445f;
                    s.WheelRadius = 0.334f; s.TireWidth = 0.215f; s.RimRadius = 0.216f; s.WheelBase = 2.75f; s.FrontOverhang = 0.93f; s.Clearance = 0.135f;
                    s.FrontBumperBottom = 0.20f; s.RearBumperBottom = 0.28f;
                    s.Top = new[] { V(0f, 0.70f), V(0.15f, 0.76f), V(0.6f, 0.85f), V(1.25f, 0.95f), V(2.0f, 0.98f), V(3.0f, 1.0f), V(3.65f, 1.02f), V(4.2f, 1.03f), V(4.69f, 1.0f) };
                    s.FrontPlanR = 0.50f; s.FrontTopR = 0.16f; s.FrontBottomR = 0.12f; s.RearPlanR = 0.42f; s.RearTopR = 0.10f; s.RearBottomR = 0.10f;
                    s.GlassFrontZ = s.F(1.25f); s.RoofFrontZ = s.F(2.25f); s.RoofRearZ = s.R(1.80f); s.GlassRearZ = s.R(1.05f);
                    s.WindshieldFillet = 0.22f; s.RearFillet = 0.18f;
                    s.Tumblehome = 0.16f; s.RoofCornerR = 0.10f; s.RoofCrown = 0.025f; s.RoofArc = 0.035f;
                    s.PillarBZ = s.F(2.40f); s.PillarCWidth = 0f; s.SideGlassRearZ = s.R(1.95f);
                    s.DoorSeams = new[] { s.F(1.30f), s.F(2.42f), s.R(1.97f) };
                    s.TopSeams = new[] { s.R(0.98f) };
                    s.HeadS0 = 0.5f; s.HeadS1 = 0.755f; s.HeadDepth = 0.62f; s.TailS0 = 0.5f; s.TailS1 = 0.755f; s.TailDepth = 0.52f;
                    s.GrilleBottom = 0.50f; s.GrilleTop = 0.535f; s.IntakeHeight = 0f;
                    s.FrontPlateY = 0.41f; s.RearPlateY = 0.66f;
                    s.KeiPlate = false; s.Hatch = false; s.SharkFin = true;
                    s.Wheels = HomeStreetWheelStyle.Alloy;
                    s.Paints = new[]
                    {
                        HomeStreetCarPaint.PearlWhite, HomeStreetCarPaint.Black, HomeStreetCarPaint.Silver, HomeStreetCarPaint.Gunmetal,
                        HomeStreetCarPaint.DarkBlue, HomeStreetCarPaint.Wine,
                    };
                    break;
            }
            return s;
        }

        static Vector2 V(float fromFront, float y) => new Vector2(fromFront, y);
    }

    /// <summary>
    /// 用程式產生停著的車（和街道其他東西一樣，合併進同材質的網格）：
    /// <list type="bullet">
    /// <item>下半車身：一圈圓角的剖面沿著車身長度放樣，車頭車尾在俯視、上緣、下緣都收成圓角，輪拱是半圓的切口（裡面是黑色的）。</item>
    /// <item>車窗艙：深色、會反光的玻璃，車頂和 A／D 柱是車漆，B 柱是亮黑飾板；法線整張一起算，分界兩邊的明暗連續。</item>
    /// <item>頭燈、尾燈、方向燈是下半車身四角的區塊（熄著，只有反光）；後照鏡、門把、門縫、雨刷、水箱護罩、空白的車牌（輕自動車黃色、其他白色）。</item>
    /// <item>輪胎（胎面、胎肩、胎壁）和輪圈（五爪鋁圈或全罩式輪蓋），車底下一塊淡淡的接觸陰影。</item>
    /// </list>
    /// 沒有任何廠牌的標誌、文字或真實車款的外型特徵。每台車一個方塊碰撞體（停著的車是實心的），並登記在 <see cref="HomeStreetContext.Items"/>。
    /// </summary>
    public static class HomeStreetCars
    {
        /// <summary>日本輕自動車的尺寸上限：長 3.40、寬 1.48、高 2.00 公尺（道路運送車両法施行規則，未查證）。</summary>
        public static readonly Vector3 KeiLimit = new Vector3(1.48f, 2.00f, 3.40f);
        /// <summary>小型車（5 ナンバー）的尺寸上限：長 4.70、寬 1.70、高 2.00 公尺（同上，未查證）。</summary>
        public static readonly Vector3 SmallLimit = new Vector3(1.70f, 2.00f, 4.70f);

        /// <summary>
        /// 停一台車：frame 裡的 localCenter 是車底中心的地面，yaw 是車頭的方向（0 = frame 的 +Z），groundY 是地面的高度（車位的水泥地）。
        /// coarse = 離走路的地方很遠的車（岔路、轉彎後），用比較少的面。碰撞體的名稱是 name，登記的名稱是「name:種類」。
        /// 回傳車子（含後照鏡）在世界座標的範圍。
        /// </summary>
        public static Bounds Park(HomeStreetContext c, Matrix4x4 frame, Vector3 localCenter, float yaw, HomeStreetCarKind kind, HomeStreetCarPaint paint,
            string name, bool coarse = false)
        {
            HomeStreetCarShape shape = HomeStreetCarShape.For(kind);
            Matrix4x4 f = frame * Matrix4x4.TRS(localCenter, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            var car = new CarBuild(c, shape, f, paint, coarse);
            car.Build();
            c.BoxCollider(name, f, new Vector3(0f, shape.Height / 2f, 0f), new Vector3(shape.Width, shape.Height, shape.Length));
            Bounds bounds = WorldBounds(f, new Vector3(0f, shape.Height / 2f, 0f),
                new Vector3(shape.Width + 2f * HomeStreetSpec.MirrorReach, shape.Height, shape.Length));
            c.Record(name + ":" + kind, bounds, solid: true);
            return bounds;
        }

        /// <summary>frame 裡一個方塊在世界座標的範圍。</summary>
        public static Bounds WorldBounds(Matrix4x4 f, Vector3 center, Vector3 size)
        {
            var b = new Bounds(f.MultiplyPoint3x4(center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
                b.Encapsulate(f.MultiplyPoint3x4(center + Vector3.Scale(corner, size)));
            }
            return b;
        }

        /// <summary>一台車的建造過程（每台車一個，建完就丟）。</summary>
        sealed class CarBuild
        {
            enum Part
            {
                None,
                Paint,
                GlossBlack,
                Trim,
                Underbody,
                Glass,
                Head,
                HeadChrome,
                Amber,
                Tail,
                TailDark,
            }

            // 下半車身剖面的分區（s，右半邊：0 = 車底中央 → 1 = 頂面中央）
            const float S1 = 0.12f, S2 = 0.22f, S3 = 0.62f, S4 = 0.82f;
            static readonly float[] LowerRing = { 0f, 0.12f, 0.17f, 0.22f, 0.32f, 0.42f, 0.5f, 0.56f, 0.62f, 0.665f, 0.71f, 0.755f, 0.82f, 0.91f, 1f };
            static readonly float[] LowerRingCoarse = { 0f, 0.12f, 0.22f, 0.42f, 0.5f, 0.62f, 0.71f, 0.755f, 0.82f, 1f };
            // 車窗艙剖面的分區（右半邊：0 = 腰線 → 1 = 車頂中央）
            const float G1 = 0.5f, G2 = 0.8f;
            static readonly float[] UpperRing = { 0f, 0.04f, 0.15f, 0.27f, 0.38f, 0.44f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f };
            static readonly float[] UpperRingCoarse = { 0f, 0.04f, 0.25f, 0.44f, 0.5f, 0.65f, 0.8f, 1f };
            const float SeamHalf = 0.005f;

            readonly HomeStreetContext _c;
            readonly HomeStreetCarShape _s;
            readonly Matrix4x4 _f;
            readonly bool _coarse;
            readonly float _halfL, _halfW, _frontAxle, _rearAxle, _archR, _hRef;
            readonly HomeStreetMeshBuilder _paint, _black, _lens, _glass, _trim, _dark, _props, _rubber, _mirror, _shadow;
            readonly Vector2 _paintUv;
            readonly float[] _lowerRing, _upperRing;

            public CarBuild(HomeStreetContext c, HomeStreetCarShape s, Matrix4x4 f, HomeStreetCarPaint paint, bool coarse)
            {
                _c = c;
                _s = s;
                _f = f;
                _coarse = coarse;
                _halfL = s.Length / 2f;
                _halfW = s.Width / 2f;
                _frontAxle = _halfL - s.FrontOverhang;
                _rearAxle = _frontAxle - s.WheelBase;
                _archR = s.WheelRadius + 0.035f;
                _lowerRing = coarse ? LowerRingCoarse : LowerRing;
                _upperRing = coarse ? UpperRingCoarse : UpperRing;

                HomeStreetMaterials m = c.M;
                Vector3 at = f.MultiplyPoint3x4(Vector3.zero);
                _paint = c.Mesh(HomeStreetPalette.IsMetallic(paint) ? m.CarMetallic.Material : m.CarSolid.Material, at);
                _paintUv = HomeStreetPalette.Uv((int)paint);
                _black = c.Mesh(m.CarSolid.Material, at);
                _lens = c.Mesh(m.CarLens.Material, at);
                _glass = c.Mesh(m.CarGlass, at);
                _trim = c.Mesh(m.CarTrim, at);
                _dark = c.Mesh(m.Dark, at);
                _props = c.Mesh(m.Props.Material, at);
                _rubber = c.Mesh(m.Rubber, at);
                _mirror = c.Mesh(m.Mirror, at);
                _shadow = c.Mesh(m.ContactShadow, at);
                _hRef = Mathf.Max(0.2f, s.Height - GlassBase((s.PillarBZ + s.RoofRearZ) / 2f));
            }

            Vector3 P(float x, float y, float z) => _f.MultiplyPoint3x4(new Vector3(x, y, z));
            Vector3 Dir(Vector3 local) => _f.MultiplyVector(local);

            // ---- 外形的函數（車子座標） ----

            static float Round(float u)
            {
                u = Mathf.Clamp01(u);
                return 1f - Mathf.Sqrt(1f - u * u);
            }

            float EndFront(float z) => Round((z - (_halfL - _s.FrontPlanR)) / _s.FrontPlanR);
            float EndRear(float z) => Round(((-_halfL + _s.RearPlanR) - z) / _s.RearPlanR);

            /// <summary>下半車身上緣的輪廓（還沒收圓角）：控制點之間用 Catmull-Rom 平滑連接。</summary>
            float ProfileTop(float z)
            {
                Vector2[] t = _s.Top;
                float d = _halfL - z;
                if (d <= t[0].x) return t[0].y;
                if (d >= t[t.Length - 1].x) return t[t.Length - 1].y;
                int i = 0;
                while (i < t.Length - 2 && d > t[i + 1].x) i++;
                Vector2 p0 = t[Mathf.Max(0, i - 1)], p1 = t[i], p2 = t[i + 1], p3 = t[Mathf.Min(t.Length - 1, i + 2)];
                float u = (d - p1.x) / Mathf.Max(1e-4f, p2.x - p1.x);
                // 斜率用相鄰兩點（不等距時也平滑）
                float m1 = (p2.y - p0.y) / Mathf.Max(1e-4f, p2.x - p0.x) * (p2.x - p1.x);
                float m2 = (p3.y - p1.y) / Mathf.Max(1e-4f, p3.x - p1.x) * (p2.x - p1.x);
                float u2 = u * u, u3 = u2 * u;
                return (2f * u3 - 3f * u2 + 1f) * p1.y + (u3 - 2f * u2 + u) * m1 + (-2f * u3 + 3f * u2) * p2.y + (u3 - u2) * m2;
            }

            float TopY(float z) => ProfileTop(z) - _s.FrontTopR * EndFront(z) - _s.RearTopR * EndRear(z);
            float HalfWidth(float z) => _halfW - _s.FrontPlanR * EndFront(z) - _s.RearPlanR * EndRear(z);

            /// <summary>下半車身分五段：車尾、後輪拱、中段、前輪拱、車頭（輪拱的兩端有垂直的切口，分段算法線才不會糊掉）。</summary>
            float SegmentStart(int segment)
            {
                switch (segment)
                {
                    case 0: return -_halfL;
                    case 1: return _rearAxle - _archR;
                    case 2: return _rearAxle + _archR;
                    case 3: return _frontAxle - _archR;
                    default: return _frontAxle + _archR;
                }
            }

            float SegmentEnd(int segment) => segment == 4 ? _halfL : SegmentStart(segment + 1);

            /// <summary>下緣：中段是車門下緣（離地高度）、前後是保險桿下緣，輪拱是半圓（和保險桿、車門下緣接起來）。</summary>
            float BottomY(float z, int segment)
            {
                switch (segment)
                {
                    case 0: return _s.RearBumperBottom + _s.RearBottomR * EndRear(z);
                    case 2: return _s.Clearance;
                    case 4: return _s.FrontBumperBottom + _s.FrontBottomR * EndFront(z);
                    default:
                    {
                        float axle = segment == 1 ? _rearAxle : _frontAxle;
                        float dz = z - axle;
                        float circle = _s.WheelRadius + Mathf.Sqrt(Mathf.Max(0f, _archR * _archR - dz * dz));
                        bool outer = segment == 1 ? dz < 0f : dz > 0f;
                        float baseY = outer
                            ? (segment == 1 ? _s.RearBumperBottom + _s.RearBottomR * EndRear(z) : _s.FrontBumperBottom + _s.FrontBottomR * EndFront(z))
                            : _s.Clearance;
                        return Mathf.Max(circle, baseY);
                    }
                }
            }

            /// <summary>下半車身剖面右半邊上的點（x ≥ 0, y）。</summary>
            Vector2 Lower(float z, float s, float yb)
            {
                float yt = TopY(z), w = HalfWidth(z);
                float h = Mathf.Max(0.02f, yt - yb);
                float rb = Mathf.Min(_s.RockerR, 0.25f * h);
                float rt = Mathf.Min(_s.ShoulderR, 0.45f * h, 0.5f * w);
                float wB = w - _s.BottomTuck, wT = w - _s.TopTuck;
                if (s <= S1)
                    return new Vector2(s / S1 * (wB - rb), yb);
                if (s <= S2)
                {
                    float a = (-90f + 90f * (s - S1) / (S2 - S1)) * Mathf.Deg2Rad;
                    return new Vector2(wB - rb + rb * Mathf.Cos(a), yb + rb + rb * Mathf.Sin(a));
                }
                if (s <= S3)
                {
                    float t = (s - S2) / (S3 - S2);
                    return new Vector2(Mathf.Lerp(wB, wT, t) + _s.SideBulge * Mathf.Sin(Mathf.PI * t), Mathf.Lerp(yb + rb, yt - rt, t));
                }
                if (s <= S4)
                {
                    float a = 90f * (s - S3) / (S4 - S3) * Mathf.Deg2Rad;
                    return new Vector2(wT - rt + rt * Mathf.Cos(a), yt - rt + rt * Mathf.Sin(a));
                }
                float xr = Mathf.Max(1e-4f, wT - rt);
                float x = (1f - (s - S4) / (1f - S4)) * xr;
                return new Vector2(x, yt + _s.TopCrown * (1f - (x / xr) * (x / xr)));
            }

            int SegmentOf(float z)
            {
                for (int k = 4; k >= 0; k--)
                    if (z >= SegmentStart(k)) return k;
                return 0;
            }

            /// <summary>側面在高度 y 的地方的 x（給門把、方向燈用）。</summary>
            float SideX(float z, float y)
            {
                float yb = BottomY(z, SegmentOf(z));
                float lo = S2, hi = S3;
                for (int i = 0; i < 20; i++)
                {
                    float mid = (lo + hi) / 2f;
                    if (Lower(z, mid, yb).y < y) lo = mid;
                    else hi = mid;
                }
                return Lower(z, (lo + hi) / 2f, yb).x;
            }

            /// <summary>車窗艙的下緣（腰線）高度：比下半車身的頂面低一點點，接縫才不會露出來。</summary>
            float GlassBase(float z) => TopY(z) - 0.003f;

            /// <summary>車窗艙下緣的半寬：坐在下半車身頂面的平面上（肩的圓角往內一點）。</summary>
            float GlassHalfWidth(float z)
            {
                float w = HalfWidth(z);
                float rt = Mathf.Min(_s.ShoulderR, 0.5f * w);
                return w - _s.TopTuck - rt - 0.004f;
            }

            /// <summary>車頂中線的高度：擋風玻璃（直線）→ 圓角 → 車頂（前後有一點拱）→ 圓角 → 後窗（直線）。</summary>
            float RoofY(float z)
            {
                HomeStreetCarShape s = _s;
                float roofMid = (s.RoofFrontZ + s.RoofRearZ) / 2f, roofHalf = Mathf.Max(0.1f, (s.RoofFrontZ - s.RoofRearZ) / 2f);
                float Roof(float zz)
                {
                    float u = (zz - roofMid) / roofHalf;
                    return s.Height - s.RoofArc * u * u;
                }
                float yA = GlassBase(s.GlassFrontZ), yD = GlassBase(s.GlassRearZ);
                float Windshield(float zz) => Mathf.Lerp(yA, Roof(s.RoofFrontZ), (s.GlassFrontZ - zz) / (s.GlassFrontZ - s.RoofFrontZ));
                float Rear(float zz) => Mathf.Lerp(Roof(s.RoofRearZ), yD, (s.RoofRearZ - zz) / (s.RoofRearZ - s.GlassRearZ));

                float fw = Mathf.Min(s.WindshieldFillet, (s.GlassFrontZ - s.RoofFrontZ) * 0.45f, roofHalf * 0.45f);
                float fr = Mathf.Min(s.RearFillet, (s.RoofRearZ - s.GlassRearZ) * 0.45f, roofHalf * 0.45f);
                if (z >= s.RoofFrontZ + fw) return Windshield(z);
                if (z > s.RoofFrontZ - fw)
                {
                    // 二次貝茲曲線，控制點在轉角：z 和 t 成正比
                    float z0 = s.RoofFrontZ + fw, z2 = s.RoofFrontZ - fw;
                    float t = (z0 - z) / (z0 - z2);
                    return (1f - t) * (1f - t) * Windshield(z0) + 2f * t * (1f - t) * Roof(s.RoofFrontZ) + t * t * Roof(z2);
                }
                if (z >= s.RoofRearZ + fr) return Roof(z);
                if (z > s.RoofRearZ - fr)
                {
                    float z0 = s.RoofRearZ + fr, z2 = s.RoofRearZ - fr;
                    float t = (z0 - z) / (z0 - z2);
                    return (1f - t) * (1f - t) * Roof(z0) + 2f * t * (1f - t) * Roof(s.RoofRearZ) + t * t * Rear(z2);
                }
                return Rear(z);
            }

            /// <summary>車窗艙剖面右半邊上的點：腰線往上往內傾的側窗、車頂兩側的圓角、微拱的車頂。</summary>
            Vector2 Upper(float z, float s)
            {
                float y0 = GlassBase(z), wb = GlassHalfWidth(z), y1 = RoofY(z);
                float h = Mathf.Max(0f, y1 - y0);
                float k = Mathf.Clamp01(h / _hRef);
                float tumble = _s.Tumblehome * k;
                float wt = wb - tumble;
                float rr = Mathf.Min(_s.RoofCornerR, 0.45f * h, 0.45f * Mathf.Max(0f, wt));
                float crown = _s.RoofCrown * k;
                float xr = Mathf.Max(0f, wt - rr);
                var center = new Vector2(xr, y1 - crown - rr);
                float theta0 = Mathf.Atan2(tumble, Mathf.Max(1e-4f, h));
                Vector2 start = center + rr * new Vector2(Mathf.Cos(theta0), Mathf.Sin(theta0));
                if (s <= G1) return Vector2.Lerp(new Vector2(wb, y0), start, s / G1);
                if (s <= G2)
                {
                    float a = Mathf.Lerp(theta0, Mathf.PI / 2f, (s - G1) / (G2 - G1));
                    return center + rr * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                }
                float x = xr * (1f - (s - G2) / (1f - G2));
                return new Vector2(x, y1 - crown * (xr > 1e-4f ? (x / xr) * (x / xr) : 0f));
            }

            // ---- 取樣 ----

            static List<float> Merge(List<float> values, float a, float b)
            {
                values.Add(a);
                values.Add(b);
                values.Sort();
                var result = new List<float>();
                foreach (float v in values)
                {
                    if (v < a - 1e-5f || v > b + 1e-5f) continue;
                    float x = Mathf.Clamp(v, a, b);
                    if (result.Count > 0 && x - result[result.Count - 1] < 0.002f)
                    {
                        if (Mathf.Approximately(x, b)) result[result.Count - 1] = b;
                        continue;
                    }
                    result.Add(x);
                }
                if (result.Count == 1) result.Add(b);
                return result;
            }

            /// <summary>下半車身某一段的 z 取樣：中段等距、輪拱照角度（兩端密）、車頭車尾的圓角照角度（末端密），加上門縫、燈的分界。</summary>
            List<float> LowerSamples(int segment)
            {
                float a = SegmentStart(segment), b = SegmentEnd(segment);
                var values = new List<float>();
                if (segment == 1 || segment == 3)
                {
                    float axle = segment == 1 ? _rearAxle : _frontAxle;
                    int n = _coarse ? 8 : 14;
                    for (int i = 0; i <= n; i++) values.Add(axle - _archR * Mathf.Cos(Mathf.PI * i / n));
                    // 輪拱和保險桿接起來的地方（下緣從平的轉成圓的）
                    float outerBase = segment == 1 ? _s.RearBumperBottom : _s.FrontBumperBottom;
                    foreach (float baseY in new[] { outerBase, _s.Clearance })
                    {
                        float rise = baseY - _s.WheelRadius;
                        if (rise <= 0f || rise >= _archR) continue;
                        float dz = Mathf.Sqrt(_archR * _archR - rise * rise);
                        values.Add(axle - dz);
                        values.Add(axle + dz);
                    }
                }
                else
                {
                    float step = _coarse ? 0.3f : 0.17f;
                    int n = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
                    for (int i = 0; i <= n; i++) values.Add(Mathf.Lerp(a, b, (float)i / n));
                }
                int endSamples = _coarse ? 4 : 8;
                for (int i = 0; i <= endSamples; i++)
                {
                    float sin = Mathf.Sin(i / (float)endSamples * Mathf.PI / 2f);
                    values.Add(_halfL - _s.FrontPlanR + _s.FrontPlanR * sin);
                    values.Add(-_halfL + _s.RearPlanR - _s.RearPlanR * sin);
                }
                values.Add(_halfL - _s.HeadDepth);
                values.Add(-_halfL + _s.TailDepth);
                if (!_coarse)
                    foreach (float[] seams in new[] { _s.DoorSeams, _s.TopSeams })
                        foreach (float seam in seams)
                        {
                            values.Add(seam - SeamHalf);
                            values.Add(seam + SeamHalf);
                        }
                return Merge(values, a, b);
            }

            List<float> UpperSamples()
            {
                HomeStreetCarShape s = _s;
                float a = s.GlassRearZ, b = s.GlassFrontZ;
                var values = new List<float>();
                float step = _coarse ? 0.25f : 0.12f;
                int n = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
                for (int i = 0; i <= n; i++) values.Add(Mathf.Lerp(a, b, (float)i / n));
                foreach (float z in new[]
                         {
                             s.RoofFrontZ, s.RoofFrontZ + s.WindshieldFillet, s.RoofFrontZ - s.WindshieldFillet, s.RoofRearZ,
                             s.RoofRearZ + s.RearFillet, s.RoofRearZ - s.RearFillet, s.PillarBZ - 0.045f, s.PillarBZ + 0.045f, s.SideGlassRearZ,
                         })
                    values.Add(z);
                if (s.PillarCWidth > 0f)
                {
                    values.Add(s.PillarCZ - s.PillarCWidth / 2f);
                    values.Add(s.PillarCZ + s.PillarCWidth / 2f);
                }
                // 擋風玻璃下緣附近密一點（從水平轉到斜的地方）
                for (int i = 1; i <= 3; i++) values.Add(b - 0.03f * i);
                return Merge(values, a, b);
            }

            // ---- 建造 ----

            public void Build()
            {
                LowerBody();
                Greenhouse();
                FrontAndRear();
                Mirrors();
                Details();
                for (int axle = 0; axle < 2; axle++)
                    foreach (int side in new[] { -1, 1 })
                        Wheel(axle == 0 ? _frontAxle : _rearAxle, side);
                ContactShadow();
            }

            void LowerBody()
            {
                int half = _lowerRing.Length;
                int rows = half * 2 - 2;
                int topRow = half - 1;
                HomeStreetSurface first = null, last = null;
                List<float> firstZ = null, lastZ = null;
                for (int segment = 0; segment < 5; segment++)
                {
                    List<float> zs = LowerSamples(segment);
                    var surface = new HomeStreetSurface(rows, zs.Count, true, false);
                    for (int col = 0; col < zs.Count; col++)
                    {
                        float z = zs[col];
                        float yb = BottomY(z, segment);
                        for (int r = 0; r < rows; r++)
                        {
                            RingParam(_lowerRing, r, out float s, out int side);
                            Vector2 p = Lower(z, s, yb);
                            surface[r, col] = P(p.x * side, p.y, z);
                        }
                    }
                    surface.ComputeNormals(topRow, zs.Count / 2, Dir(Vector3.up));
                    Emit(surface, (r, col) => LowerPart(r, col, zs));
                    if (segment == 0)
                    {
                        first = surface;
                        firstZ = zs;
                    }
                    if (segment == 4)
                    {
                        last = surface;
                        lastZ = zs;
                    }
                    // 輪拱兩端的切口（垂直的面，黑色）
                    if (segment < 4)
                    {
                        float zb = SegmentEnd(segment);
                        float y0 = BottomY(zb, segment), y1 = BottomY(zb, segment + 1);
                        if (Mathf.Abs(y1 - y0) > 0.004f)
                        {
                            float w = HalfWidth(zb) - _s.BottomTuck;
                            float axle = segment <= 1 ? _rearAxle : _frontAxle;
                            var wall = new[] { P(-w, Mathf.Min(y0, y1), zb), P(w, Mathf.Min(y0, y1), zb), P(w, Mathf.Max(y0, y1), zb), P(-w, Mathf.Max(y0, y1), zb) };
                            _dark.AddFan(wall, Dir(new Vector3(0f, 0f, Mathf.Sign(axle - zb))), Vector2.zero);
                        }
                    }
                }

                // 車頭、車尾的端面
                var front = new List<Vector3>();
                var rear = new List<Vector3>();
                for (int r = 0; r < rows; r++)
                {
                    front.Add(last[r, lastZ.Count - 1]);
                    rear.Add(first[r, 0]);
                }
                _paint.AddFan(front, Dir(Vector3.forward), _paintUv);
                _paint.AddFan(rear, Dir(Vector3.back), _paintUv);

                // 輪拱裡面的擋泥板（左右輪拱之間塞住，從側面看進去是黑的）
                foreach (float axle in new[] { _frontAxle, _rearAxle })
                {
                    float w = _halfW - 0.2f - _s.TireWidth;
                    _dark.AddBox(_f, new Vector3(0f, (_s.Clearance + _s.WheelRadius + _archR) / 2f, axle),
                        new Vector3(2f * w, _s.WheelRadius + _archR - _s.Clearance, 2f * _archR), true);
                }
            }

            /// <summary>剖面一圈上第 r 點：右半邊由車底中央往上到頂面中央，左半邊再往下回到車底。</summary>
            static void RingParam(float[] ring, int r, out float s, out int side)
            {
                int half = ring.Length;
                if (r < half)
                {
                    s = ring[r];
                    side = 1;
                }
                else
                {
                    s = ring[2 * half - 2 - r];
                    side = -1;
                }
            }

            /// <summary>第 r 格（r 到 r + 1 之間）的 s 中心和左右。</summary>
            static void CellParam(float[] ring, int r, int rows, out float s, out int side)
            {
                RingParam(ring, r, out float a, out int sa);
                RingParam(ring, (r + 1) % rows, out float b, out int sb);
                s = (a + b) / 2f;
                side = sa == sb ? sa : 1;
            }

            Part LowerPart(int r, int col, List<float> zs)
            {
                int rows = _lowerRing.Length * 2 - 2;
                CellParam(_lowerRing, r, rows, out float s, out int _);
                float z = (zs[col] + zs[Mathf.Min(col + 1, zs.Count - 1)]) / 2f;
                if (s < S1 + 0.005f) return Part.Underbody;
                if (z > _halfL - _s.HeadDepth && s > _s.HeadS0 && s < _s.HeadS1)
                    return s < _s.HeadS0 + 0.05f && z < _halfL - _s.FrontPlanR * 0.8f ? Part.Amber : Part.Head;
                if (z < -_halfL + _s.TailDepth && s > _s.TailS0 && s < _s.TailS1)
                    return s < (_s.TailS0 + _s.TailS1) / 2f ? Part.TailDark : Part.Tail;
                if (!_coarse && s > S1 + 0.04f && s < S3 + 0.04f)
                    foreach (float seam in _s.DoorSeams)
                        if (Mathf.Abs(z - seam) < SeamHalf) return Part.Trim;
                if (!_coarse && s > S4 - 0.03f)
                    foreach (float seam in _s.TopSeams)
                        if (Mathf.Abs(z - seam) < SeamHalf) return Part.Trim;
                return Part.Paint;
            }

            void Greenhouse()
            {
                List<float> zs = UpperSamples();
                int half = _upperRing.Length;
                int rows = half * 2 - 1;
                var surface = new HomeStreetSurface(rows, zs.Count, false, false);
                for (int col = 0; col < zs.Count; col++)
                {
                    float z = zs[col];
                    for (int r = 0; r < rows; r++)
                    {
                        bool right = r < half;
                        float s = right ? _upperRing[r] : _upperRing[2 * half - 2 - r];
                        Vector2 p = Upper(z, s);
                        surface[r, col] = P(right ? p.x : -p.x, p.y, z);
                    }
                }
                surface.ComputeNormals(half - 1, zs.Count / 2, Dir(Vector3.up));
                Emit(surface, (r, col) =>
                {
                    float a = r < half ? _upperRing[r] : _upperRing[2 * half - 2 - r];
                    int r1 = r + 1;
                    float b = r1 < half ? _upperRing[r1] : _upperRing[2 * half - 2 - r1];
                    float s = (a + b) / 2f;
                    float z = (zs[col] + zs[col + 1]) / 2f;
                    return UpperPart(s, z);
                });
            }

            Part UpperPart(float s, float z)
            {
                HomeStreetCarShape sh = _s;
                bool windshield = z > sh.RoofFrontZ;
                bool rearGlass = z < sh.RoofRearZ;
                if (s >= 0.47f)
                {
                    if (s > G2) return windshield || rearGlass ? Part.Glass : Part.Paint;
                    return Part.Paint; // 車頂兩側、A 柱、D 柱
                }
                // 側窗那一帶
                if (z < sh.SideGlassRearZ) return Part.Paint;
                if (Mathf.Abs(z - sh.PillarBZ) < 0.045f) return Part.GlossBlack;
                if (sh.PillarCWidth > 0f && Mathf.Abs(z - sh.PillarCZ) < sh.PillarCWidth / 2f) return sh.BlackPillarC ? Part.GlossBlack : Part.Paint;
                if (s < 0.04f) return Part.Trim; // 車窗下緣的黑色壓條
                return Part.Glass;
            }

            void Emit(HomeStreetSurface surface, System.Func<int, int, Part> partOf)
            {
                int rowCells = surface.WrapRows ? surface.Rows : surface.Rows - 1;
                int colCells = surface.WrapCols ? surface.Cols : surface.Cols - 1;
                var parts = new Part[rowCells, colCells];
                var used = new HashSet<Part>();
                for (int r = 0; r < rowCells; r++)
                    for (int col = 0; col < colCells; col++)
                    {
                        parts[r, col] = partOf(r, col);
                        used.Add(parts[r, col]);
                    }
                foreach (Part part in used)
                {
                    if (part == Part.None) continue;
                    Brush(part, out HomeStreetMeshBuilder mesh, out Vector2 uv);
                    surface.EmitTo(mesh, uv, (r, col) => parts[r, col] == part);
                }
            }

            void Brush(Part part, out HomeStreetMeshBuilder mesh, out Vector2 uv)
            {
                switch (part)
                {
                    case Part.GlossBlack:
                        mesh = _black;
                        uv = HomeStreetPalette.Uv((int)HomeStreetCarPaint.GlossBlack);
                        return;
                    case Part.Trim:
                        mesh = _trim;
                        uv = Vector2.zero;
                        return;
                    case Part.Underbody:
                        mesh = _dark;
                        uv = Vector2.zero;
                        return;
                    case Part.Glass:
                        mesh = _glass;
                        uv = Vector2.zero;
                        return;
                    case Part.Head:
                        mesh = _lens;
                        uv = HomeStreetPalette.Uv((int)HomeStreetLens.HeadHousing);
                        return;
                    case Part.HeadChrome:
                        mesh = _lens;
                        uv = HomeStreetPalette.Uv((int)HomeStreetLens.HeadChrome);
                        return;
                    case Part.Amber:
                        mesh = _lens;
                        uv = HomeStreetPalette.Uv((int)HomeStreetLens.Amber);
                        return;
                    case Part.Tail:
                        mesh = _lens;
                        uv = HomeStreetPalette.Uv((int)HomeStreetLens.TailRed);
                        return;
                    case Part.TailDark:
                        mesh = _lens;
                        uv = HomeStreetPalette.Uv((int)HomeStreetLens.TailDark);
                        return;
                    default:
                        mesh = _paint;
                        uv = _paintUv;
                        return;
                }
            }

            Vector2 PropUv(HomeStreetColor color) => HomeStreetPalette.Uv((int)color);

            /// <summary>車頭、車尾端面上的東西：水箱護罩、進氣口、車牌（空白）、反光片、尾門的縫、第三煞車燈、後雨刷。</summary>
            void FrontAndRear()
            {
                HomeStreetCarShape s = _s;
                float frontHalf = _halfW - s.FrontPlanR, rearHalf = _halfW - s.RearPlanR;
                Vector2 plate = PropUv(s.KeiPlate ? HomeStreetColor.PlateYellow : HomeStreetColor.PlateWhite);
                Vector2 frame = PropUv(HomeStreetColor.PlateFrame);

                // 車頭
                float zf = _halfL;
                _trim.AddBox(_f, new Vector3(0f, (s.GrilleBottom + s.GrilleTop) / 2f, zf + 0.004f),
                    new Vector3(2f * frontHalf - 0.06f, s.GrilleTop - s.GrilleBottom, 0.02f));
                if (s.IntakeHeight > 0f)
                    _trim.AddBox(_f, new Vector3(0f, s.IntakeHeight, zf + 0.002f), new Vector3(2f * frontHalf - 0.2f, 0.07f, 0.016f));
                _props.AddBoxUv(_f, new Vector3(0f, s.FrontPlateY, zf + 0.009f), new Vector3(0.345f, 0.18f, 0.01f), frame);
                _props.AddBoxUv(_f, new Vector3(0f, s.FrontPlateY, zf + 0.015f), new Vector3(0.33f, 0.165f, 0.006f), plate);

                // 車尾
                float zr = -_halfL;
                float bottom = BottomY(zr, 0);
                _props.AddBoxUv(_f, new Vector3(0f, s.RearPlateY, zr - 0.009f), new Vector3(0.345f, 0.18f, 0.01f), frame);
                _props.AddBoxUv(_f, new Vector3(0f, s.RearPlateY, zr - 0.015f), new Vector3(0.33f, 0.165f, 0.006f), plate);
                _trim.AddBox(_f, new Vector3(0f, bottom + 0.05f, zr - 0.003f), new Vector3(2f * rearHalf - 0.05f, 0.07f, 0.014f));
                foreach (int side in new[] { -1, 1 })
                    _lens.AddBoxUv(_f, new Vector3(side * (rearHalf - 0.1f), bottom + 0.13f, zr - 0.004f), new Vector3(0.09f, 0.035f, 0.012f),
                        HomeStreetPalette.Uv((int)HomeStreetLens.TailRed));
                if (s.Hatch)
                {
                    // 尾門的下緣（車牌上方的縫）
                    _trim.AddBox(_f, new Vector3(0f, s.RearPlateY + 0.13f, zr - 0.002f), new Vector3(2f * rearHalf - 0.12f, 0.008f, 0.006f));
                    // 第三煞車燈（後窗上緣）和後雨刷
                    float zTop = s.RoofRearZ - 0.01f;
                    _lens.AddBoxUv(_f, new Vector3(0f, RoofY(zTop) - 0.035f, zTop - 0.008f), new Vector3(0.28f, 0.03f, 0.03f),
                        HomeStreetPalette.Uv((int)HomeStreetLens.TailRed));
                    float zw = Mathf.Lerp(s.GlassRearZ, s.RoofRearZ, 0.12f);
                    float yw = Mathf.Lerp(GlassBase(s.GlassRearZ), RoofY(s.RoofRearZ), 0.12f);
                    _trim.AddBox(_f, new Vector3(0.06f, yw, zw - 0.012f), new Vector3(0.36f, 0.016f, 0.016f));
                }
            }

            /// <summary>後照鏡：在 A 柱下方的車門上，橢球形的外殼（車漆）、短短的支架、朝後的鏡面。</summary>
            void Mirrors()
            {
                float z = _s.GlassFrontZ - 0.13f;
                float y = GlassBase(z) + 0.1f;
                float wb = GlassHalfWidth(z);
                foreach (int side in new[] { -1, 1 })
                {
                    var center = new Vector3(side * (wb + 0.155f), y + 0.02f, z - 0.02f);
                    HomeStreetSurface housing = HomeStreetSurface.Ellipsoid(_f, center, new Vector3(0.1f, 0.065f, 0.055f), _coarse ? 8 : 12, _coarse ? 4 : 6);
                    housing.EmitTo(_paint, _paintUv);
                    _paint.AddBoxUv(_f, new Vector3(side * (wb + 0.05f), y - 0.01f, z), new Vector3(0.12f, 0.04f, 0.06f), _paintUv);
                    _mirror.AddBox(_f, center + new Vector3(0f, 0f, -0.05f), new Vector3(0.16f, 0.09f, 0.008f));
                }
            }

            /// <summary>門把、前葉子板的方向燈、雨刷、鯊魚鰭天線、頭燈裡的投射鏡片。</summary>
            void Details()
            {
                HomeStreetCarShape s = _s;
                // 門把：每扇門的後緣往前 0.13 公尺、腰線下 0.11 公尺
                var handleZ = new List<float> { s.PillarBZ + 0.15f };
                if (s.DoorSeams.Length >= 3) handleZ.Add(s.DoorSeams[2] + 0.15f);
                foreach (float z in handleZ)
                {
                    float y = TopY(z) - 0.11f;
                    float x = SideX(z, y);
                    foreach (int side in new[] { -1, 1 })
                        _paint.AddBoxUv(_f, new Vector3(side * (x + 0.006f), y, z), new Vector3(0.02f, 0.028f, 0.13f), _paintUv);
                }

                // 前葉子板上的方向燈（琥珀色）
                {
                    float z = Mathf.Min(_frontAxle + _archR + 0.05f, _halfL - s.HeadDepth - 0.06f);
                    float y = TopY(z) - 0.13f;
                    float x = SideX(z, y);
                    foreach (int side in new[] { -1, 1 })
                        _lens.AddBoxUv(_f, new Vector3(side * (x + 0.003f), y, z), new Vector3(0.012f, 0.025f, 0.07f), HomeStreetPalette.Uv((int)HomeStreetLens.Amber));
                }

                // 雨刷（擋風玻璃下緣，平放）
                float zw = s.GlassFrontZ - 0.07f;
                float yw = RoofY(zw) + 0.012f;
                foreach (float x in new[] { -0.32f, 0.26f })
                    _trim.AddBox(_f, new Vector3(x, yw, zw), new Vector3(0.52f, 0.014f, 0.022f));

                // 鯊魚鰭天線
                if (s.SharkFin)
                {
                    float z = s.RoofRearZ + 0.16f;
                    HomeStreetSurface fin = HomeStreetSurface.Ellipsoid(_f, new Vector3(0f, RoofY(z) - 0.004f, z), new Vector3(0.032f, 0.045f, 0.09f), 8, 4);
                    fin.EmitTo(_paint, _paintUv);
                }

                // 頭燈裡的投射鏡片（兩顆小圓，亮銀色）
                if (!_coarse)
                {
                    float sMid = (s.HeadS0 + 0.05f + s.HeadS1) / 2f;
                    foreach (float u in new[] { 0.35f, 0.8f })
                    {
                        // u = 在車頭圓角裡的位置（0 = 圓角開始、1 = 最前面）
                        float z = _halfL - s.FrontPlanR + s.FrontPlanR * Mathf.Sin(u * Mathf.PI / 2f);
                        if (z < _halfL - s.HeadDepth) continue;
                        float yb = BottomY(z, SegmentOf(z));
                        Vector2 p = Lower(z, sMid, yb);
                        Vector2 pz = Lower(z - 0.01f, sMid, BottomY(z - 0.01f, SegmentOf(z - 0.01f)));
                        Vector2 ps = Lower(z, sMid + 0.01f, yb);
                        foreach (int side in new[] { -1, 1 })
                        {
                            Vector3 a = new Vector3(p.x * side, p.y, z);
                            Vector3 tz = new Vector3(p.x * side, p.y, z) - new Vector3(pz.x * side, pz.y, z - 0.01f);
                            Vector3 ts = new Vector3(ps.x * side, ps.y, z) - a;
                            Vector3 n = Vector3.Cross(ts, tz).normalized;
                            if (Vector3.Dot(n, new Vector3(side * 0.5f, 0f, 1f)) < 0f) n = -n;
                            int start = _lens.VertexCount;
                            _lens.AddDisc(P(a.x, a.y, a.z) + Dir(n) * 0.004f, Dir(n), 0.032f, 12);
                            _lens.SetUvFrom(start, HomeStreetPalette.Uv((int)HomeStreetLens.HeadChrome));
                        }
                    }
                }
            }

            /// <summary>
            /// 一個輪子：輪胎（胎面、胎肩、胎壁）、輪圈（五爪鋁圈或全罩式輪蓋，和車燈同一個調色盤材質）、輪圈後面黑色的煞車盤一帶。
            /// 輪子的座標：X 軸是輪軸、朝車外。
            /// </summary>
            void Wheel(float axleZ, int side)
            {
                HomeStreetCarShape s = _s;
                float R = s.WheelRadius, w = s.TireWidth, rim = s.RimRadius;
                float trackX = _halfW - w / 2f - 0.025f;
                Matrix4x4 wf = _f * Matrix4x4.TRS(new Vector3(side * trackX, R, axleZ), Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f), Vector3.one);
                int segments = _coarse ? 12 : 20;
                float hw = w / 2f;
                var tire = new[]
                {
                    new Vector2(-hw + 0.012f, rim + 0.006f),
                    new Vector2(-hw, R - 0.04f),
                    new Vector2(-hw + 0.014f, R - 0.01f),
                    new Vector2(-hw + 0.04f, R),
                    new Vector2(hw - 0.04f, R),
                    new Vector2(hw - 0.014f, R - 0.01f),
                    new Vector2(hw, R - 0.04f),
                    new Vector2(hw - 0.012f, rim + 0.006f),
                };
                HomeStreetSurface.Lathe(wf, Vector3.zero, tire, segments, 3, Vector3.up).EmitTo(_rubber, Vector2.zero);

                float face = hw - 0.012f;
                Vector2 wheelUv = HomeStreetPalette.Uv((int)HomeStreetLens.Wheel);
                if (s.Wheels == HomeStreetWheelStyle.Cover)
                {
                    // 全罩式輪蓋：中間微凸的圓盤、一圈小孔
                    var cover = new[]
                    {
                        new Vector2(face - 0.004f, rim + 0.004f),
                        new Vector2(face + 0.004f, rim - 0.006f),
                        new Vector2(face - 0.006f, rim * 0.8f),
                        new Vector2(face - 0.002f, rim * 0.45f),
                        new Vector2(face + 0.006f, rim * 0.3f),
                        new Vector2(face + 0.008f, 0.001f),
                    };
                    HomeStreetSurface.Lathe(wf, Vector3.zero, cover, segments, 3, Vector3.right).EmitTo(_lens, wheelUv);
                    for (int k = 0; k < 8; k++)
                    {
                        float angle = (k + 0.5f) / 8f * 360f;
                        Matrix4x4 slot = wf * Matrix4x4.Rotate(Quaternion.Euler(angle, 0f, 0f));
                        _dark.AddBox(slot, new Vector3(face - 0.002f, rim * 0.62f, 0f), new Vector3(0.012f, 0.05f, 0.022f));
                    }
                }
                else
                {
                    // 鋁圈：輪緣、五根輻條、輪轂，後面是暗的
                    var lip = new[]
                    {
                        new Vector2(face - 0.03f, rim + 0.002f),
                        new Vector2(face, rim + 0.002f),
                        new Vector2(face + 0.002f, rim - 0.012f),
                        new Vector2(face - 0.03f, rim - 0.02f),
                    };
                    HomeStreetSurface.Lathe(wf, Vector3.zero, lip, segments, 1, Vector3.right).EmitTo(_lens, wheelUv);
                    int start = _dark.VertexCount;
                    _dark.AddDisc(wf.MultiplyPoint3x4(new Vector3(face - 0.06f, 0f, 0f)), wf.MultiplyVector(Vector3.right), rim - 0.01f, segments);
                    for (int k = 0; k < 5; k++)
                    {
                        Matrix4x4 spoke = wf * Matrix4x4.Rotate(Quaternion.Euler(k * 72f, 0f, 0f));
                        float len = rim - 0.035f;
                        _lens.AddBoxUv(spoke * Matrix4x4.TRS(new Vector3(face - 0.025f, 0.035f + len / 2f, 0f), Quaternion.Euler(0f, 0f, -5f), Vector3.one),
                            Vector3.zero, new Vector3(0.022f, len, 0.045f), wheelUv);
                    }
                    int hub = _lens.VertexCount;
                    _lens.AddCylinder(wf.MultiplyPoint3x4(new Vector3(face - 0.05f, 0f, 0f)), wf.MultiplyPoint3x4(new Vector3(face - 0.008f, 0f, 0f)),
                        rim * 0.28f, rim * 0.24f, 10);
                    _lens.SetUvFrom(hub, wheelUv);
                }
            }

            /// <summary>車底下淡淡的接觸陰影（地面上一塊邊緣漸淡的黑色，不投影）。</summary>
            void ContactShadow()
            {
                float hw = _halfW + 0.05f, hl = _halfL + 0.08f;
                float y = 0.004f;
                _shadow.AddQuad(P(-hw, y, -hl), P(-hw, y, hl), P(hw, y, hl), P(hw, y, -hl), new Rect(0f, 0f, 1f, 1f));
            }
        }
    }
}
