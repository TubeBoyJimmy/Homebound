using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 白天的版本（第八批 W4-F daytime）：他的住處（早上）、公園（下午、傍晚）、咖啡廳（早上、下午）。
    /// <list type="bullet">
    /// <item>晚上建出來的和開工前一模一樣：燈（名字、種類、顏色、強度、範圍、影子、開關）、環境光、霧、鏡頭的背景色、Renderer 和三角形的數量（數字是開工前量的）。</item>
    /// <item>白天建出來的和晚上不一樣：有天空和太陽、太陽在地平線上而且方向對、公園燈、走廊燈、路燈關著、環境光和霧換了。</item>
    /// <item>合約的物件（出生點、座位、活動點、背景人物站的位置）在每個版本都在、位置相同；每個版本都通過地點的共通檢查。</item>
    /// <item>效能：每個版本都在上限內；白天開著的即時燈、會投影子的燈不比晚上多。</item>
    /// <item>時鐘變了在原地換（星期五睡覺後跳到星期六早上，住處不重建），換回晚上和原本建的晚上一模一樣；住處在晚上和傍晚之間不動（17:30）。</item>
    /// <item>約會的臉（膚色的測試球，同山上的步道的量法）在白天不太暗、不過曝、不是花臉。</item>
    /// <item>白天建、刪兩次不會留下材質、貼圖、網格。</item>
    /// </list>
    /// 用 <see cref="SceneTime.Override"/> 選時段（測試直接建地點，沒有時鐘）；每個測試結束都清掉。
    /// </summary>
    public class DaytimePlayTests
    {
        const string RoomAsset = "Assets/Homebound/Content/Locations/Apartment/HisRoom.asset";
        const string ParkAsset = "Assets/Homebound/Content/Locations/Park/Park.asset";
        const string CafeAsset = "Assets/Homebound/Content/Locations/Cafe/Cafe.asset";

        readonly List<Object> _owned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            LocationTestUtil.ClearScene();
            SceneTime.Override = null;
        }

        [TearDown]
        public void TearDown()
        {
            SceneTime.Override = null;
            foreach (Object o in _owned)
                if (o != null) Object.DestroyImmediate(o);
            _owned.Clear();
            LocationTestUtil.DestroyAllLocations();
        }

        static LocationRoot Build(string id, DayPhase? phase)
        {
            SceneTime.Override = phase;
            switch (id)
            {
                case "his_room": return LocationTestUtil.BuildStandalone<HisRoomLocation>(null, Definition(RoomAsset));
                case "park": return LocationTestUtil.BuildStandalone<ParkLocation>(null, Definition(ParkAsset));
                default: return LocationTestUtil.BuildStandalone<CafeLocation>(null, Definition(CafeAsset));
            }
        }

        static LocationDefinition Definition(string path)
        {
            var def = LocationTestUtil.LoadAsset<LocationDefinition>(path);
            Assert.IsNotNull(def, "找不到定義檔 " + path);
            return def;
        }

        static IEnumerator Settle()
        {
            yield return null;
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
        }

        /// <summary>等地點的元件看到時段變了（每 SceneTime.PollSeconds 秒看一次），再等刪掉的燈真的不見。</summary>
        static IEnumerator WaitForPoll()
        {
            float until = Time.unscaledTime + SceneTime.PollSeconds * 2f + 0.05f;
            while (Time.unscaledTime < until) yield return null;
            yield return null;
            yield return null;
        }

        // ---- 1. 晚上：和開工前一模一樣 ----

        /// <summary>開工前量的晚上（2026-12-10，副本的 cc6e7ad＋第八批）：Renderer、三角形、燈。</summary>
        static readonly Dictionary<string, (int renderers, int triangles, string[] lights)> NightBefore = new Dictionary<string, (int, int, string[])>
        {
            ["his_room"] = (68, 13714, new[]
            {
                "CorridorLight Point (1.000,0.920,0.820) I 0.900 R 3.80 None on",
                "RoomLight Point (1.000,0.930,0.840) I 1.700 R 6.50 Soft on",
            }),
            // 公園：2026-12-10 樹換成共用的樹（trees）之後重新量（原本 90 個、55,483 個三角形；植物從 4 個網格 38,945 個三角形變成 2 個 69,436 個）
            ["park"] = (88, 85974, new[]
            {
                "Moonlight Directional (0.620,0.700,0.950) I 0.070 R 10.00 None on",
                "公園燈（主園路） Spot (1.000,0.860,0.700) I 26.000 R 15.00 None on",
                "公園燈（對岸・東） Spot (1.000,0.860,0.700) I 26.000 R 15.00 None on",
                "公園燈（對岸・西） Spot (1.000,0.860,0.700) I 26.000 R 15.00 None on",
                "公園燈（廣場） Spot (1.000,0.860,0.700) I 26.000 R 15.00 Soft on",
                "公園燈（池邊的長椅旁） Spot (1.000,0.860,0.700) I 26.000 R 15.00 None on",
                "公園燈（約會的長椅旁） Spot (1.000,0.860,0.700) I 26.000 R 15.00 Soft on",
                "公園燈（西側園路） Spot (1.000,0.860,0.700) I 26.000 R 15.00 None on",
                "販賣機的燈 Point (0.900,0.950,1.000) I 1.200 R 4.50 None on",
                "防犯燈（入口外） Spot (0.880,0.940,1.000) I 30.000 R 16.00 None on",
            }),
            // 咖啡廳只數不會動的幾何（Merged、Turned、Seats、Street、矮門）：吧台的器材、客人桌上的東西、點單夾跟著遊戲的狀態變
            // （全部的 PlayMode 一起跑時，前面的測試留下的狀態會讓它們多幾個三角形），和白天晚上無關。全部是 158 個、89,539 個三角形
            ["cafe"] = (82, 38212, new[]
            {
                "CafeCounterLight Spot (1.000,0.870,0.700) I 1.800 R 7.00 Soft on",
                "CafeLaneLampLight Point (0.840,0.920,1.000) I 2.200 R 10.00 None on",
                "CafeMainLight Spot (1.000,0.870,0.700) I 2.200 R 10.00 Soft on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafePendantLight Spot (1.000,0.800,0.560) I 1.800 R 2.80 None on",
                "CafeShowcaseLight Point (1.000,0.930,0.800) I 0.550 R 1.20 None on",
                "CafeStreetLampLight Point (0.840,0.920,1.000) I 2.600 R 12.00 None on",
            }),
        };

        /// <summary>開工前量的晚上的環境光（天空、水平、地面）、霧（顏色、起點、終點）、鏡頭的背景色。</summary>
        static readonly Dictionary<string, (Color sky, Color equator, Color ground, Color fog, float start, float end, Color background)> NightEnvironment =
            new Dictionary<string, (Color, Color, Color, Color, float, float, Color)>
            {
                ["his_room"] = (new Color(0.34f, 0.32f, 0.29f), new Color(0.29f, 0.27f, 0.24f), new Color(0.24f, 0.22f, 0.19f),
                    new Color(0.032f, 0.029f, 0.045f), 80f, 1100f, new Color(0.012f, 0.016f, 0.035f)),
                ["park"] = (new Color(0.06f, 0.07f, 0.11f), new Color(0.04f, 0.042f, 0.055f), new Color(0.02f, 0.02f, 0.022f),
                    new Color(0.011f, 0.013f, 0.024f), 22f, 210f, new Color(0.024f, 0.032f, 0.062f)),
                ["cafe"] = (new Color(0.375f, 0.312f, 0.25f), new Color(0.312f, 0.262f, 0.212f), new Color(0.212f, 0.175f, 0.144f),
                    new Color(0.03f, 0.028f, 0.042f), 30f, 220f, new Color(0.012f, 0.016f, 0.035f)),
            };

        static string LightLine(Light l) =>
            $"{l.name} {l.type} ({l.color.r:F3},{l.color.g:F3},{l.color.b:F3}) I {l.intensity:F3} R {l.range:F2} {l.shadows} {(l.isActiveAndEnabled ? "on" : "off")}";

        static void AssertColor(Color expected, Color actual, string what)
        {
            Assert.AreEqual(expected.r, actual.r, 1e-3f, what + "（R）");
            Assert.AreEqual(expected.g, actual.g, 1e-3f, what + "（G）");
            Assert.AreEqual(expected.b, actual.b, 1e-3f, what + "（B）");
        }

        static (int renderers, int triangles) Geometry(LocationRoot root, bool staticOnly = false)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && (!staticOnly || !GameplayProp(r.transform))).ToArray();
            int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>() is MeshFilter f && f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
            return (renderers.Length, triangles);
        }

        /// <summary>咖啡廳裡跟著遊戲的狀態變的東西：吧台（器材、杯子、粉）、客人桌上的東西、點單夾。</summary>
        static bool GameplayProp(Transform t)
        {
            if (t.GetComponentInParent<Homebound.Runtime.Barista.BarStation>() != null) return true;
            for (Transform x = t; x != null; x = x.parent)
                if (x.name == CafeTables.GroupName || x.name == CafeOrders.StationName) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator Night_IsBuiltExactlyAsBefore([Values("his_room", "park", "cafe")] string id)
        {
            LocationRoot root = Build(id, null);
            yield return Settle();
            (int renderers, int triangles, string[] lights) before = NightBefore[id];
            List<string> lights = root.GetComponentsInChildren<Light>(true).Select(LightLine).OrderBy(s => s, System.StringComparer.Ordinal).ToList();
            CollectionAssert.AreEqual(before.lights.OrderBy(s => s, System.StringComparer.Ordinal).ToList(), lights, "晚上的燈和開工前一樣");
            (int renderers, int triangles) now = Geometry(root, staticOnly: id == "cafe");
            Assert.AreEqual(before.renderers, now.renderers, "晚上的 MeshRenderer 數量和開工前一樣");
            Assert.AreEqual(before.triangles, now.triangles, "晚上的三角形數量和開工前一樣");
            var env = NightEnvironment[id];
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            AssertColor(env.sky, RenderSettings.ambientSkyColor, "環境光（天空）");
            AssertColor(env.equator, RenderSettings.ambientEquatorColor, "環境光（水平）");
            AssertColor(env.ground, RenderSettings.ambientGroundColor, "環境光（地面）");
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            AssertColor(env.fog, RenderSettings.fogColor, "霧的顏色");
            Assert.AreEqual(env.start, RenderSettings.fogStartDistance, 1e-3f, "霧的起點");
            Assert.AreEqual(env.end, RenderSettings.fogEndDistance, 1e-3f, "霧的終點");
            AssertColor(env.background, root.CameraBackground, "鏡頭的背景色");
            Assert.IsFalse(root.GetComponentsInChildren<Renderer>(true).Any(r => r.name == ApartmentDaySky.DomeName), "晚上沒有天空的圓頂");
            foreach (ReflectionProbe probe in root.GetComponentsInChildren<ReflectionProbe>(true))
                AssertColor(env.background, probe.backgroundColor, "反射探針的背景色");
            if (id == "his_room")
            {
                Assert.IsNotNull(root.transform.Find(HisRoomLocation.ExteriorGroupName + "/NightView"), "窗外是夜景");
                Assert.IsNull(root.transform.Find(HisRoomLocation.ExteriorGroupName + "/" + ApartmentDayView.GroupName), "晚上不建白天的窗外");
                Assert.IsTrue(root.GetComponentInChildren<RoomLightSwitch>().IsOn, "晚上一開始燈是開的");
            }
        }

        // ---- 2. 白天：和晚上不一樣 ----

        [UnityTest]
        public IEnumerator Daytime_HasSkySunAndDaylight_AndTheNightLampsAreOff([Values("his_room", "park", "cafe")] string id,
            [Values(DayPhase.Morning, DayPhase.Afternoon)] DayPhase phase)
        {
            LocationRoot root = Build(id, phase);
            yield return Settle();
            var env = NightEnvironment[id];
            Assert.Greater(RenderSettings.ambientSkyColor.grayscale, env.sky.grayscale + 0.05f, "白天的環境光比晚上亮");
            Assert.Greater(RenderSettings.fogColor.grayscale, 0.5f, "白天的霧是亮的霾（晚上是很暗的夜霧）");
            Assert.Greater(root.CameraBackground.grayscale, 0.5f, "鏡頭的背景色是白天的天空（地平線）");
            Light[] lights = root.GetComponentsInChildren<Light>(true);
            Light Find(string n) => lights.FirstOrDefault(l => l.name == n);
            switch (id)
            {
                case "his_room":
                {
                    var daylight = root.GetComponent<HisRoomDaylight>();
                    Assert.AreEqual(HisRoomDaylight.Look.Day, daylight.Current);
                    AssertSun(daylight.Sun, daylight.SunDirection, "戶外的太陽");
                    AssertSun(daylight.WindowSun, daylight.SunDirection, "窗光");
                    Assert.IsNotNull(daylight.WindowSun.cookie, "窗光有窗戶形狀的光罩");
                    Assert.AreEqual(daylight.WindowSun, RenderSettings.sun, "窗光是主光源（光罩只有主光源保證支援）");
                    Assert.Greater(daylight.SunDirection.z, 0.5f, "太陽在落地窗外（陽台朝南）");
                    Assert.IsFalse(Find(HisRoomLocation.RoomLightName).enabled, "房間的燈預設關著");
                    Assert.IsFalse(Find(HisRoomLocation.CorridorLightName).enabled, "走廊的燈關著");
                    Assert.IsFalse(daylight.NightView != null && daylight.NightView.gameObject.activeInHierarchy, "窗外不是夜景");
                    Assert.IsTrue(daylight.DayView != null && daylight.DayView.gameObject.activeInHierarchy, "窗外是白天的住宅區");
                    Assert.IsTrue(daylight.Sky != null && daylight.Sky.gameObject.activeInHierarchy, "有天空");
                    break;
                }
                case "park":
                {
                    var daylight = root.GetComponent<ParkDaylight>();
                    Assert.AreEqual(ParkDaylight.Look.Day, daylight.Current);
                    AssertSun(daylight.Sun, daylight.SunDirection, "太陽");
                    Assert.AreNotEqual(LightShadows.None, daylight.Sun.shadows, "太陽投影子（樹、長椅的影子）");
                    foreach (Light lamp in lights.Where(l => l.name.StartsWith("公園燈") || l.name == ParkLighting.MoonName || l.name == ParkSurroundings.StreetLampName))
                        Assert.IsFalse(lamp.enabled, $"{lamp.name} 白天關著");
                    Assert.IsTrue(daylight.Sky != null && daylight.Sky.gameObject.activeInHierarchy, "有天空");
                    if (phase == DayPhase.Afternoon) Assert.Less(daylight.SunDirection.z, -0.3f, "下午的太陽在南邊（約會的長椅後面）");
                    break;
                }
                default:
                {
                    var daylight = root.GetComponent<CafeDaylight>();
                    Assert.AreEqual(CafeDaylight.Look.Day, daylight.Current);
                    AssertSun(daylight.Sun, daylight.SunDirection, "太陽");
                    Assert.IsFalse(Find(CafeStreetView.StreetLampLightName).enabled, "路燈關著");
                    Assert.IsFalse(Find(CafeStreetView.LaneLampLightName).enabled, "防犯燈關著");
                    Assert.IsTrue(Find(CafeLocation.MainLightName).enabled, "店裡的燈還開著");
                    Assert.Less(Find(CafeLocation.MainLightName).intensity, 2.2f, "店裡的燈比晚上暗（不是主角）");
                    Assert.IsTrue(daylight.WindowLight != null && daylight.WindowLight.enabled, "窗戶進來的天光");
                    break;
                }
            }
        }

        static void AssertSun(Light sun, Vector3 toSun, string what)
        {
            Assert.IsNotNull(sun, what);
            Assert.IsTrue(sun.enabled, what + " 開著");
            Assert.AreEqual(LightType.Directional, sun.type, what + " 是方向光");
            Assert.Greater(toSun.y, Mathf.Sin(5f * Mathf.Deg2Rad), what + " 在地平線上");
            Assert.Greater(Vector3.Dot(sun.transform.forward, -toSun), 0.999f, what + " 照的方向是從太陽那邊來");
            Assert.Greater(sun.color.r, sun.color.b, what + " 是暖色");
        }

        // ---- 3. 合約的物件在每個版本都在、位置相同；共通檢查 ----

        static List<string> Contract(LocationRoot root)
        {
            var lines = new List<string>();
            foreach (LocationSpawnPoint s in root.Spawns) lines.Add($"spawn {s.Id} {s.Position:F3} {s.Facing.eulerAngles:F1}");
            foreach (SeatSpot s in root.GetComponentsInChildren<SeatSpot>(true)) lines.Add($"seat {s.name} {s.SitPosition:F3} {s.FacingDirection:F3} {s.SurfaceHeight:F3}");
            foreach (ActivitySpot a in root.GetComponentsInChildren<ActivitySpot>(true)) lines.Add($"activity {a.name} {a.transform.position:F3}");
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                if (!Moving(c.transform)) lines.Add($"collider {c.name} {c.bounds.center:F3} {c.bounds.size:F3}");
            lines.Sort(System.StringComparer.Ordinal);
            return lines;
        }

        static List<string> PassengerSpots(LocationRoot root) => root.PassengerSpots.Select(p => $"{p.Pose} {p.Position:F3}").ToList();

        /// <summary>
        /// 會自己動的東西：吧台上拿得起來的器材（剛建好時會滑回它的位置，差幾公釐）、物理的東西。和白天晚上無關，不比位置。
        /// </summary>
        static bool Moving(Transform t)
        {
            if (t.GetComponentInParent<Homebound.Runtime.Barista.CarryItem>() != null) return true;
            Rigidbody body = t.GetComponentInParent<Rigidbody>();
            return body != null && !body.isKinematic;
        }

        [UnityTest]
        public IEnumerator ContractObjects_AreTheSame_InEveryVersion_AndEveryVersionPassesTheAudit([Values("his_room", "park", "cafe")] string id)
        {
            LocationRoot night = Build(id, null);
            yield return Settle();
            List<string> expected = Contract(night);
            List<string> nightSpots = PassengerSpots(night);
            Assert.Greater(expected.Count(l => l.StartsWith("spawn")), 1, "有 start 和她的出生點");
            Object.DestroyImmediate(night.gameObject);
            foreach (DayPhase phase in new[] { DayPhase.Morning, DayPhase.Afternoon, DayPhase.Dusk })
            {
                LocationRoot root = Build(id, phase);
                yield return Settle();
                CollectionAssert.AreEqual(expected, Contract(root), $"{phase}：出生點、座位、活動點、碰撞體和晚上一樣");
                CollectionAssert.IsSubsetOf(nightSpots, PassengerSpots(root), $"{phase}：晚上背景人物站的位置白天都還在");
                // 咖啡廳：吧台上的器材要站在吧台裡面才操作得到，共通檢查在「吧台開放」的狀態跑（同 CafePlayTests）
                CafeBar bar = root.GetComponent<CafeBar>();
                if (bar != null) Assert.IsTrue(bar.SetOpen(true, out string why), why);
                CollectionAssert.IsEmpty(LocationAudit.Check(root), $"{phase}：地點的共通檢查");
                if (bar != null) Assert.IsTrue(bar.SetOpen(false, out string whyClose), whyClose);
                CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(root), $"{phase}：可走範圍沒有穿過實心的東西");
                Assert.IsFalse(root.GetComponentsInChildren<Camera>(true).Any(), $"{phase}：沒有攝影機");
                Object.DestroyImmediate(root.gameObject);
            }
        }

        /// <summary>
        /// 白天的公園人多一點：多出來的站著的位置都在可走範圍裡、彼此和原本的位置隔 1.0 公尺以上、離她的出生點和散步的活動點 2 公尺以上、
        /// 不在從 start 走到約會長椅的路上、不在從約會的長椅看「離開」的視線上、不在長椅和水池之間；晚上不放。
        /// </summary>
        [UnityTest]
        public IEnumerator Park_Daytime_HasAFewMoreStandingSpots_OutOfTheWay()
        {
            LocationRoot night = Build("park", null);
            yield return Settle();
            int nightCount = night.PassengerSpots.Count;
            Assert.AreEqual(ParkSpec.PassengerSpots.Length, nightCount, "晚上照舊");
            Object.DestroyImmediate(night.gameObject);

            LocationRoot root = Build("park", DayPhase.Afternoon);
            yield return Settle();
            Assert.AreEqual(nightCount + ParkSpec.DaytimePassengerSpots.Length, root.PassengerSpots.Count, "白天多幾個站著的位置");
            Vector3 heroine = root.FindSpawn(ParkSpec.HeroineBenchSpawnId).Position;
            Vector3 exit = new Vector3(ParkSpec.ExitCenter.x, 0f, ParkSpec.ExitCenter.z);
            Vector3 benchMiddle = (ParkSpec.DateBench.SeatCenter(0) + ParkSpec.DateBench.SeatCenter(1)) / 2f;
            Vector3[] path = ParkSpec.PathToHeroineBench;
            foreach ((Vector3 p, float _, string what) in ParkSpec.DaytimePassengerSpots)
            {
                Assert.IsTrue(root.Walkable.Contains(p), $"{what} 在可走範圍裡");
                foreach (PassengerSpot other in root.PassengerSpots)
                    if ((other.Position - p).sqrMagnitude > 1e-4f)
                        Assert.GreaterOrEqual(Vector3.Distance(other.Position, p), 1.0f, $"{what} 和別的位置隔 1 公尺以上");
                Assert.GreaterOrEqual(Vector3.Distance(p, heroine), 2f, $"{what} 離 heroine_bench 2 公尺以上");
                Assert.GreaterOrEqual(Vector3.Distance(p, ParkActivitySpots.StrollHeroine), 2f, $"{what} 離散步的活動點 2 公尺以上");
                for (int i = 0; i + 1 < path.Length; i++)
                    Assert.GreaterOrEqual(DistanceToSegment(p, path[i], path[i + 1]), 0.9f, $"{what} 不在從 start 走到約會長椅的路上");
                Assert.GreaterOrEqual(DistanceToSegment(p, benchMiddle, exit), 1.5f, $"{what} 不在從約會的長椅看「離開」的視線上");
                bool betweenBenchAndPond = p.z > benchMiddle.z && p.z < ParkSpec.PondCenter.z && Mathf.Abs(p.x - benchMiddle.x) < 3f;
                Assert.IsFalse(betweenBenchAndPond, $"{what} 不在約會的長椅和水池之間");
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = new Vector3(b.x - a.x, 0f, b.z - a.z), ap = new Vector3(p.x - a.x, 0f, p.z - a.z);
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
            return (ap - ab * t).magnitude;
        }

        // ---- 4. 效能 ----

        [UnityTest]
        public IEnumerator Budget_EveryVersion_IsWithinTheLimits_AndDaytimeUsesNoMoreLightsThanNight([Values("his_room", "park", "cafe")] string id)
        {
            var report = new List<string>();
            int nightEnabled = 0, nightShadowed = 0, nightRenderers = 0;
            foreach (DayPhase phase in new[] { DayPhase.Night, DayPhase.Morning, DayPhase.Afternoon, DayPhase.Dusk })
            {
                LocationRoot root = Build(id, phase);
                yield return Settle();
                Light[] lights = root.GetComponentsInChildren<Light>(true);
                int enabled = lights.Count(l => l.isActiveAndEnabled);
                int shadowed = lights.Count(l => l.isActiveAndEnabled && l.shadows != LightShadows.None);
                (int renderers, int triangles) = Geometry(root);
                int casters = root.GetComponentsInChildren<MeshRenderer>().Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
                report.Add($"{phase}：MeshRenderer {renderers}（投影子 {casters}）、三角形 {triangles}、開著的即時燈 {enabled}（投影子 {shadowed}）、燈的元件 {lights.Length}");
                // 吧台第二輪 B 段：咖啡廳多了拿得起來、會動的牛奶器材（說明書第 3 節：上限 170 → 190）
                Assert.LessOrEqual(renderers, id == "cafe" ? 190 : 160, $"{phase}：繪製的物件太多");
                Assert.LessOrEqual(triangles, 150000, $"{phase}：三角形太多");
                Assert.LessOrEqual(enabled, id == "cafe" ? 14 : 12, $"{phase}：即時燈太多");
                Assert.LessOrEqual(shadowed, 2, $"{phase}：會投影子的燈最多兩盞");
                if (phase == DayPhase.Night)
                {
                    nightEnabled = enabled;
                    nightShadowed = shadowed;
                    nightRenderers = renderers;
                }
                else
                {
                    Assert.LessOrEqual(enabled, nightEnabled, $"{phase}：開著的即時燈不比晚上多");
                    Assert.LessOrEqual(shadowed, nightShadowed, $"{phase}：會投影子的燈不比晚上多");
                    // 天空的圓頂多一個（公園另外多一塊只投影子的樹蔭）：最多多兩個
                    Assert.LessOrEqual(renderers, nightRenderers + 2, $"{phase}：繪製的物件只多天空（和公園的樹蔭）");
                }
                Object.DestroyImmediate(root.gameObject);
                yield return null;
            }
            Debug.Log($"{id} 的效能：" + string.Join("；", report));
        }

        // ---- 5. 時鐘變了在原地換；換回晚上和原本一模一樣 ----

        /// <summary>
        /// 晚上的樣子：每盞燈、環境光、霧、背景色、反射探針、畫得出來的每個 Renderer（光照層、陰影、網格的大小）和它們的材質（底色、發光）。
        /// 藏起來的東西（換回晚上之後的白天的窗外、天空）畫不出來，不算。
        /// </summary>
        static List<string> NightState(LocationRoot root)
        {
            var lines = new List<string>
            {
                $"ambient {RenderSettings.ambientSkyColor} {RenderSettings.ambientEquatorColor} {RenderSettings.ambientGroundColor}",
                $"fog {RenderSettings.fog} {RenderSettings.fogMode} {RenderSettings.fogColor} {RenderSettings.fogStartDistance} {RenderSettings.fogEndDistance}",
                $"background {root.CameraBackground}",
            };
            foreach (Light l in root.GetComponentsInChildren<Light>(true)) lines.Add("light " + LightLine(l) + $" {l.transform.position:F3}");
            foreach (ReflectionProbe p in root.GetComponentsInChildren<ReflectionProbe>(true)) lines.Add($"probe {p.name} {p.backgroundColor}");
            var materials = new HashSet<Material>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var filter = r.GetComponent<MeshFilter>();
                int vertices = filter != null && filter.sharedMesh != null ? filter.sharedMesh.vertexCount : 0;
                string where = Moving(r.transform) ? "（會動）" : r.bounds.center.ToString("F2");
                lines.Add($"renderer {r.name} {r.renderingLayerMask} {r.shadowCastingMode} {vertices} {where}");
                foreach (Material m in r.sharedMaterials)
                    if (m != null) materials.Add(m);
            }
            foreach (Material m in materials)
                lines.Add($"material {m.name} {(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")} " +
                          $"{(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")} {m.IsKeywordEnabled("_EMISSION")}");
            lines.Sort(System.StringComparer.Ordinal);
            return lines;
        }

        [UnityTest]
        public IEnumerator ClockChange_SwitchesInPlace_AndBackToNight_IsExactlyTheNight([Values("his_room", "park", "cafe")] string id)
        {
            LocationRoot root = Build(id, null);
            yield return Settle();
            List<string> night = NightState(root);
            int nightTriangles = Geometry(root).triangles;

            SceneTime.Override = DayPhase.Morning;
            yield return WaitForPoll();
            Assert.Greater(RenderSettings.fogColor.grayscale, 0.5f, "時鐘跳到早上：在原地換成白天");
            Assert.IsTrue(root.GetComponentsInChildren<Light>().Any(l => l.type == LightType.Directional && l.isActiveAndEnabled && l.color.r > l.color.b), "有太陽");

            SceneTime.Override = DayPhase.Afternoon;
            yield return WaitForPoll();
            SceneTime.Override = null; // 沒有時鐘＝晚上
            yield return WaitForPoll();
            List<string> back = NightState(root);
            CollectionAssert.AreEqual(night, back, "換回晚上之後，燈、環境光、霧、背景色、光照層、材質都和原本建的晚上一樣");
            Assert.AreEqual(nightTriangles, Geometry(root).triangles, "看得到的網格和原本的晚上一樣");
        }

        /// <summary>
        /// 真的時鐘（Boot 場景的 GameRoot）：晚上在住處（18:40），星期五睡覺之後時鐘直接設成星期六 10:00——流程不重建住處，
        /// 住處在原地換成早上，玩家的鏡頭背景色跟著換；之後時鐘到了平日的 17:30（選下班時間）又是晚上的樣子。
        /// </summary>
        [UnityTest]
        public IEnumerator Room_TheGameClockJumpingToSaturdayMorning_TurnsTheSameRoomIntoDay_AndBackAtNight()
        {
            LocationTestUtil.DestroyAllLocations();
            Homebound.Runtime.Passengers.PassengerCrowd.DensityOverride = Homebound.Runtime.Passengers.PassengerDensity.Empty;
            try
            {
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Boot", UnityEngine.SceneManagement.LoadSceneMode.Single);
                yield return null;
                var game = Object.FindAnyObjectByType<Homebound.Runtime.GameRoot>();
                Assert.IsNotNull(game, "Boot 場景沒有 GameRoot");
                if (game.Commute != null) game.Commute.AutoEventsEnabled = false;
                Assert.IsTrue(game.Locations.TryEnter(Definition(RoomAsset), LocationRoot.DefaultSpawnId, out string why), "進不了住處：" + why);
                float deadline = Time.realtimeSinceStartup + 10f;
                yield return null;
                while (game.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
                LocationRoot room = game.Locations.Current;
                var daylight = room.GetComponent<HisRoomDaylight>();
                Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(game.State.Clock.MinuteOfDay), "一開始是晚上（18:40）");
                Assert.AreEqual(HisRoomDaylight.Look.Night, daylight.Current);

                int saturday = Homebound.Core.StoryState.ComingSaturday(game.State.Clock.Day);
                game.State.Clock.Set(saturday, Homebound.Runtime.Commute.FlowSpec.SaturdayStartMinute);
                yield return WaitForPoll();
                Assert.AreSame(room, game.Locations.Current, "住處沒有重建");
                Assert.AreEqual(HisRoomDaylight.Look.Day, daylight.Current, "星期六 10:00：住處在原地換成早上");
                Assert.AreEqual(room.CameraBackground, game.Rig.Camera.backgroundColor, "玩家的鏡頭背景色跟著換");
                Assert.Greater(daylight.SunDirection.y, Mathf.Sin(25f * Mathf.Deg2Rad), "10:00 的太陽");

                game.State.Clock.Set(saturday + 2, Homebound.Runtime.Commute.CommuteLoop.NextDayStartMinute);
                yield return WaitForPoll();
                Assert.AreEqual(HisRoomDaylight.Look.Night, daylight.Current, "星期一 17:30（選下班時間）：又是晚上的樣子");
                Assert.AreEqual(room.CameraBackground, game.Rig.Camera.backgroundColor);
            }
            finally
            {
                Homebound.Runtime.Passengers.PassengerCrowd.DensityOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator Room_BuiltInTheMorning_TurnsIntoTheUsualNight_WhenTheClockSaysNight()
        {
            // 讀檔或從電梯進來時已經是星期六早上（白天建的住處），之後時鐘到了晚上：和晚上建的一模一樣
            LocationRoot night = Build("his_room", null);
            yield return Settle();
            List<string> expected = NightState(night);
            Object.DestroyImmediate(night.gameObject);
            yield return null;

            LocationRoot root = Build("his_room", DayPhase.Morning);
            yield return Settle();
            SceneTime.Override = DayPhase.Night;
            yield return WaitForPoll();
            CollectionAssert.AreEqual(expected, NightState(root), "白天建的住處換到晚上，和晚上建的一樣（白天的窗外藏起來）");
        }

        [UnityTest]
        public IEnumerator Room_FromNightToDuskAt1730_LeavesTheRoomAlone_EvenTheLampYouTurnedOff()
        {
            LocationRoot root = Build("his_room", null);
            yield return Settle();
            RoomLightSwitch lightSwitch = root.GetComponentInChildren<RoomLightSwitch>();
            lightSwitch.GetComponent<PressButton>().OnPressed();
            Assert.IsFalse(lightSwitch.IsOn, "睡覺前關了燈");
            List<string> before = NightState(root);
            SceneTime.Override = DayPhase.Dusk; // 平日睡覺之後時鐘跳到隔天 17:30
            yield return WaitForPoll();
            Assert.IsFalse(lightSwitch.IsOn, "17:30 選下班時間的時候，燈照樣關著");
            CollectionAssert.AreEqual(before, NightState(root), "住處什麼都沒動");
            Assert.AreEqual(HisRoomDaylight.Look.Night, root.GetComponent<HisRoomDaylight>().Current);
        }

        // ---- 6. 住處的早上：燈預設關著、開關照樣能用、地板上有一塊陽光 ----

        [UnityTest]
        public IEnumerator Room_Morning_LampIsOffByDefault_TheSwitchStillWorks_AndTheSunLandsOnTheFloorByTheWindow()
        {
            LocationRoot root = Build("his_room", DayPhase.Morning);
            yield return Settle();
            RoomLightSwitch lightSwitch = root.GetComponentInChildren<RoomLightSwitch>();
            Light roomLight = root.GetComponentsInChildren<Light>(true).Single(l => l.name == HisRoomLocation.RoomLightName);
            Assert.IsFalse(lightSwitch.IsOn || roomLight.enabled, "早上房間的燈預設關著");
            Assert.AreEqual(HisRoomDaylight.DayAmbientOff.Sky, RenderSettings.ambientSkyColor, "白天、燈關著的環境光");
            PressButton button = lightSwitch.GetComponent<PressButton>();
            button.OnPressed();
            Assert.IsTrue(roomLight.enabled && lightSwitch.IsOn, "按一下開燈");
            Assert.AreEqual(HisRoomDaylight.DayAmbientOn.Sky, RenderSettings.ambientSkyColor, "白天開燈的環境光");
            button.OnPressed();
            Assert.IsFalse(roomLight.enabled, "再按一下關燈");

            // 陽光的形狀：地板上、窗前 0.4 公尺的中間亮；房間深處（沙發那一帶）、窗洞兩側的牆後面沒有
            var daylight = root.GetComponent<HisRoomDaylight>();
            Light sun = daylight.WindowSun;
            var cookie = (Texture2D)sun.cookie;
            // 光罩建好之後不能讀：照同一盞燈另外算一張，複製成可以讀的再取樣
            float Sample(Vector3 world) => CookieValue(sun, world);
            Assert.Greater(Sample(new Vector3(0.45f, 0f, HisRoomSpec.RoomFarZ - 0.4f)), 0.5f, "窗前的地板照得到太陽");
            Assert.Less(Sample(new Vector3(-1.2f, 0f, 4.2f)), 0.01f, "沙發那一帶照不到");
            Assert.Less(Sample(new Vector3(HisRoomSpec.WindowLeftX - 0.5f, 1.2f, HisRoomSpec.RoomFarZ + 0.5f)), 0.01f, "窗洞旁邊的牆擋住");
            Assert.AreEqual(TextureWrapMode.Clamp, cookie.wrapMode, "光罩是 Clamp（外面不會被照亮）");
            Assert.IsTrue(HisRoomSpec.InteriorBounds.Contains(sun.transform.position), "窗光（方向光）放在房間裡（位置只決定光罩的中心）");
        }

        /// <summary>光罩在某一點的值：用 <see cref="HisRoomWindowCookie.Build"/> 重新算一張（可以讀的版本不存在，所以照同樣的燈另外建一張再讀它的像素）。</summary>
        float CookieValue(Light sun, Vector3 world)
        {
            if (_readable == null)
            {
                Texture2D tex = HisRoomWindowCookie.Build(sun.transform, out _readableSize);
                _owned.Add(tex);
                // 貼圖建好之後不能讀：重新算的時候用一張暫時的、可以讀的 RenderTexture 複製出來
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(tex, rt);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                _readable = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
                _readable.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                _readable.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                _owned.Add(_readable);
            }
            Vector3 p = world - sun.transform.position;
            float u = Vector3.Dot(p, sun.transform.right) / _readableSize + 0.5f;
            float v = Vector3.Dot(p, sun.transform.up) / _readableSize + 0.5f;
            return _readable.GetPixelBilinear(u, v).r;
        }

        Texture2D _readable;
        float _readableSize;

        // ---- 7. 約會的臉 ----

        /// <summary>
        /// 白天約會的臉（膚色的測試球：半徑 0.1、sRGB (224, 172, 150)、標準 Lit；960 × 540、後製打開；同山上的步道、水族館的量法）：
        /// 亮的一半平均亮度在 100–225（樹蔭、店裡不太暗；太陽下不過曝），紅 ÷ 藍 ≥ 0.75，花臉（相鄰像素的平均差）&lt; 1.5。
        /// 公園：長椅上的她（從你坐著的眼睛看）、池邊散步的她（從你站著的眼睛看）；咖啡廳：約會桌的她（從你坐著的眼睛看）。
        /// </summary>
        [UnityTest]
        public IEnumerator DateFaces_InDaylight_AreLitSoftly_NotTooDarkNorOverexposed([Values("park_bench", "park_pond", "cafe_date")] string where,
            [Values(DayPhase.Morning, DayPhase.Afternoon, DayPhase.Dusk)] DayPhase phase)
        {
            LocationRoot root = Build(where.StartsWith("park") ? "park" : "cafe", phase);
            yield return Settle();
            Vector3 eye, face;
            if (where == "park_bench")
            {
                SeatSpot her = Seat(root, ParkSpec.HeroineDateSeatName), me = Seat(root, ParkSpec.PlayerDateSeatName);
                eye = me.SitPosition + Vector3.up * 1.2f;
                face = her.SitPosition + Vector3.up * (ParkSpec.SeatSurfaceHeight + 0.70f);
            }
            else if (where == "park_pond")
            {
                eye = ParkActivitySpots.StrollPlayer + Vector3.up * 1.6f;
                face = ParkActivitySpots.StrollHeroine + Vector3.up * 1.47f;
            }
            else
            {
                SeatSpot her = Seat(root, CafeSpec.HeroineDateSeatName), me = Seat(root, CafeSpec.PlayerDateSeatName);
                eye = me.SitPosition + Vector3.up * 1.2f;
                face = her.SitPosition + Vector3.up * (CafeSpec.HeroineDateSeat.SurfaceHeight + 0.70f);
            }
            SkinSphere(face);
            Camera camera = MeasureCamera(root);
            yield return WarmUp(camera);
            (float lit, float redOverBlue, float blotch) = MeasureSphere(camera, eye, face);
            Debug.Log($"白天的臉 {where}（{phase}）：亮的一半 {lit:F1}、紅÷藍 {redOverBlue:F2}、花臉 {blotch:F2}");
            Assert.That(lit, Is.InRange(100f, 225f), $"{where}（{phase}）：臉的亮度");
            Assert.GreaterOrEqual(redOverBlue, 0.75f, $"{where}（{phase}）：臉藍成一片");
            Assert.Less(blotch, 1.5f, $"{where}（{phase}）：臉上一塊一塊的（花臉 {blotch:F2}）");
        }

        static SeatSpot Seat(LocationRoot root, string name) => root.GetComponentsInChildren<SeatSpot>().Single(s => s.name == name);

        void SkinSphere(Vector3 center)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "【自動測試】膚色的測試球";
            _owned.Add(go);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = center;
            go.transform.localScale = Vector3.one * 0.2f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "【自動測試】膚色" };
            material.SetColor("_BaseColor", new Color32(224, 172, 150, 255));
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            _owned.Add(material);
        }

        Camera MeasureCamera(LocationRoot root)
        {
            var go = new GameObject("【自動測試】量亮度的鏡頭");
            _owned.Add(go);
            Camera camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1500f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = root.CameraBackground;
            System.Type type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(type, "找不到 URP 的 UniversalAdditionalCameraData");
            Component data = go.GetComponent(type) ?? go.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, true);
            return camera;
        }

        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, new Vector3(0f, 1.6f, 1f), new Vector3(0f, 1.4f, 6f), 64, 36);
                yield return null;
                if (i >= 3 && !ShadersCompiling()) yield break;
            }
            Assume.That(!ShadersCompiling(), "著色器還在編譯（Library 是新的），這次不量");
        }

        static bool ShadersCompiling()
        {
#if UNITY_EDITOR
            return UnityEditor.ShaderUtil.anythingCompiling;
#else
            return false;
#endif
        }

        const int MeasureWidth = 960, MeasureHeight = 540;

        static Color32[] Render(Camera camera, Vector3 eye, Vector3 target, int width = MeasureWidth, int height = MeasureHeight)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            camera.aspect = (float)width / height;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                Color32[] pixels = texture.GetPixels32();
                Object.DestroyImmediate(texture);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static float Luma(Color32 p) => 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b;

        /// <summary>從 eye 看 sphere（半徑 0.1 m）：球上的像素裡比較亮的那一半的平均亮度、紅 ÷ 藍；花臉：球的裡面每個像素和上下左右的平均差。</summary>
        static (float lit, float redOverBlue, float blotch) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
        {
            Color32[] pixels = Render(camera, eye, sphere);
            var inside = new bool[MeasureWidth * MeasureHeight];
            var hits = new List<Color32>();
            for (int y = 0; y < MeasureHeight; y++)
            {
                for (int x = 0; x < MeasureWidth; x++)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3((x + 0.5f) / MeasureWidth, (y + 0.5f) / MeasureHeight, 0f));
                    Vector3 oc = ray.origin - sphere;
                    float b = Vector3.Dot(oc, ray.direction);
                    float disc = b * b - (oc.sqrMagnitude - 0.01f);
                    if (disc < 0f || -b - Mathf.Sqrt(disc) < 0f) continue;
                    inside[y * MeasureWidth + x] = true;
                    hits.Add(pixels[y * MeasureWidth + x]);
                }
            }
            Assert.Greater(hits.Count, 1000, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            double sum = 0;
            int count = 0;
            for (int y = 3; y < MeasureHeight - 3; y++)
            {
                for (int x = 3; x < MeasureWidth - 3; x++)
                {
                    int i = y * MeasureWidth + x;
                    if (!inside[i] || !inside[i - 3] || !inside[i + 3] || !inside[i - 3 * MeasureWidth] || !inside[i + 3 * MeasureWidth]) continue;
                    float around = (Luma(pixels[i - 1]) + Luma(pixels[i + 1]) + Luma(pixels[i - MeasureWidth]) + Luma(pixels[i + MeasureWidth])) / 4f;
                    sum += Mathf.Abs(Luma(pixels[i]) - around);
                    count++;
                }
            }
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f), count > 0 ? (float)(sum / count) : 0f);
        }

        // ---- 8. 白天建、刪兩次不會留下東西 ----

        [UnityTest]
        public IEnumerator RebuildingTheDaytimeVersionTwice_LeavesNoMaterialsTexturesOrMeshesBehind([Values("his_room", "park", "cafe")] string id)
        {
            // 先建、刪一次（第一次建會載入共用的東西：著色器、基本網格）
            LocationRoot warm = Build(id, DayPhase.Afternoon);
            yield return null;
            Object.Destroy(warm.gameObject);
            yield return null;
            yield return null;
            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = Build(id, i == 0 ? DayPhase.Morning : DayPhase.Afternoon);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                // 白天、晚上來回換一次（換回晚上時才建的夜景、換到白天才建的窗外和光罩，也要跟著地點刪掉）
                SceneTime.Override = DayPhase.Night;
                yield return WaitForPoll();
                SceneTime.Override = DayPhase.Morning;
                yield return WaitForPoll();
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"{id}：白天來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }
    }
}
