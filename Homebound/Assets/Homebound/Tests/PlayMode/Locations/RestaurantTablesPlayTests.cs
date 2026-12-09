using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Locations;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 餐廳客人桌上的東西（第八批，<see cref="RestaurantTables"/>）：有客人坐的位置面前有一份主菜（或飯後的咖啡、甜點），
    /// 沒人坐的位置照舊（餐巾和刀叉一模一樣）；約會的那一桌不動（放餐點的位置上方沒有任何頂點）；
    /// 同一桌的人進度差不多；東西都在桌面的範圍裡、不重疊（也不壓到水杯和花瓶）、底部貼著桌面或餐墊（容許 2 公釐）；
    /// 同一個種子排兩次結果一樣；換人數重排三次之後網格和材質的數量不變；新增的 Draw Call 不超過 6 個。
    /// </summary>
    public class RestaurantTablesPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Restaurant/";
        const int Seed = 20261205;

        LocationRoot _root;
        RestaurantTables _tables;

        [UnitySetUp]
        public IEnumerator BuildRestaurant()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Restaurant.asset");
            Assert.IsNotNull(definition);
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<RestaurantLocation>(definition: definition);
            yield return null;
            _tables = _root.GetComponent<RestaurantTables>();
            Assert.IsNotNull(_tables, "餐廳的根物件上要有 RestaurantTables");
            _tables.FollowPassengers = false;
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        static IEnumerable<int> CustomerSeats => Enumerable.Range(0, S.Seats.Length).Where(i => !S.Seats[i].IsDate);

        static List<int> SomeSeats(int day)
        {
            var rng = new System.Random(day * 104729);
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

        // ---- 1. 有客人的位置有餐點，沒人的位置照舊，約會桌不動 ----

        [UnityTest]
        public IEnumerator OccupiedSeats_HaveAMealOrAfterMealCoffee_EmptySeatsKeepTheirSetting_AndTheDateTableIsUntouched()
        {
            yield return null;
            // 沒有客人：每個座位（約會桌除外）都是原本的餐巾和整套刀叉
            foreach (int seat in CustomerSeats)
            {
                List<string> kinds = _tables.Items.Where(i => i.Seat == seat).Select(i => i.Kind).OrderBy(k => k).ToList();
                CollectionAssert.AreEqual(new[] { "餐巾和叉子", "刀子", "湯匙" }.OrderBy(k => k).ToList(), kinds, $"沒人的座位 {seat}");
            }
            int fullSet = _tables.Pieces.NapkinWithFork.TriangleCount + _tables.Pieces.Knife.TriangleCount + _tables.Pieces.Spoon.TriangleCount;

            var occupied = new List<int> { 2, 3, 4, 6, 9, 12, 14, 15 };
            _tables.Arrange(occupied, Seed, 4);
            foreach (int seat in CustomerSeats)
            {
                List<TabletopItem> mine = _tables.Items.Where(i => i.Seat == seat).ToList();
                if (!occupied.Contains(seat))
                {
                    CollectionAssert.AreEquivalent(new[] { "餐巾和叉子", "刀子", "湯匙" }, mine.Select(i => i.Kind), $"沒人的座位 {seat} 照舊");
                    continue;
                }
                RestaurantTables.Diner d = _tables.Diners[seat];
                if (d.Stage == RestaurantTables.Stage.AfterMeal)
                    Assert.IsTrue(d.HasHot || d.HasDessert || mine.Count > 0, $"座位 {seat}：飯後桌上要有咖啡或甜點");
                else
                    Assert.IsTrue(mine.Any(i => i.Kind.StartsWith(RestaurantMealPieces.DisplayName(d.Meal))), $"座位 {seat} 面前要有一份{RestaurantMealPieces.DisplayName(d.Meal)}");
                Assert.IsFalse(mine.Any(i => i.Kind.StartsWith("餐巾")) && d.Stage != RestaurantTables.Stage.JustServed, $"座位 {seat}：吃飯的時候餐巾已經拿去用了");
            }
            // 同一桌的人（一起來的）進度差不多：階段最多差一格
            foreach (var group in _tables.Diners.Values.GroupBy(d => d.Table))
            {
                int min = group.Min(d => (int)d.Stage), max = group.Max(d => (int)d.Stage);
                Assert.LessOrEqual(max - min, 1, $"{S.Tables[group.Key].Name} 的進度差太多");
            }
            // 約會的那一桌：紀錄裡沒有；網格的頂點離兩個放餐點的位置都至少 0.15 公尺（同 RestaurantPlayTests 的檢查）
            int dateTable = System.Array.FindIndex(S.Tables, t => t.IsDate);
            Assert.IsFalse(_tables.Items.Any(i => i.Table == dateTable), "約會桌上有東西");
            foreach ((Vector3 position, Vector3 _) in new[] { S.HeroineDishSpot, S.PlayerDishSpot })
                foreach ((Vector3 v, MeshRenderer r) in LayerVertices())
                    if (v.y > position.y + 0.004f && v.y < position.y + 0.30f)
                        Assert.GreaterOrEqual(new Vector2(v.x - position.x, v.z - position.z).magnitude, S.DishClearRadius, $"放餐點的位置旁邊有 {r.name} 的頂點");
            Assert.Greater(fullSet, 0);
        }

        // ---- 2. 擺得像人擺的 ----

        [UnityTest]
        public IEnumerator Items_StayOnTheTabletop_DoNotOverlap_AndRestOnTheTableOrThePlacemat()
        {
            yield return null;
            int checkedItems = 0;
            var stages = new HashSet<RestaurantTables.Stage>();
            var meals = new HashSet<RestaurantMeal>();
            for (int day = 1; day <= 10; day++)
            {
                List<int> seats = day % 3 == 0 ? CustomerSeats.ToList() : SomeSeats(day);
                _tables.Arrange(seats, Seed + day, day);
                foreach (RestaurantTables.Diner d in _tables.Diners.Values)
                {
                    stages.Add(d.Stage);
                    if (d.Stage != RestaurantTables.Stage.AfterMeal) meals.Add(d.Meal);
                }
                foreach (TabletopItem item in _tables.Items)
                {
                    checkedItems++;
                    S.Footprint f = S.Tables[item.Table].Footprint;
                    Assert.IsTrue(item.Inside(Rect.MinMaxRect(f.XMin, f.ZMin, f.XMax, f.ZMax)), $"第 {day} 天：{item} 超出桌緣");
                    Assert.IsTrue(Mathf.Abs(item.SupportY - S.TableHeight) < 1e-4f || Mathf.Abs(item.SupportY - RestaurantProps.MatSurface) < 1e-4f, $"{item} 放在哪裡？");
                    // 容許 2 公釐（說明書）：湯匙的匙面本來就比餐墊的表面低 1.5 公釐（餐墊是布；原本靜態的擺法就是這樣），不陷進桌面另外用頂點檢查
                    Assert.That(item.BottomY - item.SupportY, Is.InRange(-0.002f, 0.002f), $"第 {day} 天：{item} 沒有貼著{(item.SupportY > S.TableHeight ? "餐墊" : "桌面")}（{item.BottomY - item.SupportY:F4}）");
                }
                // 有客人的那幾位的東西，不擺到空位的餐墊上（空位只有它自己的餐巾、刀叉）
                foreach (int empty in CustomerSeats.Where(s => !seats.Contains(s)))
                {
                    var setting = new RestaurantProps.Setting(S.Seats[empty]);
                    Vector2 ax = new Vector2(S.Seats[empty].Right.x, S.Seats[empty].Right.z);
                    var mat = TabletopShape.Rect(Vector2.zero, new Vector2(RestaurantProps.PlacematWidth / 2f, setting.MatDepth / 2f));
                    foreach (TabletopItem item in _tables.Items.Where(i => i.Seat != empty))
                        Assert.IsFalse(TabletopSpace.Overlap(item.FlatCenter, item.Shape, item.AxisX, item.AxisZ, new Vector2(setting.Center.x, setting.Center.z), mat,
                            ax, new Vector2(-ax.y, ax.x), 0f), $"第 {day} 天：{item} 擺到空位 {empty} 的餐墊上");
                }
                foreach (var group in _tables.Items.GroupBy(i => i.Table))
                {
                    List<TabletopItem> list = group.ToList();
                    S.Table table = S.Tables[group.Key];
                    RestaurantProps.CenterpieceArea(table, out Vector3 center, out Vector2 half);
                    var glasses = S.Seats.Where(s => s.TableName == table.Name).Select(s => new RestaurantProps.Setting(s).GlassPosition).ToList();
                    for (int a = 0; a < list.Count; a++)
                    {
                        Assert.IsFalse(TabletopSpace.Overlap(list[a].FlatCenter, list[a].Shape, list[a].AxisX, list[a].AxisZ, new Vector2(center.x, center.z),
                            TabletopShape.Rect(Vector2.zero, half), Vector2.right, Vector2.up, 0f), $"{list[a]} 壓到桌子中間的花瓶");
                        foreach (Vector3 g in glasses)
                            Assert.IsFalse(TabletopSpace.Overlap(list[a].FlatCenter, list[a].Shape, list[a].AxisX, list[a].AxisZ, new Vector2(g.x, g.z),
                                TabletopShape.Circle(RestaurantProps.TumblerRadius), Vector2.right, Vector2.up, 0f), $"{list[a]} 壓到水杯");
                        for (int b = a + 1; b < list.Count; b++)
                            Assert.IsFalse(list[a].Overlaps(list[b]), $"第 {day} 天：{list[a]} 和 {list[b]} 重疊");
                    }
                }
                foreach ((Vector3 v, MeshRenderer r) in LayerVertices())
                {
                    bool onSomeTable = S.Tables.Any(t =>
                    {
                        S.Footprint tf = t.Footprint;
                        return v.x >= tf.XMin - 0.001f && v.x <= tf.XMax + 0.001f && v.z >= tf.ZMin - 0.001f && v.z <= tf.ZMax + 0.001f;
                    });
                    Assert.IsTrue(onSomeTable, $"第 {day} 天：{r.name} 的頂點 {v:F3} 不在任何一張桌子上");
                    Assert.GreaterOrEqual(v.y, S.TableHeight - 0.0005f, $"第 {day} 天：{r.name} 的頂點 {v:F3} 陷進桌面");
                }
            }
            Debug.Log($"餐廳桌上的東西：十天共檢查 {checkedItems} 件；出現過的階段 {string.Join("、", stages)}；主菜 {string.Join("、", meals)}");
            Assert.AreEqual(4, stages.Count, "剛上菜、吃到一半、吃完、飯後都有");
            Assert.GreaterOrEqual(meals.Count, 5, "六道主菜大部分都出現過");
        }

        // ---- 3. 固定的種子 ----

        [UnityTest]
        public IEnumerator TheSameSeedAndDay_ArrangeTheSameWay_AndAnotherDayLooksDifferent()
        {
            yield return null;
            List<int> seats = SomeSeats(7);
            _tables.Arrange(seats, Seed, 7);
            List<string> first = _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList();
            Vector3[] firstVertices = _tables.Layer.Meshes.SelectMany(m => m.vertices).ToArray();
            _tables.Arrange(new List<int>(), Seed, 7);
            _tables.Arrange(seats, Seed, 7);
            CollectionAssert.AreEqual(first, _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList());
            CollectionAssert.AreEqual(firstVertices, _tables.Layer.Meshes.SelectMany(m => m.vertices).ToArray());
            _tables.Arrange(seats, Seed, 8);
            CollectionAssert.AreNotEqual(first, _tables.Items.Select(i => $"{i.Kind}|{i.Seat}|{i.Position.x:F5}|{i.Position.z:F5}|{i.Rotation.eulerAngles.y:F3}").ToList());
        }

        // ---- 4. 效能 ----

        [UnityTest]
        public IEnumerator RearrangingThreeTimes_KeepsMeshesAndMaterialsStable_AndAddsAtMostSixDrawCalls()
        {
            yield return null;
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length, materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int textures = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            var counts = new List<string>();
            foreach (List<int> seats in new[] { SomeSeats(3).Take(4).ToList(), CustomerSeats.ToList(), SomeSeats(11) })
            {
                _tables.Arrange(seats, Seed, seats.Count);
                yield return null;
                counts.Add($"{seats.Count} 位客人：{_tables.Items.Count} 件、三角形 {_tables.Layer.TriangleCount}");
                Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "重排之後網格的數量變了");
                Assert.AreEqual(materials, Resources.FindObjectsOfTypeAll<Material>().Length, "重排之後材質的數量變了");
                Assert.AreEqual(textures, Resources.FindObjectsOfTypeAll<Texture2D>().Length, "重排之後貼圖的數量變了");
            }
            IReadOnlyList<MeshRenderer> added = _tables.Layer.Renderers;
            Assert.LessOrEqual(added.Count, 6, "新增的 Draw Call 超過 6 個");
            foreach (MeshRenderer r in added)
            {
                Assert.AreEqual(1, r.sharedMaterials.Length, r.name);
                Assert.AreEqual(1, r.GetComponent<MeshFilter>().sharedMesh.subMeshCount, r.name);
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, r.name);
                Assert.IsNull(r.GetComponent<Collider>(), r.name);
            }
            Assert.LessOrEqual(_tables.Layer.TriangleCount, 60000);
            Debug.Log("餐廳桌上的東西：" + string.Join("；", counts) + $"；新增的 Renderer {added.Count} 個");
        }
    }
}
