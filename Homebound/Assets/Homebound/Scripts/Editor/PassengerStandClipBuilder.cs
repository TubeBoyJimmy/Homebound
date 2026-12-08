using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Homebound.Editor
{
    /// <summary>
    /// 乘客站著的姿勢（2026-12-07）：用程式做出「放鬆的站姿」動畫片段，存在 Assets/Homebound/Animation/Passengers/。
    /// 選單：Homebound → 重建乘客的站姿。重建時沿用同一個資產檔（GUID 不變）。
    /// <para>為什麼要做：角色共用的待機動作（Quaternius 的 Idle_Loop）是遊戲主角用的備戰姿勢——握拳、兩腳張開 32–35 公分、
    /// 身體轉 17 度、膝蓋微蹲。通勤的乘客這樣站像在擺架勢；動畫庫裡沒有放鬆的站姿。</para>
    /// <para>做法：人形動畫是一組「肌肉」數值（和骨架無關，每個母版都能用）。這裡直接寫出放鬆站姿的數值
    /// （兩腿站直、兩腳和髖差不多寬、手臂自然垂下、手指放鬆、頭微微低），再把原本待機動作裡「呼吸」的起伏
    /// （胸、肩、頭每條曲線減掉自己的平均值）加回去，所以還是會呼吸。</para>
    /// <para>這裡的六個片段只給乘客用（乘客系統用 AnimatorOverrideController 把 Stand_Idle 的片段換掉）；
    /// 角色共用的 Animator（Character.controller）不動。女主角有她自己的一份（<see cref="HeroineStandBuilder"/>，
    /// 2026-12-08；用的是這裡同一組放鬆站姿的數值）。</para>
    /// 數值是 2026-12-07 在六個乘客母版上試出來的（AgentScripts/PassengerPoseProbe.cs）：
    /// T 字姿勢是 大腿前後 0.6、小腿伸直 1.0、手臂上下 0.4、手臂前後 0.3、前臂伸直 1.0、手指伸直 0.67／0.81。
    /// </summary>
    public static class PassengerStandClipBuilder
    {
        public const string Folder = "Assets/Homebound/Animation/Passengers";
        const string SourceClipName = "Idle_Loop";

        public enum Variant
        {
            /// <summary>兩腳平均站、手臂垂在兩側。</summary>
            Relaxed,
            /// <summary>重心在右腳，左膝放鬆。</summary>
            ShiftLeft,
            /// <summary>重心在左腳，右膝放鬆。</summary>
            ShiftRight,
        }

        /// <summary>
        /// 身體中心的高度（正規化：除以模型的 humanScale）。兩腿站直時腳底剛好貼地的值，男女的身材比例不同所以分開
        /// （2026-12-07 量的：男款三個都是 0.982、女款三個都是 0.977；重心偏一邊時高一點點）。
        /// </summary>
        static float BodyHeight(bool male, Variant variant)
        {
            if (variant == Variant.Relaxed) return male ? 0.9819f : 0.9770f;
            return male ? 0.9824f : 0.9779f;
        }

        public static string ClipPath(bool male, Variant variant)
        {
            return $"{Folder}/HB_Passenger_Stand_{(male ? "M" : "F")}_{variant}.anim";
        }

        [MenuItem("Homebound/重建乘客的站姿")]
        static void BuildFromMenu()
        {
            Debug.Log("[乘客] " + BuildAll());
        }

        /// <summary>建立（或更新）六個片段：男、女 × 三種站姿。回傳說明文字。</summary>
        public static string BuildAll()
        {
            AnimationClip source = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimatorBuilder.ClipSourcePath)
                .OfType<AnimationClip>().FirstOrDefault(c => c.name == SourceClipName);
            if (source == null) return $"找不到 {CharacterAnimatorBuilder.ClipSourcePath} 裡的 {SourceClipName}";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Homebound/Animation", "Passengers");

            Dictionary<string, AnimationCurve> sourceCurves = AnimationUtility.GetCurveBindings(source)
                .ToDictionary(b => b.propertyName, b => AnimationUtility.GetEditorCurve(source, b));
            int built = 0;
            foreach (bool male in new[] { true, false })
                foreach (Variant variant in (Variant[])Enum.GetValues(typeof(Variant)))
                {
                    string path = ClipPath(male, variant);
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (clip == null)
                    {
                        clip = new AnimationClip();
                        AssetDatabase.CreateAsset(clip, path);
                    }
                    Fill(clip, source, sourceCurves, male, variant);
                    EditorUtility.SetDirty(clip);
                    built++;
                }
            AssetDatabase.SaveAssets();
            return $"乘客的站姿：{built} 個片段，在 {Folder}";
        }

        static void Fill(AnimationClip clip, AnimationClip source, Dictionary<string, AnimationCurve> sourceCurves, bool male, Variant variant)
        {
            clip.ClearCurves();
            clip.frameRate = source.frameRate;
            float length = source.length;
            // 每 0.1 秒一個鍵（呼吸的起伏很慢，夠用）；頭尾同值，循環時接得起來
            int steps = Mathf.Max(2, Mathf.RoundToInt(length * 10f));

            Dictionary<string, float> pose = Pose(variant);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                pose.TryGetValue(muscle, out float value);
                string curveName = CurveName(muscle);
                sourceCurves.TryGetValue(curveName, out AnimationCurve breath);
                SetCurve(clip, curveName, Wave(value, breath, BreathGain(muscle), length, steps));
            }

            // 身體中心的位置和旋轉（相對於根節點；正規化）：朝正前方、站直。重心偏一邊時骨盆往站直的那隻腳移、微微歪
            float shift = variant == Variant.ShiftLeft ? 0.025f : variant == Variant.ShiftRight ? -0.025f : 0f;
            float roll = variant == Variant.ShiftLeft ? -2f : variant == Variant.ShiftRight ? 2f : 0f;
            Quaternion q = Quaternion.Euler(0f, 0f, roll);
            sourceCurves.TryGetValue("RootT.y", out AnimationCurve bob);
            SetCurve(clip, "RootT.x", Wave(shift, null, 0f, length, steps));
            SetCurve(clip, "RootT.y", Wave(BodyHeight(male, variant), bob, 1f, length, steps));
            SetCurve(clip, "RootT.z", Wave(0f, null, 0f, length, steps));
            SetCurve(clip, "RootQ.x", Wave(q.x, null, 0f, length, steps));
            SetCurve(clip, "RootQ.y", Wave(q.y, null, 0f, length, steps));
            SetCurve(clip, "RootQ.z", Wave(q.z, null, 0f, length, steps));
            SetCurve(clip, "RootQ.w", Wave(q.w, null, 0f, length, steps));

            // 循環、根節點的位移烘進姿勢：和原本的待機動作同一組設定（角色的根節點不會被動畫帶著走）
            AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(source));
        }

        /// <summary>
        /// 放鬆站姿的肌肉數值（沒有列到的都是 0：T 字姿勢時脊椎、頭、肩膀都是 0）。
        /// </summary>
        internal static Dictionary<string, float> Pose(Variant variant)
        {
            var m = new Dictionary<string, float>();
            void Both(string name, float value)
            {
                m["Left " + name] = value;
                m["Right " + name] = value;
            }
            // 腿：站直、膝蓋不鎖死，兩腳差不多和髖同寬，腳尖微微朝外
            Both("Upper Leg Front-Back", 0.60f);
            Both("Upper Leg In-Out", 0.03f);
            Both("Lower Leg Stretch", 0.97f);
            Both("Foot Twist In-Out", -0.05f);
            // 手臂：自然垂在身體兩側，手肘微彎
            Both("Shoulder Down-Up", -0.08f);
            Both("Arm Down-Up", -0.68f);
            Both("Arm Front-Back", 0.28f);
            Both("Arm Twist In-Out", 0.05f);
            Both("Forearm Stretch", 0.84f);
            // 手指：放鬆、微彎（握拳是 −0.9，伸直是 0.67／0.81）
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
            {
                Both(finger + " 1 Stretched", 0.25f);
                Both(finger + " 2 Stretched", 0.15f);
                Both(finger + " 3 Stretched", 0.25f);
                Both(finger + " Spread", -0.47f);
            }
            Both("Thumb 1 Stretched", -0.75f);
            Both("Thumb 2 Stretched", 0.35f);
            Both("Thumb 3 Stretched", 0.35f);
            Both("Thumb Spread", 0.25f);
            // 身體和頭：微微放鬆、稍微低頭
            m["Chest Front-Back"] = -0.03f;
            m["UpperChest Front-Back"] = -0.05f;
            m["Neck Nod Down-Up"] = 0.04f;
            m["Head Nod Down-Up"] = -0.08f;

            if (variant != Variant.Relaxed)
            {
                // 重心放在一隻腳上：另一隻腳的膝蓋放鬆、往前一點，骨盆和肩膀微微歪向兩邊
                string bent = variant == Variant.ShiftLeft ? "Left" : "Right";
                string straight = variant == Variant.ShiftLeft ? "Right" : "Left";
                float sign = variant == Variant.ShiftLeft ? 1f : -1f;
                m[bent + " Upper Leg Front-Back"] = 0.54f;
                m[bent + " Lower Leg Stretch"] = 0.86f;
                m[bent + " Upper Leg In-Out"] = 0.07f;
                m[bent + " Foot Up-Down"] = 0.06f;
                m[straight + " Upper Leg Front-Back"] = 0.61f;
                m[straight + " Lower Leg Stretch"] = 1.0f;
                m[straight + " Upper Leg In-Out"] = -0.02f;
                m[bent + " Arm Front-Back"] = 0.31f;
                m[straight + " Arm Front-Back"] = 0.25f;
                m["Spine Left-Right"] = 0.05f * sign;
                m["Chest Left-Right"] = 0.04f * sign;
                m["Head Tilt Left-Right"] = -0.03f * sign;
            }
            return m;
        }

        /// <summary>原本待機動作的起伏要加回多少：胸、頸、頭照原樣（呼吸）；肩膀一半（原本是握拳備戰，肩膀動得比較大）；其他不加。</summary>
        internal static float BreathGain(string muscle)
        {
            if (muscle.StartsWith("Chest ") || muscle.StartsWith("UpperChest ") || muscle.StartsWith("Spine ")) return 1f;
            if (muscle.StartsWith("Neck ") || muscle.StartsWith("Head ")) return 1f;
            if (muscle.Contains("Shoulder Down-Up")) return 0.5f;
            return 0f;
        }

        /// <summary>動畫片段裡的曲線名稱：身體的肌肉和 HumanTrait 的名稱一樣；手指是「LeftHand.Index.1 Stretched」這種寫法。</summary>
        public static string CurveName(string muscle)
        {
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    string prefix = side + " " + finger + " ";
                    if (muscle.StartsWith(prefix)) return $"{side}Hand.{finger}.{muscle.Substring(prefix.Length)}";
                }
            return muscle;
        }

        /// <summary>
        /// 固定值 value，加上 breath 的起伏（減掉平均值）× gain。
        /// 沒有起伏的曲線只留頭尾兩個鍵（2026-12-08；原本每條都每 0.1 秒一個鍵，一個片段有 1.2 MB，數值一樣）。
        /// </summary>
        internal static AnimationCurve Wave(float value, AnimationCurve breath, float gain, float length, int steps)
        {
            var keys = new Keyframe[steps + 1];
            float mean = 0f, swing = 0f;
            if (breath != null && gain > 0f)
            {
                for (int i = 0; i < steps; i++) mean += breath.Evaluate(length * i / steps);
                mean /= steps;
            }
            for (int i = 0; i <= steps; i++)
            {
                float t = length * i / steps;
                // 最後一個鍵用第 0 格的值：循環時頭尾一定相同
                float sampleAt = i == steps ? 0f : t;
                float delta = breath != null && gain > 0f ? (breath.Evaluate(sampleAt) - mean) * gain : 0f;
                swing = Mathf.Max(swing, Mathf.Abs(delta));
                keys[i] = new Keyframe(t, value + delta);
            }
            if (swing < 1e-6f) return new AnimationCurve(new Keyframe(0f, value, 0f, 0f), new Keyframe(length, value, 0f, 0f));
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        /// <summary>照原樣取樣一條曲線（每 length ÷ steps 一個鍵，最後一個鍵用第 0 格的值，循環時接得起來）。</summary>
        internal static AnimationCurve Resample(AnimationCurve source, float length, int steps)
        {
            var keys = new Keyframe[steps + 1];
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i <= steps; i++)
            {
                float value = source.Evaluate(i == steps ? 0f : length * i / steps);
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
                keys[i] = new Keyframe(length * i / steps, value);
            }
            if (max - min < 1e-6f) return new AnimationCurve(new Keyframe(0f, keys[0].value, 0f, 0f), new Keyframe(length, keys[0].value, 0f, 0f));
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        internal static void SetCurve(AnimationClip clip, string property, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), property), curve);
        }
    }
}
