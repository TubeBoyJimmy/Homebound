using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳客人桌上的東西（<see cref="CafeTables"/>）和吧台的點單循環（<see cref="CafeOrders"/>）用到的數字，集中在這裡。
    /// 器皿本身的尺寸在 <see cref="TablewareSpec"/>。「推估」是照「看起來像真的在營業」調的，不是查來的。
    /// 座標：每位客人自己的座標是「x：他的右手邊；y：從他面前的桌緣往桌子中間」（公尺），桌面 0.60 × 0.60（<see cref="CafeSpec.TableWidth"/>）。
    /// </summary>
    public static class CafeTablesSpec
    {
        // ---- 擺放 ----

        /// <summary>東西離桌緣至少 1.2 公分、東西和東西之間至少留 6 公釐（不穿模、不像型錄那樣排滿）。</summary>
        public const float EdgeMargin = 0.012f;
        public const float Gap = 0.006f;
        /// <summary>每個候選位置的隨機偏移（公尺、度）：每一桌都不一樣，但不會偏到拿不到。</summary>
        public const float Jitter = 0.018f;
        public const float YawJitter = 14f;
        /// <summary>慣用右手的比例（杯子放右邊、把手朝右；左撇子整個左右對調）。日本的左撇子約一成（推估）。</summary>
        public const float RightHanded = 0.88f;

        /// <summary>飲料放的位置（右撇子；左撇子把 x 變號），照順序試。第一個是「右前方、伸手就拿得到」。</summary>
        public static readonly Vector2[] DrinkSpots =
        {
            new Vector2(0.140f, 0.125f), new Vector2(0.150f, 0.200f), new Vector2(0.085f, 0.215f), new Vector2(0.190f, 0.115f),
            new Vector2(0.030f, 0.225f), new Vector2(-0.120f, 0.140f), new Vector2(-0.100f, 0.220f),
        };
        /// <summary>甜點的盤子：正前方偏左（右手拿叉子吃），照順序試。</summary>
        public static readonly Vector2[] SweetSpots =
        {
            new Vector2(-0.070f, 0.140f), new Vector2(-0.020f, 0.125f), new Vector2(-0.120f, 0.165f), new Vector2(0.050f, 0.160f),
            new Vector2(-0.085f, 0.225f), new Vector2(0.000f, 0.230f),
        };
        /// <summary>隨身的東西（x, y, 轉幾度）：書、筆記本放在旁邊；手機貼著桌緣橫放；一個人坐的時候也可以放到對面空著的那一半。</summary>
        public static readonly Vector3[] BookSpots =
        {
            new Vector3(-0.185f, 0.100f, 0f), new Vector3(-0.190f, 0.235f, 0f), new Vector3(0.190f, 0.240f, 0f),
            new Vector3(-0.060f, 0.420f, 90f), new Vector3(0.150f, 0.420f, 0f), new Vector3(-0.170f, 0.400f, 0f),
        };
        public static readonly Vector3[] PhoneSpots =
        {
            new Vector3(0.205f, 0.065f, 90f), new Vector3(-0.205f, 0.065f, 90f), new Vector3(0.215f, 0.230f, 8f), new Vector3(-0.215f, 0.230f, -8f),
            new Vector3(0.080f, 0.380f, 80f),
        };
        public static readonly Vector3[] NotebookSpots =
        {
            new Vector3(-0.160f, 0.130f, -6f), new Vector3(0.160f, 0.170f, 6f), new Vector3(0.000f, 0.420f, 90f),
        };
        /// <summary>筆電（只有一個人坐那一桌時）：正前方，飲料改放右邊。</summary>
        public static readonly Vector3[] LaptopSpots = { new Vector3(-0.040f, 0.170f, 0f), new Vector3(-0.060f, 0.190f, 4f) };

        // ---- 機率（推估） ----

        /// <summary>飲料的種類（權重，順序同 <see cref="CafeDrink"/>）：熱咖啡最多；拿鐵、冰咖啡、紅茶其次；冰淇淋汽水是喫茶店的招牌。</summary>
        public static readonly float[] DrinkWeights = { 30f, 8f, 12f, 12f, 0f, 14f, 8f, 6f, 10f };
        /// <summary>剩量（剛上桌、半杯、快喝完、空杯）的權重。</summary>
        public static readonly float[] LevelWeights = { 24f, 36f, 25f, 15f };
        /// <summary>大約一半的人點了甜點或輕食。</summary>
        public const float SweetChance = 0.5f;
        /// <summary>甜點的種類（權重，順序同 <see cref="CafeSweet"/>）。</summary>
        public static readonly float[] SweetWeights = { 24f, 18f, 22f, 16f, 20f };
        /// <summary>桌上有隨身東西的機率（一個人坐那一桌時高一點）。</summary>
        public const float BelongingChance = 0.42f;
        public const float BelongingChanceAlone = 0.62f;
        /// <summary>隨身東西的種類（權重，順序同 <see cref="CafeBelonging"/>；筆電只有一個人坐時才會出現）。</summary>
        public static readonly float[] BelongingWeights = { 30f, 14f, 26f, 12f, 10f, 8f };
        /// <summary>同一桌兩個人是一起來的（飲料的剩量差不多）的機率。</summary>
        public const float TogetherChance = 0.6f;
        /// <summary>杯碟上放小湯匙的機率。</summary>
        public const float SpoonChance = 0.5f;

        // ---- 點單循環（吧台開著、沒有事件的時候） ----

        /// <summary>吧台開放之後，第一張點單出現的時間（秒）：不用等太久，也不會一開門就來。</summary>
        public const float FirstOrderMin = 10f;
        public const float FirstOrderMax = 18f;
        /// <summary>之後每一張點單之間（秒）：不催促；同時最多 <see cref="MaxOrders"/> 張。</summary>
        public const float NextOrderMin = 45f;
        public const float NextOrderMax = 90f;
        /// <summary>沒有客人可以點（都剛拿到飲料）時，過多久再看一次。</summary>
        public const float RetrySeconds = 15f;
        public const int MaxOrders = 2;
        /// <summary>同一位客人剛拿到一杯之後，多久之內不會再點。</summary>
        public const float RecentlyServedSeconds = 120f;
        /// <summary>吧台端過去的那一杯，每隔多久往下喝一格（剛上桌 → 半杯 → 快喝完 → 空杯；推估：一杯咖啡大約十來分鐘喝完）。</summary>
        public const float SipSeconds = 150f;
        /// <summary>放到出杯位置之後，等多久才端走（秒）；端走時淡出多久。</summary>
        public const float PickupDelay = 1.5f;
        public const float FadeSeconds = 0.6f;
        /// <summary>沒有點單時放上去的一杯：等多久才收走。</summary>
        public const float UnorderedDelay = 3.0f;
        /// <summary>點單翻面變成結果的小卡（秒）、小卡留多久才收掉。</summary>
        public const float FlipSeconds = 0.4f;
        public const float ResultSeconds = 6.0f;
        /// <summary>提示停留的秒數。</summary>
        public const float HintSeconds = 6.0f;

        // ---- 吧台上的單夾、點單、累計的小黑板（吧台座標，見 Barista.BaristaLayout；出杯的位置在 (2.98, 0, 0.56)） ----

        /// <summary>
        /// 單夾：出杯位置的左邊（站在吧台裡看）、Leva（右側框在 x = 2.65）和出杯位置（放置點的碰撞體從 x = 2.92 開始）之間的空位，
        /// 離檯面靠客人的那一側邊緣約 0.17。收工的鈴（E14）在出杯位置的右邊（3.20, 0, 0.58），不會擋到它。
        /// </summary>
        public static readonly Vector3 HolderPosition = new Vector3(2.805f, 0f, 0.550f);
        /// <summary>單夾的底座（沿著吧台、前後、高）。</summary>
        public static readonly Vector3 HolderSize = new Vector3(0.140f, 0.020f, 0.045f);
        /// <summary>點單的卡片：寬 0.062、高 0.088（直式的小卡，推估；一般的手寫點單約 7.5 × 12 cm，這裡小一號）、厚 0.0012。兩張並排的間距。</summary>
        public const float CardWidth = 0.062f;
        public const float CardHeight = 0.088f;
        public const float CardThickness = 0.0012f;
        public const float CardSpacing = 0.068f;
        /// <summary>卡片往後仰幾度（站在吧台裡往下看比較好讀）。</summary>
        public const float CardTilt = 12f;
        /// <summary>累計的小黑板：單夾的左邊（x 2.66–2.73），寬 0.070、高 0.060，斜立著。</summary>
        public static readonly Vector3 TallyPosition = new Vector3(2.695f, 0f, 0.570f);
        public const float TallyWidth = 0.070f;
        public const float TallyHeight = 0.060f;
        public const float TallyTilt = 18f;
        /// <summary>小黑板上最多畫幾筆（每五筆一組；超過就不再畫，提示裡照樣有數字）。</summary>
        public const int TallyMaxMarks = 20;
    }
}
