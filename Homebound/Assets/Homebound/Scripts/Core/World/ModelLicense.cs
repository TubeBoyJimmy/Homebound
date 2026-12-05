using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>授權裡「某種用途是否允許」的值。讀不到授權資訊時是 Unknown。</summary>
    public enum LicensePermission
    {
        Unknown,
        Allowed,
        NotAllowed,
    }

    /// <summary>
    /// 模型授權裡跟這個專案有關的部分。Runtime 在載入 VRM 時從 meta 轉過來（ModelLicenseReader）。
    /// 只收必要的欄位：性相關用途要檢查；標題、作者、誰可以使用只用來顯示。
    /// 「修改」不收：UniVRM 把 VRM 0.x 轉成 1.0 時，這個欄位一律變成「禁止」，讀了反而會誤報。
    /// </summary>
    [Serializable]
    public sealed class ModelLicense
    {
        /// <summary>「VRM 0.x」或「VRM 1.0」。</summary>
        public string format;
        public string title;
        public string authors;
        /// <summary>誰可以使用這個模型（顯示用）：所有人／另外取得授權的人／只有作者。</summary>
        public string allowedUsers;
        /// <summary>是否允許性相關用途（VRM 1.0：allowExcessivelySexualUsage；VRM 0.x：sexualUssageName）。</summary>
        public LicensePermission sexualUsage;
    }

    /// <summary>
    /// 模型授權的檢查（DESIGN.md M2）。只警告、不阻擋：
    /// 一般內容不受影響；不允許性相關用途的模型，成人內容層不能使用。
    /// </summary>
    public static class ModelLicenseRules
    {
        /// <summary>回傳警告清單；空清單代表沒有問題。</summary>
        public static List<string> Warnings(ModelLicense license, string modelName)
        {
            var warnings = new List<string>();
            if (license == null || license.sexualUsage == LicensePermission.Unknown)
            {
                warnings.Add($"{modelName}：讀不到授權資訊（VRM meta），無法確認是否允許性相關用途；成人內容層使用前請自行確認授權");
                return warnings;
            }
            if (license.sexualUsage == LicensePermission.NotAllowed)
                warnings.Add($"{modelName}：授權不允許性相關用途，成人內容層不能使用這個模型（一般內容可以）");
            return warnings;
        }
    }
}
