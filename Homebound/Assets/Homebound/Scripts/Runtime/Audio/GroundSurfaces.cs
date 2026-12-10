using UnityEngine;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Audio
{
    /// <summary>腳下的地面（腳步聲用哪一組）。</summary>
    public enum GroundSurface
    {
        /// <summary>硬的磁磚、水泥（月台、車站、玄關）。</summary>
        Hard,
        /// <summary>電車的地板（塑膠地墊）。</summary>
        TrainFloor,
        /// <summary>木地板（咖啡廳、餐廳、他的住處的木質地板）。</summary>
        Wood,
        /// <summary>地毯（電影院、水族館的展示廳）。</summary>
        Carpet,
        /// <summary>柏油、人行道（街道）。</summary>
        Asphalt,
        /// <summary>公園的步道（細碎石）。</summary>
        Gravel,
        /// <summary>電梯（鋼板上的塑膠地磚）。</summary>
        Elevator,
        /// <summary>木棧道（海邊的步道、展望台、入口的小路；山頂的觀景台）：硬木床板架在根太上，底下是空的。第四輪（2026-12-10）。</summary>
        Boardwalk,
        /// <summary>乾的沙（海邊西端的沙地）。</summary>
        Sand,
        /// <summary>土和落葉（山上的步道）。</summary>
        Leaves,
    }

    /// <summary>
    /// 地點 → 地面的對照（聲音第三輪，2026-12-10）。放在聲音這邊、用地點的 id（地點的程式不用改）；地點的 id 用各地點自己的常數。
    /// 地點裡有明顯不一樣的地面時（他的住處的玄關是磁磚、房間是木質地板），用那個地點的 Spec 常數分區（只讀）。
    /// 不認得的地點用硬地板（第一版的腳步一直是硬地板）。
    /// </summary>
    public static class GroundSurfaces
    {
        /// <summary>機廠的車廂、受困的電梯：地點的程式裡沒有常數（Music.PlaylistFor 也是直接寫字串），這裡集中寫一次。</summary>
        public const string DepotCarId = "depot_car";
        public const string ElevatorStuckId = "apartment_elevator_stuck";
        /// <summary>第八批的新去處的地點 id：遊樂園、電玩場所的地點程式已經進來了，用它們的 Spec；山上的步道還在做，先寫字串（進來之後和 HillTrailSpec.LocationId 是同一個字串）。</summary>
        public const string AmusementParkId = AmusementParkSpec.LocationId;
        public const string ArcadeId = ArcadeSpec.LocationId;
        public const string HillTrailId = "hill_trail";

        /// <summary>這個地點（大部分的地方）的地面。</summary>
        public static GroundSurface ForLocation(string locationId)
        {
            switch (locationId)
            {
                case CommuteLoop.PlatformId: return GroundSurface.Hard;
                case CommuteLoop.CarId:
                case DepotCarId:
                    return GroundSurface.TrainFloor;
                case CommuteLoop.StreetId: return GroundSurface.Asphalt;
                case CommuteLoop.ElevatorId:
                case ElevatorStuckId:
                    return GroundSurface.Elevator;
                case CommuteLoop.RoomId: return GroundSurface.Wood;
                case CafeSpec.LocationId:
                case RestaurantSpec.LocationId:
                    return GroundSurface.Wood;
                case CinemaSpec.LocationId:
                case AquariumSpec.LocationId:
                    return GroundSurface.Carpet;
                case ParkSpec.LocationId: return GroundSurface.Gravel;
                // 第八批的新去處（聲音第四輪重新訂）：海邊大部分是木棧道（沙地另外分）、百貨的地磚（書店角另外分）、
                // 遊樂園廣場的連鎖磚（室外的硬地、有砂粒：和人行道同一組）、電玩場所的地毯、山上的土和落葉（觀景台另外分）
                case BeachSpec.LocationId: return GroundSurface.Boardwalk;
                case DepartmentStoreSpec.LocationId: return GroundSurface.Hard;
                case AmusementParkSpec.LocationId: return GroundSurface.Asphalt;
                case ArcadeSpec.LocationId: return GroundSurface.Carpet;
                case HillTrailId: return GroundSurface.Leaves;
                default: return GroundSurface.Hard;
            }
        }

        /// <summary>
        /// 這個地點裡、這個位置（地點的區域座標）的地面：
        /// <list type="bullet">
        /// <item>他的住處的玄關（<see cref="HisRoomSpec.FlooringStartZ"/> 以前）是磁磚。</item>
        /// <item>海邊：步道、展望台、入口的小路是木棧道；西端的沙地是沙（BeachSpec 的步道、展望台、入口小路的範圍以外）。</item>
        /// <item>百貨：書店角是橡木地板（<see cref="VenueZones.InBookCorner"/>），其他是地磚、石材。</item>
        /// <item>遊樂園：摩天輪的車廂裡（車廂的佈景）是金屬地板上的橡膠墊——和電車的地板同一組。</item>
        /// </list>
        /// 山上的步道的觀景台、涼亭要看活動點的位置：用 <see cref="At(LocationRoot, Vector3)"/>。
        /// </summary>
        public static GroundSurface At(string locationId, Vector3 localPosition)
        {
            if (locationId == CommuteLoop.RoomId && localPosition.z < HisRoomSpec.FlooringStartZ) return GroundSurface.Hard;
            if (locationId == BeachSpec.LocationId && !OnBeachBoards(localPosition)) return GroundSurface.Sand;
            if (locationId == DepartmentStoreSpec.LocationId && VenueZones.InBookCorner(localPosition)) return GroundSurface.Wood;
            if (locationId == AmusementParkSpec.LocationId && VenueZones.InGondola(localPosition)) return GroundSurface.TrainFloor;
            return ForLocation(locationId);
        }

        /// <summary>
        /// 地點裡、這個位置（世界座標）的地面：<see cref="At(string, Vector3)"/>，再加上要看活動點位置的區域——山上的步道的觀景台是木板（木棧道那一組）、
        /// 涼亭的地面是水泥（磁磚、水泥那一組）。
        /// </summary>
        public static GroundSurface At(LocationRoot location, Vector3 world)
        {
            if (location == null) return GroundSurface.Hard;
            if (location.Id == HillTrailId)
            {
                string zone = VenueZones.ZoneAt(location, world);
                if (zone == VenueZones.Lookout) return GroundSurface.Boardwalk;
                if (zone == VenueZones.Pavilion) return GroundSurface.Hard;
            }
            return At(location.Id, location.transform.InverseTransformPoint(world));
        }

        /// <summary>海邊：這個位置是不是在木板上（步道、往海那一側伸出去的展望台、從松林進來的小路）。</summary>
        static bool OnBeachBoards(Vector3 p)
        {
            bool promenade = p.x >= BeachSpec.PromenadeWestX && p.x <= BeachSpec.PromenadeEastX && p.z >= BeachSpec.PromenadeLandZ - BeachSpec.AlcoveDepth && p.z <= BeachSpec.PromenadeSeaZ;
            bool lookout = p.x >= BeachSpec.LookoutXMin && p.x <= BeachSpec.LookoutXMax && p.z > BeachSpec.PromenadeSeaZ && p.z <= BeachSpec.LookoutSeaZ;
            bool entry = Mathf.Abs(p.x) <= BeachSpec.EntryHalfWidth && p.z < BeachSpec.PromenadeLandZ && p.z >= BeachSpec.EntryFarZ;
            return promenade || lookout || entry;
        }

        /// <summary>這一種地面的腳步聲的 id。</summary>
        public static string StepSound(GroundSurface surface) => Sounds.Steps[(int)surface];

        /// <summary>給人看的名稱。</summary>
        public static string Name(GroundSurface surface)
        {
            switch (surface)
            {
                case GroundSurface.TrainFloor: return "電車的地板";
                case GroundSurface.Wood: return "木地板";
                case GroundSurface.Carpet: return "地毯";
                case GroundSurface.Asphalt: return "柏油、人行道";
                case GroundSurface.Gravel: return "碎石步道";
                case GroundSurface.Elevator: return "電梯";
                case GroundSurface.Boardwalk: return "木棧道";
                case GroundSurface.Sand: return "沙";
                case GroundSurface.Leaves: return "土和落葉";
                default: return "磁磚、水泥";
            }
        }

        /// <summary>坐下、站起來的聲音用哪一種座位：軟的（電車的長椅、電影院、沙發）或硬的（木椅、長凳）。</summary>
        public static bool SoftSeats(string locationId)
        {
            switch (locationId)
            {
                case CommuteLoop.CarId:
                case DepotCarId:
                case CinemaSpec.LocationId:
                case CommuteLoop.RoomId:
                // 第四輪：百貨書店角的扶手椅和長椅（有坐墊）、電玩場所的布面方凳（遊樂園、海邊的長椅是木頭的：硬的）
                case DepartmentStoreSpec.LocationId:
                case ArcadeSpec.LocationId:
                    return true;
                default:
                    return false;
            }
        }
    }
}
