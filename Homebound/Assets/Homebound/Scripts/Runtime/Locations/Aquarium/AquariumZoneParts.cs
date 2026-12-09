using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的零件依「區」合併（第三版）：每一區、每一種材質最後一個網格、一個 Renderer。
    /// 為什麼不整個水族館合成一份：VR 用的渲染設定（Mobile_Renderer，Forward）每個物件最多只吃 4 盞額外的燈，
    /// 整個水族館一個網格的話，入口通道、水母廳的燈會被大水槽廳的燈擠掉（通道一片黑）。分區合併之後，每一區的網格只碰得到自己那一區的燈。
    /// 自己發光、不受燈影響的小零件（導引燈、天花板的小光點、解說牌）全部合成一份（<see cref="Glow"/>），不用分區。
    /// </summary>
    public sealed class AquariumZoneParts
    {
        /// <summary>自己發光的零件的群組名稱。</summary>
        public const string GlowGroupName = "發光的零件";

        readonly Dictionary<AquariumZone, ApartmentParts> _zones = new Dictionary<AquariumZone, ApartmentParts>();

        /// <summary>自己發光的零件（全部一份）。</summary>
        public readonly ApartmentParts Glow;

        public AquariumZoneParts(ApartmentOwnedAssets owned)
        {
            foreach (AquariumZone zone in System.Enum.GetValues(typeof(AquariumZone))) _zones[zone] = new ApartmentParts(owned);
            Glow = new ApartmentParts(owned);
        }

        public ApartmentParts this[AquariumZone zone] => _zones[zone];

        /// <summary>這個材質的零件不投影子（每一區、發光的那一份都設）。</summary>
        public void NoShadows(Material material)
        {
            foreach (ApartmentParts parts in _zones.Values) parts.NoShadows(material);
            Glow.NoShadows(material);
        }

        /// <summary>每一區的群組名稱（Interior 底下）。</summary>
        public static string GroupName(AquariumZone zone)
        {
            switch (zone)
            {
                case AquariumZone.Corridor: return "入口通道";
                case AquariumZone.JellyHall: return "水母廳";
                case AquariumZone.TankHall: return "大水槽廳";
                default: return "小魚缸的走廊";
            }
        }

        /// <summary>把收集到的零件建成物件：每一區一個群組、發光的一個群組。</summary>
        public void Flush(Transform parent)
        {
            foreach (KeyValuePair<AquariumZone, ApartmentParts> pair in _zones) pair.Value.Flush(parent, GroupName(pair.Key));
            Glow.Flush(parent, GlowGroupName);
        }
    }
}
