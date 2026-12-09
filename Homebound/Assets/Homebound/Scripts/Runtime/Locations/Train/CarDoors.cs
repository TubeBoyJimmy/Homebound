using UnityEngine;
using Homebound.Runtime.Commute;
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂裡的車門和停站時門外的月台（M5）：自己讀通勤流程的公開狀態（<see cref="GameRoot.Commute"/>）。
    /// <list type="bullet">
    /// <item>行駛中門關著。到站（<see cref="CommuteLoop.AtStation"/>）時，門外的月台佈景（<see cref="StationSetPiece"/>）跟著列車減速從前方滑進來、停好，
    /// 然後月台那一側（<see cref="TrainExteriorSpec.PlatformSide"/>）的門打開；另一側不動。</item>
    /// <item>這一站剩下 <see cref="TrainExteriorSpec.DoorCloseLead"/> 秒時關門，開車前關好；開車後月台跟著窗外的街景往後退走。
    /// 住家站要等你下車，門一直開著；事件、對話讓時間停住時門也開著。</item>
    /// <item>剛上車（出發的那一站，換地點時已經停在站上）或時間直接跳到站上：月台已經擺好、門直接開著，窗外的街景也停住。
    /// 時間直接跳過一站（開走了）：門直接關上。</item>
    /// <item>沒有通勤流程時（沙盒、單獨建地點的測試）門一直關著。機廠的車廂（<see cref="DepotScenery"/>）不掛這個元件，門照原本的樣子關著。</item>
    /// </list>
    /// 月台佈景出現時，窗外街景在月台那一側的圍牆、電車線桿、街燈先藏起來（不然會穿過月台），月台退走之後再出現。
    /// 門開著時可走範圍不變，玩家走不出車外。在通勤流程之後更新（DefaultExecutionOrder）。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class CarDoors : MonoBehaviour
    {
        enum PlatformView
        {
            Hidden,
            Arriving,
            Stopped,
            Leaving,
        }

        Transform _minus;
        Transform _plus;
        StationSetPiece _setPiece;
        WindowScenery _scenery;
        GameRoot _root;
        float _findAgainAt;
        PlatformView _view = PlatformView.Hidden;
        float _viewTime;
        float _arriveSpeed;
        bool _wasAtStation;
        int _station = -1;
        bool _started;

        /// <summary>月台那一側的門開了多少（0 = 關、1 = 開）。</summary>
        public float Openness { get; private set; }
        /// <summary>門外的月台佈景看不看得到（滑進來、停好、退走中都算）。</summary>
        public bool PlatformInView => _view != PlatformView.Hidden;
        /// <summary>月台佈景已經停好（門開之前一定是停好的）。</summary>
        public bool PlatformStopped => _view == PlatformView.Stopped;
        public StationSetPiece SetPiece => _setPiece;
        /// <summary>往 −Z 滑的那一組門板、往 +Z 滑的那一組。</summary>
        public Transform LeavesMinusZ => _minus;
        public Transform LeavesPlusZ => _plus;

        public void Configure(Transform leavesMinusZ, Transform leavesPlusZ, StationSetPiece setPiece, WindowScenery scenery)
        {
            _minus = leavesMinusZ;
            _plus = leavesPlusZ;
            _setPiece = setPiece;
            _scenery = scenery;
            Apply();
        }

        void Update()
        {
            CommuteLoop loop = Loop();
            float dt = Time.deltaTime;
            // 按了「下車」之後，通勤流程已經換了階段，但畫面還在淡出：維持原樣（這節車廂淡出完就拿掉），門不會在你眼前突然關上
            if (loop != null && loop.Phase != CommutePhase.Riding && _root.Locations != null && _root.Locations.IsTransitioning) return;
            bool atStation = loop != null && loop.Phase == CommutePhase.Riding && loop.AtStation;
            int station = atStation ? loop.Station : -1;
            bool firstFrame = !_started;
            _started = true;

            if (atStation && (!_wasAtStation || station != _station)) Arrive(firstFrame, loop.StopSecondsLeft);
            else if (!atStation && _wasAtStation) Depart();
            _wasAtStation = atStation;
            _station = station;

            UpdatePlatformView(dt);
            if (!atStation) Openness = 0f;
            else Openness = X.MoveDoor(Openness, _view == PlatformView.Stopped && loop.StopSecondsLeft > X.DoorCloseLead, dt);
            Apply();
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

        void Arrive(bool firstFrame, float stopSecondsLeft)
        {
            if (_setPiece == null) return;
            float speed = _scenery != null ? _scenery.speed : 0f;
            ShowPlatform();
            if (firstFrame || speed < X.SetPieceSnapSpeed)
            {
                // 剛上車（換地點時已經停在站上）或時間直接跳到站上：月台擺好、門開著
                _view = PlatformView.Stopped;
                _setPiece.Offset = 0f;
                if (stopSecondsLeft > X.DoorCloseLead) Openness = 1f;
                // 剛建好的車廂，窗外街景還是行駛中的速度：停在站上就讓它停住（開車時通勤流程會照常讓它加速）
                if (firstFrame && _scenery != null) _scenery.speed = 0f;
                return;
            }
            // 列車還在減速：月台從前方滑進來，起始速度和街景一樣
            _view = PlatformView.Arriving;
            _viewTime = 0f;
            _arriveSpeed = speed;
            _setPiece.Offset = X.SetPieceArriveOffset(speed, 0f);
        }

        void Depart()
        {
            Openness = 0f;
            if (_view != PlatformView.Hidden) _view = PlatformView.Leaving;
        }

        void UpdatePlatformView(float dt)
        {
            if (_setPiece == null) return;
            switch (_view)
            {
                case PlatformView.Arriving:
                    _viewTime += dt;
                    _setPiece.Offset = X.SetPieceArriveOffset(_arriveSpeed, _viewTime);
                    if (_viewTime >= X.SetPieceArriveSeconds)
                    {
                        _setPiece.Offset = 0f;
                        _view = PlatformView.Stopped;
                    }
                    break;
                case PlatformView.Leaving:
                    // 跟著窗外的街景往後退（速度一樣），整段退到車廂後面就收起來
                    float speed = _scenery != null ? _scenery.speed : 18f;
                    _setPiece.Offset -= speed * dt;
                    if (_setPiece.Offset < -(X.SetPieceHalfLength + TrainCarSpec.HalfLength + 5f)) HidePlatform();
                    break;
            }
        }

        void ShowPlatform()
        {
            _setPiece.Shown = true;
            if (_scenery != null) _scenery.SetTracksideVisible(X.PlatformSide, false);
        }

        void HidePlatform()
        {
            _view = PlatformView.Hidden;
            _setPiece.Shown = false;
            if (_scenery != null) _scenery.SetTracksideVisible(X.PlatformSide, true);
        }

        void Apply()
        {
            float d = X.DoorDisplacement(Openness);
            if (_minus != null) _minus.localPosition = new Vector3(0f, 0f, -d);
            if (_plus != null) _plus.localPosition = new Vector3(0f, 0f, d);
        }
    }
}
