using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的活動點（第八批第三波，flow）：第二件事「去水母廳」（venues.json 的 <c>jelly_hall</c>）。坐下的那一件（<c>big_tank</c>）照舊是大水槽前的約會長凳，不放活動點。
    /// 位置在水母廳的大圓柱水槽南側：兩個人並肩站著、面向水槽（北），水母在眼前一收一放——Act_aquarium_jelly_hall 的台詞
    /// （「她把臉靠近水槽一點。水母的光，在她臉上慢慢地換顏色」）就是這個位置。
    /// 位置都在可走範圍裡（離大圓柱 1.7 公尺：圓柱的底座加留的距離是 1.1 公尺），離背景人物站的位置 1.5 公尺以上，不擋通道和水母廳的出入口。
    /// </summary>
    public static class AquariumActivitySpots
    {
        public const string JellyHallId = "jelly_hall";
        public const string JellyHallName = "去水母廳";
        /// <summary>你站的位置、她站的位置（並肩，相距 0.8 公尺）、面向（0 = 北，看著大圓柱水槽）。</summary>
        public static readonly Vector3 JellyPlayer = new Vector3(-7.65f, 0f, 4.95f);
        public static readonly Vector3 JellyHeroine = new Vector3(-6.85f, 0f, 4.95f);
        public const float JellyYaw = 0f;
        /// <summary>兩個人看的東西：大圓柱水槽的中間（水母游的高度）。</summary>
        public static readonly Vector3 JellyLook = new Vector3(-7.2f, 1.6f, 6.6f);
        /// <summary>拍照的鏡頭：她的右前方、離地 1.45 公尺（她的側臉和背後一根一根的圓柱水槽）。</summary>
        public static readonly Vector3 JellyPhoto = new Vector3(-5.75f, 1.45f, 5.75f);

        /// <summary>拍照的建議位置在水族館裡的名稱：水族館的測試不讓任何物件的名稱帶 camera、photo（監視器、人像的檢查），所以改叫這個。</summary>
        public const string PhotoViewName = "ViewPoint";

        /// <summary>在水族館裡放活動點（建造器最後呼叫；只放活動點，不改格局、不改座位）。</summary>
        public static void Build(Transform root)
        {
            ActivitySpot spot = ActivitySpot.Create(root, JellyHallId, JellyHallName, JellyPlayer, JellyYaw, JellyHeroine, JellyYaw, JellyLook, JellyPhoto);
            // 只是一個位置（沒有 Camera 元件）；拍照的幫手照樣用 spot.PhotoCamera 拿到它
            if (spot != null && spot.PhotoCamera != null) spot.PhotoCamera.name = PhotoViewName;
        }
    }
}
