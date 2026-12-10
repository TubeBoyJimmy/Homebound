using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式的「在遊戲裡試穿」：把現在場景裡的女主角換成另一個 VRM 檔（位置、坐或站照舊），「換回原本的」就換回定義檔的模型。
    /// <list type="bullet">
    /// <item>做法：<see cref="CharacterLoader.SetModelOverride"/> 設定「這個角色暫時改用這個檔」→ 移除現在的她（先站起來讓出座位）→
    /// 用遊戲自己的那一條路重新生成（<c>GameRoot.Characters.SpawnAsync</c> 再 <c>Locations.RefreshHeroine()</c>，和開機時一樣），
    /// 所以視線、眨眼、表情、坐姿、虛化、裙襬封口（<see cref="SkirtHemCap"/>）、授權檢查都照樣掛上 → 放回原本的位置、坐回原本的座位。</item>
    /// <item>暫時的：不存檔、不改任何設定。換地點時照樣是試穿的模型（她跟著遊戲換地點），<b>保留到按「換回原本的」為止</b>；
    /// 換場景（回標題、重新開始）、重開遊戲就回到原本的模型（覆寫只在記憶體裡，開發者模式在換場景時清掉）。</item>
    /// <item>事件或對話進行中、正在換地點時不能換：事件拿著她的參照，換掉會讓事件壞掉。</item>
    /// </list>
    /// </summary>
    public sealed class HeroineTryOn
    {
        /// <summary>現在試穿的檔（完整路徑）；沒有試穿時是 null。</summary>
        public static string ActivePath => CharacterLoader.ModelOverrideFor(CharacterIds.Heroine);
        public static bool IsActive => ActivePath != null;

        public bool Busy { get; private set; }
        /// <summary>最近一次的結果（給使用者看的一句話）。</summary>
        public string LastMessage { get; private set; } = string.Empty;
        /// <summary>最近一次換好的她（測試用）。</summary>
        public CharacterActor LastActor { get; private set; }

        /// <summary>現在不能換的原因；可以換時回傳 null。</summary>
        public static string WhyNot(GameRoot root)
        {
            if (root == null) return "不在遊戲裡";
            if (root.Characters == null || root.HeroineDefinition == null) return "這個場景沒有女主角";
            if (root.Locations != null && root.Locations.IsTransitioning) return "正在換地點";
            if (root.State != null && root.State.ActiveEvent != null) return "事件進行中（事件拿著她的參照，換掉會讓事件壞掉）";
            if (root.Events != null && root.Events.ActiveScript != null) return "事件進行中";
            if (DevModeGate.InDialogue(root)) return "對話進行中";
            // 第八批 W4-G：別的系統正在換她（衣櫃在背景準備明天的那一套，一兩秒）
            string other = ExtraWhyNot != null ? ExtraWhyNot() : null;
            if (!string.IsNullOrEmpty(other)) return other;
            return null;
        }

        /// <summary>
        /// 第八批 W4-G 加的掛勾：別的系統正在換她時回傳原因（衣櫃 LookWardrobe 在背景載入下一套的那一兩秒），沒有時回傳 null。
        /// 兩邊同時換會各自刪掉、生成她，所以這時候先不讓試穿。每次進 Play Mode 清掉。
        /// </summary>
        public static System.Func<string> ExtraWhyNot { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ExtraWhyNot = null;
        }

        /// <summary>
        /// 換成 fullPath 這個檔（null：換回定義檔原本的模型）。在 MonoBehaviour 上用 StartCoroutine 跑；完成時 <see cref="Busy"/> 變回 false。
        /// </summary>
        public IEnumerator Swap(GameRoot root, string fullPath)
        {
            if (Busy)
            {
                LastMessage = "上一次的換裝還沒完成";
                yield break;
            }
            string why = WhyNot(root);
            if (why == null && fullPath != null)
            {
                VrmFileProbe.Result probe = VrmFileProbe.Check(fullPath, DevModeSpec.MaxModelBytes);
                if (!probe.Ok) why = probe.Message;
            }
            if (why != null)
            {
                LastMessage = "不能換：" + why;
                yield break;
            }
            Busy = true;
            LastActor = null;
            try
            {
                // 記下她現在的樣子
                CharacterActor old = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
                bool present = old != null && old.gameObject.activeSelf;
                SeatSpot seat = old != null && old.Body != null ? old.Body.Seat : null;
                if (seat == null) seat = null; // 座位已經刪掉時是假的 null
                Vector3 position = old != null ? old.transform.position : Vector3.zero;
                Quaternion rotation = old != null ? old.transform.rotation : Quaternion.identity;

                if (fullPath != null) CharacterLoader.SetModelOverride(CharacterIds.Heroine, fullPath);
                else CharacterLoader.ClearModelOverride(CharacterIds.Heroine);

                // 移除現在的她：先站起來（讓出座位），停用再刪（CharacterActor 的清單在刪掉的那一幀結束時才更新，所以等一幀）
                if (old != null)
                {
                    if (old.Body != null) old.Body.ResetToStanding();
                    old.gameObject.SetActive(false);
                    Object.Destroy(old.gameObject);
                }
                yield return null;
                if (root == null) yield break;

                // 和開機時同一條路：SpawnAsync → RefreshHeroine
                Transform loader = root.Characters.transform;
                Task<CharacterActor> spawn = root.Characters.SpawnAsync(root.HeroineDefinition, loader.InverseTransformPoint(position),
                    (Quaternion.Inverse(loader.rotation) * rotation).eulerAngles.y);
                while (!spawn.IsCompleted) yield return null;
                if (root == null) yield break;
                CharacterActor actor = spawn.Status == TaskStatus.RanToCompletion ? spawn.Result : null;
                if (actor == null)
                {
                    LastMessage = "換不了：她沒有生成（見 Console）";
                    yield break;
                }
                if (root.Locations != null) root.Locations.RefreshHeroine();

                // 位置、坐或站照舊
                if (present && actor.gameObject.activeSelf)
                {
                    if (seat != null && actor.Body != null)
                    {
                        if (actor.Body.Seat != seat && !seat.IsOccupied) actor.Body.SitOn(seat, animate: false);
                    }
                    else
                    {
                        if (actor.Body != null) actor.Body.ResetToStanding();
                        actor.transform.SetPositionAndRotation(position, rotation);
                    }
                }
                LastActor = actor;
                // 第八批 W4-G：「換回原本的」是回到衣櫃今天選的那一套（沒有設定衣櫃時就是定義檔的模型）
                string back = CharacterLoader.ModelPathOf(actor);
                bool wardrobe = fullPath == null && back != null && !SamePath(back, Path.Combine(Application.streamingAssetsPath, root.HeroineDefinition.vrmFile));
                string name = fullPath != null ? Path.GetFileName(fullPath) : wardrobe ? $"衣櫃選的那一套（{Path.GetFileName(back)}）" : "原本的模型";
                if (actor.IsPlaceholder)
                    LastMessage = fullPath != null || wardrobe ? $"{(fullPath != null ? name : Path.GetFileName(back))} 讀不起來，她現在是膠囊（見 Console）" : "換回原本的了（這台電腦沒有她的模型檔，所以是膠囊）";
                else if (!actor.gameObject.activeSelf)
                    LastMessage = $"換好了（{name}）。她現在不在這個地點；換到有她的地點就看得到";
                else
                    LastMessage = fullPath != null ? $"換好了：{name}。關掉視窗（{DevModeSpec.HotkeyText}）就可以走過去看她" : wardrobe ? $"換回{name}了" : "換回原本的模型了";
            }
            finally
            {
                Busy = false;
            }
        }

        /// <summary>換場景、重開遊戲時：試穿的覆寫清掉（回到定義檔的模型；有設定衣櫃時是衣櫃今天選的那一套）。</summary>
        public static void Forget()
        {
            CharacterLoader.ClearModelOverride(CharacterIds.Heroine);
        }

        static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), System.StringComparison.OrdinalIgnoreCase);
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
