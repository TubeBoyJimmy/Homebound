using UnityEngine;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式的一幀指令：繞、升降、遠近、變焦、構圖、換姿勢、換表情、快門…（第八批 W3-C）。
    /// 輸入（桌面的鍵盤滑鼠，之後的 VR 手把）只負責產生這些指令，鏡頭和她怎麼動由 <see cref="PhotoCameraRig"/>、<see cref="PhotoSubject"/> 決定，
    /// 所以加 VR 的時候只要多寫一個「VR 手把 → 指令」的輸入，限制（R16、R13）不用重寫。
    /// </summary>
    public struct PhotoCommand
    {
        /// <summary>繞著她轉幾度（正的：鏡頭往自己的左邊繞，畫面看起來是往右轉）。</summary>
        public float Orbit;
        /// <summary>鏡頭升降幾公尺（正的往上）。</summary>
        public float Rise;
        /// <summary>遠近幾公尺（正的拉遠）。</summary>
        public float Dolly;
        /// <summary>視角改變幾度（正的變廣，負的拉近）。</summary>
        public float Zoom;
        /// <summary>構圖：瞄準的點往畫面右邊（x）、上面（y）移幾公尺。</summary>
        public Vector2 Pan;
        /// <summary>換成第幾個姿勢（照現在站著或坐著的清單；-1 是不換）。</summary>
        public int Pose;
        /// <summary>換表情：+1 下一個、-1 上一個、0 不換。</summary>
        public int ExpressionStep;
        /// <summary>合照：換你那一隻空著的手（自然 ↔ 比 YA）。0 是不換。</summary>
        public int HisPoseStep;
        /// <summary>換成另一種拍照（你拍她 ↔ 一起拍）：離開這一次、再照同意的規則開始另一種。</summary>
        public bool SwitchKind;
        public bool ToggleGaze;
        public bool ToggleGrid;
        public bool ResetFraming;
        public bool Shutter;
        public bool Exit;

        public static PhotoCommand None => new PhotoCommand { Pose = -1 };

        /// <summary>這一幀有沒有任何鏡頭的移動。</summary>
        public bool MovesCamera =>
            Orbit != 0f || Rise != 0f || Dolly != 0f || Zoom != 0f || Pan != Vector2.zero || ResetFraming;
    }
}
