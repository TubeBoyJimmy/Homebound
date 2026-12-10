using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的活動點（第八批第三波，flow）：第二件事「沿著池子散步」（venues.json 的 <c>stroll</c>）。坐下的那一件（<c>bench</c>）照舊是約會的長椅，不放活動點。
    /// 散步的終點在池子對岸的園路（北側）：兩個人並肩站著、面向池子（南），看對面公寓的窗戶倒映在水面上——
    /// Act_park_stroll 的台詞（「走到池子的另一邊，她停下來，回頭看了一眼你們走過來的路」）就是這個位置。
    /// 位置都在可走範圍裡（對岸園路：z 31.0–32.8），離「對岸的路燈下」站著的人 3.9 公尺以上、離對岸的長椅 3 公尺以上，不擋動線。
    /// </summary>
    public static class ParkActivitySpots
    {
        public const string StrollId = "stroll";
        public const string StrollName = "沿著池子散步";
        /// <summary>你站的位置、她站的位置（並肩，相距 0.8 公尺）、面向（180 = 南，看著池子）。</summary>
        public static readonly Vector3 StrollPlayer = new Vector3(-1.6f, 0f, 31.6f);
        public static readonly Vector3 StrollHeroine = new Vector3(-0.8f, 0f, 31.6f);
        public const float StrollYaw = 180f;
        /// <summary>兩個人看的東西：池子中間偏北的水面（倒影）。</summary>
        public static readonly Vector3 StrollLook = new Vector3(-1.2f, 0.2f, 25.5f);
        /// <summary>拍照的鏡頭：池子北緣的草地上、她的斜前方，離地 1.45 公尺（鏡頭往下看著她，背後是對岸的樹和園路的燈）。</summary>
        public static readonly Vector3 StrollPhoto = new Vector3(0.4f, 1.45f, 29.9f);

        /// <summary>在公園裡放活動點（建造器最後呼叫；只放活動點，不改格局、不改座位）。</summary>
        public static void Build(Transform root)
        {
            ActivitySpot.Create(root, StrollId, StrollName, StrollPlayer, StrollYaw, StrollHeroine, StrollYaw, StrollLook, StrollPhoto);
        }
    }
}
