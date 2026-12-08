using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Editor
{
    /// <summary>
    /// 女主角站著的姿勢（2026-12-08，你決定她也換成放鬆的站姿）。選單：Homebound → 重建女主角的站姿。
    /// 重建時沿用同樣的資產檔（GUID 不變）。
    /// <para>為什麼：角色共用的待機動作（Quaternius 的 Idle_Loop）是備戰姿勢——握拳、兩腳一前一後張開（她身上兩腳踝相距 0.50 m）、
    /// 身體轉 17 度。乘客 2026-12-07 已經換成放鬆的站姿，剩她一個人像在擺架勢。</para>
    /// <para>做了三個東西，都在 <see cref="Folder"/>：</para>
    /// <list type="bullet">
    /// <item><see cref="IdlePath"/>：放鬆的站姿，用乘客那一組數值（<see cref="PassengerStandClipBuilder.Pose"/>）；
    /// 呼吸的起伏照原本的待機動作（胸、頸、頭、肩）。身體不上下晃：腿是固定的，身體一晃腳就跟著離地。</item>
    /// <item><see cref="TalkPath"/>：站著說話。原本的說話動作（Idle_Talking_Loop）腿和身體也是備戰姿勢，一開口兩腳又會張開，
    /// 所以另外做一個：腿、軀幹、身體的朝向、肩膀用放鬆的站姿（固定不動）；手臂、手、手指照原本說話的動作（兩隻前臂抬起來比劃）；
    /// 頸和頭只取原本說話時的起伏（點頭），加在放鬆的站姿上。軀幹不跟著晃：人形動畫裡軀幹一動，骨盆會跟著轉一點，
    /// 腿像鐘擺一樣帶著腳滑（量到 1.9 cm）。</item>
    /// <item><see cref="ControllerPath"/>：她專用的「換片段」設定（AnimatorOverrideController），底下還是共用的 Character.controller，
    /// 只把站著待機、站著說話兩個片段換掉；坐下、坐著、站起來都照舊。女主角的定義檔改成引用它。</item>
    /// </list>
    /// 共用的 Character.controller 本身不動；乘客用的是它底下共用的那一個（<c>PassengerCrowd.SharedControllerOf</c>）。
    /// 改了她站著的動作，R16 的低角度檢查要重跑（DESIGN.md §6 U12）。
    /// </summary>
    public static class HeroineStandBuilder
    {
        public const string Folder = "Assets/Homebound/Animation/Heroine";
        public const string IdlePath = Folder + "/HB_Heroine_Stand_Idle.anim";
        public const string TalkPath = Folder + "/HB_Heroine_Stand_Talk.anim";
        public const string ControllerPath = Folder + "/Heroine.overrideController";
        public const string DefinitionPath = "Assets/Homebound/Characters/Heroine.asset";
        public const string IdleSource = "Idle_Loop";
        public const string TalkSource = "Idle_Talking_Loop";

        /// <summary>
        /// 身體中心的高度（正規化：除以模型的 humanScale）。2026-12-08 在女主角（ユズキ，humanScale 0.933）身上量的：
        /// 乘客女款的 0.9770 套在她身上，鞋底比地板低 0.3–0.8 cm（中間值 0.55 cm）；加 0.0055 之後鞋底貼地。
        /// 換別的模型當女主角要重量（AgentScripts/HeroineStandProbe.cs）。
        /// </summary>
        public const float BodyHeight = 0.9825f;

        /// <summary>
        /// 說話時手臂的修正（加在原本說話動作的數值上，左右一樣）。原本的說話動作是配著「身體前傾、肩膀往前」設計的，
        /// 直接搬到站直的身體上，兩隻手會抬到胸前交疊在一起（2026-12-08 量的：兩手相距 4–7 cm、高 1.09–1.16 m）。
        /// 加上這組修正之後手在肚子前面、兩手分開（相距 25–30 cm、高 1.01–1.09 m、在身體前面 14–22 cm）。
        /// 試的時候用 AgentScripts/HeroineTalkPoseProbe.cs。
        /// </summary>
        static readonly (string muscle, float offset)[] TalkArmOffsets =
        {
            ("Arm Front-Back", 0.25f),   // 上臂往後收一點：手肘貼近身體、手放低
            ("Arm Twist In-Out", 0.10f), // 上臂往外轉一點：兩隻前臂張開
            ("Forearm Stretch", 0.10f),  // 手肘少彎一點：手再低一點
        };

        /// <summary>
        /// 說話時身體中心要多高、往前多少（正規化），腳才會留在和待機一樣的地方。人形動畫的「身體中心」是重心：
        /// 手抬到身體前面，重心就往前、往上，照同樣的數值擺的話臀部和腳會往後、往下跑。
        /// 2026-12-08 在女主角身上量的（AgentScripts/HeroineStandProbe.cs：比待機和說話時臀部的位置）。
        /// </summary>
        public const float TalkBodyHeight = BodyHeight + TalkBodyLift;
        /// <summary>量到的：不補的話，說話時臀部比待機低 0.57 cm、往後 0.97 cm（除以 humanScale 0.9333 就是下面兩個數字）。</summary>
        const float TalkBodyLift = 0.0061f;
        const float TalkBodyForward = 0.0104f;

        /// <summary>
        /// 「腳的目標」（人形動畫給 IK 用的：腳該在哪裡、朝哪裡；相對於身體中心，正規化）。
        /// 一定要有：<c>CharacterBody</c> 坐下、站起來的過場會讀它（<c>Animator.GetIKPosition</c>），片段裡沒有這組曲線的話，
        /// 過場時腳會被拉向身體中心，腿整個折起來（2026-12-08 第一版就是這樣，逐幀的端莊檢查抓到的）。
        /// 數值是在女主角身上量的（AgentScripts/HeroineFootGoalProbe.cs）：讓她坐著（腳完全照目標擺），量到 Unity 的算法是
        /// 「目標 = 腳踝正下方 9.73 cm、旋轉 = 腳骨頭的旋轉 ×（−0.5, 0.5, −0.5, 0.5）」，再照放鬆站姿裡腳骨頭的位置算回來。
        /// 換別的模型當女主角要重量。
        /// </summary>
        static readonly Vector3 LeftFootGoal = new Vector3(-0.1047f, -0.9788f, -0.0342f);
        static readonly Vector3 RightFootGoal = new Vector3(0.1047f, -0.9788f, -0.0342f);
        static readonly Quaternion LeftFootGoalRotation = new Quaternion(-0.4901f, 0.5052f, -0.4959f, 0.5079f);
        static readonly Quaternion RightFootGoalRotation = new Quaternion(-0.4961f, 0.5080f, -0.4902f, 0.5054f);

        [MenuItem("Homebound/重建女主角的站姿")]
        static void BuildFromMenu()
        {
            Debug.Log("[角色] " + Build());
        }

        /// <summary>建立（或更新）兩個片段和她專用的換片段設定，並讓女主角的定義檔引用它。回傳說明文字。</summary>
        public static string Build()
        {
            Dictionary<string, AnimationClip> clips = CharacterAnimatorBuilder.LoadClips();
            if (!clips.TryGetValue(IdleSource, out AnimationClip idleSource)) return $"找不到片段 {IdleSource}";
            if (!clips.TryGetValue(TalkSource, out AnimationClip talkSource)) return $"找不到片段 {TalkSource}";
            var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            if (shared == null) return $"找不到共用的 Animator：{CharacterAnimatorBuilder.ControllerPath}（先執行 Homebound → 重建角色 Animator）";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Homebound/Animation", "Heroine");

            AnimationClip idle = LoadOrCreateClip(IdlePath);
            AnimationClip talk = LoadOrCreateClip(TalkPath);
            FillIdle(idle, idleSource);
            FillTalk(talk, talkSource);
            EditorUtility.SetDirty(idle);
            EditorUtility.SetDirty(talk);

            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ControllerPath);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(shared);
                AssetDatabase.CreateAsset(overrides, ControllerPath);
            }
            overrides.runtimeAnimatorController = shared;
            overrides[IdleSource] = idle;
            overrides[TalkSource] = talk;
            EditorUtility.SetDirty(overrides);

            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(DefinitionPath);
            string wired = "找不到女主角的定義檔，沒有接上";
            if (definition != null)
            {
                definition.animatorController = overrides;
                EditorUtility.SetDirty(definition);
                wired = "女主角的定義檔已經引用它";
            }
            AssetDatabase.SaveAssets();
            return $"女主角的站姿：{IdlePath}、{TalkPath}、{ControllerPath}；{wired}";
        }

        static AnimationClip LoadOrCreateClip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) return clip;
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        static Dictionary<string, AnimationCurve> CurvesOf(AnimationClip clip)
        {
            return AnimationUtility.GetCurveBindings(clip).ToDictionary(b => b.propertyName, b => AnimationUtility.GetEditorCurve(clip, b));
        }

        /// <summary>放鬆的站姿：姿勢是固定的，只有胸、頸、頭、肩跟著原本待機動作的呼吸起伏。</summary>
        static void FillIdle(AnimationClip clip, AnimationClip source)
        {
            Dictionary<string, AnimationCurve> sourceCurves = CurvesOf(source);
            clip.ClearCurves();
            clip.frameRate = source.frameRate;
            float length = source.length;
            int steps = Mathf.Max(2, Mathf.RoundToInt(length * 10f));
            Dictionary<string, float> pose = PassengerStandClipBuilder.Pose(PassengerStandClipBuilder.Variant.Relaxed);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                pose.TryGetValue(muscle, out float value);
                string curveName = PassengerStandClipBuilder.CurveName(muscle);
                sourceCurves.TryGetValue(curveName, out AnimationCurve breath);
                PassengerStandClipBuilder.SetCurve(clip, curveName,
                    PassengerStandClipBuilder.Wave(value, breath, PassengerStandClipBuilder.BreathGain(muscle), length, steps));
            }
            SetRoot(clip, length);
            AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(source));
        }

        /// <summary>
        /// 站著說話：腿、軀幹、身體的朝向、肩膀照放鬆的站姿（固定）；手臂、手、手指照原本的說話動作；
        /// 頸和頭是「放鬆站姿的數值＋原本說話時的起伏」。
        /// </summary>
        static void FillTalk(AnimationClip clip, AnimationClip source)
        {
            Dictionary<string, AnimationCurve> sourceCurves = CurvesOf(source);
            clip.ClearCurves();
            clip.frameRate = source.frameRate;
            float length = source.length;
            int steps = Mathf.Max(2, Mathf.RoundToInt(length * 10f));
            Dictionary<string, float> pose = PassengerStandClipBuilder.Pose(PassengerStandClipBuilder.Variant.Relaxed);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                pose.TryGetValue(muscle, out float value);
                string curveName = PassengerStandClipBuilder.CurveName(muscle);
                sourceCurves.TryGetValue(curveName, out AnimationCurve talk);
                AnimationCurve curve;
                if (IsLeg(muscle) || IsShoulder(muscle) || IsTorso(muscle) || talk == null) curve = PassengerStandClipBuilder.Wave(value, null, 0f, length, steps);
                else if (IsArmOrHand(muscle)) curve = PassengerStandClipBuilder.Resample(Shifted(talk, TalkArmOffset(muscle)), length, steps);
                else curve = PassengerStandClipBuilder.Wave(value, talk, 1f, length, steps);
                PassengerStandClipBuilder.SetCurve(clip, curveName, curve);
            }
            SetRoot(clip, length, TalkBodyHeight, TalkBodyForward);
            AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(source));
        }

        static float TalkArmOffset(string muscle)
        {
            foreach ((string name, float offset) in TalkArmOffsets)
                if (muscle.EndsWith(" " + name)) return offset;
            return 0f;
        }

        /// <summary>整條曲線加上一個固定的位移。</summary>
        static AnimationCurve Shifted(AnimationCurve source, float offset)
        {
            if (Mathf.Approximately(offset, 0f)) return source;
            Keyframe[] keys = source.keys;
            for (int i = 0; i < keys.Length; i++) keys[i].value += offset;
            return new AnimationCurve(keys);
        }

        /// <summary>身體中心的位置和旋轉（相對於根節點；正規化）：站在原地、朝正前方、高度固定。</summary>
        static void SetRoot(AnimationClip clip, float length, float height = BodyHeight, float forward = 0f)
        {
            (string name, float value)[] root =
            {
                ("RootT.x", 0f), ("RootT.y", height), ("RootT.z", forward),
                ("RootQ.x", 0f), ("RootQ.y", 0f), ("RootQ.z", 0f), ("RootQ.w", 1f),
            };
            foreach ((string name, float value) in root)
                PassengerStandClipBuilder.SetCurve(clip, name, PassengerStandClipBuilder.Wave(value, null, 0f, length, 2));

            // 腳的目標：身體中心比待機時高、前多少（說話時），目標就反方向扣多少，腳才留在同一個地方
            Vector3 shift = new Vector3(0f, height - BodyHeight, forward);
            SetGoal(clip, "LeftFoot", LeftFootGoal - shift, LeftFootGoalRotation, length);
            SetGoal(clip, "RightFoot", RightFootGoal - shift, RightFootGoalRotation, length);
        }

        static void SetGoal(AnimationClip clip, string goal, Vector3 position, Quaternion rotation, float length)
        {
            (string name, float value)[] curves =
            {
                (goal + "T.x", position.x), (goal + "T.y", position.y), (goal + "T.z", position.z),
                (goal + "Q.x", rotation.x), (goal + "Q.y", rotation.y), (goal + "Q.z", rotation.z), (goal + "Q.w", rotation.w),
            };
            foreach ((string name, float value) in curves)
                PassengerStandClipBuilder.SetCurve(clip, name, PassengerStandClipBuilder.Wave(value, null, 0f, length, 2));
        }

        internal static bool IsLeg(string muscle)
        {
            return muscle.Contains(" Upper Leg ") || muscle.Contains(" Lower Leg ") || muscle.Contains(" Foot ") || muscle.Contains(" Toes ");
        }

        internal static bool IsShoulder(string muscle)
        {
            return muscle.Contains(" Shoulder ");
        }

        /// <summary>軀幹（脊椎、胸、上胸）：說話時固定不動，腳才不會滑。</summary>
        internal static bool IsTorso(string muscle)
        {
            return muscle.StartsWith("Spine ") || muscle.StartsWith("Chest ") || muscle.StartsWith("UpperChest ");
        }

        internal static bool IsArmOrHand(string muscle)
        {
            if (muscle.Contains(" Arm ") || muscle.Contains(" Forearm ") || muscle.Contains(" Hand ")) return true;
            foreach (string finger in new[] { " Thumb ", " Index ", " Middle ", " Ring ", " Little " })
                if (muscle.Contains(finger)) return true;
            return false;
        }
    }
}
