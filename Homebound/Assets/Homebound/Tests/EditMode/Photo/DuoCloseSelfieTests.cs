using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Photo;

namespace Homebound.Tests.EditMode.Photo
{
    /// <summary>
    /// 【自動測試】依偎的自拍（2026-12-10 深夜；使用者看到的：「有一張女主看起來直接穿模到男主左手臂後」）。
    /// 原因：手機離她要 0.9 公尺，原本手機固定在「你前方 身高×0.40」、不夠遠就往你的外側偏——偏到從她看大約 50 度的地方；
    /// 兩個人各自轉向手機之後，你比她靠近鏡頭，她的頭落在你肩膀的後面。
    /// 改法（只有依偎的自拍；請人拍、拍貼機、肩並肩、貼著並排都不變）：往外側偏的量固定、手機往前放遠到夠；你站在她後面
    /// <see cref="DuoSpec.CloseSelfieBehind"/>。這裡只測數學（<see cref="DuoFraming"/>）；真的骨頭在 PlayMode 的 DuoClosePlayTests 量。
    /// </summary>
    public class DuoCloseSelfieTests
    {
        static readonly float[] HerHeights = { 1.50f, 1.54f, 1.60f, 1.75f };
        static readonly float[] HisHeights = { 1.50f, 1.60f, 1.78f, 2.00f };
        static readonly float[] Heads = { 0.90f, 1.00f, 1.12f };

        static DuoBody StandardHer => DuoBody.Typical(1.54f, 1f, male: false);
        static DuoBody StandardHim => DuoBody.Typical(1.78f, 1f, male: true);

        static DuoShot Selfie(DuoBody her, DuoBody him, DuoStance stance, int side = 1, DuoAdjust adjust = default) =>
            DuoFraming.Solve(DuoKind.Selfie, her, him, Vector3.zero, Vector3.forward, side, stance, adjust);

        static float Behind(DuoShot shot) => -Vector3.Dot(shot.HisPosition - shot.HerPosition, shot.Forward);

        static float AngleFrom(DuoShot shot, Vector3 feet)
        {
            Vector3 v = shot.CameraPosition - feet;
            v.y = 0f;
            return Vector3.Angle(shot.Forward, v);
        }

        /// <summary>各種身材、兩邊：鏡頭離她照樣至少 0.9（規則不變），而且從鏡頭看她比你近。</summary>
        [Test]
        public void CloseSelfie_SheIsCloserToTheCameraThanYou_EveryBody_BothSides()
        {
            foreach (float herHeight in HerHeights)
                foreach (float hisHeight in HisHeights)
                    foreach (float herHead in Heads)
                        foreach (float hisHead in Heads)
                            foreach (int side in new[] { 1, -1 })
                            {
                                DuoBody her = DuoBody.Typical(herHeight, herHead, male: false);
                                DuoBody him = DuoBody.Typical(hisHeight, hisHead, male: true);
                                DuoShot shot = Selfie(her, him, DuoStances.Close, side);
                                DuoCheck check = DuoFraming.Check(shot, her, him, DuoStances.Close);
                                string who = $"她 {herHeight:F2}×{herHead:F2}、你 {hisHeight:F2}×{hisHead:F2}、side {side}：{check}";
                                Assert.GreaterOrEqual(check.HerDistance, PhotoSpec.MinDistance - 1e-3f, who);
                                Assert.GreaterOrEqual(check.HerSurface, PhotoSpec.BodyClearance - 1e-3f, who);
                                Assert.Greater(check.HerLead, 0.04f, "從鏡頭看她比你近（她的頭才會在你的肩膀前面）。" + who);
                                Assert.AreEqual(DuoFraming.HerLead(shot), check.HerLead, 1e-5f);
                            }
        }

        /// <summary>一般的身材：整個構圖都合格；手機幾乎在你的正前方，不是在你外側很遠的地方。</summary>
        [Test]
        public void CloseSelfie_Standard_PhoneIsNearlyStraightAhead_AllRulesHold()
        {
            DuoBody her = StandardHer, him = StandardHim;
            DuoShot close = Selfie(her, him, DuoStances.Close);
            DuoCheck check = DuoFraming.Check(close, her, him, DuoStances.Close);
            Assert.IsTrue(check.Ok, check.ToString());
            Assert.Greater(check.HerLead, 0.08f, check.ToString());
            Assert.Less(AngleFrom(close, close.HisPosition), 12f, "手機幾乎在你的正前方");
            Assert.Less(AngleFrom(close, close.HerPosition), 35f, "從她看也不會偏太多（原本大約 50 度）");
            DuoShot near = Selfie(her, him, DuoStances.Near);
            Assert.Greater(AngleFrom(near, near.HerPosition), AngleFrom(close, close.HerPosition), "貼著並排的自拍照舊：手機往你的外側偏");
        }

