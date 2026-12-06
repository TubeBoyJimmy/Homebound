using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// R13 的桌面守則：玩家（頭）不能進入角色周圍的範圍。
    /// 所有會改變玩家位置的動作（走路、坐下、站起）都要經過這裡。
    /// 走路看所有人的「走路範圍」（女主角和背景乘客，<see cref="KeepOutZone"/>）；
    /// 選座位另外看女主角的「個人空間」（<see cref="CharacterPresence"/>；坐在乘客旁邊是正常的）。
    /// </summary>
    public static class PlayerSpace
    {
        /// <summary>這個位置是否在所有人（角色和乘客）的走路範圍外。</summary>
        public static bool IsFree(Vector3 position)
        {
            foreach (KeepOutZone c in KeepOutZone.ActiveAll)
                if (c.HorizontalDistanceTo(position) < c.KeepOutRadius) return false;
            return true;
        }

        /// <summary>
        /// 從 from 移到 to 是否允許：不能進入任何人的走路範圍。
        /// 如果原本就在範圍內（例如角色剛出現在身邊），只允許往外走。
        /// </summary>
        public static bool Allows(Vector3 from, Vector3 to)
        {
            return FindBlocking(from, to) == null;
        }

        /// <summary>擋住「從 from 移到 to」的人（角色或乘客）；沒有被擋就回傳 null。</summary>
        public static KeepOutZone FindBlocking(Vector3 from, Vector3 to)
        {
            foreach (KeepOutZone c in KeepOutZone.ActiveAll)
            {
                float distanceAfter = c.HorizontalDistanceTo(to);
                if (distanceAfter >= c.KeepOutRadius) continue;
                if (distanceAfter <= c.HorizontalDistanceTo(from)) return c;
            }
            return null;
        }

        /// <summary>這個位置是否在所有角色的個人空間外（選座位用：她旁邊的座位不能坐）。</summary>
        /// <remarks>
        /// 選座位已經不看這個（她旁邊的座位可以坐，U16）。之後做 R13 的不適反應（M1b，VR 的手和頭）時用：
        /// 坐在她隔壁座位的距離要排除，不能算侵入。
        /// </remarks>
        public static bool IsOutsidePersonalSpace(Vector3 position)
        {
            foreach (CharacterPresence c in CharacterPresence.Active)
                if (c.DistanceToPersonalSpaceCenter(position) < c.PersonalSpaceRadius) return false;
            return true;
        }
    }
}
