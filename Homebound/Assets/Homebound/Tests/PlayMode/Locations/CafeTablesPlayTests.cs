using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 咖啡廳客人桌上的東西（第八批，<see cref="CafeTables"/>）：有客人坐的位置面前有一杯飲料（有的還有甜點、書、手機），沒人坐的位置是乾淨的；
    /// 約會的那一桌、吧台上出杯的位置、收工的鈴的位置都是空的；東西都在桌面的範圍裡、不重疊、底部貼著桌面（容許 2 公釐）；
    /// 杯子的把手朝慣用手那一側；同一個種子排兩次結果一樣；換人數重排三次之後網格和材質的數量不變；新增的 Draw Call 不超過 6 個。
    /// 這裡的「客人」是測試直接指定的座位（<see cref="CafeTables.Arrange"/>）；跟著真的背景乘客走的部分在 CafeOrdersEventPlayTests 一起測。
    /// </summary>
    public class CafeTablesPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Cafe/";
        const int Seed = 20261205;

        LocationRoot _root;
        CafeTables _tables;

        [UnitySetUp]
        public IEnumerator BuildCafe()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Cafe.asset");
            Assert.IsNotNull(definition);
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<CafeLocation>(definition: definition);
            yield return null;
            _tables = _root.GetComponent<CafeTables>();
            Assert.IsNotNull(_tables, "咖啡廳的根物件上要有 CafeTables");
            _tables.FollowPassengers = false;
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        static IEnumerable<int> CustomerSeats => Enumerable.Range(0, S.Seats.Length).Where(i => !S.Seats[i].IsDate);

        /// <summary>每隔幾個座位有人（day 不同，坐的人也不同）。</summary>
        static List<int> SomeSeats(int day)
        {
            var rng = new System.Random(day * 7919);
            return CustomerSeats.Where(_ => rng.NextDouble() < 0.6).ToList();
        }

        IEnumerable<(Vector3 world, MeshRenderer renderer)> LayerVertices()
        {
            foreach (MeshRenderer r in _tables.Layer.Renderers)
            {
                if (!r.enabled) continue;
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                foreach (Vector3 v in mesh.vertices) yield return (m.MultiplyPoint3x4(v), r);
            }
        }

        // ---- 1. 有客人的位置有東西，沒人的位置、約會桌、出杯的位置是空的 ----

        [UnityTest]
        public IEnumerator OccupiedSeats_HaveADrinkAndMore_EmptySeatsTheDateTableAndTheServingSpotStayClear()
        {
            yield return null;
            var occupied = new List<int> { 0, 3, 4, 7, 9, 10, 13 };
            _tables.Arrange(occupied, Seed, 3);
            Assert.AreEqual(occupied.Count, _tables.Diners.Count, "每位客人都排了");
            foreach (int seat in CustomerSeats)
            {
                List<TabletopItem> mine = _tables.Items.Where(i => i.Seat == seat).ToList();
                if (!occupied.Contains(seat))
                {
                    Assert.IsEmpty(mine, $"沒人坐的座位 {seat}（{CafeTables.TableName(seat)}）上有東西：{string.Join("、", mine)}");
                    continue;
                }
                CafeTables.Diner d = _tables.Diners[seat];
                Assert.GreaterOrEqual(d.DrinkItem, 0, $"座位 {seat} 面前要有一杯飲料");
                StringAssert.Contains(CafeTablePieces.DisplayName(d.Drink), _tables.Items[d.DrinkItem].Kind);
                // 伸手拿得到：每一件東西的中心離座位不到 0.8 公尺（桌子 0.60 深，座位在桌緣外 0.3 公尺左右）
                Vector3 sit = S.Seats[seat].Center;
                foreach (TabletopItem item in mine)
                {
                    float reach = new Vector2(item.FlatCenter.x - sit.x, item.FlatCenter.y - sit.z).magnitude;
                    Assert.Less(reach, 0.80f, $"{item.Kind} 離座位 {reach:F2} m：拿不到");
                }
            }
            // 約會的那一桌：沒有任何東西（紀錄裡沒有、網格的頂點也不在那張桌子上方）
            int dateTable = System.Array.FindIndex(S.Tables, t => t.IsDate);
            Assert.IsFalse(_tables.Items.Any(i => i.Table == dateTable), "約會桌上有東西");
            S.Footprint dateTop = S.DateTable.TableFootprint;
            foreach ((Vector3 v, MeshRenderer r) in LayerVertices())
                Assert.IsFalse(v.x > dateTop.XMin - 0.01f && v.x < dateTop.XMax + 0.01f && v.z > dateTop.ZMin - 0.01f && v.z < dateTop.ZMax + 0.01f,
                    $"約會桌上方有 {r.name} 的頂點 {v:F3}");

            // 吧台上：出杯的位置（半徑 0.07、檯面上方 0.3 公尺內）、收工的鈴的位置（E14 會放）都沒有單夾、小卡、小黑板的頂點
            CafeBar bar = _root.GetComponent<CafeBar>();
            CafeOrders orders = _root.GetComponent<CafeOrders>();
            Assert.IsNotNull(orders, "咖啡廳的根物件上要有 CafeOrders");
            Vector3 serving = bar.Station.ServingSpots[0].Socket.transform.position;
            Vector3 bell = bar.Station.transform.TransformPoint(E14BarShift.BellPosition);
            Matrix4x4 sm = orders.StationRenderer.transform.localToWorldMatrix;
            foreach (Vector3 local in orders.StationMesh.vertices)
            {
                Vector3 v = sm.MultiplyPoint3x4(local);
                Assert.Greater(new Vector2(v.x - serving.x, v.z - serving.z).magnitude, 0.07f, $"出杯的位置上有單夾的頂點 {v:F3}");
                Assert.Greater(new Vector2(v.x - bell.x, v.z - bell.z).magnitude, 0.06f, $"收工的鈴的位置上有單夾的頂點 {v:F3}");
            }
        }

        // ---- 2. 擺得像人擺的：在桌面上、不重疊、貼著桌面、把手朝慣用手 ----

        [UnityTest]
        public IEnumerator Items_StayOnTheTabletop_DoNotOverlap_RestOnTheSurface_AndHandlesFaceTheDinersHand()
        {
            yield return null;
            int checkedItems = 0, handles = 0;
            var all = CustomerSeats.ToList();
            for (int day = 1; day <= 8; day++)
            {
                List<int> seats = day % 4 == 0 ? all : SomeSeats(day);
                _tables.Arrange(seats, Seed + day, day);
                foreach (TabletopItem item in _tables.Items)
                {
                    checkedItems++;
                    S.TableSet table = S.Tables[item.Table];
                    S.Footprint f = table.TableFootprint;
                    Assert.IsTrue(item.Inside(Rect.MinMaxRect(f.XMin, f.ZMin, f.XMax, f.ZMax)), $"第 {day} 天：{item} 超出桌緣");
                    Assert.AreEqual(S.TableHeight, item.SupportY, 1e-4f);
                    Assert.That(item.BottomY - item.SupportY, Is.InRange(-0.0005f, 0.002f), $"第 {day} 天：{item} 沒有貼著桌面（{item.BottomY - item.SupportY:F4}）");
                    // 和桌上本來的糖罐、紙巾架不重疊
                    S.Condiments(table, out Vector3 jar, out Vector3 napkin, out Vector3 along);
                    Vector2 nx = new Vector2(Vector3.Cross(Vector3.up, along).x, Vector3.Cross(Vector3.up, along).z);
                    Assert.IsFalse(TabletopSpace.Overlap(item.FlatCenter, item.Shape, item.AxisX, item.AxisZ, new Vector2(jar.x, jar.z), TabletopShape.Circle(S.JarRadius),
                        Vector2.right, Vector2.up, 0f), $"{item} 壓到糖罐");
                    Assert.IsFalse(TabletopSpace.Overlap(item.FlatCenter, item.Shape, item.AxisX, item.AxisZ, new Vector2(napkin.x, napkin.z),
                        TabletopShape.Rect(Vector2.zero, S.NapkinHolderSize / 2f), nx, new Vector2(along.x, along.z), 0f), $"{item} 壓到紙巾架");
                }
                foreach (var group in _tables.Items.GroupBy(i => i.Table))
                {
                    List<TabletopItem> list = group.ToList();
                    for (int a = 0; a < list.Count; a++)
                        for (int b = a + 1; b < list.Count; b++)
                            Assert.IsFalse(list[a].Overlaps(list[b]), $"第 {day} 天：{list[a]} 和 {list[b]} 重疊");
                }
                // 杯子的把手朝慣用手那一側（空杯、冰飲的方向是隨意的）
                foreach (CafeTables.Diner d in _tables.Diners.Values)
                {
                    if (!CafeTablePieces.HasSaucer(d.Drink) || d.Level == DrinkLevel.Empty || d.DrinkItem < 0) continue;
                    Vector3 handle = _tables.Items[d.DrinkItem].Rotation * Vector3.right;
                    float toward = Vector3.Dot(handle, S.Seats[d.Seat].Right) * (d.RightHanded ? 1f : -1f);
                    Assert.Greater(toward, 0.5f, $"座位 {d.Seat}：把手沒有朝慣用手（{(d.RightHanded ? "右" : "左")}）");
                    handles++;
                }
                // 網格本身：每一個頂點都在某一張桌子的桌面上方（不超出桌緣、不陷進桌面）
                foreach ((Vector3 v, MeshRenderer r) in LayerVertices())
                {
                    bool onSomeTable = S.Tables.Any(t =>
                    {
                        S.Footprint tf = t.TableFootprint;
                        return v.x >= tf.XMin - 0.001f && v.x <= tf.XMax + 0.001f && v.z >= tf.ZMin - 0.001f && v.z <= tf.ZMax + 0.001f;
                    });
                    Assert.IsTrue(onSomeTable, $"第 {day} 天：{r.name} 的頂點 {v:F3} 不在任何一張桌子上");
                    Assert.GreaterOrEqual(v.y, S.TableHeight - 0.0005f, $"第 {day} 天：{r.name} 的頂點 {v:F3} 陷進桌面");
                }
            }
            Debug.Log($"咖啡廳桌上的東西：八天共檢查 {checkedItems} 件、{handles} 個杯子的把手");
            Assert.Greater(checkedItems, 60);
        }

        // ---- 3. 固定的種子 ----

        [UnityTest]
        public IEnumerator TheSameSeedAndDay_ArrangeTheSameWay_AndAnotherDayLooksDifferent()
        {
            yield return null;
            List<int> seats = SomeSeats(5);
            _tables.Arrange(seats, Seed, 5);
            List<string> first = _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList();
            Vector3[] firstVertices = _tables.Layer.Meshes.SelectMany(m => m.vertices).ToArray();
            _tables.Arrange(new List<int>(), Seed, 5);
            Assert.IsEmpty(_tables.Items, "沒有客人：桌上是空的");
            _tables.Arrange(seats, Seed, 5);
            List<string> second = _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList();
            CollectionAssert.AreEqual(first, second, "同一天、同樣的客人：桌上一模一樣");
            CollectionAssert.AreEqual(firstVertices, _tables.Layer.Meshes.SelectMany(m => m.vertices).ToArray(), "網格也一模一樣");
            _tables.Arrange(seats, Seed, 6);
            List<string> other = _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList();
            CollectionAssert.AreNotEqual(first, other, "換一天，桌上不一樣");
        }

        // ---- 3b. 吧台端過去的那一杯：換掉原本的、之後慢慢喝完；換了一批客人就不算了 ----

        [UnityTest]
        public IEnumerator AServedCup_ReplacesTheOldDrink_GetsDrunkStepByStep_AndIsForgottenWithNewCustomers()
        {
            yield return null;
            var seats = new List<int> { 0, 1, 5 };
            _tables.Arrange(seats, Seed, 4);
            int itemsBefore = _tables.Items.Count(i => i.Seat == 5);
            Assert.IsTrue(_tables.ServeDrink(5, CafeDrink.MugCoffee));
            CafeTables.Diner d = _tables.Diners[5];
            Assert.IsTrue(d.Served);
            Assert.AreEqual(DrinkLevel.Full, d.Level);
            StringAssert.StartsWith(CafeTablePieces.DisplayName(CafeDrink.MugCoffee), _tables.Items[d.DrinkItem].Kind);
            Assert.AreEqual(itemsBefore, _tables.Items.Count(i => i.Seat == 5), "原本的那一杯收走、換上新的（不是多一杯）");
            Assert.IsFalse(_tables.ServeDrink(3, CafeDrink.Espresso), "沒人坐的座位不能送");
            foreach (DrinkLevel expected in new[] { DrinkLevel.Half, DrinkLevel.Low, DrinkLevel.Empty })
            {
                Assert.IsTrue(_tables.SipServed(5));
                Assert.AreEqual(expected, _tables.Diners[5].Level);
            }
            Assert.IsFalse(_tables.SipServed(5), "空了就不能再喝");
            _tables.Arrange(new List<int> { 0, 1, 5, 6 }, Seed, 4);
            Assert.IsFalse(_tables.Diners[5].Served, "換了一批客人：吧台端過去的那一杯不算了");
        }

        // ---- 4. 效能：重排不會越來越多、新增的 Draw Call ≤ 6 ----

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        [UnityTest]
        public IEnumerator RearrangingThreeTimes_KeepsMeshesAndMaterialsStable_AndAddsAtMostSixDrawCalls()
        {
            yield return null;
            int before = CountAssets();
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length, materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            var counts = new List<string>();
            foreach (List<int> seats in new[] { SomeSeats(2).Take(3).ToList(), CustomerSeats.ToList(), SomeSeats(9) })
            {
                _tables.Arrange(seats, Seed, seats.Count);
                yield return null;
                counts.Add($"{seats.Count} 位客人：{_tables.Items.Count} 件、三角形 {_tables.Layer.TriangleCount}");
                Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "重排之後網格的數量變了");
                Assert.AreEqual(materials, Resources.FindObjectsOfTypeAll<Material>().Length, "重排之後材質的數量變了");
            }
            Assert.AreEqual(before, CountAssets());
            // 新增的 Renderer：桌上的東西四個槽、吧台的單夾一個；每個都是一個材質、一個子網格、不投影子 → 一個 Draw Call
            var added = new List<MeshRenderer>(_tables.Layer.Renderers) { _root.GetComponent<CafeOrders>().StationRenderer };
            Assert.LessOrEqual(added.Count, 6, "新增的 Draw Call 超過 6 個");
            foreach (MeshRenderer r in added)
            {
                Assert.AreEqual(1, r.sharedMaterials.Length, r.name);
                Assert.AreEqual(1, r.GetComponent<MeshFilter>().sharedMesh.subMeshCount, r.name);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name} 不投影子（小東西的影子會多出影子貼圖的 Draw Call）");
                Assert.IsNull(r.GetComponent<Collider>(), $"{r.name} 沒有碰撞體（不擋準心）");
            }
            Assert.LessOrEqual(_tables.Layer.TriangleCount, 40000);
            Debug.Log("咖啡廳桌上的東西：" + string.Join("；", counts) + $"；新增的 Renderer {added.Count} 個");
        }
    }
}
