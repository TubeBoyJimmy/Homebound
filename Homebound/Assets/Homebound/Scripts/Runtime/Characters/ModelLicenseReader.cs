using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10.Migration;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 把 UniVRM 的 meta 轉成 Core 的 <see cref="ModelLicense"/>，並在 Console 報告授權警告。
    /// meta 由 Vrm10.LoadPathAsync 的 vrmMetaInformationCallback 提供：
    /// VRM 1.0 檔給 vrm10Meta，VRM 0.x 檔給轉換前的 vrm0Meta（另一個是 null）。
    /// 0.x 要讀轉換前的資料，因為 UniVRM 的轉換會把部分欄位改成預設值。
    /// </summary>
    public static class ModelLicenseReader
    {
        public static ModelLicense From(Meta vrm10Meta, Vrm0Meta vrm0Meta)
        {
            if (vrm10Meta != null) return FromVrm1(vrm10Meta);
            if (vrm0Meta != null) return FromVrm0(vrm0Meta);
            return null;
        }

        public static ModelLicense FromVrm1(Meta meta)
        {
            return new ModelLicense
            {
                format = "VRM 1.0",
                title = meta.Name ?? "",
                authors = meta.Authors != null ? string.Join(", ", meta.Authors) : "",
                allowedUsers = Describe(meta.AvatarPermission),
                // 1.0 規格裡這個欄位沒寫時視為不允許
                sexualUsage = meta.AllowExcessivelySexualUsage == true ? LicensePermission.Allowed : LicensePermission.NotAllowed,
            };
        }

        public static ModelLicense FromVrm0(Vrm0Meta meta)
        {
            return new ModelLicense
            {
                format = "VRM 0.x",
                title = meta.title ?? "",
                authors = meta.author ?? "",
                allowedUsers = Describe(meta.allowedUser),
                // UniVRM 讀 0.x 的 sexualUssageName：只有 "Allow" 才是 true，沒寫也是 false
                sexualUsage = meta.sexualUsage ? LicensePermission.Allowed : LicensePermission.NotAllowed,
            };
        }

        /// <summary>把授權警告印到 Console，回傳警告清單（除錯面板也顯示）。</summary>
        public static List<string> Report(ModelLicense license, string modelName)
        {
            List<string> warnings = ModelLicenseRules.Warnings(license, modelName);
            foreach (string w in warnings) Debug.LogWarning("[授權] " + w);
            return warnings;
        }

        public static string DescribeSexualUsage(ModelLicense license)
        {
            if (license == null) return "讀不到";
            switch (license.sexualUsage)
            {
                case LicensePermission.Allowed: return "允許";
                case LicensePermission.NotAllowed: return "不允許";
                default: return "讀不到";
            }
        }

        static string Describe(AvatarPermissionType permission)
        {
            switch (permission)
            {
                case AvatarPermissionType.everyone: return "所有人";
                case AvatarPermissionType.onlySeparatelyLicensedPerson: return "另外取得授權的人";
                default: return "只有作者";
            }
        }

        static string Describe(AllowedUser user)
        {
            switch (user)
            {
                case AllowedUser.Everyone: return "所有人";
                case AllowedUser.ExplicitlyLicensedPerson: return "另外取得授權的人";
                default: return "只有作者";
            }
        }
    }
}
