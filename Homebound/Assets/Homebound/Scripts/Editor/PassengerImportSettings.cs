using System;
using UnityEditor;
using UnityEngine;

namespace Homebound.Editor
{
    /// <summary>
    /// 背景乘客模型（Blender／MPFB 輸出的 FBX）的匯入設定，照調查報告 docs/passenger-characters-and-vr-hands.md §4.8：
    /// <list type="bullet">
    /// <item>單位與座標軸：globalScale 1、使用檔案的單位、烘焙座標軸轉換（根節點旋轉 0、縮放 1）。</item>
    /// <item>人形骨架（Humanoid），從模型本身建立 Avatar；MPFB 的 game_engine 骨架名稱（pelvis、spine_01…）由 Unity 自動對應。</item>
    /// <item>不匯入動畫、攝影機、燈光、材質（材質由組裝程式指定 MToon10）。</item>
    /// <item>不最佳化物件階層（頭髮、配件、CharacterBody 要拿得到骨頭）；每個頂點最多 4 個骨頭權重。</item>
    /// <item>網格不可讀取（離線合成，執行時不讀網格）。Play Mode 裡讀不到頂點（BakeMesh 也拿不到）；
    /// 量測工具（例如頭身比）要在 Edit Mode 做，用 AnimationMode.SampleAnimationClip 取樣動畫後再 BakeMesh。</item>
    /// </list>
    /// 只套用在 <see cref="Folder"/> 底下的 FBX；每次匯入都重新套用，設定才能重現。
    /// </summary>
    public sealed class PassengerImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/Homebound/Characters/Passengers/";

        /// <summary>設定有變動時加一，Unity 會重新匯入這個資料夾的 FBX 和貼圖。2：加上貼圖的設定。3：每次重新自動對應人形骨頭。</summary>
        public override uint GetVersion() => 3;

        public static bool Applies(string assetPath)
        {
            return assetPath.StartsWith(Folder, StringComparison.Ordinal)
                && assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        void OnPreprocessModel()
        {
            if (!Applies(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // 每次都讓 Unity 重新自動對應人形骨頭：.meta 會記住上一次的對應（含骨架節點的名稱），
            // 重新輸出時節點改名，舊的對應會讓 Avatar 建立失敗（2026-12-06 試作時遇到）
            HumanDescription hd = importer.humanDescription;
            hd.human = new HumanBone[0];
            hd.skeleton = new SkeletonBone[0];
            importer.humanDescription = hd;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            // 形狀鍵在 Blender 端烘掉（FBX 裡不留），這裡不另外關掉 BlendShape：
            // 萬一 FBX 帶了形狀鍵，關掉會悄悄變回基本形狀，檢查工具反而看不出來
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.optimizeGameObjects = false;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.isReadable = false;
        }

        /// <summary>
        /// 乘客的貼圖：色票（檔名含「_Palette」）每一格是一種顏色，UV 指在格子正中央，
        /// 所以用最近點取樣、不產生縮小版（縮小版會把相鄰的格子混在一起）、不壓縮（顏色要準）。
        /// 臉的貼圖照一般設定（雙線性、有縮小版）。
        /// </summary>
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder, StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.IndexOf("_Palette", StringComparison.Ordinal) >= 0)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
            }
            else
            {
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.wrapMode = TextureWrapMode.Clamp;
            }
            importer.sRGBTexture = true;
        }
    }
}
