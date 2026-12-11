using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Content;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Protagonist;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode.Photo
{
    /// <summary>
    /// 【自動測試】合照＋預設的男主角（第八批 collect2；設計 collection-design.md 第 10.3 節「第 2 段」＋說明書第 3、7 節）：
    /// <list type="bullet">
    /// <item>鏡頭和站位的數學（<see cref="DuoFraming"/>）：三種情境 × 兩種距離 × 你的身高 1.50／1.78／2.00 × 頭的大小 0.90／1.00／1.12、她 1.54：
    /// 鏡頭離地 1.2–2.2、往上仰不超過 10 度、到她中軸至少 0.9、到她身體表面至少 0.35、不在你的身體裡、兩顆頭都在畫面裡、肩膀之間至少 8 公分。
    /// 自拍時你的手搆得到手機。玩家怎麼調都守得住。</item>
    /// <item>站法是資料：「靠著拍」之後加得進來（一筆資料，數學不用改）。靠多近是她決定的（階段、心情）。</item>
    /// <item>同意：photo_together 的定義檔（和 take_photo 同一組數字、累和壓力大時說不要、不是里程碑）；兩種拍照的拒絕算同一家（R7）。</item>
    /// <item>對話：合照的節點都在對話專案裡、被拒絕之後每個選項都是好好接受；沒有加分、回憶、知道的事；Photo.yarn 的新選項不在第一個；
    /// 拍貼機加的那幾行（一起進去拍？、她說不要就不拍、撕成兩半）。</item>
    /// <item>存：duo_ 開頭的檔名，索引檔壞了也照檔名找回來；合照的紀錄一次約會一種一筆、記張數。</item>
    /// <item>背景乘客的選角：100 個種子，發出來的牌沒有一張是男主角的臉＋髮型。</item>
    /// <item>男主角的角色定義檔：年齡 30（R1）、模型的路徑在定義檔裡。</item>
    /// </list>
    /// </summary>
    public class DuoPhotoTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string PhotoYarn = "Assets/Homebound/Dialogue/Photo/Photo.yarn";
        const string TogetherYarn = "Assets/Homebound/Dialogue/Photo/PhotoTogether.yarn";
        const string ActivitiesYarn = "Assets/Homebound/Dialogue/Story/Activities.yarn";
        const float Her = 1.54f;

        static readonly float[] Heights = { 1.50f, 1.78f, 2.00f };
        static readonly float[] Heads = { 0.90f, 1.00f, 1.12f };
        static readonly DuoKind[] Kinds = { DuoKind.Selfie, DuoKind.Booth, DuoKind.Helper };
        static readonly DuoStance[] Stances = { DuoStances.Side, DuoStances.Near, DuoStances.Close };

        /// <summary>【自動測試】拍貼機的鏡頭：照電玩場所的機台（站的那一排前面 0.94、高 1.55，兩個人中間）。</summary>
        static readonly Vector3 BoothLens = new Vector3(0f, 1.55f, 0.94f);

        static DuoShot Shot(DuoKind kind, DuoBody her, DuoBody him, DuoStance stance, DuoAdjust adjust = default, int side = 1)
        {
            Vector3? fixedCamera = kind == DuoKind.Booth ? BoothLens : (Vector3?)null;
            return DuoFraming.Solve(kind, her, him, Vector3.zero, Vector3.forward, side, stance, adjust, fixedCamera);
        }

        // ---- 鏡頭和站位 ----

        [Test]
        public void Framing_EveryKind_EveryStance_ExtremeHeightsAndHeads_KeepEveryRule()
        {
            DuoBody her = DuoBody.Typical(Her, 1f, male: false);
            int combos = 0;
            foreach (DuoKind kind in Kinds)
                foreach (DuoStance stance in Stances)
                    foreach (float height in Heights)
                        foreach (float head in Heads)
                            foreach (int side in new[] { 1, -1 })
                            {
                                DuoBody him = DuoBody.Typical(height, head, male: true);
                                DuoShot shot = Shot(kind, her, him, stance, default, side);
                                DuoCheck check = DuoFraming.Check(shot, her, him, stance);
                                string where = $"{kind}／{stance.Name}／你 {height:F2} 頭 {head:F2}／{(side > 0 ? "右" : "左")}：{check}";
                                Assert.IsTrue(check.Ok, where);
                                Assert.GreaterOrEqual(check.CameraHeight, PhotoSpec.MinCameraHeight - 1e-3f, where);
                                Assert.LessOrEqual(check.CameraHeight, PhotoSpec.MaxCameraHeight + 1e-3f, where);
                                Assert.LessOrEqual(check.PitchUp, PhotoSpec.MaxPitchUpDegrees, where);
                                Assert.GreaterOrEqual(check.HerDistance, PhotoSpec.MinDistance, where);
                                Assert.GreaterOrEqual(check.HerSurface, PhotoSpec.BodyClearance, where);
                                Assert.GreaterOrEqual(check.ShoulderGap, stance.ShoulderGap - 1e-4f, where);
                                Assert.IsTrue(check.HerHeadInFrame && check.HisHeadInFrame, where);
                                Assert.LessOrEqual(shot.Fov, DuoSpec.MaxFov + 1e-3f, where);
                                combos++;
                            }
            Assert.AreEqual(3 * 3 * 3 * 3 * 2, combos);
        }

        /// <summary>
        /// 玩家怎麼調，鏡頭的限制（R16、R13）、不在你的身體裡、肩膀之間的空隙都守得住（數學保證）。
        /// 兩個人擺不擺得進畫面、自拍時手搆不搆得到手機是構圖的事：不行的調整在執行時不採用（DuoPhotoSession 停在原本的構圖），這裡只數有幾組。
        /// </summary>
        [Test]
        public void Framing_PlayerAdjustments_NeverBreakTheRules()
        {
            var random = new System.Random(20261210);
            DuoBody her = DuoBody.Typical(Her, 1f, male: false);
            int fits = 0;
            for (int i = 0; i < 2000; i++)
            {
                DuoKind kind = Kinds[i % Kinds.Length];
                DuoStance stance = Stances[(i / 3) % Stances.Length];
                DuoBody him = DuoBody.Typical(Heights[(i / 6) % 3], Heads[(i / 18) % 3], male: true);
                var adjust = new DuoAdjust
                {
                    Yaw = (float)(random.NextDouble() * 2 - 1) * 40f,
                    Rise = (float)(random.NextDouble() * 2 - 1) * 0.5f,
                    Dolly = (float)(random.NextDouble() * 2 - 1) * 2f,
                    Pan = (float)(random.NextDouble() * 2 - 1) * 1f,
                    Zoom = (float)(random.NextDouble() * 2 - 1) * 30f,
                };
                DuoShot shot = Shot(kind, her, him, stance, adjust);
                DuoCheck check = DuoFraming.Check(shot, her, him, stance);
                string where = $"第 {i} 組 {kind}：{check}";
                Assert.GreaterOrEqual(check.CameraHeight, PhotoSpec.MinCameraHeight - 1e-3f, where);
                Assert.LessOrEqual(check.CameraHeight, PhotoSpec.MaxCameraHeight + 1e-3f, where);
                Assert.LessOrEqual(check.PitchUp, PhotoSpec.MaxPitchUpDegrees, where);
                Assert.GreaterOrEqual(check.HerDistance, PhotoSpec.MinDistance - 1e-3f, where);
                Assert.GreaterOrEqual(check.HerSurface, PhotoSpec.BodyClearance - 1e-3f, where);
                Assert.GreaterOrEqual(check.HisDistance, him.ShoulderHalfWidth + DuoSpec.HisBodyClearance - 1e-3f, where);
                Assert.GreaterOrEqual(check.ShoulderGap, stance.ShoulderGap - 1e-4f, where);
                if (check.Ok) fits++;
            }
            Debug.Log($"[合照・測試] 2000 組隨機的調整裡，{fits} 組兩顆頭都擺得進去（其餘在執行時不採用）");
            Assert.Greater(fits, 1000, "大部分的調整都擺得進去");
        }

        /// <summary>
        /// 站多近（2026-12-10 晚上你看過照片之後重訂。你的原話：「情侶拍照應該是合理的會依偎彼此」「你的照片跟陌生人差不多」
        /// 「一般朋友拍照都不至於離這麼遠」）：還不是戀人 → 肩並肩；戀人 → 貼著並排；戀人而且有「靠著拍」的同意 → 依偎。
        /// </summary>
        [Test]
        public void Stance_IsData_ShoulderToShoulder_Near_AndNestledOnlyWithConsent()
        {
            Assert.AreSame(DuoStances.Side, DuoStances.For(RelationshipStage.Dating, Mood.Happy), "曖昧：肩並肩");
            Assert.AreSame(DuoStances.Side, DuoStances.For(RelationshipStage.Dating, Mood.Happy, closeAgreed: true), "還不是戀人：不會是依偎");
            Assert.AreSame(DuoStances.Near, DuoStances.For(RelationshipStage.Lovers, Mood.Happy), "戀人、沒有靠著拍的同意：貼著並排");
            Assert.AreSame(DuoStances.Near, DuoStances.For(RelationshipStage.Lovers, Mood.Neutral));
            Assert.AreSame(DuoStances.Close, DuoStances.For(RelationshipStage.Lovers, Mood.Happy, closeAgreed: true), "戀人、她提議你答應：依偎");
            Assert.IsFalse(DuoStances.Side.RequiresConsent || DuoStances.Near.RequiresConsent, "並排的兩種不是請求");
            Assert.IsTrue(DuoStances.Close.RequiresConsent, "依偎要先有一次同意");

            DuoBody her = DuoBody.Typical(Her, 1f, male: false);
            DuoBody him = DuoBody.Typical(1.78f, 1f, male: true);
            float shoulders = her.ShoulderHalfWidth + him.ShoulderHalfWidth;
            float side = DuoFraming.AxisDistance(her, him, DuoStances.Side) - shoulders;
            Assert.That(side, Is.InRange(0f, 0.05f), "肩並肩：肩膀之間不到 5 公分（原本實際隔了 23 公分）");
            float near = DuoFraming.AxisDistance(her, him, DuoStances.Near) - shoulders;
            Assert.That(near, Is.InRange(0f, side), "戀人更近");
            float close = DuoFraming.AxisDistance(her, him, DuoStances.Close) - shoulders;
            Assert.Less(close, -0.05f, "依偎：肩膀重疊 5 公分以上");
            Assert.Greater(DuoStances.Close.HisBehind, 0.05f, "她站在你前面一點");
            Assert.Greater(DuoStances.Close.HerHeadLeanDegrees, DuoStances.Near.HerHeadLeanDegrees, "頭靠過來");
            Assert.Greater(DuoStances.Close.HerBodyLeanDegrees, 0f, "上半身也靠過來");

            // 肩膀寬的人：距離跟著拉開（空隙一樣）；很瘦的身材：中軸不會整個疊在一起
            DuoBody wide = DuoBody.Typical(1.78f, 1f, male: true, shoulderHalfWidth: 0.30f);
            Assert.AreEqual(her.ShoulderHalfWidth + 0.30f + DuoStances.Near.ShoulderGap, DuoFraming.AxisDistance(her, wide, DuoStances.Near), 1e-4f);
            DuoBody thinHim = DuoBody.Typical(1.50f, 1f, male: true, shoulderHalfWidth: 0.10f);
            DuoBody thinHer = DuoBody.Typical(Her, 1f, male: false, shoulderHalfWidth: 0.10f);
            Assert.AreEqual(DuoSpec.MinAxisDistance, DuoFraming.AxisDistance(thinHer, thinHim, DuoStances.Close), 1e-4f);

            // 依偎：他真的站在她那一排後面；每一種情境的規則照守
            foreach (DuoKind kind in Kinds)
            {
                DuoShot shot = Shot(kind, her, him, DuoStances.Close);
                // 依偎的自拍有自己的距離（2026-12-10 深夜：她要在你的肩膀前面，見 DuoCloseSelfieTests）
                float behind = kind == DuoKind.Selfie ? DuoStances.Close.SelfieBehind : DuoStances.Close.HisBehind;
                Assert.AreEqual(-behind, Vector3.Dot(shot.HisPosition - shot.HerPosition, shot.Forward), 1e-4f, kind + "：他在她後面一點");
                Assert.IsTrue(DuoFraming.Check(shot, her, him, DuoStances.Close).Ok, kind + "：" + DuoFraming.Check(shot, her, him, DuoStances.Close));
                Assert.Less(shot.AxisDistance, DuoFraming.AxisDistance(her, him, DuoStances.Near), "依偎真的比較近");
            }
        }

        [Test]
        public void StancePose_LeansTowardThePartner_OnEitherSide_HandsUnchanged()
        {
            PhotoPoseDef natural = PhotoPoses.Get(PhotoPoseId.StandNatural);
            // 對方在右手邊：頭往右歪（正的）、身體往右轉（BodyTurn 負的）、上半身往右靠（正的）
            PhotoPoseDef right = DuoPoses.WithStance(natural, DuoStances.Close, 1, her: true);
            Assert.Greater(right.HeadTiltDegrees, 8f);
            Assert.Less(right.BodyTurnDegrees, -8f);
            Assert.Greater(right.BodyLeanDegrees, 2f);
            // 對方在左手邊：全部反過來
            PhotoPoseDef left = DuoPoses.WithStance(DuoPoses.Mirror(natural), DuoStances.Close, -1, her: true);
            Assert.Less(left.HeadTiltDegrees, -8f);
            Assert.Greater(left.BodyTurnDegrees, 8f);
            Assert.Less(left.BodyLeanDegrees, -2f);
            Assert.AreSame(right, DuoPoses.WithStance(natural, DuoStances.Close, 1, her: true), "同一組回傳同一個物件（姿勢不會重新開始）");
            // 肩並肩：頭往對方歪一點、上半身不靠
            PhotoPoseDef side = DuoPoses.WithStance(natural, DuoStances.Side, 1, her: true);
            Assert.Greater(side.HeadTiltDegrees, 0f);
            Assert.AreEqual(0f, side.BodyLeanDegrees, 1e-4f);
            // 舉手的姿勢：手、手指照舊；舉手那一邊的歪頭不會把頭帶離對方
            PhotoPoseDef peace = DuoPoses.Her(PhotoPoseId.StandPeace, outerIsRight: false);
            PhotoPoseDef peaceClose = DuoPoses.WithStance(peace, DuoStances.Close, 1, her: true);
            Assert.AreEqual(peace.Left, peaceClose.Left);
            Assert.AreEqual(peace.LeftFingers, peaceClose.LeftFingers);
            Assert.AreEqual(peace.Right, peaceClose.Right);
            Assert.Greater(peaceClose.HeadTiltDegrees, 8f, "比 YA 時頭還是往對方那邊");
            // 自拍時你空著的那隻手（靠她那一邊）比 YA：在自己的胸前，不舉到臉旁（會擋住她的臉）
            PhotoPoseDef selfiePeace = DuoPoses.Him(DuoHisPose.Peace, holdingPhone: true, outerIsRight: true);
            Assert.AreEqual(HandPlacement.HoldPhone, selfiePeace.Right, "外側的手拿手機");
            Assert.AreEqual(HandPlacement.ChestFront, selfiePeace.Left, "靠她那一邊的手比在胸前");
            Assert.AreEqual(FingerShape.Peace, selfiePeace.LeftFingers);
            Assert.AreEqual(HandPlacement.Cheek, DuoPoses.Him(DuoHisPose.Peace, holdingPhone: false, outerIsRight: true).Right, "請人拍：外側的手照舊舉到臉旁");
            // 你（男主角）的那一邊
            PhotoPoseDef him = DuoPoses.WithStance(DuoPoses.Him(DuoHisPose.Natural, false, true), DuoStances.Close, -1, her: false);
            Assert.Less(him.HeadTiltDegrees, -4f, "她在你的左手邊：你的頭往左歪");
            Assert.Greater(him.BodyTurnDegrees, 4f);
        }

        [Test]
        public void Adjust_IsClampedPerKind_SelfieOnlyGoesFarther_BoothCannotMove()
        {
            DuoAdjust a = DuoFraming.ClampAdjust(DuoKind.Selfie, new DuoAdjust { Yaw = 40f, Rise = -1f, Dolly = -0.5f, Pan = 1f });
            Assert.AreEqual(DuoSpec.SelfieYawRange, a.Yaw, 1e-4f);
            Assert.AreEqual(-DuoSpec.SelfieRiseRange, a.Rise, 1e-4f);
            Assert.AreEqual(0f, a.Dolly, 1e-4f, "自拍：遠近只能更遠");
            Assert.AreEqual(0f, a.Pan, 1e-4f);
            DuoAdjust h = DuoFraming.ClampAdjust(DuoKind.Helper, new DuoAdjust { Dolly = -3f, Pan = 2f, Yaw = 10f });
            Assert.AreEqual(-DuoSpec.HelperDollyIn, h.Dolly, 1e-4f);
            Assert.AreEqual(DuoSpec.HelperPanRange, h.Pan, 1e-4f);
            Assert.AreEqual(0f, h.Yaw);
            DuoAdjust b = DuoFraming.ClampAdjust(DuoKind.Booth, new DuoAdjust { Yaw = 5f, Rise = 0.1f, Dolly = 1f, Pan = 1f, Zoom = 5f });
            Assert.AreEqual(default(DuoAdjust).Yaw, b.Yaw);
            Assert.AreEqual(0f, b.Dolly + b.Rise + b.Pan + b.Zoom, 1e-5f, "機台不能調");
        }

        [Test]
        public void Selfie_YouOnTheLeft_BiggerAndNearer_TallVsShort_CameraBetweenTheEyes()
        {
            DuoBody her = DuoBody.Typical(Her, 1f, male: false);
            DuoBody him = DuoBody.Typical(1.78f, 1f, male: true);
            DuoShot shot = Shot(DuoKind.Selfie, her, him, DuoStances.Side);
            Vector3 toHim = shot.HisPosition - shot.CameraPosition, toHer = shot.HerPosition - shot.CameraPosition;
            toHim.y = toHer.y = 0f;
            Assert.Less(toHim.magnitude, toHer.magnitude, "自拍本來的樣子：你離手機比較近（照片裡比較大）");
            Vector3 right = shot.CameraRotation * Vector3.right;
            Assert.Less(Vector3.Dot(shot.HisPosition - shot.CameraPosition, right), Vector3.Dot(shot.HerPosition - shot.CameraPosition, right), "你在畫面的左邊、她在右邊");
            Assert.AreEqual(him.EyeHeight + DuoSpec.SelfieAboveEyes, DuoFraming.SelfieHeight(her, him), 1e-3f, "高度：眼睛再高 0.08");
            Assert.AreEqual(him.EyeHeight + DuoSpec.SelfieAboveEyes, shot.CameraPosition.y, 1e-3f);
            float toFace = Vector3.Distance(shot.CameraPosition, shot.HisPosition + Vector3.up * him.HeadCenterHeight);
            Assert.Greater(toFace, 0.6f, "手機在你的手伸出去的地方（身高 × 0.40）：你的臉不會大得塞滿畫面");

            DuoBody tall = DuoBody.Typical(2.00f, 1.12f, male: true);
            float tallHeight = DuoFraming.SelfieHeight(her, tall);
            Assert.Less(tallHeight, tall.EyeHeight + DuoSpec.SelfieAboveEyes - 0.05f, "差將近半公尺：鏡頭不在高的那個人的眼睛上面");
            Assert.Greater(tallHeight, (tall.EyeHeight + her.EyeHeight) * 0.5f, "在兩雙眼睛的中間往上");
        }

        [Test]
        public void Helper_InFrontOfBoth_ChestHigh_WaistUp_AndBooth_UsesTheMachinesLens()
        {
            DuoBody her = DuoBody.Typical(Her, 1f, male: false);
            DuoBody him = DuoBody.Typical(1.78f, 1f, male: true);
            DuoShot helper = Shot(DuoKind.Helper, her, him, DuoStances.Near);
            Vector3 mid = (helper.HerPosition + helper.HisPosition) * 0.5f;
            Assert.AreEqual(DuoSpec.HelperDistance, new Vector2(helper.CameraPosition.x - mid.x, helper.CameraPosition.z - mid.z).magnitude, 1e-3f);
            Assert.AreEqual(DuoSpec.HelperHeight, helper.CameraPosition.y, 1e-3f);
            float pitch = Mathf.Asin((helper.CameraRotation * Vector3.forward).y) * Mathf.Rad2Deg;
            Assert.That(pitch, Is.InRange(DuoSpec.HelperMinPitch - 0.01f, DuoSpec.HelperMaxPitch + 0.01f), "往下俯 0–6 度");
            DuoShot booth = Shot(DuoKind.Booth, her, him, DuoStances.Side);
            Assert.AreEqual(BoothLens, booth.CameraPosition, "機台的鏡頭不動");
            Assert.That(booth.Fov, Is.InRange(DuoSpec.BoothFov - 0.01f, DuoSpec.MaxFov + 0.01f));
        }

        // ---- 同意 ----

        static ConsentRequestDefinition Together() => Library().ConsentDefinitions().Single(r => r.id == PhotoPermission.TogetherRequestId);

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library);
            return library;
        }

        [Test]
        public void PhotoTogetherRequest_IsInTheContentLibrary_SameNumbersAsTakePhoto_AlwaysAllowsNo()
        {
            ConsentRequestDefinition together = Together();
            ConsentRequestDefinition take = Library().ConsentDefinitions().Single(r => r.id == PhotoPermission.RequestId);
            CollectionAssert.IsEmpty(together.Validate(), "R6");
            Assert.AreEqual(take.askMinimumStage, together.askMinimumStage);
            Assert.AreEqual(take.minimumStage, together.minimumStage);
            Assert.AreEqual(take.minimumAffection, together.minimumAffection);
            Assert.AreEqual(take.minimumTrust, together.minimumTrust);
            CollectionAssert.IsSubsetOf(new[] { Mood.Tired, Mood.Stressed }, together.declineMoods, "累、壓力大的時候說今天不要");
            Assert.IsFalse(together.isMilestone, "不是里程碑");
            Assert.IsEmpty(together.companionDestination, "不帶她去任何地方");
        }

        static GameState StateWithHer(Mood mood, int trust = 10, RelationshipStage stage = RelationshipStage.Dating)
        {
            ContentLibrary library = Library();
            var state = new GameState(1, Array.Empty<EventDefinition>(), library.ConsentDefinitions());
            state.Relationships.Restore(new List<RelationshipState>
            {
                new RelationshipState { characterId = CharacterIds.Heroine, stage = stage, familiarity = 20, affection = 20, trust = trust },
            });
            state.Relationships.SetMood(CharacterIds.Heroine, mood);
            return state;
        }

        static ConsentResolution Ask(GameState state, string requestId, string instance) =>
            state.Consent.PlayerAsks(instance, state.ConsentRequests.Get(requestId), CharacterIds.Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);

        [Test]
        public void Refusals_AreOneFamily_EitherKindBlocksBothThisDate_GrantsAreSeparate()
        {
            GameState tired = StateWithHer(Mood.Tired);
            DateSession date = tired.Story.BeginDate("park", 3);
            var permission = new PhotoPermission();
            ConsentResolution no = Ask(tired, PhotoPermission.TogetherRequestId, "duo@d3#1");
            Assert.AreEqual(ConsentOutcome.NotNow, no.Outcome, "她累：今天不要（R6）");
            permission.Record(date, "park", no);
            Assert.IsTrue(permission.WasRefused(date), "合照被拒絕：這次約會兩種都不能再問（R7）");
            Assert.IsFalse(permission.IsGranted(date, "park") || permission.IsTogetherGranted(date, "park"));
            tired.Story.FinishDate();
            Assert.IsFalse(permission.WasRefused(tired.Story.BeginDate("park", 4)), "新的約會可以再問");

            GameState fine = StateWithHer(Mood.Neutral);
            DateSession d = fine.Story.BeginDate("park", 5);
            var p = new PhotoPermission();
            ConsentResolution yesTogether = Ask(fine, PhotoPermission.TogetherRequestId, "duo@d5#1");
            Assert.IsTrue(yesTogether.IsAccepted);
            p.Record(d, "park", yesTogether);
            Assert.IsTrue(p.IsTogetherGranted(d, "park"), "合照答應了：這次約會、這個地點");
            Assert.IsFalse(p.IsGranted(d, "park"), "答應合照不等於答應「你拍她」（各記各的）");
            Assert.IsFalse(p.IsTogetherGranted(d, "aquarium"), "換了地點要重問（R11）");
            ConsentResolution takeNo = Ask(StateWithHer(Mood.Stressed), PhotoPermission.RequestId, "photo@d5#2");
            p.Record(d, "park", takeNo);
            Assert.IsTrue(p.WasRefused(d), "「你拍她」被拒絕：合照也不能再問（同一家）");
        }

        // ---- 靠著拍（依偎）----

        [Test]
        public void PhotoCloseRequest_IsInTheContentLibrary_LoversOnly_AlwaysAllowsNo()
        {
            ConsentRequestDefinition close = Library().ConsentDefinitions().Single(r => r.id == PhotoPermission.CloseRequestId);
            CollectionAssert.IsEmpty(close.Validate(), "R6：她一定有不想靠的心情");
            Assert.AreEqual(RelationshipStage.Lovers, close.askMinimumStage);
            Assert.AreEqual(RelationshipStage.Lovers, close.minimumStage, "戀人才會");
            CollectionAssert.IsSubsetOf(new[] { Mood.Tired, Mood.Stressed }, close.declineMoods);
            Assert.IsFalse(close.isMilestone);
            Assert.IsEmpty(close.companionDestination);
        }

        [Test]
        public void Close_OnlyFromTheGate_SheOffers_YouAnswer_DecliningCostsNothing_AndDoesNotCloseThePhoto()
        {
            // 曖昧：她不會提（R4：階段只決定她會不會提）
            GameState dating = StateWithHer(Mood.Happy);
            ConsentRequestDefinition request = dating.ConsentRequests.Get(PhotoPermission.CloseRequestId);
            Assert.IsNull(dating.Consent.CharacterOffers("duo@d1#1", request, CharacterIds.Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake), "還不是戀人：她不會提靠著拍");

            // 戀人：她提、你答應 → 這次約會、這個地點有效；換地點、換約會都不算（R11）
            GameState lovers = StateWithHer(Mood.Happy, stage: RelationshipStage.Lovers);
            RelationshipState her = lovers.Relationships.Get(CharacterIds.Heroine);
            (int f, int a, int t) before = (her.familiarity, her.affection, her.trust);
            DateSession date = lovers.Story.BeginDate("park", 3);
            var permission = new PhotoPermission();
            Assert.IsFalse(permission.IsCloseGranted(date, "park"), "沒有經過同意閘門就沒有");
            ConsentOffer offer = lovers.Consent.CharacterOffers("duo@d3#1", request, CharacterIds.Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsNotNull(offer, "戀人、心情好：她會提");
            ConsentResolution yes = lovers.Consent.PlayerAnswers(offer, true, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted);
            permission.Record(date, "park", yes);
            Assert.IsTrue(permission.IsCloseGranted(date, "park"));
            Assert.IsFalse(permission.IsCloseGranted(date, "aquarium"), "換了地點要重來（R11）");
            Assert.IsFalse(permission.IsTogetherGranted(date, "park") || permission.IsGranted(date, "park"), "靠著拍的同意不等於拍照的同意（各記各的）");
            lovers.Story.FinishDate();
            Assert.IsFalse(permission.IsCloseGranted(lovers.Story.BeginDate("park", 4), "park"), "新的約會要重來");
            lovers.Story.FinishDate();

            // 你說並排就好：什麼都不扣、不算她拒絕你、拍照照樣可以問；同一次約會之前的「靠著」也不延續
            DateSession second = lovers.Story.BeginDate("park", 5);
            ConsentOffer again = lovers.Consent.CharacterOffers("duo@d5#1", request, CharacterIds.Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            permission.Record(second, "park", lovers.Consent.PlayerAnswers(again, true, ParticipantCondition.Awake, ParticipantCondition.Awake));
            Assert.IsTrue(permission.IsCloseGranted(second, "park"));
            ConsentOffer third = lovers.Consent.CharacterOffers("duo@d5#2", request, CharacterIds.Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            ConsentResolution no = lovers.Consent.PlayerAnswers(third, false, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.AreEqual(ConsentOutcome.Declined, no.Outcome);
            permission.Record(second, "park", no);
            Assert.IsFalse(permission.IsCloseGranted(second, "park"), "這次說並排就好：不靠");
            Assert.IsFalse(permission.WasRefused(second), "不是她拒絕你：拍照照樣可以問");
            Assert.AreEqual(before, (her.familiarity, her.affection, her.trust), "答應、婉拒都不改任何數值");

            // 她累、壓力大：不會提（R6）
            foreach (Mood mood in new[] { Mood.Tired, Mood.Stressed })
            {
                GameState low = StateWithHer(mood, stage: RelationshipStage.Lovers);
                Assert.IsNull(low.Consent.CharacterOffers("duo@low", low.ConsentRequests.Get(PhotoPermission.CloseRequestId), CharacterIds.Heroine,
                    ParticipantCondition.Awake, ParticipantCondition.Awake), mood + "：她不會提");
            }
        }

        [Test]
        public void CloseDialogue_SheAsks_YouAnswer_AfterSheAgreedToThePhoto_AlsoInTheBooth()
        {
            CollectionAssert.Contains(Library().dialogue.NodeNames, "Photo_TogetherCloseOffer");
            string text = File.ReadAllText(TogetherYarn).Replace("\r", string.Empty);
            Match node = Regex.Match(text, @"title:\s*Photo_TogetherCloseOffer\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            Assert.IsTrue(node.Success);
            string body = node.Groups["body"].Value;
            StringAssert.Contains("<<offer \"photo_close\"", body, "她提議、你回答（R5）");
            Assert.IsFalse(body.Contains("<<ask \"photo_close\""), "不是你去要求她");
            StringAssert.Contains("stage() >= 5", body, "戀人才會");
            StringAssert.Contains("consent() == \"declined\"", body, "你說並排就好也有她的回應");
            Assert.IsFalse(body.Contains("<<respect_refusal>>"), "不是她拒絕你，沒有信任可以加");
            // 一起拍答應之後才問：在 Photo_TogetherYes、Photo_TogetherOffer 裡都是先有合照的同意、再接這一段
            Match yes = Regex.Match(text, @"title:\s*Photo_TogetherYes\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            StringAssert.Contains("<<detour Photo_TogetherCloseOffer>>", yes.Groups["body"].Value);
            Match offer = Regex.Match(text, @"title:\s*Photo_TogetherOffer\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            string offerBody = offer.Groups["body"].Value;
            Assert.Greater(offerBody.IndexOf("<<detour Photo_TogetherCloseOffer>>", StringComparison.Ordinal),
                offerBody.IndexOf("consent() == \"accepted\"", StringComparison.Ordinal), "你答應一起拍之後她才問");
            // 拍貼機：倒數之前、她答應一起拍之後
            string activities = File.ReadAllText(ActivitiesYarn).Replace("\r", string.Empty);
            Match booth = Regex.Match(activities, @"title:\s*Act_arcade_photo_booth\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            string b = booth.Groups["body"].Value;
            int close = b.IndexOf("<<detour Photo_TogetherCloseOffer>>", StringComparison.Ordinal);
            Assert.Greater(close, b.IndexOf("<<ask \"photo_together\">>", StringComparison.Ordinal), "先答應一起拍");
            Assert.Less(close, b.IndexOf("（螢幕開始倒數。）", StringComparison.Ordinal), "倒數之前");
        }

        // ---- 對話 ----

        [Test]
        public void TogetherDialogue_Compiles_EveryRefusalRespectsHer_NoNumbersNoMemories_HerAndYouOnly()
        {
            var library = Library();
            CollectionAssert.IsSubsetOf(new[] { "Photo_Together", "Photo_TogetherYes", "Photo_TogetherRefused", "Photo_TogetherOffer" }, library.dialogue.NodeNames,
                "對話專案要編譯成功、有合照的節點");
            string text = File.ReadAllText(TogetherYarn).Replace("\r", string.Empty);
            StringAssert.Contains("<<ask \"photo_together\">>", text);
            StringAssert.Contains("<<offer \"photo_together\"", text);
            Match refused = Regex.Match(text, @"title:\s*Photo_TogetherRefused\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            Assert.IsTrue(refused.Success);
            string[] options = Regex.Split(refused.Groups["body"].Value, @"\n-> ").Skip(1).ToArray();
            Assert.GreaterOrEqual(options.Length, 2);
            foreach (string option in options) StringAssert.Contains("<<respect_refusal>>", option, "被拒絕之後每一個選項都要好好接受：" + option.Split('\n')[0]);
            foreach (string word in new[] { "<<relate", "<<learn", "<<use", "<<memory", "<<spend", "<<event", "妳" })
                Assert.IsFalse(text.Contains(word), "合照的對話不加分、不寫回憶、不多給知道的事：" + word);
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("title:", StringComparison.Ordinal) || line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                Match speaker = Regex.Match(line.Trim(), @"^([^\s<>（(\-/][^:：]*?):\s");
                if (speaker.Success) CollectionAssert.Contains(new[] { "她", "你" }, speaker.Groups[1].Value, "說話的人只有她或你：" + line);
            }

            // Photo.yarn：只加了一個選項（不在第一個），沒有新的指令（那份檔的節點和指令有現有的檢查）
            string photo = File.ReadAllText(PhotoYarn).Replace("\r", string.Empty);
            Match ask = Regex.Match(photo, @"title:\s*Photo_Ask\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            string[] askOptions = Regex.Matches(ask.Groups["body"].Value, @"^-> (.*)$", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Assert.AreEqual(3, askOptions.Length, string.Join("／", askOptions));
            StringAssert.StartsWith("可以幫你拍一張嗎？", askOptions[0], "「你拍她」照舊是第一個（自動測試和有禮貌的路）");
            StringAssert.StartsWith("一起拍一張？", askOptions[1], "新的選項不放在第一個");
            StringAssert.Contains("<<set " + PhotoDialogue.TogetherAskedVariable + " to true>>", photo);
        }

        [Test]
        public void BoothLines_AskBeforeTheCountdown_NoMeansNoShot_RespectOptions_AndTheHalfComesOnlyWithARealShot()
        {
            string text = File.ReadAllText(ActivitiesYarn).Replace("\r", string.Empty);
            Match booth = Regex.Match(text, @"title:\s*Act_arcade_photo_booth\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            Assert.IsTrue(booth.Success);
            string body = booth.Groups["body"].Value;
            int ask = body.IndexOf("<<ask \"photo_together\">>", StringComparison.Ordinal);
            int countdown = body.IndexOf("（螢幕開始倒數。）", StringComparison.Ordinal);
            Assert.Greater(ask, 0, "倒數之前先問她要不要一起拍");
            Assert.Greater(countdown, ask, "她答應了才倒數");
            Assert.GreaterOrEqual(Regex.Matches(body, @"<<booth_skip>>").Count, 2, "她說不要、這次約會拒絕過：都不拍");
            StringAssert.Contains("photo_refused_today()", body, "這次約會她拒絕過拍照：不再問");
            StringAssert.Contains("<<respect_refusal>>", body);
            Match print = Regex.Match(text, @"title:\s*Act_arcade_photo_booth_print\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            string p = print.Groups["body"].Value;
            int guard = p.IndexOf("<<if duo_today(\"booth\")>>", StringComparison.Ordinal);
            int keep = p.IndexOf("<<keepsake \"duo_booth\">>", StringComparison.Ordinal);
            Assert.Greater(guard, 0);
            Assert.Greater(keep, guard, "撕成兩半、分你一半：只有真的拍成了才有");
            foreach (string word in new[] { "<<relate", "<<learn", "<<memory", "<<spend" })
                Assert.IsFalse(p.Contains(word), "印出來的那一段沒有加分：" + word);
        }

        // ---- 存 ----

        [Test]
        public void DuoFiles_Names_RecoveredFromTheFolder_AndTheRecordCountsPerKind()
        {
            Assert.AreEqual("duo_d12_park", PhotoStore.DuoGroupFor(12, "park"));
            Assert.AreEqual("duo_d12_park_03.png", PhotoStore.FileNameFor("duo_d12_park", 3));
            Assert.AreEqual("photo_d12_arcade", DuoCollection.GroupFor(DuoKind.Booth, 12, "arcade"), "大頭貼照舊存進這次約會的照片回憶");
            Assert.AreEqual("duo_d12_arcade", DuoCollection.GroupFor(DuoKind.Selfie, 12, "arcade"));

            string savedOverride = SaveSlot.PathOverride;
            bool savedTestMode = GameSettings.TestMode;
            string folder = Path.Combine(Path.GetTempPath(), "【自動測試】duo_store_" + Guid.NewGuid().ToString("N"));
            try
            {
                GameSettings.TestMode = true;
                SaveSlot.PathOverride = Path.Combine(folder, "save.json");
                PhotoStore.Reload();
                PhotoEntry a = PhotoStore.Reserve("duo_d2_park", 2, "park", "StandPeace", "Smile", "【自動測試】");
                a.duo = true;
                a.kind = "selfie";
                Directory.CreateDirectory(PhotoStore.Folder);
                var t = new Texture2D(4, 4);
                File.WriteAllBytes(PhotoStore.FullPath(a.file), t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                PhotoStore.Complete(a, true);
                Assert.AreEqual(1, PhotoStore.EntriesFor("duo_d2_park").Count);
                File.WriteAllText(Path.Combine(PhotoStore.Folder, PhotoStore.IndexFileName), "{ 壞掉的");
                PhotoStore.Reload();
                List<PhotoEntry> back = PhotoStore.EntriesFor("duo_d2_park");
                Assert.AreEqual(1, back.Count, "索引檔壞了：合照也照檔名找回來");
                Assert.IsTrue(back[0].duo);
                Assert.AreEqual(2, back[0].day);
                Assert.AreEqual("park", back[0].venue);
            }
            finally
            {
                SaveSlot.PathOverride = savedOverride;
                GameSettings.TestMode = savedTestMode;
                PhotoStore.Reload();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }

            var collection = new CollectionState();
            collection.RecordDuo("duo_d2_park", 2, "park", "selfie");
            collection.RecordDuo("duo_d2_park", 2, "park", "selfie");
            collection.RecordDuo("duo_d2_park", 2, "park", "helper");
            Assert.AreEqual(2, collection.Duo.Count, "一次約會、一種一筆");
            Assert.AreEqual(2, collection.Duo.Single(d => d.kind == "selfie").count);
            CollectionSaveData saved = collection.Capture();
            var restored = new CollectionState();
            restored.Restore(saved);
            Assert.AreEqual(2, restored.Duo.Single(d => d.kind == "selfie").count, "存讀檔之後還在");
        }

        [Test]
        public void DuoRecord_DoesNotTouchHerNumbersMemoriesOrKnowledge()
        {
            GameState state = StateWithHer(Mood.Happy);
            state.Story.BeginDate("park", 4);
            List<RelationshipState> before = state.Relationships.Capture();
            int memories = state.Story.MemoryCount, milestone = state.Story.MilestoneMemoryCount;
            DuoCollection.Record(state, DuoKind.Selfie, 4, "park", "duo_d4_park");
            DuoCollection.Record(state, DuoKind.Helper, 4, "park", "duo_d4_park");
            RelationshipState h0 = before.Single(r => r.characterId == CharacterIds.Heroine), h1 = state.Relationships.Get(CharacterIds.Heroine);
            Assert.AreEqual((h0.familiarity, h0.affection, h0.trust, h0.wariness), (h1.familiarity, h1.affection, h1.trust, h1.wariness), "合照不改任何數值");
            Assert.AreEqual(memories, state.Story.MemoryCount, "合照不是回憶");
            Assert.AreEqual(milestone, state.Story.MilestoneMemoryCount, "不算進告白要的筆數");
            Assert.IsTrue(DuoCollection.TookToday(state, DuoKind.Selfie, 4, "park"));
            Assert.IsFalse(DuoCollection.TookToday(state, DuoKind.Booth, 4, "park"));
            DuoCollection.DeliverNow(state);
        }

        // ---- 背景乘客的選角 ----

        static PassengerCasting.Pool CatalogPool()
        {
            var pool = new PassengerCasting.Pool { MaleShare = 0.55f };
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_aoi", Sex = PassengerSex.Female, MaxAge = 43, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_ritsu", Sex = PassengerSex.Female, MaxAge = 50, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "f_sumi", Sex = PassengerSex.Female, MaxAge = 38, OutfitUsable = false, PaletteCount = 5 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_navy", Sex = PassengerSex.Male, MaxAge = 42, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_teal", Sex = PassengerSex.Male, MaxAge = 37, PaletteCount = 6 });
            pool.Parts.Add(new PassengerCasting.Part { Id = "m_camel", Sex = PassengerSex.Male, MaxAge = 57, PaletteCount = 6 });
            foreach ((string id, int min) in new[] { ("black", 0), ("dark_brown", 0), ("brown", 0), ("gray", 45), ("silver", 50) })
                pool.HairColors.Add(new PassengerCasting.HairColor { Id = id, MinAge = min });
            return pool;
        }

        [Test]
        public void Casting_100Seeds_NoPassengerHasTheProtagonistsFaceAndHair_TheRulesStillHold()
        {
            PassengerCasting.Pool pool = CatalogPool();
            pool.ExcludedFaceHair = ("m_navy", "m_navy");
            int navy = pool.Parts.FindIndex(p => p.Id == "m_navy");
            int males = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                var neighbours = new List<IReadOnlyList<int>>();
                for (int i = 0; i < 83; i++) neighbours.Add(i % 7 == 0 ? new List<int>() : new List<int> { i - 1 });
                List<PassengerCasting.Look> looks = PassengerCasting.Cast(pool, 83, neighbours, DeterministicRandom.For(seed, 0, "passenger-look:duo"), out PassengerCasting.Stats stats);
                Assert.AreEqual(83, looks.Count);
                foreach (PassengerCasting.Look l in looks)
                    Assert.IsFalse(l.Face == navy && l.Hair == navy, $"種子 {seed}：有一位乘客是男主角的臉＋髮型");
                Assert.AreEqual(0, stats.NeighbourSameFaceAndHair, $"種子 {seed}：相鄰的人臉和髮型都一樣");
                Assert.AreEqual(0, stats.NeighbourSameOutfitAndPalette, $"種子 {seed}");
                males += stats.Male;
            }
            Assert.Greater(males, 100 * 30, "男性照樣有很多（衣服一樣、臉不一樣的可以出現）");

            // 沒有設定時和原本一模一樣；男性只剩男主角那一組時也不會壞（照原本的發）
            PassengerCasting.Pool plain = CatalogPool();
            var none = new List<IReadOnlyList<int>>();
            for (int i = 0; i < 40; i++) none.Add(new List<int>());
            List<PassengerCasting.Look> x = PassengerCasting.Cast(plain, 40, none, DeterministicRandom.For(3, 0, "t"), out _);
            List<PassengerCasting.Look> y = PassengerCasting.Cast(CatalogPool(), 40, none, DeterministicRandom.For(3, 0, "t"), out _);
            CollectionAssert.AreEqual(x.Select(l => l.Key), y.Select(l => l.Key), "沒有設定：結果和原本一樣");
            var only = new PassengerCasting.Pool { MaleShare = 1f, ExcludedFaceHair = ("m_only", "m_only") };
            only.Parts.Add(new PassengerCasting.Part { Id = "m_only", Sex = PassengerSex.Male, MaxAge = 40, PaletteCount = 1 });
            Assert.AreEqual(5, PassengerCasting.Cast(only, 5, none.Take(5).ToList(), DeterministicRandom.For(1, 0, "t"), out _).Count, "拿掉之後沒有牌：不拿（不會壞）");
        }

        [Test]
        public void ProtagonistFaceHair_ComesFromTheDefinitionsModel()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PassengerCatalog>("Assets/Homebound/Content/Passengers/PassengerCatalog.asset");
            Assert.IsNotNull(catalog);
            (string face, string hair) = ProtagonistBody.FaceHairMasterIds(catalog);
            Assert.AreEqual("m_navy", face, "預設：01-Navy-Tailoring 原樣（紺青的臉）");
            Assert.AreEqual("m_navy", hair);
        }

        // ---- 男主角的角色定義檔 ----

        [Test]
        public void ProtagonistDefinition_Age30_Valid_ModelPathIsInTheDefinition()
        {
            CharacterDefinition player = ProtagonistBody.LoadDefinition();
            Assert.IsNotNull(player, "Resources 裡要有 Player（男主角的角色定義檔）");
            Assert.AreEqual(CharacterIds.Player, player.characterId);
            Assert.AreEqual(ProtagonistSaveData.DefaultAge, player.age, "R1：定義檔要填年齡（預設 30；真正的年齡照存檔）");
            Assert.GreaterOrEqual(player.age, ContentRules.MinimumCharacterAge);
            // 第八批 collect3：定義檔指到男主角公版（不進版本控制）；這個檔不在時退回 01-Navy-Tailoring 原樣（再沒有就是膠囊）
            Assert.AreEqual("Characters/Player/HB_M_Protagonist_Base.vrm", player.vrmFile, "預設的男主角：男主角公版（路徑在定義檔，不寫死在程式裡）");
            CollectionAssert.AreEqual(new[] { "Characters/Passengers/01-Navy-Tailoring.vrm" }, ProtagonistBody.DefaultFallbackModels, "公版不在時退回紺青西裝的母版");
            CollectionAssert.IsEmpty(player.Validate());
            Assert.IsNotNull(player.animatorController);
        }
    }
}
