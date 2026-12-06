using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Passengers
{
    /// <summary>乘客有多少（DESIGN.md §2.3 的三個時段，加上「沒人」）。正式的「依時段決定」等 M5 的時鐘開始走再接上。</summary>
    public enum PassengerDensity
    {
        /// <summary>沒有乘客（測試、除錯用；營運中的列車不會出現，R18）。</summary>
        Empty = 0,
        /// <summary>人很少（末班車）：座位坐了一成多，沒有人站。</summary>
        Few = 1,
        /// <summary>有空位（加班時段）：座位坐了六成，少數人站著。</summary>
        Some = 2,
        /// <summary>擁擠（準時下班的尖峰）：座位幾乎坐滿，吊環前和門邊都站滿。</summary>
        Crowded = 3,
    }

    /// <summary>
    /// 背景乘客（DESIGN.md §4.4 的 Passengers）：進入有乘客的公共地點時，依人數設定把乘客放到座位和 <see cref="PassengerSpot"/> 上。
    /// <list type="bullet">
    /// <item>全部是成年的通勤族（R1–R3），外觀見 <see cref="PassengerLook"/>。</item>
    /// <item>純粹是背景（R15）：乘客不會和玩家、女主角互動，也不會「注意到」任何事；沒有任何東西會讀取乘客的狀態。</item>
    /// <item>只在定義檔 <c>hasPassengers</c> 的地點出現；Private 地點一律沒有（R18）。</item>
    /// <item>乘客不能被抓、被按、收東西（R12–R14），只有走路範圍（<see cref="PassengerPresence"/>）。</item>
    /// <item>女主角的位置（<c>heroine_*</c> 出生點）周圍 <see cref="HeroineClearance"/> 公尺內不放乘客：她旁邊的座位、
    /// E1 員工證掉落的地方、她坐下要用的座位都留空。玩家的起點周圍也留空。</item>
    /// <item>用「存檔種子＋第幾天＋地點」決定誰坐哪裡（<see cref="DeterministicRandom"/>），同一份存檔重玩結果相同。</item>
    /// </list>
    /// </summary>
    public sealed class PassengerCrowd : MonoBehaviour
    {
        /// <summary>
        /// 開機時的人數。時鐘固定在 18:40（尖峰）還沒開始走，但先不要預設滿員：用「有空位」，可以用除錯面板（F7）切換。
        /// 正式的「依時段決定人數」等時鐘開始走再做（STATUS.md 待你決定）。
        /// </summary>
        public const PassengerDensity DefaultDensity = PassengerDensity.Some;

        /// <summary>測試用：設定之後，開機時一律用這個人數（例如 M4 以前的測試需要空的車廂）。</summary>
        public static PassengerDensity? DensityOverride;

        /// <summary>
        /// 每次進 Play Mode 都清掉測試留下的設定：專案關掉了「進 Play Mode 時重新載入程式」（Enter Play Mode Options），
        /// 靜態欄位會一直留著，不清的話跑完測試再按 Play，車上會是空的。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestOverride()
        {
            DensityOverride = null;
        }

        /// <summary>女主角出生點周圍不放乘客的半徑（公尺）。</summary>
        public const float HeroineClearance = 1.2f;
        /// <summary>玩家起點周圍不放站著的乘客的半徑（公尺），不然一開始就可能被包圍。</summary>
        public const float PlayerStartClearance = 0.9f;

        GameObject _model;
        RuntimeAnimatorController _controller;
        Transform _container;
        readonly List<CharacterBody> _passengers = new List<CharacterBody>();

        /// <summary>現在車上實際的人數設定（沒有乘客的地點是 Empty）。</summary>
        public PassengerDensity Density { get; private set; } = PassengerDensity.Empty;
        /// <summary>想要的人數設定：換到有乘客的地點時用這個（在沒有乘客的地點也記得）。</summary>
        public PassengerDensity TargetDensity { get; private set; } = DefaultDensity;
        public int Count => _passengers.Count;
        public IReadOnlyList<CharacterBody> Passengers => _passengers;
        public LocationRoot Location { get; private set; }
        public bool HasModel => _model != null && _controller != null;

        /// <summary>乘客座位的比例。</summary>
        public static float SeatFraction(PassengerDensity density)
        {
            switch (density)
            {
                case PassengerDensity.Few: return 0.15f;
                case PassengerDensity.Some: return 0.6f;
                case PassengerDensity.Crowded: return 0.95f;
                default: return 0f;
            }
        }

        /// <summary>站著的位置（<see cref="PassengerSpot"/>）有人站的比例。</summary>
        public static float StandFraction(PassengerDensity density)
        {
            switch (density)
            {
                case PassengerDensity.Some: return 0.15f;
                case PassengerDensity.Crowded: return 0.75f;
                default: return 0f;
            }
        }

        public static string DisplayName(PassengerDensity density)
        {
            switch (density)
            {
                case PassengerDensity.Few: return "人很少（末班車）";
                case PassengerDensity.Some: return "有空位（加班）";
                case PassengerDensity.Crowded: return "擁擠（尖峰）";
                default: return "沒有乘客";
            }
        }

        /// <summary>設定想要的人數，下次進入有乘客的地點時用（通勤流程依時段設定：尖峰擁擠、加班有空位、末班車人很少）。</summary>
        public void SetTargetDensity(PassengerDensity density)
        {
            TargetDensity = density;
        }

        /// <summary>乘客的模型（Quaternius 的人偶，在內容清單指定）和動畫（和女主角共用同一個 Animator）。</summary>
        public void Init(GameObject model, RuntimeAnimatorController controller)
        {
            _model = model;
            _controller = controller;
        }

        /// <summary>依人數把乘客放進地點。會先清掉原本的乘客。</summary>
        public void Populate(LocationRoot location, PassengerDensity density, int seed, int day)
        {
            Clear();
            Location = location;
            TargetDensity = density;
            Density = density;
            if (location == null || density == PassengerDensity.Empty) return;
            LocationDefinition definition = location.Definition;
            if (definition == null || !definition.hasPassengers)
            {
                Density = PassengerDensity.Empty;
                return;
            }
            if (definition.privacy == LocationPrivacy.Private)
            {
                Density = PassengerDensity.Empty;
                Debug.LogError($"地點 {location.Id} 是 Private，不能有乘客（R18）");
                return;
            }
            if (!HasModel)
            {
                Density = PassengerDensity.Empty;
                Debug.LogWarning("內容清單沒有指定乘客模型，車上不會有乘客");
                return;
            }

            _container = new GameObject("Passengers").transform;
            _container.SetParent(location.transform, false);
            DeterministicRandom rng = DeterministicRandom.For(seed, day, "passengers:" + location.Id);

            var heroineSpots = new List<Vector3>();
            foreach (LocationSpawnPoint s in location.Spawns)
                if (s.Id.StartsWith("heroine_")) heroineSpots.Add(s.Position);
            LocationSpawnPoint start = location.FindSpawn(LocationRoot.DefaultSpawnId);

            var seats = new List<SeatSpot>();
            foreach (SeatSpot seat in location.GetComponentsInChildren<SeatSpot>())
                if (!seat.IsOccupied && FarFromAll(seat.SitPosition, heroineSpots, HeroineClearance)) seats.Add(seat);
            Shuffle(seats, rng);
            int seated = Mathf.RoundToInt(seats.Count * SeatFraction(density));
            for (int i = 0; i < seated; i++) SpawnSeated(seats[i], rng);

            var spots = new List<PassengerSpot>();
            foreach (PassengerSpot spot in location.PassengerSpots)
            {
                if (spot.Pose != PassengerPose.Stand) continue;
                if (!FarFromAll(spot.Position, heroineSpots, HeroineClearance)) continue;
                if (start != null && Flat(spot.Position - start.Position).magnitude < PlayerStartClearance) continue;
                spots.Add(spot);
            }
            Shuffle(spots, rng);
            int standing = Mathf.RoundToInt(spots.Count * StandFraction(density));
            for (int i = 0; i < standing; i++) SpawnStanding(spots[i], rng);
        }

        /// <summary>清掉所有乘客，座位空出來。</summary>
        public void Clear()
        {
            foreach (CharacterBody body in _passengers)
            {
                if (body == null) continue;
                body.StandUp(animate: false);
                Destroy(body.gameObject);
            }
            _passengers.Clear();
            if (_container != null) Destroy(_container.gameObject);
            _container = null;
            Density = PassengerDensity.Empty;
        }

        void SpawnSeated(SeatSpot seat, DeterministicRandom rng)
        {
            CharacterBody body = CreatePassenger(rng, "坐著的乘客");
            if (body == null) return;
            body.SitOn(seat, animate: false);
            body.Animator.Play(CharacterAnimatorIds.SitIdle, 0, (float)rng.NextDouble());
            body.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        void SpawnStanding(PassengerSpot spot, DeterministicRandom rng)
        {
            CharacterBody body = CreatePassenger(rng, "站著的乘客");
            if (body == null) return;
            body.transform.SetPositionAndRotation(spot.Position, spot.Facing);
            body.Animator.Play(CharacterAnimatorIds.StandIdle, 0, (float)rng.NextDouble());
            body.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        CharacterBody CreatePassenger(DeterministicRandom rng, string label)
        {
            GameObject go = Instantiate(_model, _container);
            go.name = label;
            Animator animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = _controller;
            animator.applyRootMotion = false;
            // 先一定要更新骨頭：坐下前要量坐姿的臀部位置，還沒畫過的角色如果被剔除，量到的會是 T-pose（坐好之後再改回剔除）
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // 每個人的動作快慢、起始時間都不一樣，不會整車一起呼吸
            animator.speed = 0.9f + 0.2f * (float)rng.NextDouble();
            if (!PassengerLook.Apply(go, animator, PassengerLook.Variant.Pick(rng)))
                Debug.LogWarning("乘客模型不是預期的人形人偶，外觀沒有分區上色");

            // 準心會被乘客擋住（不會穿過乘客抓到後面的吊環），但乘客本身不是可以互動的對象
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.85f, 0f);
            capsule.height = 1.7f;
            capsule.radius = 0.2f;
            go.AddComponent<PassengerPresence>();
            CharacterBody body = go.AddComponent<CharacterBody>();
            body.PublicModesty = false; // 乘客穿褲子，不需要通勤包和深色布料（端莊模式是女主角的窄裙用的）
            body.Init(animator);
            _passengers.Add(body);
            return body;
        }

        static bool FarFromAll(Vector3 position, List<Vector3> points, float radius)
        {
            foreach (Vector3 p in points)
                if (Flat(position - p).magnitude < radius) return false;
            return true;
        }

        static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        static void Shuffle<T>(List<T> list, DeterministicRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void OnDestroy()
        {
            Clear();
        }
    }
}
