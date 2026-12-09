using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Commute;
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台邊的列車（2 號線，月台的 +X 側）：自己讀通勤流程的公開狀態（<see cref="GameRoot.Commute"/>），通勤流程不認識它。
    /// <list type="bullet">
    /// <item>出發的月台：你一到月台（換地點的畫面淡入的時候），列車就已經沿著月台減速進站——離到站 <see cref="TrainExteriorSpec.ApproachSeconds"/> 秒、
    /// 車頭在停車位置前約 <see cref="TrainExteriorSpec.ApproachDistance"/> 公尺、<see cref="TrainExteriorSpec.ApproachStartSpeed"/> m/s，一路等減速，
    /// <see cref="CommuteLoop.TrainArrived"/> 變成 true 的那一刻剛好停在乘車位置，然後開門（約 1 秒）。
    /// 動畫只是畫面：「上車」照樣在到站的那一刻就按得下去。時間直接跳過去（測試、除錯鍵）時，列車直接停好、開著門。
    /// 列車出現的那一刻玩家看得到時（不在換地點的淡入裡，例如時間被往回設），從全黑淡入（<see cref="TrainExteriorSpec.AppearFadeSeconds"/> 秒）。
    /// 事件或對話讓通勤的時間停住時，列車照自己的時鐘開進來、關著門在月台等，時間再走到站才開門（不會停在半路）。</item>
    /// <item>住家站的月台：你一出現，列車就停在你背後、開著門；過 <see cref="TrainExteriorSpec.HomeDoorsOpenSeconds"/> 秒關門、加速開走，
    /// 開進遠方的霧裡之後拿掉，之後月台邊沒有車。</item>
    /// <item>其他時候（沒有通勤流程、除錯直接換到月台、單獨建地點的測試）：沒有車，什麼都不建。</item>
    /// </list>
    /// 不做任何鏡頭移動、震動（DESIGN.md §2.10）；沒有碰撞體（玩家走不到月台邊緣外）；沒有即時燈（頭燈、尾燈、車內都是發光材質）。
    /// 一整列車共用一個材質（<see cref="TrainExteriorMaterials"/>）；同一種樣子的車廂共用網格。產生的材質、貼圖、網格在月台刪掉時一起刪。
    /// 在通勤流程之後更新（DefaultExecutionOrder），同一幀裡看到的就是最新的狀態。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlatformTrain : MonoBehaviour
    {
        public enum TrainState
        {
            /// <summary>沒有車（還沒進站、或不是通勤流程裡的月台）。</summary>
            None,
            /// <summary>進站中（還在減速）。</summary>
            Approaching,
            /// <summary>已經停在乘車位置，門還關著（通勤的時間被事件停住，還沒到站）。</summary>
            Waiting,
            /// <summary>停好、門開著（或正在開、正在關）。</summary>
            Stopped,
            /// <summary>開走中。</summary>
            Departing,
            /// <summary>開走了（住家站）。</summary>
            Gone,
        }

        /// <summary>進站的倒數只剩這麼少（秒）時就當成已經停好（到站那一幀的誤差）。</summary>
        const float ArrivedEpsilonSeconds = 0.1f;
        /// <summary>離到站的時間比上一幀多出這麼多秒，就當成時間被往回設（除錯、測試），列車重新進站。</summary>
        const float TimeBackSeconds = 0.5f;

        GameRoot _root;
        float _findAgainAt;
        TrainExteriorMaterials _materials;
        readonly List<Object> _assets = new List<Object>();
        Transform _body;
        readonly List<Transform> _cars = new List<Transform>();
        readonly List<Transform> _leaves = new List<Transform>();
        float _approachLeft;
        float _lastSecondsLeft = float.PositiveInfinity;
        float _fade = 1f;
        float _homeElapsed;
        float _departElapsed;

        public TrainState State { get; private set; }
        /// <summary>車門的開合程度（0 = 關、1 = 開；月台那一側、停在可走區段的 4 節）。</summary>
        public float DoorOpenness { get; private set; }
        /// <summary>車頭前端的 z（月台座標）。</summary>
        public float HeadFrontZ { get; private set; }
        /// <summary>車尾後端的 z（月台座標）。</summary>
        public float TailEndZ => HeadFrontZ + (X.StopTailEndZ - X.StopHeadFrontZ);
        /// <summary>現在的速度（公尺／秒，往 -Z）。</summary>
        public float Speed { get; private set; }
        /// <summary>車頭離停車位置還有多遠（停好是 0；開走之後是負的）。</summary>
        public float DistanceToStop => HeadFrontZ - X.StopHeadFrontZ;
        /// <summary>看不看得到列車。</summary>
        public bool IsVisible => _body != null && _body.gameObject.activeSelf;
        /// <summary>有沒有任何一節車停在（或經過）月台邊：建出來的月台範圍 ±<see cref="StationPlatformSpec.BuiltHalfLength"/>。</summary>
        public bool AlongsidePlatform => IsVisible && HeadFrontZ < StationPlatformSpec.BuiltHalfLength && TailEndZ > -StationPlatformSpec.BuiltHalfLength;
        /// <summary>整列車移動的那個物件（第 0 節的中心；還沒建是 null）。</summary>
        public Transform Body => _body;
        /// <summary>每一節車（第 0 節是車頭）。</summary>
        public IReadOnlyList<Transform> Cars => _cars;
        /// <summary>會動的門板（每節開門的車兩個：往 −Z 滑的、往 +Z 滑的）。</summary>
        public IReadOnlyList<Transform> DoorLeafGroups => _leaves;
        public TrainExteriorMaterials Materials => _materials;
        /// <summary>這列車產生的材質、貼圖、網格（月台刪掉時一起刪）。</summary>
        public IReadOnlyList<Object> OwnedAssets => _assets;

        /// <summary>掛在月台上（StationPlatformLocation 建月台時呼叫）。</summary>
        public static PlatformTrain Attach(Transform platformRoot)
        {
            var go = new GameObject("PlatformTrain");
            go.transform.SetParent(platformRoot, false);
            return go.AddComponent<PlatformTrain>();
        }

        void Start()
        {
            // 通勤流程裡的月台：月台在換地點的淡出淡入時建好，列車也趁這時先建好（之後要出現時不會卡一下）
            CommuteLoop loop = Loop();
            if (loop != null && (loop.Phase == CommutePhase.OriginPlatform || loop.Phase == CommutePhase.HomePlatform)) EnsureBuilt();
        }

        void Update()
        {
            CommuteLoop loop = Loop();
            float dt = Time.deltaTime;
            CommutePhase phase = loop != null ? loop.Phase : CommutePhase.Off;
            // 按了「上車」「出站」之後，通勤流程已經換了階段，但畫面還在淡出：維持原樣（這個月台淡出完就拿掉），列車不會在你眼前突然消失
            if (phase != CommutePhase.OriginPlatform && phase != CommutePhase.HomePlatform && Transitioning()) return;
            if (phase == CommutePhase.OriginPlatform) UpdateOrigin(loop, dt);
            else if (phase == CommutePhase.HomePlatform) UpdateHome(dt);
            else Hide(TrainState.None);
        }

        CommuteLoop Loop()
        {
            if (_root == null)
            {
                if (Time.unscaledTime < _findAgainAt) return null;
                _findAgainAt = Time.unscaledTime + 1f;
                _root = FindAnyObjectByType<GameRoot>();
                if (_root == null) return null;
            }
            return _root.Commute;
        }

        bool Transitioning() => _root != null && _root.Locations != null && _root.Locations.IsTransitioning;

        // ---- 出發的月台：進站、停好、開門 ----

        void UpdateOrigin(CommuteLoop loop, float dt)
        {
            if (loop.TrainArrived)
            {
                if (State != TrainState.Stopped)
                {
                    // 一路開進來、已經在停車位置：照常開門。時間跳過去（還沒進站、或還在半路）：直接停好、開著門
                    bool cameIn = State == TrainState.Waiting || (State == TrainState.Approaching && _approachLeft <= ArrivedEpsilonSeconds);
                    Show();
                    DoorOpenness = cameIn ? 0f : 1f;
                    _fade = 1f;
                    State = TrainState.Stopped;
                }
                PlaceBody(X.StopCarCenterZ(0), 0f);
                DoorOpenness = X.MoveDoor(DoorOpenness, true, dt);
                ApplyDoorsAndFade();
                return;
            }

            float secondsLeft = loop.SecondsUntilTrain;
            // 時間被往回設（除錯、測試）：重新進站。已經停好的車又變成還沒到站，也一樣
            bool coming = State == TrainState.Approaching || State == TrainState.Waiting;
            if ((coming && secondsLeft > _lastSecondsLeft + TimeBackSeconds) || (!coming && State != TrainState.None)) Hide(TrainState.None);
            _lastSecondsLeft = secondsLeft;

            bool transitioning = Transitioning();
            if (State == TrainState.None)
            {
                // 離到站比整段進站還久（時間被往回設到比你到月台時還早）：還沒有車
                if (secondsLeft > X.ApproachSeconds + 0.01f) return;
                // 開始進站。你剛到月台（換地點的淡入裡）：列車已經在月台邊、是原本的亮度（畫面本身在淡入）；
                // 淡入的時候通勤的時間停住、列車照走，所以多算淡入的時間，淡入結束時剛好接上通勤的時間。
                // 不在換地點時（看得到它出現的那一刻）：照通勤的時間放在半路，從全黑淡入
                _approachLeft = Mathf.Min(secondsLeft, X.ApproachSeconds) + (transitioning ? X.TransitionLeadSeconds : 0f);
                _fade = transitioning ? 1f : 0f;
                Show();
            }
            else if (transitioning)
            {
                // 換地點的淡入（或淡出）裡：通勤的時間停住，列車照走。用和淡入一樣、不受 timeScale 影響的時間，淡入結束時才接得剛好（不會比通勤的時間慢）
                _approachLeft = Mathf.Max(0f, _approachLeft - Time.unscaledDeltaTime);
            }
            else
            {
                // 照自己的時鐘往前走，但不會比通勤的時間慢（時間被事件停住時列車照樣開進來、在月台等；時間往前跳時直接到那個位置）
                _approachLeft = Mathf.Max(0f, Mathf.Min(_approachLeft - dt, secondsLeft));
                _fade = Mathf.MoveTowards(_fade, 1f, dt / X.AppearFadeSeconds);
            }
            State = _approachLeft <= 0f ? TrainState.Waiting : TrainState.Approaching;
            PlaceBody(X.StopCarCenterZ(0) + X.ApproachRemaining(_approachLeft), X.ApproachSpeed(_approachLeft));
            DoorOpenness = 0f;
            ApplyDoorsAndFade();
        }

        // ---- 住家站的月台：停著、關門、開走 ----

        void UpdateHome(float dt)
        {
            if (State == TrainState.Gone) return;
            if (State != TrainState.Stopped && State != TrainState.Departing)
            {
                // 你一出現：列車停在你背後、開著門
                Show();
                State = TrainState.Stopped;
                DoorOpenness = 1f;
                _fade = 1f;
                _homeElapsed = 0f;
                _departElapsed = 0f;
            }
            if (!Transitioning()) _homeElapsed += dt;

            if (State == TrainState.Stopped)
            {
                DoorOpenness = X.MoveDoor(DoorOpenness, _homeElapsed < X.HomeDoorsOpenSeconds, dt);
                PlaceBody(X.StopCarCenterZ(0), 0f);
                float departAt = X.HomeDoorsOpenSeconds + X.DoorCloseSeconds + X.DepartPauseSeconds;
                if (_homeElapsed >= departAt && DoorOpenness <= 0f)
                {
                    State = TrainState.Departing;
                    _departElapsed = 0f;
                }
            }
            else
            {
                _departElapsed += dt;
                PlaceBody(X.StopCarCenterZ(0) - X.DepartDistance(_departElapsed), X.DepartSpeed(_departElapsed));
                // 開進遠方的霧裡：慢慢暗掉，暗到底就拿掉（之後月台邊沒有車）
                _fade = Mathf.Clamp01(1f - (X.DepartFadeFromTailZ - TailEndZ) / X.DepartFadeLength);
                if (_fade <= 0f)
                {
                    Hide(TrainState.Gone);
                    return;
                }
            }
            ApplyDoorsAndFade();
        }

        // ---- 位置、門、淡入淡出 ----

        /// <summary>第 0 節（車頭）的中心放在 z（月台座標），整列車跟著它。</summary>
        void PlaceBody(float carZeroZ, float speed)
        {
            _body.localPosition = new Vector3(X.TrackX, X.FloorYOnPlatform, carZeroZ);
            HeadFrontZ = carZeroZ - X.CabFrontZ;
            Speed = speed;
        }

        void ApplyDoorsAndFade()
        {
            float d = X.DoorDisplacement(DoorOpenness);
            for (int i = 0; i + 1 < _leaves.Count; i += 2)
            {
                _leaves[i].localPosition = new Vector3(0f, 0f, -d);
                _leaves[i + 1].localPosition = new Vector3(0f, 0f, d);
            }
            if (_materials != null) _materials.Brightness = _fade;
        }

        void Show()
        {
            EnsureBuilt();
            if (!_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
        }

        void Hide(TrainState state)
        {
            State = state;
            Speed = 0f;
            DoorOpenness = 0f;
            if (_body != null && _body.gameObject.activeSelf) _body.gameObject.SetActive(false);
        }

        // ---- 建出整列車 ----

        void EnsureBuilt()
        {
            if (_body != null) return;
            _materials = TrainExteriorMaterials.Create("PlatformTrain");
            _assets.AddRange(_materials.Assets);
            var meshes = new Dictionary<string, Mesh>();
            Mesh MeshFor(TrainExteriorBuilder.CarStyle style)
            {
                if (meshes.TryGetValue(style.Name, out Mesh mesh)) return mesh;
                mesh = TrainExteriorBuilder.BuildCar(style, "PlatformTrain_" + style.Name);
                meshes.Add(style.Name, mesh);
                _assets.Add(mesh);
                return mesh;
            }
            Mesh minus = TrainExteriorBuilder.BuildMovingLeaves(-1, "PlatformTrain_DoorLeavesMinusZ");
            Mesh plus = TrainExteriorBuilder.BuildMovingLeaves(1, "PlatformTrain_DoorLeavesPlusZ");
            _assets.Add(minus);
            _assets.Add(plus);

            // 整列車繞 Y 轉 180 度：往 -Z 開，車廂座標的 +X（會開門的那一側）朝向月台
            _body = new GameObject("Train").transform;
            _body.SetParent(transform, false);
            _body.localRotation = Quaternion.Euler(0f, 180f, 0f);
            int last = X.CarCount - 1;
            for (int car = 0; car < X.CarCount; car++)
            {
                bool cab = car == 0 || car == last;
                bool opens = X.CarOpensDoors(car);
                var style = new TrainExteriorBuilder.CarStyle(cab, car == 0, X.CarHasPantograph(car), opens);
                Transform c = AddRenderer(_body, "Car" + car, MeshFor(style));
                c.localPosition = new Vector3(0f, 0f, -car * StationPlatformSpec.CarPitch);
                // 車尾那一節反過來掛：駕駛室朝後
                if (car == last) c.localRotation = Quaternion.Euler(0f, 180f, 0f);
                _cars.Add(c);
                if (!opens) continue;
                _leaves.Add(AddRenderer(c, "DoorLeavesMinusZ", minus));
                _leaves.Add(AddRenderer(c, "DoorLeavesPlusZ", plus));
            }
            _body.gameObject.SetActive(false);
        }

        Transform AddRenderer(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (Object o in _assets)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o);
                else DestroyImmediate(o);
            }
            _assets.Clear();
        }
    }
}
