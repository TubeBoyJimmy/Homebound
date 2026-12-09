using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 百貨的禮品樓層（地點 department_store）的規格：只測 <see cref="DepartmentStoreSpec"/> 的數字——合約的名稱（活動 id 照 STORY-DATA.md 第 9 節）、
    /// 座位的尺寸（座面高、座墊深、膝蓋的規則）、書店角兩張扶手椅和 heroine_books 的距離、heroine_start 和 start 並肩、
    /// 可走範圍（和家具保持距離、主走道淨寬、其他走道至少 0.9 公尺、從 start 走得到每個活動點且不超過 60 公尺）、商品位置、背景人物的位置、電扶梯的數字。
    /// 實際建出來之後的檢查在 PlayMode 的 DepartmentStorePlayTests。
    /// </summary>
    public class DepartmentStoreSpecTests
    {
        const float Grid = 0.05f;
        static readonly RectWalkableArea Walkable = S.CreateWalkable();

        // ---- 合約 ----

        [Test]
        public void Contract_NamesAreExactlyAsAgreed()
        {
            Assert.AreEqual("department_store", S.LocationId);
            Assert.AreEqual("百貨的禮品樓層", S.DisplayName);
            Assert.AreEqual("heroine_start", S.HeroineStartSpawnId);
            Assert.AreEqual("heroine_books", S.HeroineBooksSpawnId);
            Assert.AreEqual("book_seat_heroine", S.HeroineBookSeatName);
            Assert.AreEqual("book_seat_player", S.PlayerBookSeatName);
            Assert.AreEqual("checkout_spot", S.CheckoutSpotName);
            Assert.AreEqual("ItemSlots", S.ItemSlotsGroupName);
            Assert.AreEqual("ItemModels", S.ItemModelsGroupName);
            // STORY-DATA.md 第 9 節：department_store 的活動 id
            CollectionAssert.AreEqual(new[] { "gift_corner", "book_corner", "sweets_counter" }, S.Activities.Select(a => a.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "禮品區", "書店角", "甜點櫃" }, S.Activities.Select(a => a.Name).ToArray());
            Assert.AreEqual("item_slot_01", S.ItemSlotName(1));
            Assert.AreEqual("item_slot_24", S.ItemSlotName(24));
            // 交辦列的十三種（書兩種厚度）：每一種都有一個模型的名字
            CollectionAssert.AreEquivalent(new[]
            {
                "mug", "tea_tin", "scarf", "handkerchief", "small_plant", "candle", "notebook", "pen_box",
                "book_thin", "book_thick", "chocolate_box", "cookie_tin", "glass_ornament", "umbrella",
            }, S.ItemModelKinds);
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineBookSeatName));
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerBookSeatName));
            Assert.IsTrue(S.Seats.Where(s => s.Name != S.HeroineBookSeatName && s.Name != S.PlayerBookSeatName).All(s => s.Name == "座位"));
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTrainBenchHeight_WithTheContractDepth_AndKneesClearTheFrontEdge()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatHeight, 0f, "座面高要等於電車長椅（她的坐姿照這個調的）");
            Assert.That(S.SeatDepth, Is.InRange(0.40f, 0.46f), "座墊深");
            Assert.AreEqual(S.SeatDepth / 2f - 0.13f, S.SeatHipsBackOffset, 1e-5f, "hipsBackOffset = 座墊深 ÷ 2 − 0.13");
            Assert.LessOrEqual(S.SeatHipsBackOffset, 0.332f - S.SeatDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            foreach (S.Seat seat in S.Seats)
            {
                string label = $"{seat.Name} {seat.Center}";
                Assert.GreaterOrEqual(-seat.HipsBackOffset + 0.362f, S.SeatDepth / 2f + 0.03f - 1e-5f, label + "：膝蓋要在座墊前緣前面至少 3 公分");
                Assert.AreEqual(1f, seat.Facing.magnitude, 1e-4f);
                Assert.AreEqual(0f, seat.Facing.y, 1e-6f);
                Assert.AreEqual(S.SeatHeight - S.SeatCushionThickness / 2f, seat.CushionCenter.y, 1e-5f, "座墊方塊的頂面就是座面");
                Assert.IsTrue(Walkable.Contains(seat.StandPosition), label + $" 站起來的位置 {seat.StandPosition} 不在可走範圍內");
                Assert.IsFalse(Walkable.Contains(seat.SitPosition), label + " 的座墊中心不能在可走範圍裡");
            }
            Assert.AreEqual(2 + 2 + S.AisleBenchSeats, S.Seats.Length, "兩張扶手椅、書店角的長凳兩格、主走道旁的長椅四格");
        }

        [Test]
        public void BookSeats_AreWithinOneMeterOfHeroineBooks_AndStandUpOutsideHerSpace()
        {
            Vector3 her = S.HeroineBooksSpot;
            Assert.IsTrue(Walkable.Contains(her), "heroine_books 在可走範圍內");
            foreach (string name in new[] { S.HeroineBookSeatName, S.PlayerBookSeatName })
            {
                S.Seat seat = S.FindSeat(name);
                float sit = Flat(seat.SitPosition - her).magnitude;
                float stand = Flat(seat.StandPosition - her).magnitude;
                Assert.LessOrEqual(sit, 1.0f, $"{name} 的座位離 heroine_books {sit:F2} m（合約 1.0 以內）");
                Assert.Less(sit, PassengerCrowd.HeroineClearance, $"{name}：背景人物不會坐 heroine_* 1.2 公尺內的座位");
                Assert.GreaterOrEqual(stand, CharacterPresence.DefaultKeepOutRadius + 0.05f, $"{name} 站起來的位置離她 {stand:F2} m（她的走路範圍 0.6）");
                Assert.Greater(Vector3.Dot(seat.Facing, Flat(her - seat.SitPosition).normalized), 0.5f, $"{name} 面向 heroine_books 那一側");
            }
            S.Seat a = S.FindSeat(S.HeroineBookSeatName), b = S.FindSeat(S.PlayerBookSeatName);
            Assert.Greater(Vector3.Dot(a.Facing, b.Facing), 0.99f, "兩張扶手椅並排、面向同一邊");
            Assert.That(Flat(a.SitPosition - b.SitPosition).magnitude, Is.InRange(1.0f, 1.4f), "中間放得下一張小邊桌");
            // 其他座位都不在 heroine_* 1.2 公尺內（背景人物照樣會坐）
            foreach (S.Seat seat in S.Seats.Where(s => s.Name == "座位"))
                foreach (Vector3 spawn in new[] { S.HeroineStartSpot, S.HeroineBooksSpot })
                    Assert.GreaterOrEqual(Flat(seat.SitPosition - spawn).magnitude, PassengerCrowd.HeroineClearance, $"座位 {seat.Center} 離 heroine 的出生點太近");
        }

        // ---- 出生點、「離開」 ----

        [Test]
        public void Start_IsOneMeterInsideTheEscalatorOpening_AndHeroineStartIsBesideIt()
        {
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-5f, "start 在南牆（電扶梯口）往裡 1.0 公尺");
            Assert.That(S.StartSpot.x, Is.InRange(-S.EscalatorOpeningHalfWidth, S.EscalatorOpeningHalfWidth));
            Assert.AreEqual(0f, S.StartYaw, "面向樓層（背對電扶梯）");
            Assert.IsTrue(Walkable.Contains(S.StartSpot));
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-5f, "「離開」在 start 正後方 1.0 公尺（電扶梯口的乘降板）");
            Assert.AreEqual(1.2f, exit.y, 1e-5f);
            Assert.LessOrEqual(exit.x + S.ExitSize.x / 2f, S.EscalatorOpeningHalfWidth, "「離開」的寬度在電扶梯口的開口裡");
            Assert.GreaterOrEqual(S.EntryWallMargin, S.ExitSize.z / 2f + 0.1f, "可走範圍不會讓鏡頭進到「離開」裡面");

            float apart = Flat(S.HeroineStartSpot - S.StartSpot).magnitude;
            Assert.That(apart, Is.InRange(0.7f, 0.9f), "heroine_start 和 start 並肩（VENUE8：0.7–0.9）");
            Assert.AreEqual(S.StartYaw, S.HeroineStartYaw, "面向同一邊");
            Assert.AreEqual(S.StartSpot.z, S.HeroineStartSpot.z, 1e-5f, "並肩：同一排");
            Assert.IsTrue(Walkable.Contains(S.HeroineStartSpot));
            Assert.GreaterOrEqual(apart, CharacterPresence.DefaultKeepOutRadius, "玩家在她的走路範圍外");
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_StaysClearOfEveryFootprint_TheWalls_AndTheEscalatorWell()
        {
            int count = 0;
            for (float x = -S.HalfWidth; x <= S.HalfWidth; x += Grid)
            {
                for (float z = -2f; z <= S.Depth + 1f; z += Grid)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!Walkable.Contains(p)) continue;
                    count++;
                    Assert.That(p.x, Is.InRange(-S.HalfWidth + S.WallMargin - 1e-3f, S.HalfWidth - S.WallMargin + 1e-3f), $"{p} 太靠近東西牆");
                    Assert.That(p.z, Is.InRange(S.EntryWallMargin - 1e-3f, S.Depth - S.WallMargin + 1e-3f), $"{p} 太靠近南北牆（或進了電扶梯井）");
                    foreach (S.Footprint f in S.Furniture)
                        Assert.GreaterOrEqual(f.DistanceTo(p), f.Clearance - 2e-3f, $"{p} 離 {f.Name} 太近");
                    Assert.GreaterOrEqual(S.SweetsBlock.DistanceTo(p), S.FurnitureClearance - 2e-3f, $"{p} 進了甜點櫃（店員走道、後場）");
                    foreach (S.RoundFootprint r in S.RoundFurniture)
                        Assert.GreaterOrEqual(r.DistanceTo(p), S.FurnitureClearance - 2e-3f, $"{p} 離 {r.Name} 太近");
                    Assert.IsFalse(S.SweetsStaffAisle.Contains(new Vector2(p.x, p.z)), $"{p} 在展示櫃後面的店員走道上");
                }
            }
            Assert.Greater(count, 40000, "可走範圍太小");
        }

        [Test]
        public void Furniture_StaysInsideTheFloor_AndDoesNotOverlap()
        {
            S.Footprint[] all = S.Furniture;
            foreach (S.Footprint f in all)
            {
                Assert.GreaterOrEqual(f.XMin, -S.HalfWidth - 1e-4f, f.Name);
                Assert.LessOrEqual(f.XMax, S.HalfWidth + 1e-4f, f.Name);
                Assert.GreaterOrEqual(f.ZMin, -1e-4f, f.Name);
                Assert.LessOrEqual(f.ZMax, S.Depth + 1e-4f, f.Name);
                Assert.Greater(f.Height, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
            }
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    Assert.IsFalse(all[i].Overlaps(all[j]), $"{all[i].Name} 和 {all[j].Name} 重疊");
            foreach (S.RoundFootprint r in S.RoundFurniture)
                foreach (S.Footprint f in all)
                    Assert.GreaterOrEqual(f.DistanceTo(r.Center), r.Radius - 1e-3f, $"{r.Name} 和 {f.Name} 重疊");
        }

        [Test]
        public void MainAisle_IsAtLeast1_8mClearFromTheEscalatorToTheNextShop()
        {
            Assert.GreaterOrEqual(S.MainAisleWidth, 1.8f, "交辦：主走道淨寬至少 1.8 公尺");
            Debug.Log($"百貨的禮品樓層：主走道兩側實心物件之間的淨寬 {S.MainAisleClearWidth:F2} m");
            Assert.GreaterOrEqual(S.MainAisleClearWidth, 1.8f);
            // 主走道正中間 1.8 公尺寬的一條，從電扶梯口到隔壁店的門口都可以走（可走範圍本身離家具 0.15，所以實際的淨寬更寬）
            for (float z = S.EntryWallMargin; z <= S.Depth - S.WallMargin; z += Grid)
                for (float x = -0.9f; x <= 0.9f + 1e-4f; x += Grid)
                    Assert.IsTrue(Walkable.Contains(new Vector3(x, 0f, z)), $"主走道的 ({x:F2}, {z:F2}) 不能走");
        }

        /// <summary>
        /// 其他走道至少 0.9 公尺（LOCATION.md）：可走範圍往內縮 0.30（0.9 − 頭和家具各留的 0.15 × 2）之後，從 start 照樣走得到每個活動點、每個座位站起來的地方、
        /// 每個商品位置的前面——也就是說，去這些地方的路上，兩側實心的東西之間至少 0.9 公尺。
        /// </summary>
        [Test]
        public void EveryDestination_IsReachableThroughAislesAtLeast0_9mWide()
        {
            const float erode = 0.30f;
            System.Func<Vector3, bool> wide = p => Walkable.Contains(p) && Around(p, erode, 12).All(q => Walkable.Contains(q));
            HashSet<(int, int)> reach = Flood(wide, S.StartSpot);
            var targets = new List<(string, Vector3)>();
            foreach (S.Activity a in S.Activities)
            {
                targets.Add((a.Id + " 的玩家", a.Player));
                targets.Add((a.Id + " 的她", a.Heroine));
            }
            foreach (S.Seat seat in S.Seats) targets.Add(($"{seat.Name} 站起來的位置", seat.StandPosition));
            foreach (S.ItemSlot slot in S.ItemSlots) targets.Add((slot.Name + " 的前面", Approach(slot)));
            targets.Add(("收銀檯前", new Vector3(S.CheckoutSpot.x, 0f, S.ServiceCounter.ZMin - 0.45f)));
            foreach ((string name, Vector3 target) in targets)
            {
                bool ok = reach.Any(c => Flat(Point(c) - target).magnitude <= erode + 0.08f);
                Assert.IsTrue(ok, $"{name} {target}：從 start 沒有 0.9 公尺寬的路走得到");
            }
        }

        [Test]
        public void EveryActivity_IsWithin60mWalkFromStart()
        {
            Dictionary<(int, int), float> dist = Distances(p => Walkable.Contains(p), S.StartSpot);
            float far = 0f;
            foreach (S.Activity a in S.Activities)
            {
                foreach (Vector3 stand in new[] { a.Player, a.Heroine })
                {
                    Assert.IsTrue(dist.TryGetValue(Cell(stand), out float d), $"{a.Id}：從 start 走不到 {stand}");
                    Assert.LessOrEqual(d, S.MaxWalkToActivity, $"{a.Id}：路程 {d:F1} m");
                    far = Mathf.Max(far, d);
                }
            }
            Debug.Log($"百貨的禮品樓層：從 start 到最遠的活動點，路程 {far:F1} m");
        }

        // ---- 活動點 ----

        [Test]
        public void Activities_StandOnTheWalkableArea_SideBySide_FacingWhatTheyLookAt_WithALowPhotoCamera()
        {
            foreach (S.Activity a in S.Activities)
            {
                Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(a.Id, "^[a-z0-9_]+$"), a.Id);
                Assert.IsTrue(Walkable.Contains(a.Player), $"{a.Id} 的玩家位置不在可走範圍");
                Assert.IsTrue(Walkable.Contains(a.Heroine), $"{a.Id} 的她的位置不在可走範圍");
                float apart = Flat(a.Player - a.Heroine).magnitude;
                Assert.That(apart, Is.InRange(CharacterPresence.DefaultKeepOutRadius + 0.05f, 1.2f), $"{a.Id}：兩個人相距 {apart:F2}（ActivitySpot 0.5–1.2，而且玩家在她的走路範圍外）");
                foreach ((Vector3 pos, float yaw) in new[] { (a.Player, a.PlayerYaw), (a.Heroine, a.HeroineYaw) })
                {
                    Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    Vector3 toLook = Flat(a.LookTarget - pos);
                    Assert.Greater(Vector3.Dot(facing, toLook.normalized), 0.7f, $"{a.Id}：{pos} 面向看的東西（45 度以內）");
                    foreach (S.Footprint f in S.Furniture) Assert.GreaterOrEqual(f.DistanceTo(pos), 0.25f, $"{a.Id}：{pos} 太靠近 {f.Name}");
                    foreach (S.RoundFootprint r in S.RoundFurniture) Assert.GreaterOrEqual(r.DistanceTo(pos), 0.25f, $"{a.Id}：{pos} 太靠近 {r.Name}");
                }
                Assert.GreaterOrEqual(a.PhotoCamera.y, ActivitySpot.MinPhotoCameraHeight, $"{a.Id} 的拍照鏡頭離地至少 1.2");
                Vector3 aim = new Vector3(a.Heroine.x, 1.25f, a.Heroine.z) - a.PhotoCamera;
                float pitchUp = Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg;
                Assert.LessOrEqual(pitchUp, 10f, $"{a.Id} 的拍照鏡頭往上仰 {pitchUp:F0} 度");
                Assert.That(aim.magnitude, Is.InRange(0.8f, 3.5f), $"{a.Id}：拍照鏡頭離她 {aim.magnitude:F2} m（拍得到上半身和背後的景）");
            }
            // 每個活動點，她的臉附近都有一盞專門的燈（book_corner：書架的暖光；sweets_counter：展示櫃的光）
            Assert.Less(Vector3.Distance(S.BookFaceLightPosition, new Vector3(S.BookActivity.Heroine.x, 1.5f, S.BookActivity.Heroine.z)), 1.0f);
            Assert.Less(Vector3.Distance(S.ShowcaseFaceLightPosition, new Vector3(S.SweetsActivity.Heroine.x, 1.5f, S.SweetsActivity.Heroine.z)), 1.0f);
        }

        // ---- 商品位置 ----

        [Test]
        public void ItemSlots_Are24_In12_5_7_AtReachableHeights_WithClearFronts()
        {
            Assert.AreEqual(24, S.ItemSlots.Length);
            Assert.AreEqual(12, S.ItemSlots.Count(s => s.Zone == S.Zone.Gift), "禮品區 12");
            Assert.AreEqual(5, S.ItemSlots.Count(s => s.Zone == S.Zone.Books), "書店角 5");
            Assert.AreEqual(7, S.ItemSlots.Count(s => s.Zone == S.Zone.Sweets), "甜點櫃 7");
            CollectionAssert.AreEqual(Enumerable.Range(1, 24).Select(S.ItemSlotName).ToArray(), S.ItemSlots.Select(s => s.Name).ToArray());
            foreach (S.ItemSlot slot in S.ItemSlots)
            {
                Assert.That(slot.Position.y, Is.InRange(0.7f, 1.5f), $"{slot.Name} 的高度（交辦 0.7–1.5）");
                Assert.AreEqual(0f, slot.Forward.y, 1e-6f, slot.Name);
                Assert.IsFalse(Walkable.Contains(slot.Position), $"{slot.Name} 放在家具上，不在走路的地方");
                Vector3 approach = Approach(slot);
                Assert.IsTrue(Walkable.Contains(approach), $"{slot.Name} 前面 {approach} 站得到");
                Assert.LessOrEqual(Flat(approach - slot.Position).magnitude, 0.9f, $"{slot.Name} 伸手拿得到");
                // 區：照位置
                switch (slot.Zone)
                {
                    case S.Zone.Gift: Assert.Less(slot.Position.x, -S.MainAisleHalfWidth, slot.Name); break;
                    case S.Zone.Books: Assert.Greater(slot.Position.z, S.CrossAisleNorthZ, slot.Name); break;
                    default: Assert.Less(slot.Position.z, S.CrossAisleSouthZ, slot.Name); break;
                }
                foreach (S.ItemSlot other in S.ItemSlots)
                    if (other.Name != slot.Name)
                        Assert.Greater(Vector3.Distance(other.Position, slot.Position), 2f * S.ItemSlotClearRadius, $"{slot.Name} 和 {other.Name} 太近");
            }
        }

        // ---- 背景人物 ----

        [Test]
        public void PassengerSpots_AreWalkable_AwayFromActivitiesAndSlots_AndGiveAboutEightPeopleWhenSome()
        {
            Assert.GreaterOrEqual(S.PassengerSpots.Length, 24);
            foreach ((Vector3 p, float yaw, string what) in S.PassengerSpots)
            {
                string label = $"站著的人 {p}（{what}）";
                Assert.IsTrue(Walkable.Contains(p), label + " 不在可走範圍");
                Assert.Greater(Mathf.Abs(p.x), 0.9f, label + " 站在主走道的正中間");
                foreach (S.Activity a in S.Activities)
                    foreach (Vector3 stand in new[] { a.Player, a.Heroine })
                        Assert.GreaterOrEqual(Flat(p - stand).magnitude, 0.8f, $"{label} 擋到 {a.Id}");
                foreach (S.ItemSlot slot in S.ItemSlots)
                    Assert.GreaterOrEqual(Flat(p - slot.Position).magnitude, 0.75f, $"{label} 擋在 {slot.Name} 前面");
                Assert.GreaterOrEqual(Flat(p - S.CheckoutSpot).magnitude, 1.0f, label + " 擋在收銀前面");
                foreach ((Vector3 q, float _, string __) in S.PassengerSpots)
                    if (q != p) Assert.GreaterOrEqual(Flat(q - p).magnitude, 0.8f, $"{label} 和 {q} 兩個人站得太近");
            }
            // 乘客系統：站的位置排除 heroine_* 1.2 公尺內、start 0.9 公尺內；「有空位」站 15%、坐 60%
            int usable = S.PassengerSpots.Count(s => Flat(s.position - S.HeroineStartSpot).magnitude >= PassengerCrowd.HeroineClearance
                                                     && Flat(s.position - S.HeroineBooksSpot).magnitude >= PassengerCrowd.HeroineClearance
                                                     && Flat(s.position - S.StartSpot).magnitude >= PassengerCrowd.PlayerStartClearance);
            int seats = S.Seats.Count(s => s.Name == "座位");
            int some = Mathf.RoundToInt(usable * PassengerCrowd.StandFraction(PassengerDensity.Some)) + Mathf.RoundToInt(seats * PassengerCrowd.SeatFraction(PassengerDensity.Some));
            int crowded = Mathf.RoundToInt(usable * PassengerCrowd.StandFraction(PassengerDensity.Crowded)) + Mathf.RoundToInt(seats * PassengerCrowd.SeatFraction(PassengerDensity.Crowded));
            Debug.Log($"百貨的禮品樓層：站的位置 {usable}、座位 {seats}；有空位 {some} 人、擁擠 {crowded} 人");
            Assert.That(some, Is.InRange(8, 12), "交辦：中等（八到十二個）");
        }

        [Test]
        public void PassengersAndSeats_AreNotRightBehindHer_InAnyActivityPhoto()
        {
            // 拍照的鏡頭看出去，她背後 3 公尺以內、離那條視線 15 度以內有人的話，照片裡會有陌生人疊在她身後
            var people = new List<(Vector3 p, string label)>();
            foreach ((Vector3 p, float _, string what) in S.PassengerSpots) people.Add((p, $"站著的人 {p}（{what}）"));
            foreach (S.Seat seat in S.Seats) people.Add((seat.Center, $"{seat.Name} {seat.Center}"));
            foreach (S.Activity a in S.Activities)
            {
                Vector3 toHer = Flat(a.Heroine - a.PhotoCamera);
                foreach ((Vector3 p, string label) in people)
                {
                    Vector3 toThem = Flat(p - a.PhotoCamera);
                    bool beyondHer = Vector3.Dot(toThem, toHer) > toHer.sqrMagnitude;
                    if (!beyondHer || Flat(p - a.Heroine).magnitude > 3f) continue;
                    Assert.GreaterOrEqual(Vector3.Angle(toThem, toHer), 15f, $"{a.Id} 的照片：{label} 在她背後");
                }
            }
        }

        // ---- 電扶梯、牆、燈 ----

        [Test]
        public void Escalator_IsAnS1000At30Degrees_AndItsWellIsOutsideTheWalkableArea()
        {
            Assert.AreEqual(30f, S.EscalatorAngle);
            Assert.AreEqual(1.55f, S.EscalatorWidth, 1e-5f);
            Assert.AreEqual(1.24f, S.EscalatorHandrailSpan, 1e-5f);
            Assert.AreEqual(1.008f, S.EscalatorSkirtSpan, 1e-5f);
            Assert.AreEqual(1.0f, S.EscalatorStepWidth, 1e-5f);
            Assert.AreEqual(0.5f, S.EscalatorSpeed, 1e-5f, "30 m/min");
            Assert.LessOrEqual(S.EscalatorWidth / 2f, S.EscalatorOpeningHalfWidth, "電扶梯放得進開口");
            EscalatorPath path = S.CreateEscalatorPath();
            Assert.AreEqual(S.EscalatorTreadLift, path.HeightAt(S.EscalatorUpperCombZ), 1e-3f, "上端的水平段和樓層的地板齊平");
            Assert.AreEqual(-S.FloorToFloor + S.EscalatorTreadLift, path.HeightAt(S.EscalatorLowerCombZ), 1e-3f, "下端在下一層");
            Assert.Less(S.EscalatorUpperNewelZ + S.EscalatorNewelRadius, 0f, "扶手的半圓不超出南牆的牆面");
            for (float z = S.EscalatorShaftEndZ; z < 0.3f; z += Grid)
                for (float x = -S.EscalatorOpeningHalfWidth; x <= S.EscalatorOpeningHalfWidth; x += Grid)
                    Assert.IsFalse(Walkable.Contains(new Vector3(x, 0f, z)), $"電扶梯口的 ({x:F2}, {z:F2}) 不能走");
        }

        // ---- 小工具 ----

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>商品位置的前面（客人站著伸手的地方）：從商品位置往 forward 走到可走範圍裡的第一個點，再多 0.10。</summary>
        static Vector3 Approach(S.ItemSlot slot)
        {
            Vector3 p = Flat(slot.Position);
            for (float d = 0.05f; d < 1.2f; d += 0.01f)
            {
                Vector3 q = p + slot.Forward * d;
                if (Walkable.Contains(q)) return p + slot.Forward * Mathf.Min(d + 0.10f, 1.2f);
            }
            return p + slot.Forward * 1.2f;
        }

        static IEnumerable<Vector3> Around(Vector3 p, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                yield return p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                yield return p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * 0.5f;
            }
        }

        static (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / Grid), Mathf.RoundToInt(p.z / Grid));
        static Vector3 Point((int x, int z) c) => new Vector3(c.x * Grid, 0f, c.z * Grid);

        static HashSet<(int, int)> Flood(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int, int)>();
            (int, int) first = Cell(start);
            Assert.IsTrue(canStand(Point(first)), $"起點 {start} 附近的格點不能站");
            visited.Add(first);
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                (int x, int z) = queue.Dequeue();
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (x + dx, z + dz);
                    if (visited.Contains(next) || !canStand(Point(next))) continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            return visited;
        }

        /// <summary>從 start 沿著格點走（八個方向，斜的算 √2 格）到每一格的路程（公尺）。</summary>
        static Dictionary<(int, int), float> Distances(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var dist = new Dictionary<(int, int), float>();
            var open = new SortedSet<(float, int, int)>();
            (int sx, int sz) = Cell(start);
            dist[(sx, sz)] = 0f;
            open.Add((0f, sx, sz));
            (int, int, float)[] steps =
            {
                (1, 0, Grid), (-1, 0, Grid), (0, 1, Grid), (0, -1, Grid),
                (1, 1, Grid * 1.4142f), (1, -1, Grid * 1.4142f), (-1, 1, Grid * 1.4142f), (-1, -1, Grid * 1.4142f),
            };
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (d > dist[(x, z)] + 1e-6f) continue;
                foreach ((int dx, int dz, float len) in steps)
                {
                    (int, int) next = (x + dx, z + dz);
                    if (!canStand(Point(next))) continue;
                    float nd = d + len;
                    if (dist.TryGetValue(next, out float old) && old <= nd) continue;
                    dist[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            return dist;
        }
    }
}
