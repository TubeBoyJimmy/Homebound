using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// R13 的桌面守則：玩家（頭）不能進入角色周圍的範圍。
    /// 所有會改變玩家位置的動作（走路、坐下、站起）都要經過這裡。
    /// </summary>
    public static class PlayerSpace
    {
        /// <summary>這個位置是否在所有角色的範圍外。</summary>
        public static bool IsFree(Vector3 position)
        {
            foreach (CharacterPresence c in CharacterPresence.Active)
                if (c.HorizontalDistanceTo(position) < c.KeepOutRadius) return false;
            return true;
        }

        /// <summary>
        /// 從 from 移到 to 是否允許：不能進入角色的範圍。
        /// 如果原本就在範圍內（例如角色剛出現在身邊），只允許往外走。
        /// </summary>
        public static bool Allows(Vector3 from, Vector3 to)
        {
            foreach (CharacterPresence c in CharacterPresence.Active)
            {
                float distanceAfter = c.HorizontalDistanceTo(to);
                if (distanceAfter >= c.KeepOutRadius) continue;
                if (distanceAfter <= c.HorizontalDistanceTo(from)) return false;
            }
            return true;
        }
    }
}
