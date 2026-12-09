using System.Collections.Generic;
using UnityEngine;
using C = Homebound.Runtime.Locations.CafeTablePalette;
using T = Homebound.Runtime.Locations.TablewareSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>咖啡廳客人的飲料（沒有酒；外帶杯也不要）。</summary>
    public enum CafeDrink
    {
        /// <summary>熱咖啡（咖啡杯和杯碟）。</summary>
        Coffee,
        /// <summary>義式濃縮（小杯和杯碟）。</summary>
        Espresso,
        /// <summary>紅茶（寬口的茶杯和杯碟）。</summary>
        Tea,
        /// <summary>拿鐵（馬克杯）。</summary>
        Latte,
        /// <summary>手沖（馬克杯，吧台上做的那一杯端過來就是這個）。</summary>
        MugCoffee,
        /// <summary>冰咖啡（直筒的玻璃杯、冰塊、吸管、紙杯墊）。</summary>
        IcedCoffee,
        /// <summary>冰紅茶。</summary>
        IcedTea,
        /// <summary>柳橙汁。</summary>
        Juice,
        /// <summary>哈密瓜汽水加一球香草冰淇淋和櫻桃（喫茶店的「冰淇淋汽水」）。</summary>
        CreamSoda,
    }

    /// <summary>飲料還剩多少：剛上桌、喝了一半、快喝完、空了。</summary>
    public enum DrinkLevel { Full, Half, Low, Empty }

    /// <summary>甜點、輕食（五種）。</summary>
    public enum CafeSweet { Cheesecake, PoundCake, Pudding, Croissant, Sandwich }

    /// <summary>甜點吃到哪裡：剛上桌、吃了一半、吃完了（盤子上剩一點碎屑和叉子、湯匙）。</summary>
    public enum EatenState { Fresh, Half, Done }

    /// <summary>客人桌上的隨身東西（沒有文字、沒有品牌）。</summary>
    public enum CafeBelonging { Book, OpenBook, Phone, PhoneDown, Notebook, Laptop }

    /// <summary>
    /// 咖啡廳客人桌上的東西的零件（<see cref="TabletopPiece"/>）：九種飲料 × 四種剩量、五種甜點 × 三種吃的進度、六種隨身的東西（書、手機有幾種顏色）。
    /// 地點建好時做一次（只是頂點資料，沒有 Mesh 物件），擺的時候複製進 <see cref="CafeTables"/> 的合併網格。
    /// 材質分四槽：<see cref="Ceramic"/> 白瓷（杯子、杯碟、盤子）、<see cref="Palette"/> 調色盤（飲料、甜點、湯匙、書、手機）、
    /// <see cref="Glass"/> 玻璃（冰飲的杯子、冰塊）、<see cref="Screen"/> 筆電亮著的螢幕。尺寸見 <see cref="TablewareSpec"/>。
    /// 座標：原點在底部中心，+Z 是離開客人的方向（往桌子中間），+X 是客人的右手邊（杯子的把手預設朝右）。
    /// </summary>
    public sealed class CafeTablePieces
    {
        public const int Ceramic = 0, Palette = 1, Glass = 2, Screen = 3, SlotCount = 4;

        static readonly int[] BookColors = { C.CoverNavy, C.CoverRed, C.CoverGreen, C.CoverMustard };
        static readonly int[] PhoneColors = { C.PhoneGray, C.PhonePink, C.LaptopDark };

        readonly Dictionary<(CafeDrink, DrinkLevel, bool), TabletopPiece> _drinks = new Dictionary<(CafeDrink, DrinkLevel, bool), TabletopPiece>();
        readonly Dictionary<(CafeSweet, EatenState), TabletopPiece> _sweets = new Dictionary<(CafeSweet, EatenState), TabletopPiece>();
        readonly Dictionary<(CafeBelonging, int), TabletopPiece> _belongings = new Dictionary<(CafeBelonging, int), TabletopPiece>();

        public CafeTablePieces()
        {
            foreach (CafeDrink drink in System.Enum.GetValues(typeof(CafeDrink)))
                foreach (DrinkLevel level in System.Enum.GetValues(typeof(DrinkLevel)))
                    foreach (bool spoon in new[] { false, true })
                        _drinks[(drink, level, spoon)] = BuildDrink(drink, level, spoon);
            foreach (CafeSweet sweet in System.Enum.GetValues(typeof(CafeSweet)))
                foreach (EatenState state in System.Enum.GetValues(typeof(EatenState)))
                    _sweets[(sweet, state)] = BuildSweet(sweet, state);
            for (int i = 0; i < BookColors.Length; i++)
            {
                _belongings[(CafeBelonging.Book, i)] = Book(BookColors[i], open: false);
                _belongings[(CafeBelonging.OpenBook, i)] = Book(BookColors[i], open: true);
            }
            for (int i = 0; i < PhoneColors.Length; i++)
            {
                _belongings[(CafeBelonging.Phone, i)] = Phone(PhoneColors[i], faceUp: true);
                _belongings[(CafeBelonging.PhoneDown, i)] = Phone(PhoneColors[i], faceUp: false);
            }
            _belongings[(CafeBelonging.Notebook, 0)] = Notebook();
            _belongings[(CafeBelonging.Laptop, 0)] = Laptop(C.LaptopSilver);
            _belongings[(CafeBelonging.Laptop, 1)] = Laptop(C.LaptopDark);
        }

        /// <summary>一杯飲料（spoon：杯碟上放一根小湯匙；只有杯碟的才有）。</summary>
        public TabletopPiece Drink(CafeDrink drink, DrinkLevel level, bool spoon = false) => _drinks[(drink, level, spoon && HasSaucer(drink))];
        public TabletopPiece Sweet(CafeSweet sweet, EatenState state) => _sweets[(sweet, state)];
        /// <summary>隨身的東西；variant 是顏色（書四種、手機三種、筆電兩種），超過就循環。</summary>
        public TabletopPiece Belonging(CafeBelonging kind, int variant)
        {
            int count = Variants(kind);
            return _belongings[(kind, ((variant % count) + count) % count)];
        }

        public static int Variants(CafeBelonging kind)
        {
            switch (kind)
            {
                case CafeBelonging.Book:
                case CafeBelonging.OpenBook: return BookColors.Length;
                case CafeBelonging.Phone:
                case CafeBelonging.PhoneDown: return PhoneColors.Length;
                case CafeBelonging.Laptop: return 2;
                default: return 1;
            }
        }

        public static bool HasSaucer(CafeDrink drink) => drink == CafeDrink.Coffee || drink == CafeDrink.Espresso || drink == CafeDrink.Tea;
        public static bool IsIced(CafeDrink drink) => drink == CafeDrink.IcedCoffee || drink == CafeDrink.IcedTea || drink == CafeDrink.Juice || drink == CafeDrink.CreamSoda;

        /// <summary>所有零件（測試量三角形用）。</summary>
        public IEnumerable<TabletopPiece> All
        {
            get
            {
                foreach (TabletopPiece p in _drinks.Values) yield return p;
                foreach (TabletopPiece p in _sweets.Values) yield return p;
                foreach (TabletopPiece p in _belongings.Values) yield return p;
            }
        }

        public static string DisplayName(CafeDrink drink)
        {
            switch (drink)
            {
                case CafeDrink.Coffee: return "熱咖啡";
                case CafeDrink.Espresso: return "義式濃縮";
                case CafeDrink.Tea: return "紅茶";
                case CafeDrink.Latte: return "拿鐵";
                case CafeDrink.MugCoffee: return "手沖咖啡";
                case CafeDrink.IcedCoffee: return "冰咖啡";
                case CafeDrink.IcedTea: return "冰紅茶";
                case CafeDrink.Juice: return "柳橙汁";
                default: return "冰淇淋汽水";
            }
        }

        public static string DisplayName(CafeSweet sweet)
        {
            switch (sweet)
            {
                case CafeSweet.Cheesecake: return "起司蛋糕";
                case CafeSweet.PoundCake: return "磅蛋糕";
                case CafeSweet.Pudding: return "布丁";
                case CafeSweet.Croissant: return "可頌";
                default: return "三明治";
            }
        }

        static string LevelName(DrinkLevel level)
        {
            switch (level)
            {
                case DrinkLevel.Full: return "剛上桌";
                case DrinkLevel.Half: return "半杯";
                case DrinkLevel.Low: return "快喝完";
                default: return "空杯";
            }
        }

        static string StateName(EatenState state) => state == EatenState.Fresh ? "剛上桌" : state == EatenState.Half ? "吃了一半" : "吃完";

        static Vector2 P(int color) => C.Uv(color);
        static readonly Vector2 NoUv = Vector2.zero;

        // ================= 飲料 =================

        TabletopPiece BuildDrink(CafeDrink drink, DrinkLevel level, bool spoon)
        {
            var p = new TabletopPiece($"{DisplayName(drink)}（{LevelName(level)}）", SlotCount);
            switch (drink)
            {
                case CafeDrink.Coffee:
                    TablewareGeometry.Saucer(p[Ceramic], T.SaucerRadius);
                    TablewareGeometry.CupWithHandle(p, T.SaucerWell, T.CupRimRadius, T.CupHeight, T.CupFootRadius, 0.80f, level, P(C.Coffee), P(C.CoffeeStain));
                    if (spoon) TablewareGeometry.SpoonOnSaucer(p[Palette], T.SaucerRadius, T.SaucerWell, P(C.Metal));
                    return p.Finish(true, T.SaucerRadius * 0.45f);
                case CafeDrink.Espresso:
                    TablewareGeometry.Saucer(p[Ceramic], T.DemitasseSaucerRadius);
                    TablewareGeometry.CupWithHandle(p, T.SaucerWell * 0.8f, T.DemitasseRimRadius, T.DemitasseHeight, 0.019f, 0.72f, level, P(C.Crema), P(C.CoffeeStain), thick: true);
                    if (spoon) TablewareGeometry.SpoonOnSaucer(p[Palette], T.DemitasseSaucerRadius, T.SaucerWell * 0.8f, P(C.Metal), 0.75f);
                    return p.Finish(true, T.DemitasseSaucerRadius * 0.45f);
                case CafeDrink.Tea:
                    TablewareGeometry.Saucer(p[Ceramic], T.SaucerRadius);
                    TablewareGeometry.CupWithHandle(p, T.SaucerWell, T.TeaCupRimRadius, T.TeaCupHeight, 0.026f, 0.78f, level, P(C.Tea), P(C.CoffeeStain), wide: true);
                    if (spoon) TablewareGeometry.SpoonOnSaucer(p[Palette], T.SaucerRadius, T.SaucerWell, P(C.Metal));
                    return p.Finish(true, T.SaucerRadius * 0.45f);
                case CafeDrink.Latte:
                case CafeDrink.MugCoffee:
                    Mug(p, level, drink == CafeDrink.Latte ? C.Crema : C.Coffee, drink == CafeDrink.Latte);
                    return p.Finish(true, T.MugRadius);
                default:
                    IcedGlass(p, drink, level);
                    return p.Finish(true, T.CoasterRadius);
            }
        }





        /// <summary>馬克杯（沒有杯碟）：直筒、厚一點的杯壁、大的把手。拿鐵的液面中間有一圈奶泡。</summary>
        static void Mug(TabletopPiece p, DrinkLevel level, int liquid, bool foam)
        {
            float r = T.MugRadius, h = T.MugHeight;
            const float wall = 0.0045f, bottom = 0.009f;
            p[Ceramic].Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(r - 0.004f, 0f), new Vector2(r, 0.005f), new Vector2(r, h), new Vector2(r - wall, h - 0.001f),
                new Vector2(r - wall, bottom + 0.004f), new Vector2(r - wall - 0.004f, bottom), new Vector2(0f, bottom),
            }, 18, NoUv);
            var handle = new List<Vector3>
            {
                new Vector3(r - 0.001f, h * 0.80f, 0f), new Vector3(r + 0.016f, h * 0.81f, 0f), new Vector3(r + 0.028f, h * 0.70f, 0f),
                new Vector3(r + 0.029f, h * 0.45f, 0f), new Vector3(r + 0.020f, h * 0.27f, 0f), new Vector3(r - 0.001f, h * 0.24f, 0f),
            };
            p[Ceramic].Tube(handle, 0.0055f, 6, NoUv);
            float level01 = TablewareGeometry.LevelFraction(level);
            if (level01 > 0f)
            {
                float y = Mathf.Lerp(bottom + 0.006f, h * 0.86f, level01);
                p[Palette].FlatDisc(new Vector3(0f, y, 0f), r - wall - 0.0004f, 18, P(liquid));
                if (foam && level == DrinkLevel.Full) p[Palette].FlatDisc(new Vector3(0.004f, y + 0.0005f, -0.003f), (r - wall) * 0.55f, 14, P(C.MilkFoam), 1f, 0.85f);
            }
            else
            {
                p[Palette].FlatDisc(new Vector3(0f, bottom + 0.0006f, 0f), (r - wall) * 0.5f, 14, P(C.CoffeeStain));
            }
        }

        /// <summary>
        /// 冰飲：紙杯墊、直筒的玻璃杯（厚杯底）、裡面的飲料（實心的柱子）、浮在上面的冰塊、斜插的吸管。
        /// 冰淇淋汽水多一球冰淇淋和一顆櫻桃（剛上桌、半杯時）。空杯只剩一點融化的冰水和兩顆小冰塊。
        /// </summary>
        static void IcedGlass(TabletopPiece p, CafeDrink drink, DrinkLevel level)
        {
            float rb = T.GlassBottomRadius, rt = T.GlassTopRadius, h = T.GlassHeight, c = T.CoasterThickness;
            p[Palette].Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(T.CoasterRadius, 0f), new Vector2(T.CoasterRadius, c), new Vector2(0f, c),
            }, 20, P(C.Coaster));
            var o = new Vector3(0f, c, 0f);
            const float glassBottom = 0.010f;
            p[Glass].Lathe(o, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(rb, 0f), new Vector2(rb + 0.0005f, 0.004f), new Vector2(rt, h), new Vector2(rt - 0.0025f, h - 0.0005f),
                new Vector2(rb - 0.0015f, glassBottom + 0.002f), new Vector2(rb - 0.004f, glassBottom), new Vector2(0f, glassBottom),
            }, 18, NoUv);

            float innerAt(float y) => Mathf.Lerp(rb - 0.0015f, rt - 0.0025f, Mathf.InverseLerp(glassBottom + 0.002f, h - 0.0005f, y)) - 0.0006f;
            int color = drink == CafeDrink.IcedCoffee ? C.Coffee : drink == CafeDrink.IcedTea ? C.IcedTea : drink == CafeDrink.Juice ? C.Juice : C.Soda;
            float level01 = TablewareGeometry.LevelFraction(level);
            float top;
            if (level01 > 0f)
            {
                top = Mathf.Lerp(glassBottom + 0.012f, h * 0.82f, level01);
                p[Palette].Lathe(o + Vector3.up * (glassBottom + 0.0005f), Quaternion.identity, new[]
                {
                    new Vector2(innerAt(glassBottom + 0.002f) - 0.001f, 0f), new Vector2(innerAt(top), top - glassBottom - 0.0005f), new Vector2(0f, top - glassBottom - 0.0005f),
                }, 16, P(level == DrinkLevel.Low && drink == CafeDrink.CreamSoda ? C.MelonSoda : color));
            }
            else
            {
                top = glassBottom + 0.006f;
                p[Palette].Lathe(o + Vector3.up * (glassBottom + 0.0005f), Quaternion.identity, new[]
                {
                    new Vector2(innerAt(glassBottom + 0.002f) - 0.001f, 0f), new Vector2(innerAt(top), 0.0055f), new Vector2(0f, 0.0055f),
                }, 14, P(C.Water));
            }
            // 冰塊：浮在液面（空杯時躺在杯底）
            int cubes = level == DrinkLevel.Empty ? 2 : drink == CafeDrink.Juice ? 0 : 3;
            for (int i = 0; i < cubes; i++)
            {
                float angle = (i * 125f + 20f) * Mathf.Deg2Rad;
                float radial = Mathf.Max(0.004f, innerAt(top) - 0.014f);
                var at = new Vector3(Mathf.Cos(angle) * radial, top + (level == DrinkLevel.Empty ? -0.001f : -0.004f), Mathf.Sin(angle) * radial);
                float size = level == DrinkLevel.Empty ? 0.010f : 0.019f;
                p[Glass].Box(o + at, Quaternion.Euler(12f * i, 37f * i + 15f, 9f), Vector3.one * size, NoUv);
            }
            // 冰淇淋汽水：一球冰淇淋和櫻桃
            if (drink == CafeDrink.CreamSoda && (level == DrinkLevel.Full || level == DrinkLevel.Half))
            {
                float scoop = level == DrinkLevel.Full ? 1f : 0.65f;
                var s = o + new Vector3(0.002f, top + 0.010f * scoop, -0.002f);
                p[Palette].Ellipsoid(s, new Vector3(0.028f, 0.022f, 0.028f) * scoop, Quaternion.identity, 14, 7, -0.6f, Mathf.PI / 2f, P(C.IceCream));
                if (level == DrinkLevel.Full)
                    p[Palette].Ellipsoid(s + new Vector3(0.006f, 0.026f, 0.004f), new Vector3(0.0085f, 0.0085f, 0.0085f), Quaternion.identity, 8, 5, -Mathf.PI / 2f, Mathf.PI / 2f, P(C.Cherry));
            }
            // 吸管：從杯底附近斜斜地伸出杯口（在杯口的高度還在杯子裡面）
            if (level != DrinkLevel.Empty || drink != CafeDrink.Juice)
            {
                var a = o + new Vector3(0.010f, glassBottom + 0.003f, 0.004f);
                var b = o + new Vector3(0.030f, glassBottom + 0.003f + T.StrawLength * 0.92f, 0.012f);
                p[Palette].Tube(new List<Vector3> { a, b }, T.StrawRadius, 6, P(C.Straw));
            }
        }

        // ================= 甜點、輕食 =================

        TabletopPiece BuildSweet(CafeSweet sweet, EatenState state)
        {
            var p = new TabletopPiece($"{DisplayName(sweet)}（{StateName(state)}）", SlotCount);
            float plateR = sweet == CafeSweet.Pudding ? T.SmallPlateRadius : sweet == CafeSweet.Croissant || sweet == CafeSweet.Sandwich ? T.BreadPlateRadius : T.CakePlateRadius;
            float top = TablewareGeometry.Plate(p[Ceramic], plateR);
            var at = new Vector3(0f, top, 0f);
            RestaurantMeshKit k = p[Palette];
            switch (sweet)
            {
                case CafeSweet.Cheesecake:
                    if (state != EatenState.Done) Cheesecake(k, at + new Vector3(-0.006f, 0f, -0.006f), state == EatenState.Half ? 0.40f : 0f);
                    break;
                case CafeSweet.PoundCake:
                    if (state != EatenState.Done) PoundCake(k, at + new Vector3(-0.012f, 0f, 0f), state == EatenState.Half ? 0.55f : 1f);
                    break;
                case CafeSweet.Pudding:
                    TablewareGeometry.Pudding(k, at, state, P(C.Caramel), P(C.Custard), P(C.Cream), P(C.Cherry));
                    break;
                case CafeSweet.Croissant:
                    if (state != EatenState.Done) Croissant(k, at, state == EatenState.Half ? 3 : 5);
                    break;
                default:
                    if (state != EatenState.Done) Sandwiches(k, at, state == EatenState.Half ? 1 : 2);
                    break;
            }
            // 吃了一半、吃完：叉子（布丁是湯匙）放在盤子上；吃完的盤子上留一點碎屑
            if (state != EatenState.Fresh)
            {
                bool spoon = sweet == CafeSweet.Pudding;
                if (sweet != CafeSweet.Pudding || state == EatenState.Done || state == EatenState.Half)
                {
                    if (state == EatenState.Done) TablewareGeometry.Utensil(k, at + new Vector3(0.010f, 0.0012f, -0.010f), -40f, spoon, Mathf.Min(0.12f, plateR * 1.25f), P(C.Metal));
                    else TablewareGeometry.Utensil(k, at + new Vector3(plateR * 0.55f, 0.0012f, -0.006f), 0f, spoon, Mathf.Min(0.12f, plateR * 1.25f), P(C.Metal));
                }
                if (state == EatenState.Done && sweet != CafeSweet.Pudding) TablewareGeometry.Crumbs(k, at, plateR, P(sweet == CafeSweet.Cheesecake ? C.CheeseTop : C.Crumbs));
            }
            return p.Finish(true, plateR * 0.45f);
        }


        /// <summary>扇形的一片起司蛋糕：尖端朝客人（−Z）；底下一層餅乾底、上面烤過的表面。eaten 是從尖端吃掉了多少（0–1）。</summary>
        static void Cheesecake(RestaurantMeshKit k, Vector3 at, float eaten)
        {
            float r = T.CheesecakeLength;
            const float half = 18f * Mathf.Deg2Rad;
            float front = r * eaten;
            var outline = new List<Vector2>();
            if (front < 0.004f) outline.Add(new Vector2(0f, 0f));
            else
            {
                outline.Add(new Vector2(-Mathf.Sin(half) * front, Mathf.Cos(half) * front));
                outline.Add(new Vector2(Mathf.Sin(half) * front, Mathf.Cos(half) * front));
            }
            for (int i = 0; i <= 3; i++)
            {
                float a = Mathf.Lerp(half, -half, i / 3f);
                outline.Add(new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r));
            }
            // 尖端在原點、往 +Z 長：整片往客人那邊移一半，讓它在盤子中間
            Vector3 o = at + new Vector3(0f, 0f, -r * 0.55f);
            k.Prism(o, Quaternion.identity, outline, 0.006f, P(C.Crust));
            k.Prism(o + Vector3.up * 0.006f, Quaternion.identity, outline, T.CheesecakeHeight - 0.013f, P(C.CheeseBody));
            k.Prism(o + Vector3.up * (T.CheesecakeHeight - 0.007f), Quaternion.identity, outline, 0.007f, P(C.CheeseTop));
        }

        /// <summary>橫放的一片磅蛋糕（四周是烤色、切面是黃色）和一小坨鮮奶油。length 是剩下的長度比例。</summary>
        static void PoundCake(RestaurantMeshKit k, Vector3 at, float length)
        {
            float l = T.PoundCakeLength * length, w = T.PoundCakeWidth, t = T.PoundCakeThickness;
            Quaternion yaw = Quaternion.Euler(0f, 12f, 0f);
            Vector3 c = at + yaw * new Vector3(0f, 0f, (T.PoundCakeLength - l) / 2f);
            k.Prism(c, yaw, Rect(w, l), t - 0.002f, P(C.Crust));
            k.Prism(c, yaw, Rect(w - 0.006f, l - 0.006f), t, P(C.Sponge));
            k.Ellipsoid(at + new Vector3(0.045f, 0.010f, 0.012f), new Vector3(0.016f, 0.011f, 0.016f), Quaternion.identity, 10, 5, -0.4f, Mathf.PI / 2f, P(C.Cream));
        }

        static Vector2[] Rect(float width, float length)
        {
            return new[] { new Vector2(-width / 2f, -length / 2f), new Vector2(width / 2f, -length / 2f), new Vector2(width / 2f, length / 2f), new Vector2(-width / 2f, length / 2f) };
        }


        /// <summary>可頌：幾段橢圓體沿著一條弧排成新月形（中間粗、兩端細，顏色深淺交錯）。count 是剩下幾段。</summary>
        static void Croissant(RestaurantMeshKit k, Vector3 at, int count)
        {
            const int total = 5;
            const float arc = 0.046f;
            var center = at + new Vector3(0f, 0f, -0.030f);
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / total;
                float angle = Mathf.Lerp(35f, 145f, t) * Mathf.Deg2Rad;
                var pos = center + new Vector3(Mathf.Cos(angle) * arc, 0f, Mathf.Sin(angle) * arc);
                float girth = Mathf.Lerp(0.55f, 1f, 1f - Mathf.Abs(t - 0.5f) * 2f);
                var radii = new Vector3(0.020f * girth + 0.004f, 0.017f * girth + 0.003f, 0.016f);
                Quaternion along = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)), Vector3.up);
                k.Ellipsoid(pos + Vector3.up * radii.y * 0.92f, radii, along * Quaternion.Euler(0f, 90f, 0f), 10, 6, -1.2f, Mathf.PI / 2f,
                    P(i % 2 == 0 ? C.CroissantLight : C.CroissantDark));
            }
        }

        /// <summary>兩塊三角形的三明治（吐司、內餡、吐司），斜邊朝中間；一塊是蛋沙拉，一塊是火腿生菜。count 是剩下幾塊。</summary>
        static void Sandwiches(RestaurantMeshKit k, Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var outline = new[] { new Vector2(s * 0.058f, 0f), new Vector2(s * 0.005f, 0.054f), new Vector2(s * 0.005f, -0.054f) };
                float t = T.SandwichThickness;
                const float bread = 0.0075f;
                k.Prism(at, Quaternion.identity, outline, bread, P(C.Bread));
                if (i == 0) k.Prism(at + Vector3.up * bread, Quaternion.identity, outline, t - 2f * bread, P(C.Egg));
                else
                {
                    k.Prism(at + Vector3.up * bread, Quaternion.identity, outline, (t - 2f * bread) * 0.45f, P(C.Lettuce));
                    k.Prism(at + Vector3.up * (bread + (t - 2f * bread) * 0.45f), Quaternion.identity, outline, (t - 2f * bread) * 0.55f, P(C.Ham));
                }
                k.Prism(at + Vector3.up * (t - bread), Quaternion.identity, outline, bread, P(C.Bread));
            }
        }



        // ================= 隨身的東西 =================

        /// <summary>文庫本：闔起來（封面、書頁、書背、露出來的書籤緞帶），或打開、封面朝上蓋在桌上（讀到一半）。</summary>
        static TabletopPiece Book(int cover, bool open)
        {
            var p = new TabletopPiece(open ? "攤開蓋著的書" : "書", SlotCount);
            RestaurantMeshKit k = p[Palette];
            float w = T.BookWidth, l = T.BookLength, t = T.BookThickness;
            if (!open)
            {
                const float board = 0.0018f;
                k.Box(new Vector3(0f, board / 2f, 0f), Quaternion.identity, new Vector3(w, board, l), P(cover));
                k.Box(new Vector3(0.0015f, board + (t - 2f * board) / 2f, 0f), Quaternion.identity, new Vector3(w - 0.004f, t - 2f * board, l - 0.004f), P(C.Pages));
                k.Box(new Vector3(0f, t - board / 2f, 0f), Quaternion.identity, new Vector3(w, board, l), P(cover));
                k.Box(new Vector3(-w / 2f + board / 2f, t / 2f, 0f), Quaternion.identity, new Vector3(board, t, l), P(cover));
                k.Box(new Vector3(0.022f, t * 0.45f, -l / 2f - 0.012f), Quaternion.Euler(0f, 6f, 0f), new Vector3(0.0045f, 0.0008f, 0.026f), P(C.Bookmark));
                return p.Finish(false);
            }
            // 打開蓋著：兩半各往外斜一點，書背在中間翹起來
            const float tilt = 9f;
            foreach (float s in new[] { -1f, 1f })
            {
                Quaternion r = Quaternion.Euler(0f, 0f, s * tilt);
                float halfW = w;
                // 外緣貼桌面：書頁那一塊在下面、封面在上面
                var pages = new Vector3(s * (halfW / 2f + 0.002f), 0f, 0f);
                float lift = Mathf.Sin(tilt * Mathf.Deg2Rad) * halfW / 2f;
                k.Box(pages + new Vector3(0f, 0.004f + lift, 0f), r, new Vector3(halfW - 0.004f, 0.007f, l - 0.004f), P(C.Pages));
                k.Box(pages + new Vector3(0f, 0.0085f + lift + 0.0009f, 0f), r, new Vector3(halfW, 0.0018f, l), P(cover));
            }
            k.Box(new Vector3(0f, 0.0085f + Mathf.Sin(tilt * Mathf.Deg2Rad) * w + 0.0005f, 0f), Quaternion.identity, new Vector3(0.010f, 0.003f, l), P(cover));
            return p.Finish(false);
        }

        /// <summary>手機：螢幕朝上（暗的螢幕）或朝下（看得到背面的顏色和鏡頭）。</summary>
        static TabletopPiece Phone(int color, bool faceUp)
        {
            var p = new TabletopPiece(faceUp ? "手機" : "蓋著的手機", SlotCount);
            RestaurantMeshKit k = p[Palette];
            float w = T.PhoneWidth, l = T.PhoneLength, t = T.PhoneThickness;
            k.Box(new Vector3(0f, t / 2f, 0f), Quaternion.identity, new Vector3(w, t, l), P(faceUp ? C.LaptopDark : color));
            if (faceUp) k.Box(new Vector3(0f, t + 0.0003f, 0f), Quaternion.identity, new Vector3(w - 0.004f, 0.0006f, l - 0.004f), P(C.PhoneGlass));
            else k.Box(new Vector3(-w * 0.25f, t + 0.0008f, l * 0.36f), Quaternion.identity, new Vector3(0.022f, 0.0016f, 0.024f), P(C.PhoneGlass));
            return p.Finish(false);
        }

        /// <summary>闔起來的筆記本（牛皮紙封面）和斜放在上面的一支筆。</summary>
        static TabletopPiece Notebook()
        {
            var p = new TabletopPiece("筆記本和筆", SlotCount);
            RestaurantMeshKit k = p[Palette];
            float w = T.NotebookWidth, l = T.NotebookLength, t = T.NotebookThickness;
            k.Box(new Vector3(0f, 0.0006f, 0f), Quaternion.identity, new Vector3(w, 0.0012f, l), P(C.Kraft));
            k.Box(new Vector3(0.001f, t / 2f, 0f), Quaternion.identity, new Vector3(w - 0.004f, t - 0.0024f, l - 0.004f), P(C.NotePaper));
            k.Box(new Vector3(0f, t - 0.0006f, 0f), Quaternion.identity, new Vector3(w, 0.0012f, l), P(C.Kraft));
            Quaternion pen = Quaternion.Euler(0f, 28f, 0f);
            var c = new Vector3(0.012f, t + 0.0046f, -0.010f);
            k.Cylinder(c - pen * new Vector3(0f, 0f, 0.068f), c + pen * new Vector3(0f, 0f, 0.068f), 0.0045f, 8, P(C.Pen));
            return p.Finish(false);
        }

        /// <summary>13 吋筆電：機身、鍵盤、打開約 105 度的上蓋（朝客人那一面是很淡的亮光，沒有任何畫面）。</summary>
        static TabletopPiece Laptop(int color)
        {
            var p = new TabletopPiece("筆電", SlotCount);
            RestaurantMeshKit k = p[Palette];
            float w = T.LaptopWidth, d = T.LaptopDepth, t = T.LaptopThickness;
            k.Box(new Vector3(0f, t / 2f, 0f), Quaternion.identity, new Vector3(w, t, d), P(color));
            k.Box(new Vector3(0f, t + 0.0004f, 0.030f), Quaternion.identity, new Vector3(w - 0.030f, 0.0008f, d * 0.46f), P(C.Keys));
            // 上蓋：繞著後緣（鉸鏈）從闔起來的位置轉開
            var hinge = new Vector3(0f, t, d / 2f - 0.004f);
            Quaternion open = Quaternion.Euler(T.LaptopLidAngle, 0f, 0f);
            const float lidLength = 0.200f, lidThickness = 0.006f;
            k.Box(hinge + open * new Vector3(0f, lidThickness / 2f, -lidLength / 2f), open, new Vector3(w, lidThickness, lidLength), P(color));
            p[Screen].Box(hinge + open * new Vector3(0f, -0.0004f, -lidLength / 2f - 0.006f), open, new Vector3(w - 0.026f, 0.0008f, lidLength - 0.030f), NoUv);
            return p.Finish(false);
        }
    }
}
