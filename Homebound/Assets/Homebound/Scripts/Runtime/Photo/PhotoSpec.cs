using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式的數字（第八批 W3-C）。鏡頭的限制來自內容規則，不能放寬：
    /// <list type="bullet">
    /// <item>R16（公共地點）：鏡頭離地不低於 <see cref="MinCameraHeight"/>、不往上仰超過 <see cref="MaxPitchUpDegrees"/>，
    /// 和地點的活動點（<see cref="ActivitySpot.MinPhotoCameraHeight"/>、<see cref="ActivitySpot.Validate"/>）用同一組數字、同一種量法。</item>
    /// <item>R13（個人空間）：鏡頭和她的距離不小於 <see cref="MinDistance"/>（量的是到她身體中軸的水平距離；鏡頭在 1.2 公尺以上，
    /// 所以到她身上任何一點的直線距離只會更遠），伸出去的手也不能靠鏡頭比 <see cref="BodyClearance"/> 更近。</item>
    /// </list>
    /// 其他是手感和畫面的數字，可以照試玩調。
    /// </summary>
    public static class PhotoSpec
    {
        // ---- R16、R13：鏡頭的限制（不能放寬）----

        /// <summary>鏡頭離地至少這麼高（公尺）：和活動點的拍照位置同一個數字。</summary>
        public const float MinCameraHeight = ActivitySpot.MinPhotoCameraHeight;
        /// <summary>鏡頭離地最高（公尺）：差不多是舉高手機的高度。</summary>
        public const float MaxCameraHeight = 2.2f;
        /// <summary>往上仰最多幾度（量法和 <see cref="ActivitySpot.Validate"/> 一樣：鏡頭正前方的仰角）。</summary>
        public const float MaxPitchUpDegrees = 10f;
        /// <summary>和她的距離至少這麼遠（公尺，到她身體中軸的水平距離）。</summary>
        public const float MinDistance = 0.9f;
        /// <summary>鏡頭到她身體表面（伸出去的手也算）至少留這麼遠（公尺）。</summary>
        public const float BodyClearance = 0.35f;

        // ---- 構圖的範圍（手感）----

        /// <summary>最遠（公尺）。再遠她在畫面裡太小，也容易穿到別的空間。</summary>
        public const float MaxDistance = 5f;
        /// <summary>往下俯最多幾度（不是內容規則，只是不要拍成正上方往下看）。</summary>
        public const float MaxPitchDownDegrees = 55f;
        /// <summary>變焦的範圍（垂直視角，度）。</summary>
        public const float MinFov = 25f;
        public const float MaxFov = 60f;
        public const float DefaultFov = 38f;
        /// <summary>構圖的左右平移最多幾公尺（瞄準的點離開她的中軸多遠）。</summary>
        public const float MaxPan = 0.6f;
        /// <summary>瞄準的高度範圍（離地，公尺）。</summary>
        public const float MinAimHeight = 0.3f;
        public const float MaxAimHeight = 2.0f;
        /// <summary>站著時瞄準她胸口的高度（離地）；坐著時是 <see cref="SeatedAimHeight"/>。</summary>
        public const float StandingAimHeight = 1.3f;
        public const float SeatedAimHeight = 0.95f;
        /// <summary>沒有活動點的建議位置、也沒辦法從你站的地方開始時，第一個構圖的距離和高度。</summary>
        public const float DefaultDistance = 1.9f;
        public const float DefaultHeight = 1.45f;
        /// <summary>從你站的地方開始構圖時，距離收在這個範圍（公尺）。</summary>
        public const float MinStartDistance = 1.5f;
        public const float MaxStartDistance = 3.0f;

        /// <summary>檢查有沒有撞到牆、道具的球的半徑（公尺）：鏡頭本身的大小再加一點。</summary>
        public const float CameraRadius = 0.12f;
        /// <summary>撞到東西時，鏡頭停在離它多遠的地方（公尺）。</summary>
        public const float WallMargin = 0.04f;
        /// <summary>鏡頭和其他人（背景人物）的身體至少留多少（公尺，加在他們走路範圍的半徑上）。</summary>
        public const float OthersClearance = 0.12f;

        // ---- 桌面的手感 ----

        /// <summary>滑鼠左右：每移動一個點，繞多少度（和轉頭一樣乘上設定的靈敏度）。</summary>
        public const float MouseOrbitDegrees = 0.12f;
        /// <summary>滑鼠上下：每移動一個點，鏡頭升降多少公尺。</summary>
        public const float MouseRiseMeters = 0.0025f;
        public const float KeyOrbitDegreesPerSecond = 60f;
        public const float KeyRiseMetersPerSecond = 0.6f;
        public const float KeyDollyMetersPerSecond = 1.2f;
        public const float KeyPanMetersPerSecond = 0.45f;
        public const float KeyZoomDegreesPerSecond = 18f;
        /// <summary>滾輪一格變焦幾度。</summary>
        public const float ScrollZoomDegrees = 2.5f;

        // ---- 照片 ----

        /// <summary>照片的大小（16:9）。</summary>
        public const int Width = 1920;
        public const int Height = 1080;
        /// <summary>縮圖的大小（相簿的縮圖牆、拍完從角落滑出來的小預覽）。</summary>
        public const int ThumbWidth = 320;
        public const int ThumbHeight = 180;
        /// <summary>一次約會最多幾張。</summary>
        public const int MaxPhotosPerDate = 12;
        /// <summary>相簿的縮圖快取最多幾張（每張約 230 KB）。</summary>
        public const int ThumbnailCacheSize = 48;
        /// <summary>相簿每幀最多讀幾張縮圖（讀檔和解碼在主執行緒，一張約 1–2 ms）。</summary>
        public const int ThumbLoadsPerFrame = 2;

        // ---- 她 ----

        /// <summary>在活動點附近（這麼近以內，公尺）就用那個活動點建議的拍照位置和背景。</summary>
        public const float ActivitySearchRadius = 3f;
        /// <summary>她要站到活動點的位置時，你離那裡至少要這麼遠（公尺；不然她不移動，就在原地拍）。</summary>
        public const float PlayerClearanceForSpot = 0.75f;
        /// <summary>換姿勢、進出拍照模式時，姿勢淡入淡出的時間（秒）。</summary>
        public const float PoseBlendSeconds = 0.35f;
        /// <summary>她轉向鏡頭的時間（秒）。</summary>
        public const float TurnSeconds = 0.4f;
        /// <summary>換姿勢時她說一句話的機率（「偶爾說一句」）。</summary>
        public const float LineChance = 0.6f;
        /// <summary>她說的話在畫面上停留幾秒。</summary>
        public const float LineSeconds = 3.5f;

        // ---- 畫面 ----

        /// <summary>進出拍照模式的淡出、淡入（秒）。</summary>
        public const float FadeSeconds = 0.2f;
        /// <summary>快門的白光（秒）。</summary>
        public const float FlashSeconds = 0.28f;
        /// <summary>拍好的小預覽：滑出來、停住、滑回去（秒）。</summary>
        public const float PreviewSlideSeconds = 0.25f;
        public const float PreviewHoldSeconds = 2.2f;
        /// <summary>按下快門時她正在眨眼的話，最多等這麼久（秒）讓她睜開眼睛。</summary>
        public const float BlinkWaitSeconds = 0.25f;
        /// <summary>她主動提議拍照：約會的事件結束之後等幾秒再說（讓你先看一下周圍）。</summary>
        public const float OfferDelaySeconds = 1.5f;
    }
}
