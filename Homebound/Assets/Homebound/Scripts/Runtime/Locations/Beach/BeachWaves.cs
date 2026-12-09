using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海浪的時間：每一幀把時間交給海面的著色器（全域變數 <c>_HbBeachTime</c>；浪、白浪、水邊的上下、細波紋都用它算）。
    /// 只看時間、沒有累積的狀態：同一個時間永遠是同一個畫面（測試、截圖用 <see cref="Advance"/> 指定時間）。
    /// <para>
    /// 移動向量（時間累積的抗鋸齒、放大）：著色器要知道上一幀的樣子，所以另外交 <c>_HbBeachTimePrev</c>（上一幀最後的時間）；
    /// 同一幀裡被叫好幾次（測試、截圖）時，「上一幀」一律是上一幀結束時的時間（同 <see cref="AquariumSwimmer"/>）。
    /// </para>
    /// </summary>
    public sealed class BeachWaves : MonoBehaviour
    {
        public static readonly int TimeId = Shader.PropertyToID("_HbBeachTime");
        public static readonly int PrevTimeId = Shader.PropertyToID("_HbBeachTimePrev");

        float _time;
        float _prevTime;
        int _frame = -1;
        bool _advanced;

        /// <summary>現在的時間（秒）。</summary>
        public float WaveTime => _time;
        /// <summary>上一幀結束時的時間（還沒動過時和現在一樣）。</summary>
        public float PreviousWaveTime => _advanced ? _prevTime : _time;

        void Update()
        {
            Advance(_time + Time.deltaTime);
        }

        /// <summary>把海面推進到時間 time（秒）。</summary>
        public void Advance(float time)
        {
            if (Time.frameCount != _frame)
            {
                _prevTime = _advanced ? _time : time;
                _frame = Time.frameCount;
                _advanced = true;
            }
            _time = time;
            Shader.SetGlobalFloat(TimeId, time);
            Shader.SetGlobalFloat(PrevTimeId, _prevTime);
        }
    }
}
