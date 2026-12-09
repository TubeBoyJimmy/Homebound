using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 「你現在看著哪一種魚」（M5 第五批，水族館約會 E16 的小互動；台詞的 watching()）。
    /// 判斷方法：鏡頭正前方 <see cref="MaxAngleDegrees"/> 度以內、離得最近的那個魚的標記（<see cref="FishMarker"/>）。
    /// 比較近的魚會擋在前面，所以同時在視線裡時算近的那一種；背對水槽時沒有任何標記在視線裡，就是空字串。
    /// <list type="bullet">
    /// <item><see cref="Pick"/>：純函式，只看位置和方向，不需要場景也能測。</item>
    /// <item><see cref="Watching(Camera)"/>：讀場景的薄層——玩家的鏡頭（VR 是頭盔），和目前地點裡所有的 FishMarker。</item>
    /// </list>
    /// 只給台詞挑句子用：看哪一種魚不改任何數值。
    /// </summary>
    public static class FishGaze
    {
        /// <summary>視線的錐角（度）：鏡頭正前方這個角度以內才算「看著」。</summary>
        public const float MaxAngleDegrees = 12f;

        /// <summary>
        /// 從 eye 往 forward 看，在 maxAngleDegrees 以內、離 eye 最近的那個標記的魚種 id；沒有就是空字串。
        /// forward 不用是單位向量；長度是 0 時一律是空字串。
        /// </summary>
        public static string Pick(Vector3 eye, Vector3 forward, IEnumerable<(string speciesId, Vector3 position)> markers,
            float maxAngleDegrees = MaxAngleDegrees)
        {
            if (markers == null || forward.sqrMagnitude < 1e-8f) return string.Empty;
            Vector3 look = forward.normalized;
            float minCos = Mathf.Cos(maxAngleDegrees * Mathf.Deg2Rad);
            string best = string.Empty;
            float bestDistance = float.PositiveInfinity;
            foreach ((string speciesId, Vector3 position) in markers)
            {
                if (string.IsNullOrEmpty(speciesId)) continue;
                Vector3 to = position - eye;
                float distance = to.magnitude;
                if (distance < 1e-4f || Vector3.Dot(to / distance, look) < minCos) continue;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = speciesId;
                }
            }
            return best;
        }

        /// <summary>讀場景：玩家的鏡頭（位置和正前方）看著目前地點（<see cref="LocationRoot.Current"/>）裡的哪一種魚。沒有鏡頭或地點時是空字串。</summary>
        public static string Watching(Camera camera)
        {
            if (camera == null) return string.Empty;
            Transform eye = camera.transform;
            return Watching(eye.position, eye.forward, LocationRoot.Current);
        }

        /// <summary>讀場景：從 eye 往 forward 看，這個地點裡的哪一種魚。</summary>
        public static string Watching(Vector3 eye, Vector3 forward, LocationRoot location)
        {
            if (location == null) return string.Empty;
            var markers = new List<(string, Vector3)>();
            foreach (FishMarker marker in location.GetComponentsInChildren<FishMarker>())
                markers.Add((marker.SpeciesId, marker.transform.position));
            return Pick(eye, forward, markers);
        }
    }
}
