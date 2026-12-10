using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園（地點 <c>park</c>，Public，有背景人物）：住家站附近、住宅區裡的小公園（街區公園），永遠是晚上。
    /// 兩個主角下班後來這裡，並肩坐在池邊的長椅上聊天。全部在執行時用程式產生，尺寸與配置見 <see cref="ParkSpec"/>：
    /// <list type="bullet">
    /// <item>地面（<see cref="ParkGround"/>）：園路和廣場的鋪面、草地、緣石。</item>
    /// <item>水池（<see cref="ParkPond"/>）：暗的水面（反射探針的倒影和漣漪）、花崗岩的池緣石、四周的草地和景石、靠園路那一側的擬木柵。</item>
    /// <item>植栽（<see cref="ParkPlanting"/>）：生垣、闊葉樹、池邊的松樹、灌木。</item>
    /// <item>家具（<see cref="ParkFurniture"/>）：四張長椅（11 個座位；約會的那一張是 2 人座）、飲水台、告示牌（只有色塊）、門柱、車止め。</item>
    /// <item>自動販賣機（<see cref="ParkVending"/>）：三個按鈕、取物口的 vending_slot、回收箱。</item>
    /// <item>外面（<see cref="ParkSurroundings"/>）：入口外的道路、對面的住宅、電線桿和防犯燈、鄰居的住宅和公寓、遠景。</item>
    /// <item>燈光（<see cref="ParkLighting"/>）：七盞公園燈（會投影子的只有兩盞）、月光、夜霧、夜空、反射探針、後製。</item>
    /// </list>
    /// 內容規則：沒有任何文字、標誌、品牌；沒有兒童遊樂設施；沒有酒；沒有人像、監視器、鏡子。
    /// 出生點：<c>start</c>（入口內側）、<c>heroine_bench</c>（約會的長椅前面）。背景人物站的位置：販賣機旁、池邊的護欄旁、對岸的路燈下。
    /// 建出來的貼圖、材質、網格在地點刪掉時一起刪掉（<see cref="OnDestroy"/>）。
    /// </summary>
    public sealed class ParkLocation : LocationBuilder
    {
        public const string ParkGroupName = "Park";

        [SerializeField] int seed = 20261209;

        readonly List<Object> _generated = new List<Object>();

        /// <summary>上次 <see cref="Build"/> 花的時間（毫秒）。</summary>
        public float LastBuildMilliseconds { get; private set; }
        /// <summary>自動販賣機的三個按鈕（順序同 <see cref="ParkSpec.VendingButtonNames"/>）。</summary>
        public IReadOnlyList<PressButton> VendingButtons { get; private set; } = new PressButton[0];
        /// <summary>取物口開口中央的空 Transform（<see cref="ParkSpec.VendingSlotName"/>）。</summary>
        public Transform VendingSlot { get; private set; }
        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights { get; private set; } = new Light[0];
        /// <summary>這個地點自己產生的材質、貼圖、網格（測試用：地點刪掉之後都要不在）。</summary>
        public IReadOnlyList<Object> GeneratedAssets => _generated;

        public void Configure(int parkSeed)
        {
            seed = parkSeed;
        }

        public override void Build(LocationRoot root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // 第八批 W4-F：現在是一天裡的哪一段（沒有時鐘時是晚上）；白天的樣子由 ParkDaylight 換，晚上照原本的做法建
            DayPhase phase = SceneTime.Current;
            Transform park = ParkContext.Group(root.transform, ParkGroupName);
            var c = new ParkContext(park, ParkMaterials.Create(seed, _generated), seed, _generated);

            ParkGround.Build(c);
            ParkPond.Build(c);
            ParkPlanting.Build(c);
            ParkFurniture.Build(c);
            ParkVending.Result vending = ParkVending.Build(c);
            ParkSurroundings.Build(c);
            ParkLighting.BuildLamps(c);
            c.FlushMeshes();
            ParkLighting.BuildEnvironment(c);
            VendingButtons = vending.Buttons;
            VendingSlot = vending.Slot;
            RealtimeLights = c.RealtimeLights;

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = HomeStreetLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineBenchSpawnId, S.HeroineBenchSpot, S.HeroineBenchYaw);
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots)
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 第八批 W4-F：白天的公園人多一點（多幾個站著的位置；晚上照舊三個）
            if (ParkDaylight.LookFor(phase) == ParkDaylight.Look.Day)
                foreach ((Vector3 position, float yaw, string _) in S.DaytimePassengerSpots)
                    root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 第八批第三波：約會的第二件事（沿著池子散步）的活動點
            ParkActivitySpots.Build(root.transform);
            // 第八批 W4-F：白天換成白天的樣子（太陽、天空、燈關掉）；之後時鐘變了也在原地跟著換
            root.gameObject.AddComponent<ParkDaylight>().Init(root, c, phase);

            // 反射探針最後才拍（要等所有東西都建好）
            ParkLighting.RenderProbe(c);
            LastBuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
        }

        void OnDestroy()
        {
            foreach (Object o in _generated)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o);
                else DestroyImmediate(o);
            }
            _generated.Clear();
        }
    }
}
