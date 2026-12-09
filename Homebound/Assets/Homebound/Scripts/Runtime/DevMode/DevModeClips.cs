using UnityEngine;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式展示台用的動畫片段（放在 Resources，建置版也拿得到）：走路的循環。
    /// 遊戲的角色 Animator（Character.controller）沒有走路的狀態；展示台用 AnimatorOverrideController 把站著的待機片段（Idle_Loop）
    /// 換成這個片段，在原地走（Quaternius Universal Animation Library 的 Walk_Loop，CC0，根節點的移動已經烘進姿勢）。
    /// 這個檔由 Editor 產生一次（找 Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx 裡的 Walk_Loop）；
    /// 沒有這個檔時展示台的「走路」按鈕不能按。
    /// </summary>
    public sealed class DevModeClips : ScriptableObject
    {
        public const string ResourcePath = "HB_DevMode_Clips";
        /// <summary>原地走路的循環（Walk_Loop）。</summary>
        public AnimationClip walk;

        static DevModeClips s_loaded;

        public static DevModeClips Load()
        {
            if (s_loaded == null) s_loaded = Resources.Load<DevModeClips>(ResourcePath);
            return s_loaded;
        }
    }
}
