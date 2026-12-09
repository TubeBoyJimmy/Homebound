using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Settings
{
    /// <summary>
    /// 「實驗功能」的登記入口（設定的「特效」頁最下面一區）。主線上沒有人登記時，這一區不顯示。
    /// 例如研究分支的光線追蹤開關：
    /// <code>
    /// ExperimentalFeatures.Register("raytracing", "光線追蹤（預覽）", () => Rt.On, on => Rt.Set(on),
    ///     () => Rt.Supported ? null : "這張顯示卡不支援");
    /// </code>
    /// <list type="bullet">
    /// <item>名稱：字串表有 <c>settings.experimental.&lt;id&gt;</c> 時用字串表的（跟著語言換），沒有時顯示登記時給的名稱。</item>
    /// <item>開關存在設定檔（<see cref="GameSettings.experimental"/>）：登記時有存過的值就套用一次（能用的時候）。</item>
    /// <item>「不能用的原因」回傳非空字串時，那一行變灰、顯示原因。</item>
    /// </list>
    /// </summary>
    public static class ExperimentalFeatures
    {
        public sealed class Feature
        {
            public string Id;
            public string Name;
            public Func<bool> Get;
            public Action<bool> Set;
            public Func<string> UnavailableReason;

            /// <summary>不能用的原因；能用時是 null。</summary>
            public string WhyUnavailable
            {
                get
                {
                    try
                    {
                        string why = UnavailableReason?.Invoke();
                        return string.IsNullOrEmpty(why) ? null : why;
                    }
                    catch (Exception e)
                    {
                        return e.Message;
                    }
                }
            }
        }

        static readonly List<Feature> s_features = new List<Feature>();

        /// <summary>登記的功能改變了（設定頁重新排）。</summary>
        public static event Action ListChanged;

        public static IReadOnlyList<Feature> All => s_features;
        public static bool Any => s_features.Count > 0;

        /// <summary>登記一個實驗功能（同一個 id 再登記一次會取代舊的）。</summary>
        public static void Register(string id, string name, Func<bool> get, Action<bool> set, Func<string> unavailableReason = null)
        {
            if (string.IsNullOrEmpty(id) || get == null || set == null) throw new ArgumentException("實驗功能要有 id、讀和寫");
            s_features.RemoveAll(f => f.Id == id);
            var feature = new Feature { Id = id, Name = string.IsNullOrEmpty(name) ? id : name, Get = get, Set = set, UnavailableReason = unavailableReason };
            s_features.Add(feature);
            ApplySaved(feature);
            ListChanged?.Invoke();
        }

        public static void Unregister(string id)
        {
            if (s_features.RemoveAll(f => f.Id == id) > 0) ListChanged?.Invoke();
        }

        /// <summary>設定檔裡存過的值套用到每一個登記的功能（開機、恢復預設值時）。</summary>
        public static void ApplySaved()
        {
            foreach (Feature feature in s_features) ApplySaved(feature);
        }

        static void ApplySaved(Feature feature)
        {
            bool? saved = GameSettings.Current.ExperimentalValue(feature.Id);
            if (!saved.HasValue || feature.WhyUnavailable != null) return;
            try
            {
                if (feature.Get() != saved.Value) feature.Set(saved.Value);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"實驗功能 {feature.Id} 套用失敗：{e.Message}");
            }
        }

        /// <summary>設定頁切換開關：寫進功能、存進設定。</summary>
        public static void Toggle(Feature feature, bool on)
        {
            if (feature == null || feature.WhyUnavailable != null) return;
            try
            {
                feature.Set(on);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"實驗功能 {feature.Id} 切換失敗：{e.Message}");
                return;
            }
            GameSettings.Edit(SettingsCategory.Effects, s => s.SetExperimental(feature.Id, on));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_features.Clear();
            ListChanged = null;
        }
    }
}
