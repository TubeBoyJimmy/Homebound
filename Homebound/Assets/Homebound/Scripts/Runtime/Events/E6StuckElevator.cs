using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E6 電梯受困（第八批 W4-B nights，一般版本；DESIGN.md §2.7 的 E6）：她答應來你家（道別時的 <c>come_over</c>，同行：你的住處）、
    /// 兩個人一起搭公寓電梯，電梯走到一半停住。通勤流程（<c>CommuteLoop.Nights.cs</c>）換到受困的電梯
    /// （<c>apartment_elevator_stuck</c>，Private：同一座電梯，主燈熄了、只剩停電燈），兩個人的位置照搬，然後開始這個事件。
    /// 台詞在 <c>Dialogue/Nights/E6_StuckElevator.yarn</c>。事件結束之後流程把時間往後跳四十分鐘（救援是場景切換），回到正常的電梯，
    /// 接回到你家的流程（E13 照常）。
    /// <list type="bullet">
    /// <item><b>什麼時候</b>：不是她第一次來你家（E13 留下的旗標 <c>visited</c>，或回憶 <c>she_visited</c>）、整份存檔只發生一次
    /// （定義檔的 oncePerSave，加上 <see cref="DoneFlag"/>、回憶 <c>stuck_elevator</c>）、符合條件的那一趟一半的機會（定義檔的 chance；
    /// 用存檔種子加天數算，同一份存檔同一天結果一樣）。自動事件關著時不發生；除錯面板 Ctrl+F6 強制（只跳過機率，其他條件照樣要符合）。</item>
    /// <item><b>戲</b>：她有點怕看不到外面的小空間（<c>afraid_of_small_spaces</c>，會開始數數字）。知道 → 燈一暗就有「記得」的選項；
    /// 不知道 → 她先說「還好啦」，你注意到她在小聲數數字，她自己說出來。中段叫話題的選單（還有額度時），她也會為了分心問你的事。
    /// 一路敷衍（每個有冷淡選項的選單都選最冷淡的）不留回憶，也不扣分。</item>
    /// <item>對講機只交代一句「維修人員大約四十分鐘後到」，之後沒有任何人在聽：<b>沒有任何「被聽到、被看到」的判斷</b>（R15）。</item>
    /// <item><b>沒有接觸</b>（R13）、<b>這個事件裡沒有任何同意請求</b>：同行只代表她在場（R11）。外套借她墊著坐是旁白
    /// （她的模型沒有坐地板的姿勢，見 tools-nights/results/verify-with-heroine.md）。</item>
    /// </list>
    /// 對話裡的動作（<c>&lt;&lt;event 名稱&gt;&gt;</c>）：<see cref="IntercomAction"/> 對講機的聲音、<see cref="PhoneLightAction"/> 把手機的手電筒打開放在地上
    /// （螢幕朝下，光打在天花板上：一盞很弱的燈，她的臉看得比較清楚）。
    /// 兩個檢查（DESIGN.md §1.6）：沒有任何數值因為她沒有主動、也沒有答應的接觸而上升（這裡沒有接觸）；
    /// 沒有任何玩法要靠旁觀者「沒發現」（受困的電梯是獨立的 Private 地點，不掛乘客系統，R18）。
    /// </summary>
    public sealed class E6StuckElevator : DialogueEvent
    {
        public const string EventId = "E6_stuck_elevator";
        public const string Node = "E6_Stuck";
        /// <summary>受困的電梯（地點的 id）。</summary>
        public const string LocationId = "apartment_elevator_stuck";
        /// <summary>這一份存檔困過了（不管有沒有好好陪她都設；回憶 stuck_elevator 只在好的那條路上留）。</summary>
        public const string DoneFlag = "nights_stuck_elevator";
        public const string MemoryId = "stuck_elevator";
        public const string IntercomAction = "intercom";
        public const string PhoneLightAction = "phone_light";
        /// <summary>手機的手電筒（場景裡的物件名稱；測試、截圖找它）。</summary>
        public const string PhoneLightName = "【E6】手機的手電筒";

        protected override string StartNode => Node;

        /// <summary>手機的手電筒打開了沒（這一次事件裡）。</summary>
        public bool PhoneLightOn { get; private set; }

        protected override void OnBegin()
        {
            // 困過了：不管接下來怎麼選都記下來（整份存檔只發生一次；回憶另外只在好的那條路上留）
            Session.SetFlag(DoneFlag);
            base.OnBegin();
        }

        protected override bool OnDialogueAction(string name)
        {
            switch (name)
            {
                case IntercomAction:
                    PlayPlaceholder(Sounds.DoorChime, 0.35f, 1.7f);
                    return true;
                case PhoneLightAction:
                    PhoneLightOn = PlacePhoneLight(LocationRoot.Current) != null || PhoneLightOn;
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 開始前的場景條件：她在這裡、現在的地點是受困的電梯（只在通勤流程把兩個人帶進來之後）。
        /// </summary>
        public static string WhyNotNow(EventRunner runner)
        {
            if (LocationRoot.Current == null || LocationRoot.Current.Id != LocationId) return "不在受困的電梯裡";
            return DialogueEvent.HeroineMustBePresent(runner);
        }

        /// <summary>
        /// 把手機的手電筒打開、螢幕朝下放在地上（兩個人中間）：地上一支手機、背面一個小亮點；光打在天花板上反射下來，
        /// 所以燈放在天花板下面、很弱、偏白（停電燈是暖色的）。跟著地點一起刪掉。已經有了就不再放。
        /// </summary>
        public static GameObject PlacePhoneLight(LocationRoot location)
        {
            if (location == null) return null;
            Transform existing = location.transform.Find(PhoneLightName);
            if (existing != null) return existing.gameObject;
            var root = new GameObject(PhoneLightName);
            root.transform.SetParent(location.transform, false);
            root.transform.localPosition = NightsSpec.PhoneOnFloor;
            // 手機本身：深色的薄板（螢幕朝下），背面的閃光燈是一個小亮點
            var phone = new GameObject("手機");
            phone.transform.SetParent(root.transform, false);
            phone.transform.localScale = new Vector3(0.072f, 0.008f, 0.150f);
            phone.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            phone.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            phone.AddComponent<MeshRenderer>().sharedMaterial = PhoneBodyMaterial;
            var flash = new GameObject("閃光燈");
            flash.transform.SetParent(root.transform, false);
            flash.transform.localScale = new Vector3(0.008f, 0.002f, 0.008f);
            flash.transform.localPosition = new Vector3(0.02f, 0.009f, 0.055f);
            flash.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            flash.AddComponent<MeshRenderer>().sharedMaterial = PhoneFlashMaterial;
            // 天花板反射下來的光（手機在地上，燈在天花板下面）
            var bounce = new GameObject("天花板反射的光");
            bounce.transform.SetParent(root.transform, false);
            bounce.transform.localPosition = new Vector3(0f, NightsSpec.PhoneBounceHeight, 0f);
            Light light = bounce.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = NightsSpec.PhoneLightColor;
            light.intensity = NightsSpec.PhoneLightIntensity;
            light.range = NightsSpec.PhoneLightRange;
            light.shadows = LightShadows.None;
            return root;
        }

        // 手機的兩個小材質：整個遊戲共用一份（第一次用到時建，不跟著地點刪：只有兩個，不會越來越多）
        static Material s_phoneBody;
        static Material s_phoneFlash;

        static Material PhoneBodyMaterial
        {
            get
            {
                if (s_phoneBody != null) return s_phoneBody;
                s_phoneBody = new Material(CarMeshes.DefaultMaterial) { name = "E6PhoneBody" };
                s_phoneBody.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
                s_phoneBody.SetFloat("_Smoothness", 0.7f);
                return s_phoneBody;
            }
        }

        static Material PhoneFlashMaterial
        {
            get
            {
                if (s_phoneFlash != null) return s_phoneFlash;
                s_phoneFlash = new Material(CarMeshes.DefaultMaterial) { name = "E6PhoneFlash" };
                s_phoneFlash.SetColor("_BaseColor", Color.black);
                s_phoneFlash.EnableKeyword("_EMISSION");
                s_phoneFlash.SetColor("_EmissionColor", Color.white * 4f);
                return s_phoneFlash;
            }
        }

        /// <summary>先用現有的聲音頂著（需要的聲音寫在回報：電梯頓住、對講機、機廠的環境聲）。</summary>
        internal static void PlayPlaceholder(string sound, float volume, float pitch)
        {
            AudioService service = AudioService.Current;
            if (service != null) service.Play(sound, volume, pitch);
        }
    }
}
