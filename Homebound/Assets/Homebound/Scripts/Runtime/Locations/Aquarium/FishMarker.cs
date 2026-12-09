using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館裡某一種魚的標記（合約）：流程之後要做「你看著某一種魚，她跟著說話」，用「視線方向和標記的夾角」判斷你在看哪一種。
    /// Transform 跟著那種魚移動（魚群跟著魚群的中心、水母跟著整群上下漂）；沒有碰撞體（不用物理查詢）。
    /// 同一種魚可以有好幾個標記（例如兩隻魟魚各一個），id 和名稱見 <see cref="AquariumSpec.Species"/>。
    /// </summary>
    public sealed class FishMarker : MonoBehaviour
    {
        /// <summary>魚種的 id（例如 sardines、ray、shark、turtle、jellyfish）。</summary>
        public string SpeciesId;
        /// <summary>顯示名稱（例如「沙丁魚群」）。</summary>
        public string DisplayName;
        /// <summary>這種魚看起來大概多大（公尺）：視線落在這個半徑裡就算看著牠。</summary>
        public float GazeRadius;

        public void Configure(string speciesId, string displayName, float gazeRadius)
        {
            SpeciesId = speciesId;
            DisplayName = displayName;
            GazeRadius = gazeRadius;
        }
    }
}
