namespace Homebound.Core
{
    /// <summary>
    /// DESIGN.md §1 內容規則裡可以用資料檢查的部分。
    /// Editor 驗證器和測試共用這裡的判斷，讓每條規則只寫在一個地方。
    /// </summary>
    public static class ContentRules
    {
        /// <summary>
        /// R1 角色年齡下限。
        /// （提案）訂 20 歲是為了避開「剛滿 18、還在讀高中」的模糊地帶。
        /// 使用者確認前若要調整，只改這一行。
        /// </summary>
        public const int MinimumCharacterAge = 20;

        /// <summary>R1：年齡一定要填（沒填視為 0），而且不能低於下限。</summary>
        public static bool IsAllowedCharacterAge(int age) => age >= MinimumCharacterAge;
    }
}
