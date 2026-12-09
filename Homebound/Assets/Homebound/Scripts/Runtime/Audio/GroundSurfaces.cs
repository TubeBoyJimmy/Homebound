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
                default: return GroundSurface.Hard;
            }
        }

        /// <summary>
        /// 這個地點裡、這個位置（地點的區域座標）的地面：他的住處的玄關（<see cref="HisRoomSpec.FlooringStartZ"/> 以前）是磁磚，其他照 <see cref="ForLocation"/>。
        /// </summary>
        public static GroundSurface At(string locationId, Vector3 localPosition)
        {
            if (locationId == CommuteLoop.RoomId && localPosition.z < HisRoomSpec.FlooringStartZ) return GroundSurface.Hard;
            return ForLocation(locationId);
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
                    return true;
                default:
                    return false;
            }
        }
    }
}
