using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 地點裡的小區域（聲音第四輪，2026-12-10）：空間感、外面的聲音、腳下的地面會跟著變的地方。全部用地點自己的 Spec 常數（只讀）、
    /// 或活動點（<see cref="ActivitySpot"/>，id 是合約）的位置算，不改地點的程式。
    /// <list type="bullet">
    /// <item><see cref="Gondola"/>：遊樂園的摩天輪車廂（車廂的佈景離廣場 4 公里：鏡頭在 <c>AmusementParkSpec.GondolaSetOrigin</c> 的 <c>GondolaViewRadius</c> 公尺內，和 AmusementParkRide 判斷「坐上去」的條件一樣）。</item>
    /// <item><see cref="PhotoBooth"/>：電玩場所的拍貼機的隔間（兩台的拍照空間：背景板到鏡頭那一面、兩側的牆之間）。</item>
    /// <item><see cref="BookCorner"/>：百貨的書店角（橡木地板的那一塊：主走道的東邊、橫向走道的北邊）。</item>
    /// <item><see cref="Pines"/>：海邊的入口小路（步道往陸地、黑松林中間）。</item>
    /// <item><see cref="Lookout"/>、<see cref="Pavilion"/>：山上的步道的觀景台、涼亭（地點還沒進來：照活動點 lookout、pavilion 的位置，半徑見 <see cref="HillTrailAudio"/>）。</item>
    /// </list>
    /// </summary>
    public static class VenueZones
    {
        public const string Gondola = "gondola";
        public const string PhotoBooth = "photo_booth";
        public const string BookCorner = "book_corner";
        public const string Pines = "pines";
        public const string Lookout = "lookout";
        public const string Pavilion = "pavilion";

        /// <summary>這個位置（世界座標）在地點的哪個小區域（沒有就是 null）。</summary>
        public static string ZoneAt(LocationRoot location, Vector3 world)
        {
            if (location == null) return null;
            Vector3 p = location.transform.InverseTransformPoint(world);
            switch (location.Id)
            {
                case AmusementParkSpec.LocationId:
                    return InGondola(p) ? Gondola : null;
                case ArcadeSpec.LocationId:
                    return InPhotoBooth(p) ? PhotoBooth : null;
                case DepartmentStoreSpec.LocationId:
                    return InBookCorner(p) ? BookCorner : null;
                case BeachSpec.LocationId:
                    return PineDepth(p) > 0f ? Pines : null;
                case GroundSurfaces.HillTrailId:
                    return HillZone(location, world);
                default:
                    return null;
            }
        }

        /// <summary>摩天輪的車廂裡（地點的區域座標）：離車廂的佈景 <c>GondolaViewRadius</c> 公尺內。</summary>
        public static bool InGondola(Vector3 local) => Vector3.Distance(local, AmusementParkSpec.GondolaSetOrigin) < AmusementParkSpec.GondolaViewRadius;

        /// <summary>拍貼機的拍照空間裡（兩台的任何一台；地點的區域座標）。</summary>
        public static bool InPhotoBooth(Vector3 local)
        {
            foreach (ArcadeSpec.BoothSlot b in ArcadeSpec.Booths)
            {
                bool x = local.x >= b.XMin + ArcadeSpec.PhotoSideWall && local.x <= b.XMax - ArcadeSpec.PhotoSideWall;
                bool z = local.z >= b.Origin.z && local.z <= b.CameraFaceZ;
                if (x && z) return true;
            }
            return false;
        }

        /// <summary>書店角（橡木地板）：主走道的東邊、橫向走道的北邊。</summary>
        public static bool InBookCorner(Vector3 local) =>
            local.x >= DepartmentStoreSpec.MainAisleHalfWidth && local.z >= DepartmentStoreSpec.CrossAisleNorthZ && local.z <= DepartmentStoreSpec.Depth;

        /// <summary>海邊：在入口小路上往黑松林裡走了多深（公尺；在步道上是 0）。</summary>
        public static float PineDepth(Vector3 local)
        {
            if (local.z >= BeachSpec.PromenadeLandZ) return 0f;
            if (Mathf.Abs(local.x) > BeachSpec.EntryHalfWidth + 1.5f) return 0f;
            return BeachSpec.PromenadeLandZ - local.z;
        }

        // ---- 山上的步道（地點還在做）：照活動點的位置 ----

        static readonly Dictionary<LocationRoot, (Transform lookout, Transform pavilion)> _hillSpots = new Dictionary<LocationRoot, (Transform, Transform)>();
        static readonly Dictionary<LocationRoot, float> _hillRetryAt = new Dictionary<LocationRoot, float>();

        /// <summary>觀景台、涼亭的活動點沒找齊時，隔多久（秒）再找一次：活動點晚一點才建好也接得上，又不會每一幀都翻整個地點。</summary>
        public const float HillSpotRetrySeconds = 1f;

        /// <summary>山上的步道的觀景台、涼亭的位置（活動點的玩家站的地方；找不到是 null）。兩個都找到之後就記住；沒找齊時每 <see cref="HillSpotRetrySeconds"/> 秒再找一次。</summary>
        public static (Transform lookout, Transform pavilion) HillSpots(LocationRoot location)
        {
            if (location == null) return (null, null);
            if (_hillSpots.TryGetValue(location, out var cached)) return cached;
            if (_hillRetryAt.TryGetValue(location, out float retry) && Time.realtimeSinceStartup < retry) return _hillPartial.TryGetValue(location, out var part) ? part : (null, null);
            // 地點換掉的會留著已經刪掉的 key：順便清（只在真的去找的時候，不是每一幀）
            var dead = new List<LocationRoot>();
            foreach (LocationRoot k in _hillSpots.Keys) if (k == null) dead.Add(k);
            foreach (LocationRoot k in _hillRetryAt.Keys) if (k == null) dead.Add(k);
            foreach (LocationRoot k in dead) { _hillSpots.Remove(k); _hillRetryAt.Remove(k); _hillPartial.Remove(k); }
            ActivitySpot look = ActivitySpot.Find(location.transform, HillTrailAudio.LookoutActivityId);
            ActivitySpot pav = ActivitySpot.Find(location.transform, HillTrailAudio.PavilionActivityId);
            var found = (look != null ? (look.PlayerStand != null ? look.PlayerStand : look.transform) : null,
                         pav != null ? (pav.PlayerStand != null ? pav.PlayerStand : pav.transform) : null);
            if (found.Item1 != null && found.Item2 != null)
            {
                _hillSpots[location] = found;
                _hillRetryAt.Remove(location);
                _hillPartial.Remove(location);
            }
            else
            {
                _hillRetryAt[location] = Time.realtimeSinceStartup + HillSpotRetrySeconds;
                _hillPartial[location] = found;
            }
            return found;
        }

        static readonly Dictionary<LocationRoot, (Transform lookout, Transform pavilion)> _hillPartial = new Dictionary<LocationRoot, (Transform, Transform)>();

        /// <summary>忘掉這個地點找過的活動點（進到地點時、測試用）：下一次重新找。</summary>
        public static void ForgetHillSpots(LocationRoot location)
        {
            if (location == null) return;
            _hillSpots.Remove(location);
            _hillRetryAt.Remove(location);
            _hillPartial.Remove(location);
        }

        static string HillZone(LocationRoot location, Vector3 world)
        {
            // 真的山上的步道（2026-12-10 地點合併進來之後接上）：觀景台的木造平台、涼亭的屋頂下照它的 Spec 的長方形算
            // （地點的本地座標）。原本是「離活動點幾公尺的圓」：平台 8 × 5.5 公尺，活動點在欄杆邊，平台的另一頭會落在圓外。
            if (IsBuiltHill(location))
            {
                Vector3 p = location.transform.InverseTransformPoint(world);
                if (Mathf.Abs(p.x) <= HillTrailSpec.DeckHalfWidth && p.z >= HillTrailSpec.DeckZMin && p.z <= HillTrailSpec.DeckZMax) return Lookout;
                if (p.x >= HillTrailSpec.PavilionXMin && p.x <= HillTrailSpec.PavilionXMax && p.z >= HillTrailSpec.PavilionZMin && p.z <= HillTrailSpec.PavilionZMax) return Pavilion;
                return null;
            }
            (Transform lookout, Transform pavilion) = HillSpots(location);
            if (lookout != null && Flat(world - lookout.position) < HillTrailAudio.LookoutRadius) return Lookout;
            if (pavilion != null && Flat(world - pavilion.position) < HillTrailAudio.PavilionRadius) return Pavilion;
            return null;
        }

        static readonly Dictionary<LocationRoot, bool> _builtHill = new Dictionary<LocationRoot, bool>();

        /// <summary>這個地點是不是真的山上的步道（有它的建造元件）；測試用的假地點不是，照活動點找。</summary>
        static bool IsBuiltHill(LocationRoot location)
        {
            if (_builtHill.TryGetValue(location, out bool built)) return built;
            if (_builtHill.Count > 8) _builtHill.Clear();
            built = location.GetComponentInChildren<HillTrailLocation>(true) != null;
            _builtHill[location] = built;
            return built;
        }

        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;
    }

    /// <summary>
    /// 山上的步道（地點 hill_trail，還在做、沒進這一份副本）的聲音參數：地點進來之後，照它的 Spec 調這幾個數字（或改成用它的常數）。
    /// 活動點的 id（trail、lookout、pavilion）是 STORY-DATA 的合約，所以觀景台、涼亭的位置現在就用活動點找。
    /// </summary>
    public static class HillTrailAudio
    {
        public const string LookoutActivityId = "lookout";
        public const string PavilionActivityId = "pavilion";
        /// <summary>離觀景台的活動點（玩家站的位置）幾公尺內算「在觀景台上」（空間感、地面換成木板）。觀景台是木造平台：約 6 × 4 公尺（推估）→ 半徑 4.5。</summary>
        public const float LookoutRadius = 4.5f;
        /// <summary>離觀景台幾公尺開始聽到觀景台的風和遠處的城市（交叉淡接：這個距離 → <see cref="LookoutRadius"/>）。</summary>
        public const float LookoutBlendStart = 14f;
        /// <summary>涼亭（屋頂下）：離活動點幾公尺內（約 4 × 4 公尺的亭子 → 半徑 2.5）。</summary>
        public const float PavilionRadius = 2.5f;
    }
}
