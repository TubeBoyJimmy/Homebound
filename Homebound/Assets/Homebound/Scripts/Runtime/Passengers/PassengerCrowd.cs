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
    /// <item>全部是成年的通勤族（R1–R3）。外觀有兩種來源：乘客母版（<see cref="PassengerCatalog"/>、<see cref="PassengerModelBank"/>，
    /// 2026-12-07 起）；沒有母版檔時用人偶（<see cref="PassengerLook"/>）。</item>
    /// <item>純粹是背景（R15）：乘客不會和玩家、女主角互動，也不會「注意到」任何事；沒有任何東西會讀取乘客的狀態。</item>
    /// <item>只在定義檔 <c>hasPassengers</c> 的地點出現；Private 地點一律沒有（R18）。</item>
    /// <item>乘客不能被抓、被按、收東西（R12–R14），只有走路範圍（<see cref="PassengerPresence"/>）。</item>
    /// <item>女主角的位置（<c>heroine_*</c> 出生點）周圍 <see cref="HeroineClearance"/> 公尺內不放乘客：她旁邊的座位、
    /// E1 員工證掉落的地方、她坐下要用的座位都留空。玩家的起點周圍也留空。</item>
    /// <item>用「存檔種子＋第幾天＋地點」決定誰坐哪裡（<see cref="DeterministicRandom"/>），同一份存檔重玩結果相同。
    /// 位置和外觀分兩遍、用兩串亂數：先排位置（和 2026-12-07 之前抽的順序一樣），再決定外觀；換外觀的做法不會動到誰坐哪裡。</item>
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
        PassengerCatalog _catalog;
        Transform _container;
        readonly List<CharacterBody> _passengers = new List<CharacterBody>();

        /// <summary>一位乘客的位置（第一遍排出來的）：坐哪個座位，或站在哪個位置；以及原本那串亂數抽出來的動作快慢、起始時間、人偶的外觀。</summary>
        struct Placement
        {
            public SeatSpot Seat;
            public PassengerSpot Spot;
            public float Speed;
            public float Phase;
            public PassengerLook.Variant Mannequin;
        }

        /// <summary>現在車上實際的人數設定（沒有乘客的地點是 Empty）。</summary>
        public PassengerDensity Density { get; private set; } = PassengerDensity.Empty;
        /// <summary>想要的人數設定：換到有乘客的地點時用這個（在沒有乘客的地點也記得）。</summary>
        public PassengerDensity TargetDensity { get; private set; } = DefaultDensity;
        public int Count => _passengers.Count;
        public IReadOnlyList<CharacterBody> Passengers => _passengers;
        public LocationRoot Location { get; private set; }
        /// <summary>有沒有乘客可以用的模型：有可以上場的母版，或內容清單有指定人偶。</summary>
        public bool HasModel => _controller != null && (_model != null || PassengerModelBank.HasUsableOutfit(PassengerModelBank.Templates(_catalog, _controller)));
        /// <summary>現在場上的乘客是不是母版（false：人偶，或沒有乘客）。</summary>
        public bool UsingMasters { get; private set; }
        /// <summary>最近一次選角的統計（用母版時才有；除錯、測試用）。</summary>
        public PassengerCasting.Stats LastCast { get; private set; }

        /// <summary>兩個座位的中心相距不到這麼遠算相鄰（公尺；座位寬約 0.46）。</summary>
        public const float SeatNeighbourDistance = 0.6f;
        /// <summary>只要有一個人是站著的，兩人相距不到這麼遠算相鄰（公尺）。</summary>
        public const float StandNeighbourDistance = 1.0f;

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

        /// <summary>
        /// 乘客的模型和動畫。catalog 是乘客母版的目錄：有母版檔時用母版；
        /// 沒有（或 <see cref="PassengerModelBank.ForceFallback"/>）時用 model（Quaternius 的人偶，在內容清單指定）。
        /// 這裡就先把母版載入（每個 Play 階段只載一次，約 1.4 秒），之後排乘客不用等。
        /// <para>controller 是角色共用的 Animator。傳進來的如果是某個角色自己換過片段的版本
        /// （AnimatorOverrideController，例如女主角 2026-12-08 起有她自己的站姿），乘客用它底下共用的那一個：
        /// 乘客的站姿自己另外換（<see cref="PassengerModelBank.StandController"/>），人偶照原本的待機動作。</para>
        /// </summary>
        public void Init(GameObject model, RuntimeAnimatorController controller, PassengerCatalog catalog = null)
        {
            _model = model;
            _controller = SharedControllerOf(controller);
            _catalog = catalog;
            PassengerModelBank.Templates(_catalog, _controller);
        }

        /// <summary>換過片段的 Animator（AnimatorOverrideController）底下共用的那一個；本來就是共用的就原樣回傳。</summary>
        public static RuntimeAnimatorController SharedControllerOf(RuntimeAnimatorController controller)
        {
            while (controller is AnimatorOverrideController overridden && overridden.runtimeAnimatorController != null)
                controller = overridden.runtimeAnimatorController;
            return controller;
        }

        /// <summary>這位乘客的身高（公尺）：母版是待機站姿的最高點 × 縮放，人偶是人偶原本的身高 × 縮放。不是乘客時回傳 0。</summary>
        public static float HeightOf(CharacterBody passenger)
        {
            return passenger != null && passenger.TryGetComponent(out PassengerPresence presence) ? presence.Height : 0f;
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
            IReadOnlyList<PassengerTemplate> templates = PassengerModelBank.Templates(_catalog, _controller);
            bool masters = PassengerModelBank.HasUsableOutfit(templates);
            if (_controller == null || (_model == null && !masters))
            {
                Density = PassengerDensity.Empty;
                Debug.LogWarning("內容清單沒有指定乘客模型，車上不會有乘客");
                return;
            }

            _container = new GameObject("Passengers").transform;
            _container.SetParent(location.transform, false);
            // 第一遍：位置。這一串亂數抽的順序和 2026-12-07 之前一樣（洗座位 → 每位坐著的人抽動作快慢、人偶外觀、起始時間 → 洗站位 → 每位站著的人照樣抽），
            // 所以同一份存檔、同一天、同一個地點，誰坐哪裡、誰站哪裡都和以前相同
            DeterministicRandom rng = DeterministicRandom.For(seed, day, "passengers:" + location.Id);
            var placements = new List<Placement>();

            var heroineSpots = new List<Vector3>();
            foreach (LocationSpawnPoint s in location.Spawns)
                if (s.Id.StartsWith("heroine_")) heroineSpots.Add(s.Position);
            LocationSpawnPoint start = location.FindSpawn(LocationRoot.DefaultSpawnId);

            var seats = new List<SeatSpot>();
            foreach (SeatSpot seat in location.GetComponentsInChildren<SeatSpot>())
                if (!seat.IsOccupied && FarFromAll(seat.SitPosition, heroineSpots, HeroineClearance)) seats.Add(seat);
            Shuffle(seats, rng);
            int seated = Mathf.RoundToInt(seats.Count * SeatFraction(density));
            for (int i = 0; i < seated; i++) placements.Add(Place(seats[i], null, rng));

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
            for (int i = 0; i < standing; i++) placements.Add(Place(null, spots[i], rng));

            // 第二遍：外觀。母版的外觀用另一串亂數，和位置互不影響；選角時就照「避免複製人」的規則排（PassengerCasting）
            UsingMasters = masters;
            List<PassengerCasting.Look> looks = null;
            if (masters)
            {
                DeterministicRandom lookRng = DeterministicRandom.For(seed, day, "passenger-look:" + location.Id);
                PassengerCasting.Pool pool = PassengerModelBank.CastingPool(_catalog, templates);
                // 背景裡不會有一個和你一模一樣的人（collect2；設計第 7.4 節）：男主角現在的臉＋髮型那幾張牌拿掉
                pool.ExcludedFaceHair = Protagonist.ProtagonistBody.FaceHairMasterIds(_catalog);
                looks = PassengerCasting.Cast(pool, placements.Count, Neighbours(placements), lookRng, out PassengerCasting.Stats stats);
                LastCast = stats;
            }
            for (int i = 0; i < placements.Count; i++)
            {
                Placement placement = placements[i];
                CharacterBody body = masters ? CreateFromLook(placement, templates, looks[i]) : CreateMannequin(placement);
                if (body == null) continue;
                if (placement.Seat != null)
                {
                    body.SitOn(placement.Seat, animate: false);
                    body.Animator.Play(CharacterAnimatorIds.SitIdle, 0, placement.Phase);
                    AimSeatedHead(body, placement, location);
                }
                else
                {
                    body.transform.SetPositionAndRotation(placement.Spot.Position, placement.Spot.Facing);
                    body.Animator.Play(CharacterAnimatorIds.StandIdle, 0, placement.Phase);
                }
                body.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        /// <summary>
        /// 坐著的背景人物看向這個地點「會看的東西」（<see cref="LocationRoot.GazeTargets"/>：電影院的銀幕…）：挑在他前方、夠近的裡面最近的一個。
        /// 沒有合適的就不加，照坐姿動畫原本的樣子（通勤的坐姿，頭微微低著）。每個人轉過去的程度不太一樣——
        /// 用已經抽好的起始時間算，不另外抽亂數（多抽一次，後面洗站位的結果就會不同）。
        /// </summary>
        static void AimSeatedHead(CharacterBody body, Placement placement, LocationRoot location)
        {
            if (body == null || placement.Seat == null || location == null || location.GazeTargets.Count == 0) return;
            Vector3 seat = placement.Seat.SeatCenter;
            Vector3 forward = Flat(placement.Seat.FacingDirection);
            bool found = false;
            float best = float.MaxValue;
            Vector3 target = default;
            foreach (GazeTarget candidate in location.GazeTargets)
            {
                Vector3 world = location.transform.TransformPoint(candidate.LocalPosition);
                Vector3 to = world - seat;
                float distance = to.magnitude;
                if (distance > candidate.MaxDistance || distance < PassengerSeatedGaze.MinDistance || distance >= best) continue;
                if (Vector3.Angle(forward, Flat(to)) > PassengerSeatedGaze.MaxYawDegrees) continue;
                found = true;
                best = distance;
                target = world;
            }
            if (!found) return;
            float weight = 0.72f + 0.24f * Mathf.Repeat(placement.Phase * 7.13f, 1f);
            body.gameObject.AddComponent<PassengerSeatedGaze>().Init(body.Animator, target, weight);
        }

        /// <summary>從原本那串亂數抽一位乘客的動作快慢、人偶外觀、起始時間（順序不能改：改了，後面洗站位的結果就會不同）。</summary>
        static Placement Place(SeatSpot seat, PassengerSpot spot, DeterministicRandom rng)
        {
            var placement = new Placement { Seat = seat, Spot = spot };
            // 每個人的動作快慢、起始時間都不一樣，不會整車一起呼吸
            placement.Speed = 0.9f + 0.2f * (float)rng.NextDouble();
            placement.Mannequin = PassengerLook.Variant.Pick(rng);
            placement.Phase = (float)rng.NextDouble();
            return placement;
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
            UsingMasters = false;
            LastCast = null;
        }

        /// <summary>誰和誰相鄰（選角用）：隔壁座位，或有人站著而且離得很近。</summary>
        static List<IReadOnlyList<int>> Neighbours(List<Placement> placements)
        {
            var positions = new Vector3[placements.Count];
            for (int i = 0; i < placements.Count; i++)
                positions[i] = placements[i].Seat != null ? placements[i].Seat.SitPosition : placements[i].Spot.Position;
            var result = new List<IReadOnlyList<int>>(placements.Count);
            for (int i = 0; i < placements.Count; i++)
            {
                var near = new List<int>();
                for (int j = 0; j < placements.Count; j++)
                {
                    if (j == i) continue;
                    bool bothSeated = placements[i].Seat != null && placements[j].Seat != null;
                    float limit = bothSeated ? SeatNeighbourDistance : StandNeighbourDistance;
                    if (Flat(positions[i] - positions[j]).magnitude < limit) near.Add(j);
                }
                result.Add(near);
            }
            return result;
        }

        /// <summary>人偶（沒有母版時的備援）：和 2026-12-07 之前一樣。</summary>
        CharacterBody CreateMannequin(Placement placement)
        {
            GameObject go = Instantiate(_model, _container);
            go.name = placement.Seat != null ? "坐著的乘客" : "站著的乘客";
            Animator animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = _controller;
            if (!PassengerLook.Apply(go, animator, placement.Mannequin))
                Debug.LogWarning("乘客模型不是預期的人形人偶，外觀沒有分區上色");
            // 人偶的膠囊照原本的尺寸（人偶本身 1.83 公尺，再照身高縮放）
            return Finish(go, animator, placement, 1.7f, null, placement.Mannequin.Height);
        }

        /// <summary>
        /// 母版：照選角的結果（<see cref="PassengerCasting.Look"/>）複製一份組合——某個母版的身體和衣服，配上同性別母版的頭髮和臉——
        /// 再上配色、髮色，照身高縮放。組合組不出來時退回這套衣服原本的樣子。
        /// </summary>
        CharacterBody CreateFromLook(Placement placement, IReadOnlyList<PassengerTemplate> templates, PassengerCasting.Look look)
        {
            PassengerTemplate outfit = templates[look.Outfit];
            PassengerTemplate hair = templates[look.Hair];
            PassengerTemplate face = templates[look.Face];
            PassengerComposition composition = PassengerModelBank.Compose(outfit, hair, face);
            if (composition == null)
            {
                hair = outfit;
                face = outfit;
                composition = PassengerModelBank.Compose(outfit, outfit, outfit);
            }
            if (composition == null) return _model != null ? CreateMannequin(placement) : null;

            float scale = Mathf.Lerp(composition.MinScale, composition.MaxScale, look.HeightT);
            GameObject go = Instantiate(composition.Prefab, _container);
            go.name = (placement.Seat != null ? "坐著的乘客 " : "站著的乘客 ") + outfit.Id;
            go.transform.localScale = new Vector3(scale, scale, scale);
            PassengerMasterEntry entry = outfit.Entry;
            PassengerOutfitPalette palette = entry.palettes.Count > 0 ? entry.palettes[Mathf.Abs(look.Palette) % entry.palettes.Count] : null;
            PassengerHairColor hairColor = _catalog != null && look.HairColor >= 0 && look.HairColor < _catalog.hairColors.Count
                ? _catalog.hairColors[look.HairColor]
                : null;
            PassengerModelBank.ApplyColors(go, composition, palette, hairColor);

            // 站著的姿勢：放鬆的站姿（每個人抽一種），不是角色共用的那個握拳、兩腳張開的待機動作
            Animator animator = go.GetComponent<Animator>();
            animator.runtimeAnimatorController = PassengerModelBank.StandController(outfit.Entry.sex, look.PoseT);
            CharacterBody body = Finish(go, animator, placement, composition.StandingHeight, outfit.Id, composition.StandingHeight * scale);
            // 母版的腿比人偶長（動漫比例）：坐下時臀部要貼到座面，腳用 IK 踩在地上（只有乘客這樣做，女主角的坐法不變）
            body.SeatHipsOnSurface = true;
            // 坐著時膝蓋開多少每個人不一樣：穿西裝褲的男性開一點，女性併攏
            bool male = entry.sex == PassengerSex.Male;
            body.KneeHalfGap = male ? Mathf.Lerp(0.075f, 0.115f, look.KneeT) : Mathf.Lerp(CharacterBody.SeatedKneeHalfGap, 0.07f, look.KneeT);
            body.FootHalfGap = male ? Mathf.Lerp(0.08f, 0.11f, look.KneeT) : Mathf.Lerp(CharacterBody.SeatedFootHalfGap, 0.07f, look.KneeT);

            var presence = go.GetComponent<PassengerPresence>();
            presence.HairId = hair.Id;
            presence.FaceId = face.Id;
            presence.HairColorId = hairColor != null ? hairColor.id : hair.Entry.naturalHairColor;
            presence.PaletteId = palette != null ? palette.id : "";
            presence.Skirt = entry.skirt; // R16：VR 的保護只看這個旗標
            return body;
        }

        /// <summary>乘客共通的設定：動畫、準心用的膠囊、走路範圍、身體。localHeight 是模型沒有縮放時的身高（膠囊跟著物件一起縮放）。</summary>
        CharacterBody Finish(GameObject go, Animator animator, Placement placement, float localHeight, string masterId, float height)
        {
            animator.applyRootMotion = false;
            // 先一定要更新骨頭：坐下前要量坐姿的臀部位置，還沒畫過的角色如果被剔除，量到的會是 T-pose（坐好之後再改回剔除）
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = placement.Speed;

            // 準心會被乘客擋住（不會穿過乘客抓到後面的吊環），但乘客本身不是可以互動的對象
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, localHeight * 0.5f, 0f);
            capsule.height = localHeight;
            capsule.radius = 0.2f;
            var presence = go.AddComponent<PassengerPresence>();
            presence.MasterId = masterId;
            presence.Height = height;
            CharacterBody body = go.AddComponent<CharacterBody>();
            // 乘客不用通勤包和深色布料（端莊模式是女主角的窄裙用的）。裙裝的乘客靠自己的裙子：要先過 R16 的低角度檢查才會上場，
            // VR 另外有貼近、趴低就不畫的保護（PassengerPresence.Skirt）
            body.PublicModesty = false;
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
