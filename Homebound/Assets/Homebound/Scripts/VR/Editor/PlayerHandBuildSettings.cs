using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Homebound.VR.Editor
{
    /// <summary>
    /// 玩家的手的建立設定（選單「Homebound/VR/重建玩家的手」讀這個檔，<see cref="AssetPath"/>）：
    /// 來源模型、比例、膚色、袖子。換來源：在 Inspector 改「來源」再執行選單，手的素材會原地更新（GUID 不變）。
    /// <list type="bullet">
    /// <item>來源一：<see cref="sourceModel"/>：Unity 的人形模型（有 Humanoid Avatar 的 FBX、prefab，或匯入成 prefab 的 VRM），
    /// 骨頭用 <c>Animator.GetBoneTransform(HumanBodyBones.*)</c> 找。</item>
    /// <item>來源二（沒有填 sourceModel 時）：<see cref="sourceVrm"/>，StreamingAssets 底下的 VRM 檔（0.x、1.0），
    /// 骨頭照 VRM 裡的人形對應表找（和 UniVRM 建 Avatar 用的是同一張表）；只讀網格的數值，不解碼任何貼圖。</item>
    /// </list>
    /// 這個檔只在 Editor 用（建立器），遊戲執行時不會載入。
    /// </summary>
    public sealed class PlayerHandBuildSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Homebound/Content/VR/Hands/HB_PlayerHand_BuildSettings.asset";

        [Header("來源（有填 sourceModel 就用它，否則用 sourceVrm）")]
        [Tooltip("Unity 的人形模型：有 Humanoid Avatar（手指也要對應）的 FBX、prefab，或匯入成 prefab 的 VRM")]
        public GameObject sourceModel;
        [Tooltip("StreamingAssets 底下的 VRM 檔（VRM 0.x 或 1.0）。只讀網格的數值，不解碼貼圖")]
        public string sourceVrm = "Characters/Heroine.vrm";
        [Tooltip("皮膚的材質（子網格）名稱含這些字（逗號分隔、不分大小寫）就算皮膚；空白＝全部的子網格（只靠骨頭權重分出手）")]
        public string skinMaterialKeywords = "skin";

        [Header("形狀")]
        [Tooltip("比例：每根骨頭在自己的軸向上縮放，最後整隻手縮放到手長 19 公分（VrHandModel 的約定）。來源本來就是成年男性時全部設 1")]
        public HandProportions proportions = HandProportions.AnimeFemaleToMale;
        [Tooltip("細分一次（原本的頂點不動、邊的中點照法線往外鼓）：來源的面數少、近看有稜角時打開")]
        public bool subdivide = true;

        [Header("皮膚（程式畫的貼圖：膚色、陰影色、指甲、指節）")]
        public Color skinLit = new Color(0.965f, 0.86f, 0.78f);
        public Color skinShade = new Color(0.90f, 0.68f, 0.64f);
        [Tooltip("明暗、邊緣光、描邊的數值照來源的皮膚材質（MToon 0.x／MToon10，只讀數字）；來源不是 MToon 時用下面的值")]
        public bool shadingFromSource = true;
        [Range(0f, 1f)] public float shadingToony = 0.78f;
        [Range(-1f, 1f)] public float shadingShift = -0.25f;
        [Range(0f, 1f)] public float giEqualization = 0.9f;
        [Tooltip("描邊寬（公尺，世界座標）")]
        public float outlineWidth = 0.001f;
        public Color outlineColor = new Color(0.275f, 0.09f, 0.125f);

        [Header("袖子（程式產生）")]
        public Color cuffColor = new Color(0.97f, 0.97f, 0.96f);
        public Color cuffShade = new Color(0.76f, 0.78f, 0.88f);
        public Color cuffOutline = new Color(0.30f, 0.32f, 0.40f);
        public Color sleeveColor = new Color(0.17f, 0.19f, 0.26f);
        public Color sleeveShade = new Color(0.09f, 0.10f, 0.15f);
        public Color sleeveOutline = new Color(0.04f, 0.04f, 0.07f);

        /// <summary>讀設定檔；不存在就用預設值建一個（來源是女主角的 VRM，改成成年男性的比例）。</summary>
        public static PlayerHandBuildSettings LoadOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PlayerHandBuildSettings>(AssetPath);
            if (settings != null) return settings;
            settings = CreateInstance<PlayerHandBuildSettings>();
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.CreateAsset(settings, AssetPath);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }

    /// <summary>手的比例：每根骨頭在自己的軸向上的縮放（1 = 不變）。最後整隻手還會等比縮放到手長 19 公分。</summary>
    [Serializable]
    public struct HandProportions
    {
        [Tooltip("手掌：腕關節到指根的長度")] public float palmLength;
        [Tooltip("手掌：寬（拇指那一側到小指那一側）")] public float palmWidth;
        [Tooltip("手掌：厚（手背到手心）")] public float palmThickness;
        [Tooltip("四指：長")] public float fingerLength;
        [Tooltip("四指：粗")] public float fingerThickness;
        [Tooltip("拇指：長")] public float thumbLength;
        [Tooltip("拇指：粗")] public float thumbThickness;
        [Tooltip("手腕、前臂：粗")] public float wrist;

        public static HandProportions Identity => new HandProportions
        {
            palmLength = 1f, palmWidth = 1f, palmThickness = 1f, fingerLength = 1f, fingerThickness = 1f, thumbLength = 1f, thumbThickness = 1f, wrist = 1f,
        };

        /// <summary>
        /// 女主角（VRoid，手很小、手指細長）→ 成年男性：手掌加寬加厚、手指稍微縮短加粗；
        /// 她的手放大到 19 公分時手腕反而太粗，要收細（2026-12-07 截圖比對後定的）。
        /// </summary>
        public static HandProportions AnimeFemaleToMale => new HandProportions
        {
            palmLength = 1.06f, palmWidth = 1.16f, palmThickness = 1.10f, fingerLength = 0.93f, fingerThickness = 1.10f, thumbLength = 0.97f, thumbThickness = 1.10f, wrist = 0.86f,
        };

        public bool IsIdentity =>
            palmLength == 1f && palmWidth == 1f && palmThickness == 1f && fingerLength == 1f && fingerThickness == 1f && thumbLength == 1f && thumbThickness == 1f && wrist == 1f;

        public override string ToString() =>
            $"手掌 長×{palmLength} 寬×{palmWidth} 厚×{palmThickness}；四指 長×{fingerLength} 粗×{fingerThickness}；拇指 長×{thumbLength} 粗×{thumbThickness}；手腕 粗×{wrist}";
    }
}
