using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式「選模型」（第八批 W1-E，2026-12-10）的開關和數字，全部集中在這裡。
    /// <para>
    /// 這是給使用者本人用的工具：使用者自己選檔、自己看，覺得可以的按「採用」，檔案複製到 <see cref="OutfitsFolderRelative"/>；
    /// 之後 AI 助理只處理那個資料夾裡的東西（使用者自己的模型資料夾裡有不適合給 AI 助理看的檔）。
    /// 程式裡不寫死任何使用者的路徑；工具不上傳、不連網路。
    /// </para>
    /// </summary>
    public static class DevModeSpec
    {
        // ---------------------------------------------------------------- 開關

        /// <summary>
        /// 發行版要不要有這個功能（集中的開關）。現在是 true：使用者還在用它挑服裝。
        /// 正式發行前改成 false：發行版就沒有開發者模式（Editor、開發版照樣有，見 <see cref="Enabled"/>）。
        /// </summary>
        public const bool EnabledInReleaseBuilds = true;

        /// <summary>這一次執行有沒有開發者模式（Editor 裡 <see cref="Debug.isDebugBuild"/> 一定是 true）。</summary>
        public static bool Enabled => EnabledInReleaseBuilds || Debug.isDebugBuild;

        /// <summary>
        /// 開關視窗的按鍵：Ctrl+Shift+M（M＝Model）。不用 F10：Windows 會把單獨的 F10 當成「打開選單列」，焦點會跳離遊戲畫面
        /// （DebugOverlay.cs 的註解；2026-12-10 交辦的人更正）。F1–F9、F11、F12 已經有用途。
        /// </summary>
        public const string HotkeyText = "Ctrl+Shift+M";

        // ---------------------------------------------------------------- 檔案

        /// <summary>載入前擋掉超大的檔（位元組）：這麼大的模型在遊戲裡會很吃記憶體，多半是沒有壓縮的貼圖。</summary>
        public const long MaxModelBytes = 200L * 1024 * 1024;
        /// <summary>讀 glTF 的 JSON 區塊時最多讀多少（位元組）；正常的 VRM 只有幾百 KB。</summary>
        public const int MaxJsonChunkBytes = 64 * 1024 * 1024;
        /// <summary>記住最近用過的幾個資料夾。</summary>
        public const int RecentFolderCount = 5;
        /// <summary>工具第一次打開的資料夾（相對於 StreamingAssets）。</summary>
        public const string DefaultFolderRelative = "Characters";
        /// <summary>採用的模型複製到這裡（相對於 StreamingAssets）。</summary>
        public const string OutfitsFolderRelative = "Characters/Outfits";
        /// <summary>採用清單的檔名（和採用的模型放在同一個資料夾）。</summary>
        public const string CatalogFileName = "approved.json";
        /// <summary>這個工具自己的小設定檔（放 Application.persistentDataPath；不動遊戲的設定檔 settings.json）。</summary>
        public const string PrefsFileName = "devmode_model_viewer.json";
        /// <summary>採用時取的名稱最多幾個字（例如「米色風衣」）。</summary>
        public const int MaxOutfitNameLength = 20;
        /// <summary>採用的模型改名成 outfit_001.vrm 這種安全的英數名稱。</summary>
        public const string OutfitFilePrefix = "outfit_";

        // ---------------------------------------------------------------- 展示台

        /// <summary>
        /// 展示台的位置：離所有地點都很遠（遊戲鏡頭的遠端裁切是 1500 公尺，這裡離原點約 3.5 公里），地板一樣是 y = 0
        /// （座位 <c>SeatSpot.SitPosition</c> 假設地板在 0）。
        /// </summary>
        public static readonly Vector3 StageOrigin = new Vector3(2500f, 0f, 2500f);
        /// <summary>
        /// 展示台的東西放在這一層（沒有名稱的使用者圖層），展示台的鏡頭只畫這一層：地點的東西（例如很大的地面）不會出現在展示台上。
        /// </summary>
        public const int StageLayer = 31;
        /// <summary>比例尺人形的身高（公尺）。</summary>
        public const float ScaleFigureHeight = 1.60f;
        /// <summary>刻度尺的高度（公尺），每 10 公分一格、每 50 公分一條長的。</summary>
        public const float RulerHeight = 2.0f;
        /// <summary>刻度尺、比例尺人形放在模型的哪一側（公尺，展示台的 -X 方向）。</summary>
        public const float RulerOffsetX = -0.85f;
        public const float FigureOffsetX = -1.25f;
        /// <summary>地上有刻度的圓盤：半徑、厚度（公尺）。</summary>
        public const float FloorDiscRadius = 1.6f;
        public const float FloorDiscThickness = 0.02f;
        /// <summary>座位的方塊和電車的座位一樣（<see cref="TrainCarSpec"/>：座面高 0.46 公尺、深 0.43、背靠到 0.80）。</summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        public const float SeatWidth = TrainCarSpec.SeatWidth;
        public const float SeatDepth = TrainCarSpec.SeatDepth;
        public const float SeatCushionThickness = TrainCarSpec.SeatCushionThickness;
        public const float SeatBackrestTop = TrainCarSpec.BackrestTop;
        public const float SeatBackrestThickness = TrainCarSpec.BackrestThickness;
        /// <summary>座墊中心在展示台中心後方多遠（公尺）：坐下時她的身體大約在展示台中央。</summary>
        public const float SeatCenterBack = 0.12f;

        // 背景、燈光（中性：淺灰的背景、白色的主光、冷色的補光、均勻的環境光）
        public static readonly Color Background = new Color(0.78f, 0.79f, 0.81f);
        public static readonly Color Ambient = new Color(0.50f, 0.50f, 0.52f);
        public static readonly Color KeyLightColor = new Color(1f, 0.98f, 0.95f);
        public const float KeyLightIntensity = 1.0f;
        public static readonly Vector3 KeyLightEuler = new Vector3(38f, -32f, 0f);
        public static readonly Color FillLightColor = new Color(0.86f, 0.90f, 1f);
        public const float FillLightIntensity = 0.30f;
        public static readonly Vector3 FillLightEuler = new Vector3(20f, 150f, 0f);

        // 鏡頭
        public const float CameraFov = 28f;
        public const float CameraNear = 0.05f;
        public const float CameraFar = 40f;
        /// <summary>拉近、拉遠的範圍（公尺）。</summary>
        public const float MinDistance = 0.35f;
        public const float MaxDistance = 7f;
        /// <summary>
        /// 視角的上下限（度，正的是往下看）。不給太低的仰角：這個工具是用來看服裝的，不從下往上看人（和截圖的規則一樣）。
        /// </summary>
        public const float MinPitch = -5f;
        public const float MaxPitch = 60f;
        /// <summary>鏡頭最低的高度（公尺；拖曳、拉近時）。</summary>
        public const float MinCameraHeight = 0.6f;
        /// <summary>五個固定的視角（正面、背面、側面、臉、全身）的鏡頭最低高度：站著、坐著的人的眼睛高度。</summary>
        public const float PresetMinCameraHeight = 1.2f;
        /// <summary>視點（看的那一點）的高度範圍（公尺）。</summary>
        public const float MinTargetHeight = 0.1f;
        public const float MaxTargetHeight = 2.0f;

        // 表情、眨眼（展示台在遊戲暫停時也要動，所以用不受暫停影響的時間）
        /// <summary>「自動輪流」時每個表情停幾秒。</summary>
        public const float ExpressionCycleSeconds = 2.0f;
        /// <summary>眨眼的間隔（秒）。</summary>
        public const float BlinkIntervalSeconds = 3.5f;
        /// <summary>彈簧骨（頭髮、裙子）每一步最多算多久（秒）：卡一下的時候不會一次跳太遠。</summary>
        public const float MaxSpringStep = 1f / 30f;

        // ---------------------------------------------------------------- 視窗

        /// <summary>視窗和畫面邊緣的距離（介面座標）。</summary>
        public const float WindowMargin = 16f;
        /// <summary>左欄（選檔）、右欄（資訊）的寬度比例；中間是展示台。</summary>
        public const float LeftColumnShare = 0.27f;
        public const float RightColumnShare = 0.33f;
        /// <summary>介面的字級。</summary>
        public const int FontSize = 14;
    }
}
