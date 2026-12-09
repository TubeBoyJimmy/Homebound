namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E16 水族館（M5 第五批，約會的去處）：她答應一起出去、選了水族館之後（只有準時下班的班次之後開著），兩個人並肩坐在大水槽前的長椅上。
    /// 你在她旁邊的座位（date_seat_player）坐下時由通勤流程開始。台詞在 E16_AquariumDate.yarn：前三次各有不同的話題（旗標 aqua_1..3），
    /// 之後看她當天的心情；每次都剛好一個 <c>relate 2 4 3</c>（和咖啡廳一樣，路線的數學不用重算）。
    /// <para>
    /// 小互動（看魚）：進行到「一起看魚」那一段時，台詞用 watching() 看你正看著哪一種魚（鏡頭正前方約 12 度以內最近的 FishMarker，
    /// <see cref="Homebound.Runtime.Locations.FishGaze"/>），她接著說那種魚的事；沒有在看任何一種就說整個水槽。看哪一種魚不改任何數值。
    /// </para>
    /// 兩個檢查（DESIGN.md §1.6）：沒有任何接觸（只有對話）；其他遊客只是背景，沒有任何「被看到」的判斷或玩法（R15）。
    /// 水族館不賣酒（R8），沒有兒童區、沒有未成年的角色（R3）。
    /// </summary>
    public sealed class E16AquariumDate : DialogueEvent
    {
        public const string EventId = "E16_aquarium_date";
        public const string Node = "E16_Start";
        protected override string StartNode => Node;
    }
}
