using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 通勤的聲音（M5 第七批）：自己去看現有的公開狀態，決定哪些循環要播、什麼時候響一次；不改遊戲的任何狀態。
    /// 看的東西：通勤流程（<see cref="CommuteLoop"/> 的 Phase、AtStation、Station、StopSecondsLeft、SecondsUntilNextStation）、
    /// 月台的列車（<see cref="PlatformTrain"/> 的狀態、速度、門）、車廂的門（<see cref="CarDoors"/>）、窗外街景的速度（<see cref="WindowScenery"/>）。
    /// <list type="bullet">
    /// <item>月台（出發的站、住家的站，或除錯直接換過去）：月台的環境聲；看得到列車時「列車滾過」的循環跟著離你最近的那一節走，
    /// 音量、音高跟著速度（停著是 0）。進站最後 <see cref="BrakeLeadSeconds"/> 秒響煞車；停好、門要開之前響提示音、門開始開時響開門聲（離你最近的門）。
    /// 住家站：門要關之前響提示音、開始關時響關門聲，開走時響發車的馬達聲。</item>
    /// <item>營運中的車廂（不是機廠的那一節）：行駛聲和停站的低鳴交叉淡接，照窗外街景的速度（就是你看到的速度）；
    /// 到站前 <see cref="ArrivalDipSeconds"/> 秒行駛聲慢慢變小、變低；到站前 <see cref="ArrivalChimeLeadSeconds"/> 秒響「快到站」的提示音。
    /// 停站時門要開、要關之前響提示音（從離你最近的那道門上方的喇叭，3D；2026-12-10 以前是 2D），門開始開、開始關時在離你最近的兩道門響開關門聲。
    /// 「快到站」的提示音從你頭上的天花板喇叭來（3D）。</item>
    /// </list>
    /// 換地點時，上一個地點的聲音由 <see cref="AudioService"/> 跟著畫面淡出、地點換掉時停掉（這裡的循環都屬於地點）。
    /// 時間直接跳過去（測試、除錯鍵）時不補響：門直接開著就不響開門聲，一下跳過好幾站也不會連響好幾次。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class CommuteAudio : MonoBehaviour
    {
        // ---- 循環的名稱 ----
        public const string PlatformLoop = "commute.platform";
        public const string RollLoop = "commute.train_roll";
        public const string RunLoop = "commute.car_run";
        public const string IdleLoop = "commute.car_idle";

        // ---- 時間（秒）----
        /// <summary>進站時，離停住還有幾秒開始響煞車聲（聲音本身約 2.5 秒，慢慢收掉時剛好停住）。</summary>
        public const float BrakeLeadSeconds = 2.5f;
        /// <summary>門要開之前多久響提示音（能預先知道的時候；不然和開門聲一起）。</summary>
        public const float OpenChimeLeadSeconds = 0.4f;
        /// <summary>門要關之前多久響提示音。</summary>
        public const float CloseChimeLeadSeconds = 1.0f;
        /// <summary>到站前幾秒響「快到站」的提示音（兩站之間最短 8 秒：開車後約 3.5 秒）。</summary>
        public const float ArrivalChimeLeadSeconds = 4.5f;
        /// <summary>到站前這幾秒，行駛聲慢慢變小、變低（煞車開始的感覺；到站之後照街景的減速交叉淡到停站的低鳴）。</summary>
        public const float ArrivalDipSeconds = 3.5f;

        // ---- 速度 ----
        /// <summary>train_roll 是用 15 m/s 合成的：這個速度時音高 1。</summary>
        public const float RollReferenceSpeed = 15f;
        /// <summary>窗外街景行駛時的速度（WindowScenery.speed 的初始值；看到更快的就用更快的當基準）。</summary>
        public const float CruiseSpeedFallback = 18f;

        /// <summary>列車的聲音放在輪子的高度：軌面上 0.5 公尺（月台座標）。</summary>
        const float WheelHeightAboveRail = 0.5f;
        /// <summary>車外的門的聲音：門的高度中間（離車廂地板 1 公尺）。</summary>
        const float DoorSoundHeight = 1.0f;

        GameRoot _root;
        AudioService _audio;
        Transform _trainAnchor;
        LocationRoot _location;
        bool _isPlatform;
        bool _isCar;
        PlatformTrain _train;
        CarDoors _doors;
        WindowScenery _scenery;
        float _cruise = CruiseSpeedFallback;
        readonly List<Vector3> _doorPoints = new List<Vector3>(32);

        // 月台
        PlatformTrain.TrainState _lastTrainState;
        float _lastTrainDoors;
        bool _brakePlayed;
        bool _platformOpenChimed;
        bool _homeTiming;
        float _homeElapsed;
        bool _homeCloseChimed;

        // 車廂
        bool _wasAtStation;
        int _lastStation = -1;
        float _arrivedAt;
        bool _carOpenChimed;
        bool _carCloseChimed;
        float _lastCarDoors;
        int _arrivalChimeFor = -1;

        /// <summary>列車的聲音跟著的那一點（離你最近的那一節的輪子；自己的物件，不放在地點底下）。</summary>
        public Transform TrainAnchor => _trainAnchor;
        /// <summary>現在的地點是不是月台／營運中的車廂（測試、除錯用）。</summary>
        public bool OnPlatform => _isPlatform;
        public bool InCar => _isCar;
        /// <summary>行駛聲現在多大（0–1，營運中的車廂；停站、不在車廂是 0）：背景音樂在行駛中壓低一點用。</summary>
        public float RunLevel { get; private set; }

        public void Init(GameRoot root, AudioService audio)
        {
            _root = root;
            _audio = audio;
            if (_trainAnchor == null)
            {
                _trainAnchor = new GameObject("列車的聲音位置").transform;
                _trainAnchor.SetParent(transform, false);
            }
        }

        void Update()
        {
            if (_audio == null) return;
            LocationRoot location = LocationRoot.Current;
            if (location != _location) Enter(location);
            if (location == null) return;
            if (_isPlatform) UpdatePlatform();
            else if (_isCar) UpdateCar();
        }

        /// <summary>換到新的地點：認出是月台還是營運中的車廂，狀態歸零。上一個地點的循環由 AudioService 收掉（它們屬於那個地點）。</summary>
        void Enter(LocationRoot location)
        {
            _location = location;
            RunLevel = 0f;
            TrainCarLocation car = location != null ? location.GetComponent<TrainCarLocation>() : null;
            _isCar = car != null && !car.InDepot;
            _isPlatform = location != null && location.GetComponent<StationPlatformLocation>() != null;
            _train = _isPlatform ? location.GetComponentInChildren<PlatformTrain>(true) : null;
            _doors = _isCar ? location.GetComponentInChildren<CarDoors>(true) : null;
            _scenery = _isCar ? location.GetComponentInChildren<WindowScenery>(true) : null;
            _cruise = CruiseSpeedFallback;
            _lastTrainState = _train != null ? _train.State : PlatformTrain.TrainState.None;
            _lastTrainDoors = _train != null ? _train.DoorOpenness : 0f;
            _brakePlayed = false;
            _platformOpenChimed = false;
            _homeTiming = false;
            _homeElapsed = 0f;
            _homeCloseChimed = false;
            _wasAtStation = false;
            _lastStation = -1;
            _carOpenChimed = false;
            _carCloseChimed = false;
            _lastCarDoors = _doors != null ? _doors.Openness : 0f;
            _arrivalChimeFor = -1;
        }

        CommuteLoop Loop => _root != null ? _root.Commute : null;

        bool Transitioning => _root != null && _root.Locations != null && _root.Locations.IsTransitioning;

        /// <summary>聽的人（玩家的鏡頭）在哪裡；沒有時是地點的原點。</summary>
        Vector3 ListenerPosition()
        {
            Camera cam = _root != null && _root.Rig != null && !(_root.Rig is Object o && o == null) ? _root.Rig.Camera : null;
            if (cam != null) return cam.transform.position;
            return _location != null ? _location.transform.position : Vector3.zero;
        }

        // ===================================================================================
        // 月台
        // ===================================================================================

        void UpdatePlatform()
        {
            _audio.StartLoop(PlatformLoop, Sounds.AmbPlatform);
            if (_train == null) return;

            CommuteLoop loop = Loop;
            CommutePhase phase = loop != null ? loop.Phase : CommutePhase.Off;
            PlatformTrain.TrainState state = _train.State;
            bool present = _train.IsVisible && state != PlatformTrain.TrainState.None && state != PlatformTrain.TrainState.Gone;
            float speed = _train.Speed;

            // 列車滾過：跟著離你最近的那一節，音量和音高跟著速度（停著是 0），淡入淡出跟著列車本身的淡入淡出
            if (present)
            {
                PlaceTrainAnchor();
                float brightness = _train.Materials != null ? _train.Materials.Brightness : 1f;
                float volume = RollVolume(speed) * brightness;
                float pitch = RollPitch(speed);
                if (!_audio.IsLoopPlaying(RollLoop)) _audio.StartLoop(RollLoop, Sounds.TrainRoll, _trainAnchor, volume, pitch);
                _audio.SetLoop(RollLoop, volume, pitch);
            }
            else _audio.StopLoop(RollLoop, 0.5f);

            // 進站：停住前 BrakeLeadSeconds 秒響煞車（等減速，剩下的秒數 = 速度 ÷ 減速度）；快停住時響開門的提示音
            if (state == PlatformTrain.TrainState.Approaching)
            {
                float secondsToStop = speed / X.ApproachDeceleration;
                if (!_brakePlayed && secondsToStop <= BrakeLeadSeconds && secondsToStop > 0.4f)
                {
                    _audio.PlayOn(Sounds.TrainBrake, _trainAnchor);
                    _brakePlayed = true;
                }
                if (!_platformOpenChimed && phase == CommutePhase.OriginPlatform && secondsToStop <= OpenChimeLeadSeconds && _brakePlayed)
                {
                    PlayAtNearestDoor(Sounds.DoorChime, 1);
                    _platformOpenChimed = true;
                }
            }
            else if (state == PlatformTrain.TrainState.None || state == PlatformTrain.TrainState.Gone)
            {
                _brakePlayed = false;
                _platformOpenChimed = false;
            }

            float doors = _train.DoorOpenness;
            // 門開始開（從關著開始動；時間跳過去、直接開著的不算）
            if (state == PlatformTrain.TrainState.Stopped && _lastTrainDoors <= 0f && doors > 0f && doors < 0.5f)
            {
                if (!_platformOpenChimed) PlayAtNearestDoor(Sounds.DoorChime, 1);
                _platformOpenChimed = true;
                PlayAtNearestDoor(Sounds.DoorOpen, 2);
            }

            // 住家站：照列車自己的時間（門開著停 HomeDoorsOpenSeconds 秒，換地點的淡入不算），門要關之前響提示音
            if (phase == CommutePhase.HomePlatform && state == PlatformTrain.TrainState.Stopped)
            {
                if (!_homeTiming)
                {
                    _homeTiming = true;
                    _homeElapsed = 0f;
                }
                if (!Transitioning) _homeElapsed += Time.deltaTime;
                if (!_homeCloseChimed && doors >= 1f && _homeElapsed >= X.HomeDoorsOpenSeconds - CloseChimeLeadSeconds)
                {
                    PlayAtNearestDoor(Sounds.DoorChime, 1);
                    _homeCloseChimed = true;
                }
            }
            // 門開始關（停著、真的在關；列車被拿掉、時間往回設時門直接變 0 的不算）
            if (state == PlatformTrain.TrainState.Stopped && _lastTrainDoors >= 0.999f && doors < _lastTrainDoors && doors > 0f)
            {
                if (!_homeCloseChimed) PlayAtNearestDoor(Sounds.DoorChime, 1);
                _homeCloseChimed = true;
                PlayAtNearestDoor(Sounds.DoorClose, 2);
            }
            // 開走
            if (state == PlatformTrain.TrainState.Departing && _lastTrainState != PlatformTrain.TrainState.Departing)
                _audio.PlayOn(Sounds.TrainDepart, _trainAnchor);

            _lastTrainState = state;
            _lastTrainDoors = doors;
        }

        /// <summary>train_roll 的音量：停著是 0，越快越大聲（15 m/s 是 1）。</summary>
        public static float RollVolume(float speed)
        {
            if (speed <= 0.05f) return 0f;
            return Mathf.Pow(Mathf.Clamp01(speed / RollReferenceSpeed), 0.7f);
        }

        /// <summary>train_roll 的音高：15 m/s 是 1；接縫的節奏也跟著變快變慢（實際上和速度成正比，這裡壓縮一點，慢的時候才不會太低沉）。</summary>
        public static float RollPitch(float speed)
        {
            return Mathf.Clamp(0.55f + 0.45f * speed / RollReferenceSpeed, 0.55f, 1.3f);
        }

        /// <summary>把列車的聲音放到離你最近的那一點：列車在月台座標沿著 z 從車頭排到車尾，取你的 z 夾在車頭和車尾之間，高度是輪子。</summary>
        void PlaceTrainAnchor()
        {
            Transform frame = _train.transform;
            Vector3 listener = frame.InverseTransformPoint(ListenerPosition());
            float z = Mathf.Clamp(listener.z, Mathf.Min(_train.HeadFrontZ, _train.TailEndZ), Mathf.Max(_train.HeadFrontZ, _train.TailEndZ));
            float y = X.FloorYOnPlatform - X.FloorAboveRail + WheelHeightAboveRail;
            _trainAnchor.position = frame.TransformPoint(new Vector3(X.TrackX, y, z));
        }

        /// <summary>在月台上列車離你最近的 count 道開著的門播（3D）。</summary>
        void PlayAtNearestDoor(string id, int count)
        {
            _doorPoints.Clear();
            IReadOnlyList<Transform> cars = _train.Cars;
            for (int c = X.FirstOpenCar; c < X.FirstOpenCar + StationPlatformSpec.OpenCarCount && c < cars.Count; c++)
            {
                Transform car = cars[c];
                if (car == null) continue;
                foreach (float door in TrainCarSpec.DoorCenters)
                    _doorPoints.Add(car.TransformPoint(new Vector3(X.PlatformSide * X.BodyHalfWidth, DoorSoundHeight, door)));
            }
            PlayAtNearest(id, count);
        }

        // ===================================================================================
        // 營運中的車廂
        // ===================================================================================

        void UpdateCar()
        {
            CommuteLoop loop = Loop;
            bool riding = loop != null && loop.Phase == CommutePhase.Riding;

            // 行駛聲 ⇄ 停站的低鳴：照窗外街景的速度（你看到的速度）等功率交叉淡接
            float speed = _scenery != null ? Mathf.Max(0f, _scenery.speed) : 0f;
            _cruise = Mathf.Max(_cruise, speed);
            float ratio = _cruise > 0.01f ? Mathf.Clamp01(speed / _cruise) : 0f;
            float approach = 0f;
            if (riding && !loop.AtStation)
            {
                float secondsLeft = loop.SecondsUntilNextStation;
                if (!float.IsInfinity(secondsLeft))
                {
                    approach = Mathf.Clamp01(1f - secondsLeft / ArrivalDipSeconds);
                    // 快到站的提示音：每一站一次（時間一下跳過去的不補響）
                    int next = loop.Station + 1;
                    if (_arrivalChimeFor != next && secondsLeft <= ArrivalChimeLeadSeconds && secondsLeft > 0.5f)
                    {
                        _audio.PlayAt(Sounds.CarArrival, CeilingSpeaker());
                        _arrivalChimeFor = next;
                    }
                }
            }
            float run = Mathf.Sqrt(ratio) * (1f - 0.25f * approach);
            RunLevel = run;
            float runPitch = (0.82f + 0.18f * ratio) * (1f - 0.06f * approach);
            float idle = Mathf.Sqrt(1f - ratio);
            if (!_audio.IsLoopPlaying(RunLoop)) _audio.StartLoop(RunLoop, Sounds.AmbTrainRun, null, run, runPitch);
            if (!_audio.IsLoopPlaying(IdleLoop)) _audio.StartLoop(IdleLoop, Sounds.AmbTrainIdle, null, idle, 1f);
            _audio.SetLoop(RunLoop, run, runPitch);
            _audio.SetLoop(IdleLoop, idle, 1f);

            if (!riding || _doors == null)
            {
                _wasAtStation = false;
                _lastCarDoors = _doors != null ? _doors.Openness : 0f;
                return;
            }

            bool atStation = loop.AtStation;
            int station = loop.Station;
            if (atStation && (!_wasAtStation || station != _lastStation))
            {
                // 到站（或剛上車）：這一站的開關門重新算
                _arrivedAt = Time.time;
                _carOpenChimed = false;
                _carCloseChimed = false;
            }
            float doors = _doors.Openness;
            if (atStation)
            {
                // 門要開：門外的月台滑進來、停好之後才開（StationSetPiece，SetPieceArriveSeconds 秒）→ 停好之前一點點響提示音
                if (!_carOpenChimed && doors <= 0f && _doors.PlatformInView && !_doors.PlatformStopped
                    && Time.time - _arrivedAt >= X.SetPieceArriveSeconds - OpenChimeLeadSeconds)
                {
                    PlayAtNearestCarDoor(Sounds.DoorChime, 1, ChimeSpeakerHeight);
                    _carOpenChimed = true;
                }
                // 門開始開（直接開著的不算）
                if (_lastCarDoors <= 0f && doors > 0f && doors < 0.5f)
                {
                    if (!_carOpenChimed) PlayAtNearestCarDoor(Sounds.DoorChime, 1, ChimeSpeakerHeight);
                    _carOpenChimed = true;
                    PlayAtNearestCarDoor(Sounds.DoorOpen, 2);
                }
                // 門要關：這一站剩下 DoorCloseLead 秒時開始關 → 再早 CloseChimeLeadSeconds 秒響提示音
                if (!_carCloseChimed && doors >= 0.999f && loop.StopSecondsLeft <= X.DoorCloseLead + CloseChimeLeadSeconds)
                {
                    PlayAtNearestCarDoor(Sounds.DoorChime, 1, ChimeSpeakerHeight);
                    _carCloseChimed = true;
                }
            }
            // 門開始關（時間直接跳過一站時 CarDoors 讓門一下變 0：那不是在關，不響）
            if (_lastCarDoors >= 0.999f && doors < _lastCarDoors && doors > 0f)
            {
                if (!_carCloseChimed) PlayAtNearestCarDoor(Sounds.DoorChime, 1, ChimeSpeakerHeight);
                _carCloseChimed = true;
                PlayAtNearestCarDoor(Sounds.DoorClose, 2);
            }
            _lastCarDoors = doors;
            _wasAtStation = atStation;
            _lastStation = station;
        }

        /// <summary>在車廂裡會開的那一側（月台側）離你最近的 count 道門播（3D）；height：離車廂地板多高（門的聲音在門的中間、提示音在門上方的喇叭）。</summary>
        void PlayAtNearestCarDoor(string id, int count, float height = DoorSoundHeight)
        {
            _doorPoints.Clear();
            Transform frame = _location.transform;
            foreach (float door in TrainCarSpec.DoorCenters)
                _doorPoints.Add(frame.TransformPoint(new Vector3(X.PlatformSide * CarDoorLeaves.LeafX, height, door)));
            PlayAtNearest(id, count);
        }

        /// <summary>車內的開關門提示音從門上方的喇叭來：門的上緣再往上 0.15 公尺（TrainCarSpec.DoorHeight）。</summary>
        static float ChimeSpeakerHeight => TrainCarSpec.DoorHeight + 0.15f;

        /// <summary>
        /// 「快到站」的提示音的位置：你頭上的天花板（車廂的中線、天花板下 0.1 公尺，前後位置是你的位置夾在車廂裡）——車內廣播的喇叭沿著天花板裝了一排，
        /// 聽到的是最近的那一個。
        /// </summary>
        Vector3 CeilingSpeaker()
        {
            Transform frame = _location.transform;
            Vector3 local = frame.InverseTransformPoint(ListenerPosition());
            float z = Mathf.Clamp(local.z, -TrainCarSpec.HalfLength + 1f, TrainCarSpec.HalfLength - 1f);
            return frame.TransformPoint(new Vector3(0f, TrainCarSpec.CeilingHeight - 0.1f, z));
        }

        /// <summary>_doorPoints 裡離聽的人最近的 count 個點各播一次（第二個小聲一點）。</summary>
        void PlayAtNearest(string id, int count)
        {
            Vector3 listener = ListenerPosition();
            for (int k = 0; k < count && _doorPoints.Count > 0; k++)
            {
                int best = 0;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < _doorPoints.Count; i++)
                {
                    float d = (_doorPoints[i] - listener).sqrMagnitude;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                _audio.PlayAt(id, _doorPoints[best], k == 0 ? 1f : 0.75f);
                _doorPoints.RemoveAt(best);
            }
        }
    }
}
