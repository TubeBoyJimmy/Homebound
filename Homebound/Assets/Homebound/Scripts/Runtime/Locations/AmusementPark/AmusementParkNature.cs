using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園的樹（2026-12-10 第八批 W5-B：換成共用的樹，<see cref="TreePlanting"/>）：每個群組（World/Static、遠的樹）一組合併網格，
    /// 材質整個遊樂園共用（葉叢、樹皮各一個）。廣場和攤位都蓋完之後（<see cref="AmusementParkPlaza.Build"/> 的最後）一次變成網格。
    /// 枝葉的高度限制：可走範圍的上方 2.5 公尺以上（<see cref="TreeSpec.HeadroomOverWalkable"/>）。
    /// 樹的網格放在原本的群組底下（World 整個會移動：每幀都畫移動向量，風在頂點著色器裡）。
    /// </summary>
    public static class AmusementParkNature
    {
        sealed class State
        {
            public TreeMaterials Materials;
            public readonly Dictionary<Transform, TreePlanting> Groups = new Dictionary<Transform, TreePlanting>();
        }

        static readonly ConditionalWeakTable<AmusementParkContext, State> s_state = new ConditionalWeakTable<AmusementParkContext, State>();
        static WalkableLookup s_walkable;

        public static TreePlanting For(AmusementParkContext c, Transform group)
        {
            if (!s_state.TryGetValue(c, out State state))
            {
                state = new State { Materials = TreeMaterials.Create(c.Generated) };
                s_state.Add(c, state);
            }
            if (!state.Groups.TryGetValue(group, out TreePlanting planting))
            {
                // 64 公尺的區塊（同遊樂園其他的合併網格）：同一個群組裡的樹大多合成一兩個網格
                planting = new TreePlanting(state.Materials, Floor, 64f, new Vector3(32f, 0f, 20f));
                state.Groups.Add(group, planting);
            }
            return planting;
        }

        public static float Floor(Vector3 p)
        {
            if (s_walkable == null) s_walkable = new WalkableLookup(AmusementParkSpec.CreateWalkable(), TreeSpec.WalkableMargin);
            return s_walkable.Contains(p.x, p.z) ? TreeSpec.HeadroomOverWalkable : float.NegativeInfinity;
        }

        public static void Flush(AmusementParkContext c)
        {
            if (!s_state.TryGetValue(c, out State state)) return;
            foreach (KeyValuePair<Transform, TreePlanting> pair in state.Groups) pair.Value.Flush(pair.Key, c.Generated);
            s_state.Remove(c);
        }
    }
}
