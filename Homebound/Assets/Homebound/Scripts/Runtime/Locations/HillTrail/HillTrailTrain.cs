using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遠景的電車（觀景台看得到的高架的電車線上，四列 10 節的電車）：只看時間、沒有累積的狀態（同一個時間永遠是同一個畫面）。
    /// <list type="bullet">
    /// <item>每列來回跑：往右（From → To，靠左的軌道）一趟、在端頭停一下（看不到）、往左回來（靠另一條軌道）。四列錯開四分之一個週期，
    /// 平均兩分半鐘左右有一列經過觀景台的正前方。</item>
    /// <item>一趟：用 <see cref="HillTrailSpec.TrainSpeed"/> 開（縮小後 4.5 公尺／秒：真實約 65 公里／小時，從觀景台看每秒移動不到 1 度），
    /// 進站前減速、在車站停 <see cref="HillTrailSpec.TrainDwell"/> 秒、再加速離開。</item>
    /// <item>電車是一般的網格物件，位置每幀由 <see cref="HillTrailWind"/> 推進（物件本身移動：URP 用上一幀的物件矩陣算移動向量）。</item>
    /// </list>
    /// </summary>
    public sealed class HillTrailTrain : MonoBehaviour
    {
        /// <summary>電車在端頭停著（看不到）的時間。</summary>
        public const float HiddenSeconds = 6f;
        /// <summary>兩條軌道的中心離高架橋中心線的距離（往行進方向的左邊：日本的電車靠左行駛）。</summary>
        public const float TrackOffset = 0.7f;
        /// <summary>電車的長（車頭到車尾）。</summary>
        public static float TrainLength => S.TrainCars * S.TrainCarLength;

        readonly List<Transform> _trains = new List<Transform>();

        public IReadOnlyList<Transform> Trains => _trains;

        public void SetTrains(IEnumerable<Transform> trains)
        {
            _trains.Clear();
            _trains.AddRange(trains);
        }

        /// <summary>一趟要跑多遠（車頭從起點的端頭到另一端的延伸段）。</summary>
        public static float RunLength => S.RailwayLength + TrainLength;

        /// <summary>車站在一趟裡的位置（車頭停的地方：整列停在月台的正中間）。forward：往右（From → To）的那一趟。</summary>
        public static float StopAt(bool forward)
        {
            float station = S.StationAlong * S.RailwayLength;
            return (forward ? station : S.RailwayLength - station) + TrainLength / 2f;
        }

        /// <summary>一趟要多久（秒）。</summary>
        public static float RunSeconds => RunLength / S.TrainSpeed + S.TrainSpeed / S.TrainAcceleration + S.TrainDwell;

        /// <summary>一列電車的週期：往右一趟、端頭、往左一趟、端頭。</summary>
        public static float Period => 2f * (RunSeconds + HiddenSeconds);

        /// <summary>一趟開始之後 tau 秒，車頭跑了多遠（進站減速、停、出站加速）。</summary>
        public static float DistanceAt(float tau, float stop)
        {
            float v = S.TrainSpeed, a = S.TrainAcceleration;
            float brake = v * v / (2f * a);
            float t1 = (stop - brake) / v;
            float t2 = t1 + v / a;
            float t3 = t2 + S.TrainDwell;
            float t4 = t3 + v / a;
            if (tau < t1) return v * tau;
            if (tau < t2)
            {
                float dt = tau - t1;
                return stop - brake + v * dt - 0.5f * a * dt * dt;
            }
            if (tau < t3) return stop;
            if (tau < t4)
            {
                float dt = tau - t3;
                return stop + 0.5f * a * dt * dt;
            }
            return Mathf.Min(stop + brake + v * (tau - t4), RunLength);
        }

        /// <summary>第 k 列電車在時間 time 的位置（車頭、軌道面）和方向；看不到（停在端頭）時回傳 false。</summary>
        public static bool PoseAt(int k, float time, out Vector3 position, out Quaternion rotation)
        {
            float tau = Mathf.Repeat(time + k * Period / 4f, Period);
            Vector3 dir = S.RailwayDirection;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            float run = RunSeconds;
            bool forward;
            if (tau < run) forward = true;
            else if (tau < run + HiddenSeconds) { position = Vector3.zero; rotation = Quaternion.identity; return false; }
            else if (tau < 2f * run + HiddenSeconds) { forward = false; tau -= run + HiddenSeconds; }
            else { position = Vector3.zero; rotation = Quaternion.identity; return false; }

            float s = DistanceAt(tau, StopAt(forward));
            Vector3 start = forward ? S.RailwayFrom : S.RailwayTo;
            Vector3 heading = forward ? dir : -dir;
            // 靠左行駛：行進方向的左邊
            Vector3 left = forward ? -right : right;
            position = start + heading * s + left * TrackOffset + Vector3.up * S.ViaductHeight;
            rotation = Quaternion.LookRotation(heading, Vector3.up);
            return true;
        }

        /// <summary>第一列電車剛好停在車站的時間（建好時從這裡開始：第一眼就看得到停在車站的電車）。</summary>
        public static float FirstStopTime
        {
            get
            {
                float v = S.TrainSpeed, a = S.TrainAcceleration;
                float stop = StopAt(true);
                return (stop - v * v / (2f * a)) / v + v / a + 2f;
            }
        }

        /// <summary>把所有的電車放到時間 time 的位置（<see cref="HillTrailWind.Advance"/> 每幀呼叫）。</summary>
        public void Advance(float time)
        {
            for (int k = 0; k < _trains.Count; k++)
            {
                Transform train = _trains[k];
                if (train == null) continue;
                bool visible = PoseAt(k, time, out Vector3 position, out Quaternion rotation);
                if (train.gameObject.activeSelf != visible) train.gameObject.SetActive(visible);
                if (visible) train.SetLocalPositionAndRotation(position, rotation);
            }
        }
    }
}
