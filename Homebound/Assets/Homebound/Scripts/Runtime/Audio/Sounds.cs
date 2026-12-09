namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 聲音的 id（聲音表 <see cref="SoundBank"/> 裡每一筆的 id、Generated 資料夾裡的檔名）。程式裡一律用這裡的常數，不要散落字串。
    /// 第一批（DESIGN.md §5 M5 第七批）：通勤和介面。檔案由 Editor 的產生器（Homebound.Editor.Audio.SoundBuilder）合成。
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
        /// <summary>開關門的提示音（叮—咚×2，約 1.6 秒；月台上 3D、車內 2D）。</summary>
        public const string DoorChime = "door_chime";
        /// <summary>門打開（3D）。</summary>
        public const string DoorOpen = "door_open";
        /// <summary>門關上（3D）。</summary>
        public const string DoorClose = "door_close";
        /// <summary>快到站的車內提示音（單音兩下，2D）。</summary>
        public const string CarArrival = "car_arrival";
        /// <summary>硬地板的腳步（8 個變化：0、2、4、6 是左腳，1、3、5、7 是右腳；2D。FootstepAudio 左右輪流）。</summary>
        public const string StepHard = "step_hard";
        /// <summary>對話前進（2D）。</summary>
        public const string UiAdvance = "ui_advance";
        /// <summary>選項確認（2D）。</summary>
        public const string UiChoice = "ui_choice";
        /// <summary>手機收到訊息（2D）。</summary>
        public const string PhoneMessage = "phone_message";

        /// <summary>全部的 id（聲音表的檢查、測試用：每一個都要在聲音表裡、都要有檔）。</summary>
        public static readonly string[] All =
        {
            AmbTrainRun, AmbTrainIdle, AmbPlatform, TrainRoll, TrainBrake, TrainDepart,
            DoorChime, DoorOpen, DoorClose, CarArrival, StepHard, UiAdvance, UiChoice, PhoneMessage,
        };
    }
}
