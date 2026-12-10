using UnityEngine;

namespace Homebound.Runtime.Collection
{
    /// <summary>數值變動的提示要怎麼出（說明書第 3 節的調整 2：做成可以切換的三種，使用者還沒決定要哪一種）。</summary>
    public enum StatNoticeMode
    {
        /// <summary>不提示：數值只在手機「我們」頁（今天 +N）和當天總結看（設計第 4.4 節原本的建議）。</summary>
        Off,
        /// <summary>一段對話或事件結束的時候，三個數值有變就出一行「這一次：熟悉度 +2　好感 +3」（不在她說話的當下跳）。先當預設。</summary>
        EventEnd,
        /// <summary>變動的當下就出（她還在說話也一樣）。</summary>
        Immediate,
    }

    /// <summary>
    /// 收藏和數值呈現的數字、顏色（collect1；集中在這裡，一個地方改就換）。
    /// <see cref="StatNotice"/> 是數值變動的提示要用哪一種——要不要放進設定頁讓玩家自己選，等使用者決定（設定頁那一層這一批不能動）。
    /// </summary>
    public static class CollectionSpec
    {
        /// <summary>數值變動的提示（預設 EventEnd；測試可以換，換完要還原）。</summary>
        public static StatNoticeMode StatNotice = DefaultStatNotice;

        public const StatNoticeMode DefaultStatNotice = StatNoticeMode.EventEnd;

        /// <summary>提示停在畫面上幾秒（和「筆記本多了一行」同一種提示）。</summary>
        public const float NoticeSeconds = 6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay() => StatNotice = DefaultStatNotice;

        // ---- 「我們」頁最上面的那一塊（版面：內寬約 512＝名稱 56、量表 320、數字 40、今天 72，中間各留 8）----

        public const float BarNameWidth = 56f;
        public const float BarWidth = 320f;
        public const float BarNumberWidth = 40f;
        public const float BarTodayWidth = 72f;
        public const float BarGap = 8f;
        public const float BarHeight = 14f;
        public const float BarRowHeight = 24f;

        /// <summary>熟悉度淡藍、好感暖橘、信任綠；量表的底是很淡的灰；門檻的那一條細線是米白。</summary>
        public static readonly Color FamiliarityColor = new Color(0.55f, 0.75f, 1f);
        public static readonly Color AffectionColor = new Color(1f, 0.66f, 0.36f);
        public static readonly Color TrustColor = new Color(0.52f, 0.85f, 0.56f);
        public static readonly Color BarBackground = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color ThresholdColor = new Color(1f, 0.95f, 0.82f, 0.95f);
        /// <summary>禮物帶來的那一段好感：同一個顏色的淡色。</summary>
        public const float GiftAlpha = 0.42f;
        public static readonly Color UpColor = new Color(0.62f, 0.92f, 0.62f);
        public static readonly Color DownColor = new Color(1f, 0.62f, 0.62f);
        public static readonly Color SameColor = new Color(0.65f, 0.67f, 0.72f);
    }
}
