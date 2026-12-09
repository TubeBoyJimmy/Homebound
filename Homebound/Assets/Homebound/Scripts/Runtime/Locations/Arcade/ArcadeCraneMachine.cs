using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 活動點那一台夾娃娃機（物件 <see cref="ArcadeSpec.CraneMachineName"/>）「之後可以玩」的結構：只是零件的參照和可以動的範圍，**沒有玩法**。
    /// <para>
    /// 機台座標（這個物件自己的座標）：原點是機櫃正面中心的地板，+Z 往機台裡面，+X 是站在機台前面的人的右手邊，+Y 往上。
    /// <list type="bullet">
    /// <item><see cref="RailZ"/>（crane_rail_z）：橫跨左右的橫樑，沿著 Z（前後）移動；範圍 <see cref="ArcadeSpec.CraneTravelZMin"/>–<see cref="ArcadeSpec.CraneTravelZMax"/>。</item>
    /// <item><see cref="RailX"/>（crane_rail_x）：掛在橫樑上的台車（RailZ 的子物件），沿著 X（左右）移動；範圍 <see cref="ArcadeSpec.CraneTravelXMin"/>–<see cref="ArcadeSpec.CraneTravelXMax"/>。</item>
    /// <item><see cref="Claw"/>（crane_claw）：台車底下吊著的爪子（RailX 的子物件），之後沿著 −Y 放下去（最低到 <see cref="ArcadeSpec.CraneClawLowestY"/>）；
    /// 三支爪 <see cref="Arms"/>（crane_claw_arm_0..2）是它的子物件，各自繞自己的 X 軸轉就是開合（0 度＝收起、正的＝張開）。
    /// <see cref="Cable"/>（crane_cable）是台車到爪子之間的吊線，放下去時把它的 Y 縮放拉長就好（網格的長度是 1 公尺、從原點往下）。</item>
    /// <item><see cref="Prizes"/>（crane_prizes）底下每一個獎品是自己的物件（crane_prize_0…），之後可以各自加剛體。現在沒有碰撞體。</item>
    /// <item><see cref="Joystick"/>（crane_joystick）：樞紐在搖桿的底部，傾斜它就是推搖桿；<see cref="Button"/>（crane_button）：按下去就是往 −Y 移幾公釐。兩個都還不是互動物件（沒有碰撞體）。</item>
    /// <item><see cref="Hole"/>（crane_hole）：獎品掉下去的洞的中心（獎品台的高度）；<see cref="Exit"/>（crane_exit）：取出口的中心，<see cref="ExitFlap"/> 是取出口的透明蓋子（樞紐在上緣）。</item>
    /// </list>
    /// </para>
    /// </summary>
    public sealed class ArcadeCraneMachine : MonoBehaviour
    {
        [SerializeField] Transform railZ;
        [SerializeField] Transform railX;
        [SerializeField] Transform claw;
        [SerializeField] Transform cable;
        [SerializeField] Transform[] arms;
        [SerializeField] Transform prizes;
        [SerializeField] Transform joystick;
        [SerializeField] Transform button;
        [SerializeField] Transform hole;
        [SerializeField] Transform exit;
        [SerializeField] Transform exitFlap;

        public Transform RailZ => railZ;
        public Transform RailX => railX;
        public Transform Claw => claw;
        public Transform Cable => cable;
        public IReadOnlyList<Transform> Arms => arms;
        public Transform Prizes => prizes;
        public Transform Joystick => joystick;
        public Transform Button => button;
        public Transform Hole => hole;
        public Transform Exit => exit;
        public Transform ExitFlap => exitFlap;

        public void Setup(Transform railZ, Transform railX, Transform claw, Transform cable, Transform[] arms, Transform prizes,
            Transform joystick, Transform button, Transform hole, Transform exit, Transform exitFlap)
        {
            this.railZ = railZ;
            this.railX = railX;
            this.claw = claw;
            this.cable = cable;
            this.arms = arms;
            this.prizes = prizes;
            this.joystick = joystick;
            this.button = button;
            this.hole = hole;
            this.exit = exit;
            this.exitFlap = exitFlap;
        }

        /// <summary>
        /// 把爪子移到機台座標的 (x, z)（超出範圍時夾回範圍裡）：只動 crane_rail_z 的 Z 和 crane_rail_x 的 X，高度不變。
        /// 之後的玩法、測試、預覽用；這一版沒有任何東西會自己呼叫它。
        /// </summary>
        public void PlaceGantry(float x, float z)
        {
            Vector3 zPos = railZ.localPosition;
            zPos.z = Mathf.Clamp(z, S.CraneTravelZMin, S.CraneTravelZMax);
            railZ.localPosition = zPos;
            Vector3 xPos = railX.localPosition;
            xPos.x = Mathf.Clamp(x, S.CraneTravelXMin, S.CraneTravelXMax);
            railX.localPosition = xPos;
        }

        /// <summary>爪子現在在機台座標的哪裡（爪子的轉軸中心）。</summary>
        public Vector3 ClawLocal => transform.InverseTransformPoint(claw.position);
    }
}
