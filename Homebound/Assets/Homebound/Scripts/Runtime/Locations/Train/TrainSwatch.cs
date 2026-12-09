namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 列車外觀和車內停站佈景用的調色盤格子（<see cref="TrainExteriorMaterials"/>）。每一格有自己的底色、金屬感、光滑度和發光，
    /// 網格的每個面只取其中一格的正中間，所以一個材質就畫得出整列車的顏色。之後要加顏色，加在最後面（格子最多 64 個）。
    /// </summary>
    public enum TrainSwatch
    {
        // ---- 車體 ----
        /// <summary>不鏽鋼車體的外板。</summary>
        Steel,
        /// <summary>顏色深一點的不鏽鋼（車端、駕駛室的框）。</summary>
        SteelDark,
        /// <summary>窗下的色帶（單純的一種顏色）。</summary>
        Band,
        /// <summary>車門的門板（外側）。</summary>
        DoorSteel,
        /// <summary>門框的內側（門洞的側面和上緣）。</summary>
        DoorFrame,
        /// <summary>門檻（鋁製的踏板）。</summary>
        Sill,
        /// <summary>黑色的橡膠（窗框、門板中間的密封條、連結幌的摺子）。</summary>
        Rubber,
        /// <summary>亮面的黑（車頭的前窗一帶）。</summary>
        GlossBlack,
        /// <summary>車頂。</summary>
        Roof,
        /// <summary>車頂的冷氣機。</summary>
        RoofEquipment,
        /// <summary>冷氣機上的風扇格柵。</summary>
        FanGrille,
        /// <summary>冷氣機側面的百葉。</summary>
        Louver,
        /// <summary>車底的設備箱。</summary>
        Underfloor,
        /// <summary>車底顏色淺一點的設備箱。</summary>
        UnderfloorLight,
        /// <summary>轉向架的框架。</summary>
        Bogie,
        /// <summary>車輪。</summary>
        Wheel,
        /// <summary>空氣彈簧（黑色橡膠）。</summary>
        AirSpring,
        /// <summary>車頭下方的排障器。</summary>
        Skirt,
        /// <summary>車頭的連結器。</summary>
        Coupler,
        /// <summary>集電弓的框架。</summary>
        PantographFrame,
        /// <summary>集電弓底座的礙子。</summary>
        Insulator,
        /// <summary>集電弓頂端的集電板。</summary>
        PanHead,
        /// <summary>連結幌。</summary>
        Gangway,
        /// <summary>行先顯示器：暗的面板，沒有任何內容。</summary>
        DestinationPanel,
        /// <summary>沒亮的燈。</summary>
        LampOff,
        /// <summary>亮著的頭燈（發光）。</summary>
        HeadlightOn,
        /// <summary>亮著的尾燈（發光）。</summary>
        TaillightOn,
        /// <summary>沒亮的尾燈（暗紅色的燈罩）。</summary>
        TaillightOff,
        /// <summary>門板上的窗：看得到車內亮著的門區（微微發光）。</summary>
        DoorWindow,

        // ---- 從車窗、車門看進去的車內（只靠發光，不受月台的燈影響） ----
        InteriorFloor,
        InteriorWall,
        InteriorCeiling,
        /// <summary>天花板的 LED 燈帶（很亮）。</summary>
        InteriorLed,
        /// <summary>座椅（和車內座椅布同一個顏色）。</summary>
        InteriorSeat,
        InteriorSeatBase,
        /// <summary>對面的車窗：外面是晚上，暗的。</summary>
        InteriorWindow,
        /// <summary>車內看到的車門（不鏽鋼，被車內的燈照亮）。</summary>
        InteriorDoor,
        InteriorDoorWindow,

        // ---- 車內停站時，門外的月台佈景 ----
        PlatformFloor,
        PlatformCoping,
        PlatformWhiteLine,
        PlatformTactile,
        PlatformEdgeFace,
        PlatformUnder,
        CanopySteel,
        CanopyUnderside,
        /// <summary>雨棚的燈具（發光）。</summary>
        CanopyLight,
        BenchSeat,
        BenchFrame,
        RailTop,
        BoundaryWall,
        /// <summary>燈箱廣告：只有顏色，沒有任何文字或圖案。</summary>
        AdBlue,
        AdWarm,
        AdGreen,
        AdFrame,
    }
}
