using System;
using UnityEditor;

namespace Homebound.Editor
{
    /// <summary>
    /// Quaternius Universal Animation Library（CC0）的匯入設定，照官方附的 Unity_Setup.png：
    /// 烘焙座標軸轉換、人形骨架（從模型本身建立 Avatar）、名稱以 _Loop 結尾的片段要循環。
    /// 另外把根節點的移動和旋轉烘進姿勢（Based Upon: Original），讓角色在原地播放，
    /// 坐下時臀部仍會跟著動畫往下降。
    /// 只套用在 <see cref="Folder"/> 底下的 FBX；每次匯入都重新套用，設定才能重現。
    /// </summary>
    public sealed class QuaterniusImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/ThirdParty/Quaternius/";

        public static bool Applies(string assetPath)
        {
            return assetPath.StartsWith(Folder, StringComparison.Ordinal)
                && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>FBX 裡的片段名稱是「Armature|Idle_Loop」；匯入後只留「|」後面的部分。</summary>
        public static string CleanClipName(string takeName)
        {
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }

        public static bool IsLoopClip(string clipName)
        {
            return clipName.EndsWith("_Loop", StringComparison.Ordinal);
        }

        void OnPreprocessModel()
        {
            if (!Applies(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = true;
        }

        // 片段清單要等讀完檔案才有，所以片段設定放在這裡，而不是 OnPreprocessModel。
        void OnPreprocessAnimation()
        {
            if (!Applies(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = CleanClipName(clip.takeName);
                clip.loopTime = IsLoopClip(clip.name);
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
    }
}
