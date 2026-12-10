using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 換地點（DESIGN.md §4.4 的 LocationService）：畫面淡出 → 刪掉目前的地點 → 從定義檔建出新的地點 → 玩家站到出生點 →
    /// 有乘客的地點放進乘客 → 發出「進入地點」訊號（§3.2）→ 淡入。換地點不做強制的鏡頭移動（§2.10），只用淡出淡入。
    /// <list type="bullet">
    /// <item>女主角：新地點有 <c>heroine_*</c> 出生點時她站在那裡，沒有就不在場。<b>Private 地點她預設不在場</b>：
    /// 和她一起進入「保證只有兩人」的地點，必須是事件在她明確同意之後的結果（R4、R17）。唯一的入口是「同行」
    /// （Core 的 <see cref="Company"/>：只能從被接受的同意建立，綁那個地點和那一天，見 <see cref="HeroineMayEnterPrivate"/>）。
    /// 換地點（除錯的 F8、預覽場景）沒有同行，不能繞過同意把兩人放進去，也不會發出「Private、兩人在場」的訊號。</item>
    /// <item>事件或對話進行中、手上拿著東西時不能換（地點刪掉時，事件要用的東西也會一起不見）。</item>
    /// <item>你坐著時先站起來（和按 E 站起來一樣經過意圖路由器）。</item>
    /// </list>
    /// M5 的通勤循環會用它在月台、車廂、街道之間切換；現在先接在除錯面板的 F8。
    /// </summary>
    public sealed class LocationSwitcher : MonoBehaviour
    {
        public const float FadeSeconds = 0.35f;

        GameState _state;
        InteractionRouter _router;
        IPlayerRig _player;
        Camera _camera;
        PassengerCrowd _passengers;
        EventRunner _events;
        IReadOnlyList<LocationDefinition> _locations;
        float _fade;
        Texture2D _black;

        public LocationRoot Current { get; private set; }
        public bool IsTransitioning { get; private set; }

        /// <summary>
        /// 她在不在這個地點的額外條件（通勤流程設定：她今天沒搭這班車、或已經各自回家時，就不在場）。
        /// 沒有設定時，只看地點有沒有她的出生點、是不是 Public。
        /// </summary>
        public Func<LocationRoot, bool> HeroineFilter { get; set; }

        /// <summary>進入地點之後（地點建好、玩家和她都放好、訊號發出去之後）通知：通勤流程在這時候放出入口。</summary>
        public event Action<LocationRoot> Entered;
        public IReadOnlyList<LocationDefinition> Locations => _locations;
        /// <summary>
        /// 放乘客時用的「第幾天」：通勤流程把它固定在出發那天（末班車過了午夜，乘客還是出發那天的安排）。
        /// 沒有設定時用時鐘的日期。
        /// </summary>
        public int? PassengerSeedDay { get; set; }

        /// <summary>最近一次換地點失敗的原因（除錯面板顯示）。</summary>
        public string LastMessage { get; private set; } = string.Empty;

        public void Init(GameState state, InteractionRouter router, IPlayerRig player, Camera camera,
            PassengerCrowd passengers, EventRunner events, IReadOnlyList<LocationDefinition> locations)
        {
            _state = state;
            _router = router;
            _player = player;
            _camera = camera;
            _passengers = passengers;
            _events = events;
            _locations = locations ?? new List<LocationDefinition>();
        }

        /// <summary>換掉玩家（VR 玩家不能用、退回桌面時）：之後換地點時放的是新的玩家，鏡頭背景色也設在新的鏡頭上。</summary>
        public void ReplacePlayer(IPlayerRig player, Camera camera)
        {
            _player = player;
            _camera = camera;
        }

        /// <summary>開機時建好的第一個地點：記下來並發出「進入地點」訊號。</summary>
        public void Adopt(LocationRoot location)
        {
            Current = location;
            Publish(location);
            Entered?.Invoke(location);
        }

        /// <summary>
        /// 她在這個地點要不要坐下、坐哪個位子（例如通勤時比較空的電車上她會坐著，你可以選擇坐她旁邊）；
        /// 回傳 null 就站在 <c>heroine_*</c> 出生點。由通勤流程設定。
        /// </summary>
        public Func<LocationRoot, SeatSpot> HeroineSeat { get; set; }

        /// <summary>
        /// true：不管地點和流程，她都不在場。預設 false。2026-12-06 以前 VR 模式會設成 true（R13、R16 的 VR 處理還沒做）；
        /// 現在 VR 也有她，保留給之後需要暫時讓她不在場的情況。
        /// </summary>
        public bool HideHeroine { get; set; }

        /// <summary>
        /// 她在這個地點站哪一個 <c>heroine_*</c> 出生點（同一個地點有好幾個時，由通勤流程指定，例如月台上「等車」和「下車後在你旁邊」）；
        /// 回傳 null 或找不到時用第一個。
        /// </summary>
        public Func<LocationRoot, string> HeroineSpawn { get; set; }

        Func<LocationRoot, bool> EffectiveHeroineFilter => HideHeroine ? (Func<LocationRoot, bool>)(_ => false) : HeroineFilter;

        /// <summary>
        /// 她能不能進這個 Private 地點（R17）：今天她答應過和你一起來這裡（同行，<see cref="Company.Allows"/>）。
        /// 「今天」照事件用的日子（通勤時是出發那天）。沒有同行、目的地不是這裡、或已經隔天，都不行。
        /// </summary>
        public bool HeroineMayEnterPrivate(LocationRoot location)
        {
            if (_state == null || location == null || location.Definition == null) return false;
            int today = _events != null ? _events.Today : _state.Clock.Day;
            if (_state.Company.Allows(CharacterIds.Heroine, location.Definition.id, today)) return true;
            // 第八批 W4-B（nights）：去同行目的地的路上被困住的地方（受困的電梯：她答應來你家、電梯真的困住時；由通勤流程判斷）
            return HeroinePrivateEnRoute != null && HeroinePrivateEnRoute(location);
        }

        /// <summary>
        /// 第八批 W4-B（nights）：去同行目的地的路上，她能不能在這個 Private 地點（R17：只在同行成立的那一天、真的被困在路上時；由通勤流程設定）。
        /// 沒有設定時沒有這條路（照原本只看同行的目的地）。
        /// </summary>
        public Func<LocationRoot, bool> HeroinePrivateEnRoute { get; set; }

        /// <summary>依目前的條件重新決定她在不在目前的地點（例如通勤流程換了階段，或她的模型剛載入完成）。</summary>
        public void RefreshHeroine()
        {
            Place(Current);
        }

        void Place(LocationRoot location)
        {
            PlaceHeroine(location, EffectiveHeroineFilter, HeroineSeat, HeroineMayEnterPrivate(location),
                location != null && HeroineSpawn != null ? HeroineSpawn(location) : null);
        }

        /// <summary>
        /// 不換地點的淡出淡入：畫面變黑時執行 midway（例如她回家了、讓她離開），再淡入。換地點、事件、對話進行中不能用。
        /// 用來表現「一段不演出來的過程」，不做強制的鏡頭移動（§2.10）。
        /// </summary>
        public bool TryBlink(Action midway, out string whyNot)
        {
            whyNot = WhyNotNow();
            if (whyNot != null) return false;
            StartCoroutine(Blink(midway));
            return true;
        }

        IEnumerator Blink(Action midway)
        {
            IsTransitioning = true;
            yield return Fade(0f, 1f);
            midway?.Invoke();
            yield return null;
            yield return Fade(1f, 0f);
            IsTransitioning = false;
        }

        /// <summary>
        /// 在同一個地點裡，她出現或消失之後（例如切換桌面／VR）：照換地點時的順序，先放她、再重新排乘客，
        /// 乘客才不會站在她身上或坐她的位子。
        /// </summary>
        public void RefreshHeroineAndPassengers()
        {
            RefreshHeroine();
            if (_passengers != null && _state != null && Current != null)
                _passengers.Populate(Current, _passengers.TargetDensity, _state.Seed, PassengerSeedDay ?? _state.Clock.Day);
        }

        /// <summary>現在能不能換地點；不能時回傳原因。</summary>
        public string WhyNotNow()
        {
            if (IsTransitioning) return "正在換地點";
            if (_events != null && _events.ActiveScript != null) return "事件進行中";
            if (_events != null && _events.Dialogue != null && _events.Dialogue.IsRunning) return "對話進行中";
            if (_router != null && (_router.HeldIn(HandSide.Right) != null || _router.HeldIn(HandSide.Left) != null)) return "手上拿著東西";
            return null;
        }

        /// <summary>換到另一個地點（淡出淡入）。不能換時回傳 false 和原因。</summary>
        public bool TryEnter(LocationDefinition definition, string spawnId, out string whyNot)
        {
            whyNot = definition == null || definition.prefab == null ? "地點定義檔沒有 prefab" : WhyNotNow();
            if (whyNot != null)
            {
                LastMessage = $"不能換地點：{whyNot}";
                return false;
            }
            if (_router != null && _router.IsSeated)
            {
                IntentResult stood = _router.Submit(Intent.Stand());
                if (!stood.Accepted)
                {
                    whyNot = "你現在站不起來：" + stood.Reason;
                    LastMessage = $"不能換地點：{whyNot}";
                    return false;
                }
            }
            LastMessage = $"換到 {definition.displayName}";
            StartCoroutine(Enter(definition, spawnId));
            return true;
        }

        /// <summary>清單裡的下一個地點（F8 用）；清單是空的時回傳 null。</summary>
        public LocationDefinition Next()
        {
            if (_locations.Count == 0) return null;
            int index = -1;
            for (int i = 0; i < _locations.Count; i++)
                if (Current != null && _locations[i] == Current.Definition) index = i;
            return _locations[(index + 1) % _locations.Count];
        }

        IEnumerator Enter(LocationDefinition definition, string spawnId)
        {
            IsTransitioning = true;
            yield return Fade(0f, 1f);

            _passengers?.Clear();
            if (Current != null) Destroy(Current.gameObject);
            Current = null;
            yield return null; // 等舊地點真的刪掉（座位、碰撞體、LocationRoot.Current）再建新的

            LocationRoot location = GameRoot.CreateLocation(definition);
            Current = location;
            if (_camera != null) _camera.backgroundColor = location.CameraBackground;
            LocationSpawnPoint spawn = location.FindSpawnOrDefault(spawnId);
            if (_player != null && spawn != null) _player.PlaceAt(spawn.Position, spawn.Facing);
            Place(location);
            if (_passengers != null && _state != null)
                _passengers.Populate(location, _passengers.TargetDensity, _state.Seed, PassengerSeedDay ?? _state.Clock.Day);
            Publish(location);
            Entered?.Invoke(location);

            yield return null;
            yield return Fade(1f, 0f);
            IsTransitioning = false;
        }

        /// <summary>
        /// 女主角站到這個地點的 <c>heroine_*</c> 出生點；沒有就讓她不在場。seatFor 給了座位時，她直接坐在那個位子上（一出場就坐著）。
        /// 她的模型載入要幾秒，載入完成時如果玩家已經換了地點，GameRoot 也會呼叫這裡把她放到正確的地方。
        /// </summary>
        /// <param name="privateAllowed">這個地點是 Private 時，她能不能在場（只有同行允許時才是 true，R17）。</param>
        /// <param name="spawnId">指定要站的 <c>heroine_*</c> 出生點；null 或找不到時用第一個。</param>
        public static void PlaceHeroine(LocationRoot location, Func<LocationRoot, bool> filter = null,
            Func<LocationRoot, SeatSpot> seatFor = null, bool privateAllowed = false, string spawnId = null)
        {
            CharacterActor heroine = CharacterActor.FindIncludingInactive(CharacterIds.Heroine);
            if (heroine == null || location == null) return;
            LocationSpawnPoint spot = filter == null || filter(location) ? HeroineSpotFor(location, privateAllowed, spawnId) : null;
            if (spot == null)
            {
                heroine.gameObject.SetActive(false);
                return;
            }
            heroine.gameObject.SetActive(true);
            // 沒有模型（膠囊佔位）時不能坐，照樣站著
            SeatSpot seat = heroine.Body != null && seatFor != null ? seatFor(location) : null;
            if (seat != null)
            {
                if (heroine.Body.Seat != seat) heroine.Body.SitOn(seat, animate: false);
                return;
            }
            // 不管原本的座位還在不在（可能跟著舊地點刪掉了），都變回站姿再放到位置上
            if (heroine.Body != null) heroine.Body.ResetToStanding();
            heroine.transform.SetPositionAndRotation(spot.Position, spot.Facing);
        }

        /// <summary>
        /// 她在這個地點的位置：指定的 <c>heroine_*</c> 出生點，沒指定（或找不到）就用第一個。沒有出生點時回傳 null（她不在場）。
        /// 地點是 Private 時，只有 privateAllowed（同行允許，R17）才有位置；預設一律不在場。
        /// </summary>
        public static LocationSpawnPoint HeroineSpotFor(LocationRoot location, bool privateAllowed = false, string spawnId = null)
        {
            if (location == null) return null;
            if (location.Definition != null && location.Definition.privacy == LocationPrivacy.Private && !privateAllowed) return null;
            if (!string.IsNullOrEmpty(spawnId) && spawnId.StartsWith("heroine_"))
            {
                LocationSpawnPoint named = location.FindSpawn(spawnId);
                if (named != null) return named;
            }
            foreach (LocationSpawnPoint s in location.Spawns)
                if (s.Id.StartsWith("heroine_")) return s;
            return null;
        }

        void Publish(LocationRoot location)
        {
            if (_state == null || location == null) return;
            var participants = new List<string> { CharacterIds.Player };
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine != null && heroine.gameObject.activeInHierarchy) participants.Add(CharacterIds.Heroine);
            LocationDefinition d = location.Definition;
            _state.Signals.PublishLocationEntered(new LocationVisit(location.Id, d != null ? d.privacy : LocationPrivacy.Public, participants));
        }

        IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                _fade = Mathf.Lerp(from, to, t / FadeSeconds);
                yield return null;
            }
            _fade = to;
        }

        void OnGUI()
        {
            if (_fade <= 0f) return;
            if (_black == null)
            {
                _black = new Texture2D(1, 1);
                _black.SetPixel(0, 0, Color.black);
                _black.Apply();
            }
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, _fade);
            GUI.depth = -1000;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _black);
            GUI.color = previous;
        }

        void OnDestroy()
        {
            if (_black != null) Destroy(_black);
        }
    }
}
