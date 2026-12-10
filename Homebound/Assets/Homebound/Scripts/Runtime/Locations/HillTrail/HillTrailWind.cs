using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道每一幀要在 CPU 上做的事，全部在 <see cref="Advance"/> 這一個入口（測試、量亮度、截圖都用它）：
    /// <list type="number">
    /// <item>設定風的時間（著色器的全域變數 <c>_HbHillTime</c>：樹冠、芒草的擺動、地上的光斑的晃動都在著色器裡用它算）。</item>
    /// <item>遠景的電車（<see cref="HillTrailTrain"/>）放到同一個時間的位置。</item>
    /// </list>
    /// 移動向量（時間累積的抗鋸齒、放大用）：著色器要知道「上一幀」的樣子，所以另外交 <c>_HbHillTimePrev</c>（上一幀最後的時間）；
    /// 同一幀裡 <see cref="Advance"/> 被叫好幾次（測試、截圖）時，「上一幀」一律是上一幀結束時的時間（同 <see cref="AquariumSwimmer"/>）。
    /// 只看時間、沒有累積的狀態：同一個時間永遠是同一個畫面。
    /// </summary>
    public sealed class HillTrailWind : MonoBehaviour
    {
        public static readonly int TimeId = Shader.PropertyToID("_HbHillTime");
        public static readonly int PrevTimeId = Shader.PropertyToID("_HbHillTimePrev");

        HillTrailTrain _train;
        float _time;
        float _prevTime;
        int _frame = -1;
        bool _advanced;

        /// <summary>現在的時間（秒）。</summary>
        public float WindTime => _time;
        /// <summary>上一幀結束時的時間（移動向量用；還沒動過時和現在一樣）。</summary>
        public float PreviousWindTime => _advanced ? _prevTime : _time;
        public HillTrailTrain Train => _train;

        public void SetTrain(HillTrailTrain train)
        {
            _train = train;
        }

        void Update()
        {
            Advance(_time + Time.deltaTime);
        }

        /// <summary>把風、光斑、電車都放到時間 time（秒）。</summary>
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
            if (_train != null) _train.Advance(time);
        }
    }
}
