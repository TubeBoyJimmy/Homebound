namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 聲音的 id（聲音表 <see cref="SoundBank"/> 裡每一筆的 id、Generated 資料夾裡的檔名）。程式裡一律用這裡的常數，不要散落字串。
    /// 第一批（DESIGN.md §5 M5 第七批）：通勤和介面。第三輪（2026-12-10）：七種地面的腳步、坐下站起、咖啡廳和餐廳的交談聲、電影院的配樂。
    /// 檔案由 Editor 的產生器（Homebound.Editor.Audio.SoundBuilder）合成。
    /// </summary>
    public static class Sounds
    {
        /// <summary>車廂裡行駛的環境聲（10 秒循環，2D）。</summary>
        public const string AmbTrainRun = "amb_train_run";
        /// <summary>停站時車內的低鳴（8 秒循環，2D）。</summary>
        public const string AmbTrainIdle = "amb_train_idle";
        /// <summary>月台的環境聲（12 秒循環，2D）。</summary>
        public const string AmbPlatform = "amb_platform";
        /// <summary>列車滾過（月台上看到的列車；循環，3D，音量和音高跟著速度）。</summary>
        public const string TrainRoll = "train_roll";
        /// <summary>煞車（約 2.5 秒，3D）。</summary>
        public const string TrainBrake = "train_brake";
        /// <summary>發車的馬達（約 5 秒，3D）。</summary>
        public const string TrainDepart = "train_depart";
        /// <summary>開關門的提示音（叮—咚×2，約 1.6 秒；3D，從門上方的喇叭）。</summary>
        public const string DoorChime = "door_chime";
        /// <summary>門打開（3D）。</summary>
        public const string DoorOpen = "door_open";
        /// <summary>門關上（3D）。</summary>
        public const string DoorClose = "door_close";
        /// <summary>快到站的車內提示音（單音兩下；3D，從頭上的喇叭）。</summary>
        public const string CarArrival = "car_arrival";

        // ---- 腳步（七種地面；每一種 16 個檔：變化編號 % 4 = 0 左腳跟、1 右腳跟、2 前腳掌、3 收腳。3D，在腳的位置）----

        /// <summary>硬的磁磚、水泥（月台、車站）。</summary>
        public const string StepHard = "step_hard";
        /// <summary>電車的地板（塑膠地墊）。</summary>
        public const string StepTrain = "step_train";
        /// <summary>木地板（咖啡廳、餐廳、他的住處）。</summary>
        public const string StepWood = "step_wood";
        /// <summary>地毯（電影院、水族館的展示廳）。</summary>
        public const string StepCarpet = "step_carpet";
        /// <summary>柏油、人行道（街道）。</summary>
        public const string StepAsphalt = "step_asphalt";
        /// <summary>公園的步道（細碎石）。</summary>
        public const string StepGravel = "step_gravel";
        /// <summary>電梯（鋼板上的塑膠地磚）。</summary>
        public const string StepElevator = "step_elevator";

        /// <summary>坐下：衣服和椅子的輕響（8 個檔：變化編號 % 2 = 0 軟的座位、1 硬的椅子。3D，在座位）。</summary>
        public const string SeatSit = "seat_sit";
        /// <summary>站起來（同上）。</summary>
        public const string SeatStand = "seat_stand";

        // ---- 地點的環境聲（2D 的循環；長的不進版本控制）----

        /// <summary>咖啡廳・近的兩桌的交談聲（47 秒）。</summary>
        public const string AmbCafeChatter = "amb_cafe_chatter";
        /// <summary>咖啡廳・遠的三桌（59 秒）：人越多越大。</summary>
        public const string AmbCafeCrowd = "amb_cafe_crowd";
        /// <summary>咖啡廳沒有人時的底噪（空調、冰箱，16 秒）。</summary>
        public const string AmbCafeRoom = "amb_cafe_room";
        /// <summary>餐廳・近的兩桌（53 秒）。</summary>
        public const string AmbRestaurantChatter = "amb_restaurant_chatter";
        /// <summary>餐廳・遠的四桌（61 秒）。</summary>
        public const string AmbRestaurantCrowd = "amb_restaurant_crowd";
        /// <summary>餐廳沒有人時的底噪（抽油煙機、空調，16 秒）。</summary>
        public const string AmbRestaurantRoom = "amb_restaurant_room";
        /// <summary>水族館的展示廳：水循環的低鳴、隔著玻璃的氣泡（20 秒）。</summary>
        public const string AmbAquarium = "amb_aquarium";

        // ---- 電影院的配樂（三種氣氛 × 左右；64 秒的單聲道循環，3D，銀幕後面）----

        public const string AmbCinemaCalmL = "amb_cinema_calm_l";
        public const string AmbCinemaCalmR = "amb_cinema_calm_r";
        public const string AmbCinemaBrightL = "amb_cinema_bright_l";
        public const string AmbCinemaBrightR = "amb_cinema_bright_r";
        public const string AmbCinemaTenseL = "amb_cinema_tense_l";
        public const string AmbCinemaTenseR = "amb_cinema_tense_r";

        /// <summary>對話前進（2D）。</summary>
        public const string UiAdvance = "ui_advance";
        /// <summary>選項確認（2D）。</summary>
        public const string UiChoice = "ui_choice";
        /// <summary>手機收到訊息（2D）。</summary>
        public const string PhoneMessage = "phone_message";

        /// <summary>七種地面的腳步（<see cref="GroundSurfaces"/> 的順序）。</summary>
        public static readonly string[] Steps = { StepHard, StepTrain, StepWood, StepCarpet, StepAsphalt, StepGravel, StepElevator };

        /// <summary>全部的 id（聲音表的檢查、測試用：每一個都要在聲音表裡、都要有檔——不進版本控制的長循環可以還沒產生）。</summary>
        public static readonly string[] All =
        {
            AmbTrainRun, AmbTrainIdle, AmbPlatform, TrainRoll, TrainBrake, TrainDepart,
            DoorChime, DoorOpen, DoorClose, CarArrival,
            StepHard, StepTrain, StepWood, StepCarpet, StepAsphalt, StepGravel, StepElevator, SeatSit, SeatStand,
            AmbCafeChatter, AmbCafeCrowd, AmbCafeRoom, AmbRestaurantChatter, AmbRestaurantCrowd, AmbRestaurantRoom, AmbAquarium,
            AmbCinemaCalmL, AmbCinemaCalmR, AmbCinemaBrightL, AmbCinemaBrightR, AmbCinemaTenseL, AmbCinemaTenseR,
            UiAdvance, UiChoice, PhoneMessage,
        };
    }
}
