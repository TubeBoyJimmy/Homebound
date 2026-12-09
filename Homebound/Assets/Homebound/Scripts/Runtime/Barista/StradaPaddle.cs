using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// Strada 沖煮頭上的撥桿（DESIGN.md §5 M5 第五批）：撥桿的角度就是壓力。
    /// 一開始的幾度是關；到預浸的角度之前是低壓；再往後一路加到全壓。撥回去就停。
    /// 撥桿本身是一個 <see cref="HingeControl"/>（放手留在原地）；這個元件只負責「角度 → 壓力」。
    /// </summary>
    public sealed class StradaPaddle : MonoBehaviour, IPressureSource
    {
        BarStation _station;

        public HingeControl Hinge { get; private set; }

        public void Setup(BarStation station, HingeControl hinge)
        {
            _station = station;
            Hinge = hinge;
        }

        public float PressureBar => _station == null || Hinge == null ? 0f : PressureAt(Hinge.Angle, _station.Feel, _station.Coffee.fullPressureBar);

        /// <summary>撥桿轉到 angle 度時的壓力（bar）。</summary>
        public static float PressureAt(float angle, BaristaFeel feel, float fullBar)
        {
            if (angle <= feel.paddleDeadDegrees) return 0f;
            if (angle <= feel.paddlePreinfusionDegrees) return feel.paddlePreinfusionBar;
            float t = Mathf.InverseLerp(feel.paddlePreinfusionDegrees, feel.paddleMaxDegrees, angle);
            return Mathf.Lerp(feel.paddlePreinfusionBar, fullBar, Mathf.Clamp01(t));
        }

        public void OnWaterMoved(float grams, float deltaTime)
        {
        }
    }
}
