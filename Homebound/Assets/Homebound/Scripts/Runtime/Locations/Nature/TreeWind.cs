using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 共用的樹（Homebound/Tree）的風：時間交給著色器（全域變數 <c>_HbTreeTime</c>、<c>_HbTreeTimePrev</c>），擺動在頂點著色器裡算（TreeWind.hlsl）。
    /// <list type="bullet">
    /// <item>時間就是遊戲的時間（<see cref="Time.time"/>）：每個有樹的地點掛一個 <see cref="TreeWindClock"/>，每幀交一次；
    /// 同一幀裡有兩個地點（換地點的那一下）也是同一個時間，不會打架。</item>
    /// <item>移動向量要知道「上一幀」的樣子：<see cref="Advance"/> 記下上一幀最後的時間（同一幀裡叫好幾次時，上一幀一律是上一幀結束時的時間；
    /// 同 <see cref="HillTrailWind"/>）。</item>
    /// <item><see cref="Offset"/> 是和著色器一模一樣的算法（測試用它算一個頂點這一幀、上一幀在哪裡，和讀回來的移動向量比）。</item>
    /// </list>
    /// </summary>
    public static class TreeWind
    {
        public static readonly int TimeId = Shader.PropertyToID("_HbTreeTime");
        public static readonly int PrevTimeId = Shader.PropertyToID("_HbTreeTimePrev");

        static int s_frame = -1;
        static float s_time;
        static float s_prev;
        static bool s_started;

        /// <summary>現在的風的時間（秒）。</summary>
        public static float CurrentTime => s_time;
        /// <summary>上一幀結束時的風的時間（還沒動過時和現在一樣）。</summary>
        public static float PreviousTime => s_started ? s_prev : s_time;

        /// <summary>把風放到時間 time（秒）。每幀第一次叫的時候，把上一次的時間記成「上一幀」。</summary>
        public static void Advance(float time)
        {
            if (Time.frameCount != s_frame)
            {
                s_prev = s_started ? s_time : time;
                s_frame = Time.frameCount;
                s_started = true;
            }
            s_time = time;
            Shader.SetGlobalFloat(TimeId, time);
            Shader.SetGlobalFloat(PrevTimeId, s_prev);
        }

        /// <summary>
        /// 一個頂點在時間 t 被風吹動的位移（世界座標，公尺）：和 TreeWind.hlsl 的 HbTreeWindOffset 一模一樣。
        /// branch = uv1（大枝的相位、大枝的彎曲比例、次級枝的相位、次級枝的彎曲比例）；tree = uv2（整棵樹的相位、樹冠整體的比例、葉子晃動的比例、—）。
        /// </summary>
        public static Vector3 Offset(Vector3 positionWS, Vector4 branch, Vector4 tree, float t, float strength, Vector2 direction)
        {
            Vector2 dir = (direction + new Vector2(1e-4f, 0f)).normalized;
            var along = new Vector3(dir.x, 0f, dir.y);
            var side = new Vector3(-dir.y, 0f, dir.x);
            Vector3 up = Vector3.up;
            float treePhase = tree.x;
            float travel = (positionWS.x * dir.x + positionWS.z * dir.y) * 0.05f;
            float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.29f - travel + treePhase * 0.15f);
            float s0 = 0.75f * Mathf.Sin(t * 1.0f + treePhase) + 0.25f * Mathf.Sin(t * 1.63f + treePhase * 1.7f + 1.1f);
            Vector3 o = (along * (0.35f + 0.65f * s0) + side * (0.3f * Mathf.Sin(t * 0.77f + treePhase * 2.3f))) * (0.07f * tree.y);
            float s1 = 0.7f * Mathf.Sin(t * 1.8f + branch.x) + 0.3f * Mathf.Sin(t * 2.9f + branch.x * 1.37f + 0.4f);
            o += (along * 0.55f + up * 0.45f + side * 0.2f) * (0.06f * branch.y * s1);
            float s2 = 0.65f * Mathf.Sin(t * 3.1f + branch.z) + 0.35f * Mathf.Sin(t * 4.7f + branch.z * 1.21f + 2.0f);
            o += (along * 0.4f + up * 0.5f + side * 0.35f) * (0.05f * branch.w * s2);
            float ph = positionWS.x * 3.1f + positionWS.y * 2.3f + positionWS.z * 2.7f + branch.z;
            o += new Vector3(Mathf.Sin(t * 7.3f + ph), 0.6f * Mathf.Sin(t * 8.9f + ph * 1.3f), Mathf.Cos(t * 6.7f + ph * 0.7f)) * (0.012f * tree.z);
            return o * (strength * gust);
        }

        /// <summary>任何時間、任何方向，位移最多這麼多（每一層的上限加起來；測試、網格的邊界用）。</summary>
        public static float MaxOffset(float strength) => (0.07f * 1.3f + 0.06f * 1.2f + 0.05f * 1.2f + 0.012f * 1.5f) * strength;
    }

    /// <summary>每個有樹的地點掛一個：每幀把遊戲的時間交給樹的風（<see cref="TreeWind.Advance"/>）。</summary>
    public sealed class TreeWindClock : MonoBehaviour
    {
        void Update()
        {
            TreeWind.Advance(Time.time);
        }
    }
}
