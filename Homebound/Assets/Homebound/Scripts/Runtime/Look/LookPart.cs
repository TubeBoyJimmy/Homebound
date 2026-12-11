namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 模型的材質分成的部位。玩家能換色的只有髮色、瞳色和五件衣服；眉毛、睫毛跟著髮色稍微變；皮膚和臉不能改（R2）。
    /// 存檔裡記的是名稱（<c>ToString()</c>），之後加新的部位只能加在後面、不能改名。
    /// </summary>
    public enum LookPart
    {
        /// <summary>分不出來：不換色。</summary>
        Other = 0,
        /// <summary>頭髮（包括髮帽、後面的頭髮、髮髻）。</summary>
        Hair,
        /// <summary>瞳孔、虹膜（兩眼一樣）。</summary>
        Eyes,
        /// <summary>上衣（襯衫、毛衣、連身裙）。</summary>
        Tops,
        /// <summary>下身（褲子、裙子）。</summary>
        Bottoms,
        /// <summary>外套（大衣、西裝外套、風衣，含翻領）。</summary>
        Outer,
        /// <summary>鞋子、襪子。</summary>
        Shoes,
        /// <summary>配件（眼鏡、領帶、緞帶、包）。</summary>
        Accessory,
        /// <summary>眉毛：照髮色稍微跟著（玩家不能單獨選）。</summary>
        Brows,
        /// <summary>睫毛、眼線：照髮色再少一點跟著。</summary>
        Lashes,
        /// <summary>皮膚、臉、嘴、眼白、眼睛的高光：不能改（R2）。</summary>
        Locked,
        /// <summary>
        /// 皮膚（臉和身體的皮膚，手跟著身體）：只有男主角（你的造型）可以換。分析模型時要明說「皮膚可以換」（<see cref="LookModelInfo.Analyze"/> 的 skinChoosable）
        /// 才會把皮膚的材質從 <see cref="Locked"/> 改分到這裡；她的模型照舊是 <see cref="Locked"/>（她的皮膚是鎖著的）。第八批 collect3 加的。
        /// </summary>
        Skin,
    }

    public static class LookParts
    {
        /// <summary>玩家可以選顏色的部位（畫面上的順序）。</summary>
        public static readonly LookPart[] Choosable =
        {
            LookPart.Hair, LookPart.Eyes, LookPart.Outer, LookPart.Tops, LookPart.Bottoms, LookPart.Shoes, LookPart.Accessory,
        };

        /// <summary>
        /// 男主角（你的造型）可以選顏色的部位，照套用的順序：膚色排第一個（頭髮和皮膚的對比要照換過的膚色算）。
        /// 她的造型不用這一份（她的皮膚鎖著，見 <see cref="Choosable"/>）。
        /// </summary>
        public static readonly LookPart[] PlayerChoosable =
        {
            LookPart.Skin, LookPart.Hair, LookPart.Eyes, LookPart.Outer, LookPart.Tops, LookPart.Bottoms, LookPart.Shoes, LookPart.Accessory,
        };

        /// <summary>衣服（一鍵換一套配色會換的部位；每套服裝模型自己記）。</summary>
        public static readonly LookPart[] Clothing = { LookPart.Outer, LookPart.Tops, LookPart.Bottoms, LookPart.Shoes, LookPart.Accessory };

        public static bool IsClothing(LookPart part) => part == LookPart.Tops || part == LookPart.Bottoms || part == LookPart.Outer || part == LookPart.Shoes || part == LookPart.Accessory;

        /// <summary>髮色、瞳色：跟著「她」走（換了別套服裝模型也延續），不是跟著模型檔。</summary>
        public static bool IsPersonal(LookPart part) => part == LookPart.Hair || part == LookPart.Eyes;

        /// <summary>這個部位的材質會不會被換（眉毛、睫毛跟著髮色換）。</summary>
        public static bool IsRecolored(LookPart part) => part != LookPart.Other && part != LookPart.Locked;
    }
}
