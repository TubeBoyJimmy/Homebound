using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 一個地點的根物件（DESIGN.md §4.4）：地點裡的所有東西都在它底下，刪掉它地點就整個消失。
    /// 它記得這個地點的定義檔、玩家可以走的範圍、出生點，以及鏡頭的背景色。
    /// <para>
    /// 規則：地點一律建在世界原點，同一時間只有一個地點。換地點時先刪掉舊的，再建新的。
    /// 用程式建的地點，把 <see cref="LocationBuilder"/> 和這個元件掛在同一個物件上：進入 Play Mode 時
    /// （<c>Awake</c>）會自動呼叫建造器；在 Editor 裡預覽時，自己呼叫 <see cref="BuildIfNeeded"/>。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocationRoot : MonoBehaviour
    {
        /// <summary>每個地點都要有的預設出生點。</summary>
        public const string DefaultSpawnId = "start";

        /// <summary>目前的地點：最後一個建好、還沒刪掉的。沒有任何地點時是 null。</summary>
        public static LocationRoot Current { get; private set; }

        /// <summary>
        /// 目前地點的可走範圍。沒有地點時（例如測試直接呼叫 <see cref="TrainCarBuilder.Build"/>）沿用車廂的範圍，
        /// 行為和 M2.5 一樣。
        /// </summary>
        public static IWalkableArea CurrentWalkable =>
            Current != null && Current.Walkable != null ? Current.Walkable : TrainCarWalkableArea.Instance;

        [SerializeField] LocationDefinition definition;

        readonly List<LocationSpawnPoint> _spawns = new List<LocationSpawnPoint>();
        readonly List<PassengerSpot> _passengerSpots = new List<PassengerSpot>();
        readonly List<GazeTarget> _gazeTargets = new List<GazeTarget>();

        public LocationDefinition Definition => definition;
        public string Id => definition != null && !string.IsNullOrEmpty(definition.id) ? definition.id : name;
        public IWalkableArea Walkable { get; private set; }
        /// <summary>鏡頭的背景色（看得到天空的地點是夜空的顏色）。進入地點時套用到玩家的鏡頭。</summary>
        public Color CameraBackground { get; set; } = Color.black;
        public bool IsBuilt { get; private set; }
        public IReadOnlyList<LocationSpawnPoint> Spawns => _spawns;
        public IReadOnlyList<PassengerSpot> PassengerSpots => _passengerSpots;
        /// <summary>坐著的背景人物會看的東西（沒有的地點，他們照坐姿動畫原本的樣子）。</summary>
        public IReadOnlyList<GazeTarget> GazeTargets => _gazeTargets;

        public void SetDefinition(LocationDefinition value)
        {
            definition = value;
        }

        public void SetWalkable(IWalkableArea area)
        {
            Walkable = area;
        }

        /// <summary>加一個出生點（位置會放到地板上；yaw 是面向，0 度 = +Z）。</summary>
        public LocationSpawnPoint AddSpawn(string id, Vector3 position, float yawDegrees)
        {
            var go = new GameObject("Spawn_" + id);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.z), Quaternion.Euler(0f, yawDegrees, 0f));
            var spawn = go.AddComponent<LocationSpawnPoint>();
            spawn.Configure(id);
            _spawns.Add(spawn);
            return spawn;
        }

        /// <summary>加一個乘客會待的位置（只放在有乘客的公共地點，見 <see cref="PassengerSpot"/>）。</summary>
        public PassengerSpot AddPassengerSpot(PassengerPose pose, Vector3 position, float yawDegrees)
        {
            var go = new GameObject("PassengerSpot_" + pose);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(new Vector3(position.x, 0f, position.z), Quaternion.Euler(0f, yawDegrees, 0f));
            var spot = go.AddComponent<PassengerSpot>();
            spot.Configure(pose);
            _passengerSpots.Add(spot);
            return spot;
        }

        /// <summary>
        /// 加一個「坐著的背景人物會看的東西」（銀幕、水槽、海）：localPosition 是地點的區域座標；
        /// 離座位 maxDistance 公尺以內、而且在那個人前方的才會看（見 Passengers 的 PassengerSeatedGaze）。
        /// </summary>
        public void AddGazeTarget(Vector3 localPosition, float maxDistance)
        {
            _gazeTargets.Add(new GazeTarget(localPosition, maxDistance));
        }

        public LocationSpawnPoint FindSpawn(string id)
        {
            foreach (LocationSpawnPoint s in _spawns)
                if (s != null && s.Id == id) return s;
            return null;
        }

        /// <summary>找指定的出生點；找不到就用 <c>start</c>，連 <c>start</c> 都沒有就用第一個。</summary>
        public LocationSpawnPoint FindSpawnOrDefault(string id)
        {
            LocationSpawnPoint spawn = string.IsNullOrEmpty(id) ? null : FindSpawn(id);
            if (spawn == null) spawn = FindSpawn(DefaultSpawnId);
            if (spawn == null && _spawns.Count > 0) spawn = _spawns[0];
            return spawn;
        }

        void Awake()
        {
            if (Application.isPlaying) BuildIfNeeded();
        }

        /// <summary>呼叫同一個物件上的建造器（只做一次），收集出生點和乘客位置，然後成為目前的地點。</summary>
        public void BuildIfNeeded()
        {
            if (IsBuilt) return;
            IsBuilt = true;
            foreach (LocationBuilder builder in GetComponents<LocationBuilder>()) builder.Build(this);

            foreach (LocationSpawnPoint s in GetComponentsInChildren<LocationSpawnPoint>(true))
                if (!_spawns.Contains(s)) _spawns.Add(s);
            foreach (PassengerSpot p in GetComponentsInChildren<PassengerSpot>(true))
                if (!_passengerSpots.Contains(p)) _passengerSpots.Add(p);

            if (Walkable == null) Debug.LogError($"地點 {Id} 沒有設定可以走的範圍（LocationRoot.SetWalkable）", this);
            if (FindSpawn(DefaultSpawnId) == null) Debug.LogError($"地點 {Id} 沒有 {DefaultSpawnId} 出生點", this);
            Current = this;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