        /// <summary>只有依偎的自拍多退後：請人拍、拍貼機、另外兩種站法的自拍都和你看過的一樣。</summary>
        [Test]
        public void CloseSelfie_YouStandFartherBehind_OnlyInTheNestledSelfie()
        {
            DuoBody her = StandardHer, him = StandardHim;
            Assert.AreEqual(DuoSpec.CloseSelfieBehind, Behind(Selfie(her, him, DuoStances.Close)), 1e-4f, "依偎的自拍");
            Assert.Greater(DuoSpec.CloseSelfieBehind, DuoSpec.CloseBehind);
            foreach (DuoKind kind in new[] { DuoKind.Helper, DuoKind.Booth })
            {
                DuoShot shot = DuoFraming.Solve(kind, her, him, Vector3.zero, Vector3.forward, 1, DuoStances.Close);
                Assert.AreEqual(DuoSpec.CloseBehind, Behind(shot), 1e-4f, kind + "：依偎照舊");
            }
            Assert.AreEqual(DuoSpec.NearBehind, Behind(Selfie(her, him, DuoStances.Near)), 1e-4f, "貼著並排的自拍照舊");
            Assert.AreEqual(DuoSpec.SideBehind, Behind(Selfie(her, him, DuoStances.Side)), 1e-4f, "肩並肩的自拍照舊");
            Assert.AreEqual(0f, DuoStances.Near.SelfieBehind, "貼著並排沒有自拍專用的距離");
            Assert.AreEqual(0f, DuoStances.Side.SelfieBehind, "肩並肩沒有自拍專用的距離");
            // 另外兩種站法的自拍：手機還是在「你前方 身高×0.40」
            DuoShot nearShot = Selfie(her, him, DuoStances.Near);
            Assert.AreEqual(him.ArmReach, Vector3.Dot(nearShot.CameraPosition - nearShot.HisPosition, nearShot.Forward), 1e-3f, "貼著並排：手機往前的距離不變");
        }

        /// <summary>你怎麼調（左右轉到底、往前多伸、上下）：鏡頭離她照樣至少 0.9；她不會落到你後面。</summary>
        [Test]
        public void CloseSelfie_PlayerAdjustments_KeepTheDistance_AndSheStaysInFront()
        {
            DuoBody her = StandardHer, him = StandardHim;
            foreach (int side in new[] { 1, -1 })
                foreach (float yaw in new[] { -DuoSpec.SelfieYawRange, 0f, DuoSpec.SelfieYawRange })
                    foreach (float dolly in new[] { 0f, DuoSpec.SelfieReachExtra })
                        foreach (float rise in new[] { -DuoSpec.SelfieRiseRange, 0f, DuoSpec.SelfieRiseRange })
                        {
                            var adjust = new DuoAdjust { Yaw = yaw, Dolly = dolly, Rise = rise };
                            DuoShot shot = Selfie(her, him, DuoStances.Close, side, adjust);
                            DuoCheck check = DuoFraming.Check(shot, her, him, DuoStances.Close);
                            string what = $"side {side}、轉 {yaw}、多伸 {dolly}、上下 {rise}：{check}";
                            Assert.GreaterOrEqual(check.HerDistance, PhotoSpec.MinDistance - 1e-3f, what);
                            Assert.Greater(check.HerLead, -0.01f, "轉到底她也不會落到你後面。" + what);
                        }
            float plain = DuoFraming.Check(Selfie(her, him, DuoStances.Close), her, him, DuoStances.Close).HerDistance;
            DuoShot extended = Selfie(her, him, DuoStances.Close, 1, new DuoAdjust { Dolly = DuoSpec.SelfieReachExtra });
            float farther = DuoFraming.Check(extended, her, him, DuoStances.Close).HerDistance;
            Assert.Greater(farther, plain + 0.05f, "往前多伸一點，手機真的離她更遠（水平距離）");
        }
    }
}
