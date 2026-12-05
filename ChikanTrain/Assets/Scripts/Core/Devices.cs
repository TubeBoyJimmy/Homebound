namespace ChikanTrain.Core
{
    /// 目前運作的輸入裝置。Phase 4 加入 VR 實作後，由此切換。
    public static class Devices
    {
        public static IInteractionDevice Current;
    }
}