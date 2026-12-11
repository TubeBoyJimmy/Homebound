using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 一個人的身體，合照的站位和鏡頭只看這幾個數字（執行時從骨頭量：<see cref="DuoBodies.Measure"/>；測試直接填）。
    /// 高度都是離他腳下的地多高（公尺）。
    /// </summary>
    public struct DuoBody
    {
        /// <summary>站著的頭頂（含頭髮）。</summary>
        public float Height;
        public float EyeHeight;
        /// <summary>頭（含頭髮）的中心和半徑：「兩顆頭都在畫面裡」照這個算。</summary>
        public float HeadCenterHeight;
        public float HeadRadius;
        /// <summary>肩膀外側（含手臂、衣服）到身體中軸的水平距離：站位的「肩膀之間至少 8 公分」照這個算。</summary>
        public float ShoulderHalfWidth;
        public float ChestHeight;
        /// <summary>腰（請人拍的「腰以上」）。</summary>
        public float WaistHeight;
        /// <summary>自拍時手機在身體中軸前方多遠（身高 × <see cref="DuoSpec.ArmReachPerHeight"/>）。</summary>
        public float ArmReach;
        /// <summary>
        /// 肩關節的高度、離身體中軸多遠、手臂（肩關節到手腕）多長：自拍時拿手機的那隻手伸多遠（<see cref="DuoPhotoSession"/>；
        /// 模型的手臂比「身高 × 0.40」短的時候，手停在畫面外）。
        /// </summary>
        public float ShoulderHeight;
        public float ShoulderJoint;
        public float ArmLength;

        /// <summary>
        /// 照身高、頭的大小推一個一般的身材（動漫的比例：一顆頭約佔身高的 13–14%）。測試和「沒有模型（膠囊）」時用；
        /// 頭的大小是以脖子為中心整個等比縮放（臉、頭髮一起），身高跟著頭變一點。
        /// </summary>
        public static DuoBody Typical(float height, float headScale = 1f, bool male = true, float shoulderHalfWidth = -1f)
        {
            float r = 0.112f * height / 1.70f;
            float neck = height - 2.15f * r;
            float hs = Mathf.Max(0.5f, headScale);
            var b = new DuoBody
            {
                HeadRadius = r * hs,
                HeadCenterHeight = neck + 1.05f * r * hs,
                EyeHeight = neck + 0.95f * r * hs,
                Height = neck + 2.15f * r * hs,
                ChestHeight = height * 0.73f,
                WaistHeight = height * 0.56f,
                ShoulderHalfWidth = shoulderHalfWidth > 0f ? shoulderHalfWidth : (male ? 0.235f * height / 1.77f : 0.195f * height / 1.54f),
                ArmReach = DuoSpec.ArmReachPerHeight * height,
                ShoulderHeight = 0.815f * height,
                ShoulderJoint = 0.095f * height,
                ArmLength = 0.305f * height,
            };
            return b;
        }

        public override string ToString() =>
            $"身高 {Height:F2}、眼睛 {EyeHeight:F2}、頭 {HeadCenterHeight:F2}±{HeadRadius:F3}、肩寬一半 {ShoulderHalfWidth:F3}、手臂 {ArmLength:F2}";
    }

    /// <summary>
    /// 一種站法（資料）：兩個人肩膀外側之間留多少（負的是重疊）、你站在她後面多遠、要不要先有一次同意，
    /// 和兩個人的頭往對方歪、身體往對方轉、上半身往對方靠各幾度。站位照兩個人<b>量到的</b>肩寬算，所以身材不同也一樣近。
    /// <list type="bullet">
    /// <item><see cref="DuoStances.Side"/>：肩並肩（曖昧）。</item>
    /// <item><see cref="DuoStances.Near"/>：貼著並排（戀人，沒有靠在一起的時候）。</item>
    /// <item><see cref="DuoStances.Close"/>：依偎（戀人；她問可不可以靠著你、你答應之後——同意請求 <c>photo_close</c>，R5、R16）。
    /// 她站在你前面一點、肩膀疊在你身前、頭靠過來。</item>
    /// </list>
    /// </summary>
    public sealed class DuoStance
    {
        public string Id;
        public string Name;
        /// <summary>兩個人肩膀外側之間留多少（公尺）；負的是重疊。中軸的距離＝兩個人的肩寬一半相加＋這個數（最近 <see cref="DuoSpec.MinAxisDistance"/>）。</summary>
        public float ShoulderGap = DuoSpec.SideGap;
        /// <summary>你站在她那一排後面多遠（依偎時她在前）。</summary>
        public float HisBehind;
        /// <summary>
        /// 自拍時你站在她後面多遠。0：和 <see cref="HisBehind"/> 一樣，手機往你的外側偏（肩並肩、貼著並排）。
        /// 大於 0（依偎）：自拍用這個距離，而且手機不往外側偏、改成往前放遠——她才會在你的肩膀前面（<see cref="DuoFraming.Solve"/>）。
        /// </summary>
        public float SelfieBehind;
        /// <summary>要先有一次同意才用（依偎）。</summary>
        public bool RequiresConsent;
        public float HerHeadLeanDegrees;
        public float HisHeadLeanDegrees;
        public float HerTurnDegrees;
        public float HisTurnDegrees;
        public float HerBodyLeanDegrees;
        public float HisBodyLeanDegrees;
    }

    public static class DuoStances
    {
        public static readonly DuoStance Side = new DuoStance
        {
            Id = "side", Name = "肩並肩", ShoulderGap = DuoSpec.SideGap, HisBehind = DuoSpec.SideBehind,
            HerHeadLeanDegrees = DuoSpec.SideHerHeadLean, HisHeadLeanDegrees = DuoSpec.SideHisHeadLean,
            HerTurnDegrees = DuoSpec.SideTurn, HisTurnDegrees = DuoSpec.SideTurn,
        };

        public static readonly DuoStance Near = new DuoStance
        {
            Id = "near", Name = "貼著並排", ShoulderGap = DuoSpec.NearGap, HisBehind = DuoSpec.NearBehind,
            HerHeadLeanDegrees = DuoSpec.NearHerHeadLean, HisHeadLeanDegrees = DuoSpec.NearHisHeadLean,
            HerTurnDegrees = DuoSpec.NearTurn, HisTurnDegrees = DuoSpec.NearTurn,
        };

        public static readonly DuoStance Close = new DuoStance
        {
            Id = "close", Name = "依偎", ShoulderGap = -DuoSpec.CloseOverlap, HisBehind = DuoSpec.CloseBehind, SelfieBehind = DuoSpec.CloseSelfieBehind,
            RequiresConsent = true,
            HerHeadLeanDegrees = DuoSpec.CloseHerHeadLean, HisHeadLeanDegrees = DuoSpec.CloseHisHeadLean,
            HerTurnDegrees = DuoSpec.CloseHerTurn, HisTurnDegrees = DuoSpec.CloseHisTurn,
            HerBodyLeanDegrees = DuoSpec.CloseHerBodyLean, HisBodyLeanDegrees = DuoSpec.CloseHisBodyLean,
        };

        /// <summary>
        /// 這一次用哪一種站法：戀人而且這次有「靠著拍」的同意（closeAgreed：她提議、你答應，只能來自同意閘門）→ 依偎；
        /// 戀人、沒有靠在一起 → 貼著並排；還不是戀人 → 肩並肩。不加任何數值。
        /// </summary>
        public static DuoStance For(RelationshipStage stage, Mood mood, bool closeAgreed = false)
        {
            if (stage >= RelationshipStage.Lovers) return closeAgreed ? Close : Near;
            return Side;
        }
    }

    /// <summary>玩家可以調的構圖（照情境夾在範圍裡；<see cref="DuoFraming.ClampAdjust"/>）。</summary>
    public struct DuoAdjust
    {
        /// <summary>自拍：手機繞著你左右轉（度）。</summary>
        public float Yaw;
        /// <summary>自拍：上下（公尺）。</summary>
        public float Rise;
        /// <summary>自拍：手再伸遠一點（只能更遠）；請人拍：往後（正）往前（負）。</summary>
        public float Dolly;
        /// <summary>請人拍：左右（公尺）。</summary>
        public float Pan;
        /// <summary>視角再放寬多少（度，0 以上）。</summary>
        public float Zoom;
    }

    /// <summary>一次合照的構圖：兩個人站哪裡、面向哪裡，鏡頭在哪裡、看哪裡、視角多大。</summary>
    public struct DuoShot
    {
        public DuoKind Kind;
        /// <summary>兩個人腳下的點（y 是她腳下的地）。</summary>
        public Vector3 HerPosition;
        public Vector3 HisPosition;
        /// <summary>兩個人面向的水平方向（鏡頭那一邊）。</summary>
        public Vector3 Forward;
        /// <summary>他站在她的哪一邊：+1 是她的右手邊（照片裡在左邊，自拍本來的樣子），-1 是左手邊。</summary>
        public int Side;
        public float AxisDistance;
        public Vector3 CameraPosition;
        public Quaternion CameraRotation;
        public float Fov;
        /// <summary>兩顆頭（請人拍時連腰）剛好擺進畫面要多大的視角（不含外面留的那一圈）；大於 <see cref="DuoSpec.MaxFov"/> 代表擺不進去。</summary>
        public float NeededFov;
        public float FloorY;

        public bool Fits => NeededFov <= DuoSpec.MaxFov + 1e-3f;
        /// <summary>他的外側那隻手（拿手機、比 YA、揮手）是右手。</summary>
        public bool HisOuterIsRight => Side > 0;
        /// <summary>她的外側那隻手是右手（他在她的左手邊時）。</summary>
        public bool HerOuterIsRight => Side < 0;
    }

    /// <summary>一次構圖的檢查結果（測試和執行時都用）：每一條規則有沒有過、量到的數字。</summary>
    public struct DuoCheck
    {
        public float CameraHeight;
        public float PitchUp;
        public float HerDistance;
        public float HerSurface;
        public float HisDistance;
        public float ShoulderGap;
        /// <summary>從鏡頭看她比你靠近鏡頭多少（<see cref="DuoFraming.HerLead"/>；正的是她在前）。只是量出來給測試和紀錄看，不是規則。</summary>
        public float HerLead;
        public bool HerHeadInFrame;
        public bool HisHeadInFrame;
        public List<string> Problems;

        public bool Ok => Problems == null || Problems.Count == 0;
        public override string ToString() =>
            $"鏡頭離地 {CameraHeight:F2}、仰 {PitchUp:F1}°、到她中軸 {HerDistance:F2}、到她身體 {HerSurface:F2}、到你中軸 {HisDistance:F2}、肩膀之間 {ShoulderGap:F3}、她在前 {HerLead:F3}"
            + (Ok ? string.Empty : "；問題：" + string.Join("；", Problems));
    }

    /// <summary>
    /// 合照的鏡頭和站位（第八批 collect2；設計第 6.3、8.5 節）。只有向量的數學，不碰 Unity 的物件，所以 EditMode 可以直接測
    /// 每一種情境 × 兩種距離 × 很矮到很高、頭很小到很大的組合。
    /// <list type="bullet">
    /// <item>站位：兩個人並排、面向鏡頭；中軸的距離＝兩個人<b>量到的</b>肩寬一半相加＋站法的 <see cref="DuoStance.ShoulderGap"/>
    /// （肩並肩留 3 公分、戀人貼著、依偎時重疊而且他站在她後面一點）。他在她的右手邊（照片裡在左邊）；那邊擋住時可以換到左邊。</item>
    /// <item>自拍：手機在他外側那隻手伸出去的地方（他中軸前方 身高×0.40、外側 0.10）、高度在眼睛上面 0.08；兩個人的眼睛差很多時放在兩雙眼睛的中間。
    /// 手臂短、到她中軸不到 0.9 時把外側的偏移加大到夠為止。</item>
    /// <item>大頭貼：機台的鏡頭（固定）。請人拍：兩個人中間的正前方 2.4 公尺、高 1.50。</item>
    /// <item>構圖：照兩顆頭的實際位置和大小（請人拍再加上兩個人的腰）找中心、算要多大的視角；進不來時自動放寬，最多 60 度。
    /// 往上仰一律不超過 <see cref="PhotoSpec.MaxPitchUpDegrees"/>（R16）。</item>
    /// </list>
    /// 鏡頭的限制和「你拍她」完全一樣（<see cref="Check"/>）：離地 1.2–2.2、往上仰不超過 10 度、到她中軸至少 0.9、到她身體表面至少 0.35；
    /// 另外鏡頭不能在你的身體裡面（自拍時你拿手機的那隻手例外）、兩個人的肩膀之間照站法的空隙。
    /// </summary>
    public static class DuoFraming
    {
        /// <summary>這兩個人、這種站法，中軸隔多遠：肩寬一半 + 肩寬一半 + 站法要留的空隙（負的是重疊），最近 <see cref="DuoSpec.MinAxisDistance"/>。</summary>
        public static float AxisDistance(DuoBody her, DuoBody him, DuoStance stance)
        {
            DuoStance s = stance ?? DuoStances.Side;
            return Mathf.Max(DuoSpec.MinAxisDistance, her.ShoulderHalfWidth + him.ShoulderHalfWidth + s.ShoulderGap);
        }

        /// <summary>照情境把玩家的調整夾在範圍裡。</summary>
        public static DuoAdjust ClampAdjust(DuoKind kind, DuoAdjust a)
        {
            switch (kind)
            {
                case DuoKind.Selfie:
                    a.Yaw = Mathf.Clamp(a.Yaw, -DuoSpec.SelfieYawRange, DuoSpec.SelfieYawRange);
                    a.Rise = Mathf.Clamp(a.Rise, -DuoSpec.SelfieRiseRange, DuoSpec.SelfieRiseRange);
                    a.Dolly = Mathf.Clamp(a.Dolly, 0f, DuoSpec.SelfieReachExtra);
                    a.Pan = 0f;
                    break;
                case DuoKind.Helper:
                    a.Yaw = 0f;
                    a.Rise = 0f;
                    a.Dolly = Mathf.Clamp(a.Dolly, -DuoSpec.HelperDollyIn, DuoSpec.HelperDollyOut);
                    a.Pan = Mathf.Clamp(a.Pan, -DuoSpec.HelperPanRange, DuoSpec.HelperPanRange);
                    break;
                default:
                    // 機台：不能調
                    a = default;
                    break;
            }
            a.Zoom = Mathf.Clamp(a.Zoom, 0f, DuoSpec.MaxFov);
            return a;
        }

        /// <summary>
        /// 算一次構圖。herFeet：她站的地方（她不動）；forward：兩個人面向的水平方向；side：他站在她的哪一邊（+1 右手邊，照片裡在左邊）。
        /// fixedCamera：大頭貼是機台的鏡頭；請人拍時活動點有建議的位置也可以給（只取距離）。
        /// </summary>
        public static DuoShot Solve(DuoKind kind, DuoBody her, DuoBody him, Vector3 herFeet, Vector3 forward, int side, DuoStance stance,
            DuoAdjust adjust = default, Vector3? fixedCamera = null)
        {
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-8f ? forward.normalized : Vector3.forward;
            side = side < 0 ? -1 : 1;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float d = AxisDistance(her, him, stance);
            // 依偎：他站在她那一排後面一點（她在前）。依偎的自拍有自己的距離，而且手機往前放遠（見下面自拍那一段）
            bool selfieInFront = kind == DuoKind.Selfie && stance != null && stance.SelfieBehind > 0f;
            float behind = selfieInFront ? stance.SelfieBehind : stance != null ? Mathf.Max(0f, stance.HisBehind) : 0f;
            adjust = ClampAdjust(kind, adjust);
            Vector3 outward = right * side; // 他的外側
            var shot = new DuoShot
            {
                Kind = kind,
                Forward = forward,
                Side = side,
                AxisDistance = d,
                FloorY = herFeet.y,
                HerPosition = herFeet,
                HisPosition = herFeet + outward * d - forward * behind,
            };
            Vector3 H = shot.HerPosition, P = shot.HisPosition;
            Vector3 center = (H + P) * 0.5f;

            switch (kind)
            {
                case DuoKind.Selfie:
                {
                    // 手機在你外側那隻手伸出去的地方：你中軸前方「身高 × 0.40」（再加上你要它更遠的那一點）、外側照「到她中軸至少 0.9」解
                    // 依偎（selfieInFront）反過來：往外側偏的量固定、手機往前放遠到夠——鏡頭幾乎在你的正前方，她才會在你的肩膀前面
                    float reach = him.ArmReach;
                    float lateral = DuoSpec.SelfieLateral;
                    if (selfieInFront) reach = SelfieReach(reach, lateral, d, adjust.Yaw, forward, outward, behind);
                    reach += Mathf.Max(0f, adjust.Dolly);
                    if (!selfieInFront) lateral = SelfieLateral(reach, d, adjust.Yaw, forward, outward, behind);
                    Vector3 c = P + Quaternion.AngleAxis(adjust.Yaw, Vector3.up) * (forward * reach + outward * lateral);
                    c.y = herFeet.y + SelfieHeight(her, him) + adjust.Rise;
                    shot.CameraPosition = c;
                    break;
                }
                case DuoKind.Booth:
                {
                    Vector3 c = fixedCamera ?? (center + forward * DuoSpec.BoothFallbackDistance + Vector3.up * DuoSpec.BoothFallbackHeight);
                    c.y = Mathf.Max(c.y, herFeet.y + PhotoSpec.MinCameraHeight);
                    // 機台太近（不應該發生）：往後退到夠遠
                    Vector3 flat = new Vector3(c.x - H.x, 0f, c.z - H.z);
                    float need = PhotoSpec.MinDistance + DuoSpec.DistanceMargin;
                    if (flat.magnitude < need)
                    {
                        Vector3 back = new Vector3(c.x - center.x, 0f, c.z - center.z);
                        back = back.sqrMagnitude > 1e-6f ? back.normalized : forward;
                        for (int i = 0; i < 40 && new Vector2(c.x - H.x, c.z - H.z).magnitude < need; i++) c += back * 0.05f;
                    }
                    shot.CameraPosition = c;
                    break;
                }
                default:
                {
                    float distance = DuoSpec.HelperDistance + adjust.Dolly;
                    if (fixedCamera.HasValue)
                    {
                        Vector3 flat = fixedCamera.Value - center;
                        flat.y = 0f;
                        if (flat.magnitude >= DuoSpec.HelperMinDistance) distance = flat.magnitude + adjust.Dolly;
                    }
                    distance = Mathf.Max(distance, DuoSpec.HelperMinDistance);
                    Vector3 c = center + forward * distance + right * adjust.Pan;
                    shot.CameraPosition = new Vector3(c.x, herFeet.y + DuoSpec.HelperHeight, c.z);
                    break;
                }
            }

            Aim(ref shot, her, him, adjust.Zoom);
            return shot;
        }

        /// <summary>
        /// 自拍的手機高度：兩個人裡眼睛比較高的那一個再高 0.08；兩雙眼睛差很多（例如 2.00 對 1.54）時，放在兩雙眼睛中間往上 0.125 再加 0.08，
        /// 不會因為一個人很高，另一個人的臉被拍成從很高的地方往下看。
        /// </summary>
        public static float SelfieHeight(DuoBody her, DuoBody him)
        {
            float top = Mathf.Max(her.EyeHeight, him.EyeHeight);
            float mid = (her.EyeHeight + him.EyeHeight) * 0.5f;
            return Mathf.Min(top, mid + DuoSpec.SelfieAboveMidEyes) + DuoSpec.SelfieAboveEyes;
        }

        /// <summary>
        /// 自拍時手機往外側偏多少：從 <see cref="DuoSpec.SelfieLateral"/> 開始，手機到她中軸（水平）不到 0.9（再加一點誤差）時加大到夠為止。
        /// 左右轉了 yaw 度之後也要夠（往她那邊轉的時候最容易不夠）。
        /// </summary>
        public static float SelfieLateral(float reach, float axisDistance, float yaw, Vector3 forward, Vector3 outward, float hisBehind = 0f)
        {
            float need = PhotoSpec.MinDistance + DuoSpec.DistanceMargin;
            float lateral = DuoSpec.SelfieLateral;
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
            for (int i = 0; i < 200; i++)
            {
                Vector3 offset = turn * (forward * reach + outward * lateral);
                // 她在他的內側 axisDistance 公尺、前面 hisBehind 公尺
                Vector3 fromHer = offset + outward * axisDistance - forward * hisBehind;
                if (new Vector2(fromHer.x, fromHer.z).magnitude >= need) break;
                lateral += 0.01f;
            }
            return lateral;
        }

        /// <summary>
        /// 依偎的自拍：手機往前要放多遠。從手臂伸得到的距離開始，手機到她中軸（水平）不到 0.9（再加一點誤差）時<b>往前</b>加到夠為止；
        /// 往外側偏的量不變，所以鏡頭幾乎在你的正前方。左右轉了 yaw 度之後也要夠。
        /// 這樣手機會比真的手臂伸得到的地方遠（身高 1.77 時離你的肩膀約 1 公尺）：照片看不出來（拿手機的手本來就在畫面外），
        /// 是「鏡頭離她至少 0.9 公尺」這條規則的結果——規則不動。
        /// </summary>
        public static float SelfieReach(float reach, float lateral, float axisDistance, float yaw, Vector3 forward, Vector3 outward, float hisBehind)
        {
            float need = PhotoSpec.MinDistance + DuoSpec.DistanceMargin;
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
            for (int i = 0; i < 200; i++)
            {
                Vector3 offset = turn * (forward * reach + outward * lateral);
                Vector3 fromHer = offset + outward * axisDistance - forward * hisBehind;
                if (new Vector2(fromHer.x, fromHer.z).magnitude >= need) break;
                reach += 0.01f;
            }
            return reach;
        }

        /// <summary>
        /// 從鏡頭看，她比你靠近鏡頭多少（公尺）：沿著「鏡頭看向兩個人中間」的水平方向量兩個人的中軸。正的是她在前。
        /// 依偎的自拍要是正的——兩個人各自轉向鏡頭之後，她的頭才會在你的肩膀前面，不會被你的肩膀擋住。
        /// </summary>
        public static float HerLead(DuoShot shot)
        {
            Vector3 view = (shot.HerPosition + shot.HisPosition) * 0.5f - shot.CameraPosition;
            view.y = 0f;
            if (view.sqrMagnitude < 1e-8f) return 0f;
            return Vector3.Dot(shot.HisPosition - shot.HerPosition, view.normalized);
        }

        /// <summary>
        /// 構圖：照要拍進去的那幾點（兩顆頭的上下左右；請人拍再加兩個人的腰）找中心、轉過去、算要多大的視角。
        /// 俯仰夾在這種情境的範圍裡（往上仰不超過 R16 的上限）。視角至少是這種情境的基本視角，最多 60 度。
        /// </summary>
        static void Aim(ref DuoShot shot, DuoBody her, DuoBody him, float extraFov)
        {
            DuoSpec.Framing(shot.Kind, out float baseFov, out float minPitch, out float maxPitch);
            List<Vector3> points = Targets(shot, her, him);
            Vector3 c = shot.CameraPosition;
            Vector3 mean = Vector3.zero;
            foreach (Vector3 p in points) mean += p;
            mean /= points.Count;
            Vector3 dir = (mean - c).sqrMagnitude > 1e-8f ? (mean - c).normalized : -shot.Forward;
            float aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
            float needTan = 0f;
            for (int iter = 0; iter < 4; iter++)
            {
                dir = ClampPitch(dir, minPitch, maxPitch);
                Basis(dir, out Vector3 r, out Vector3 u);
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                foreach (Vector3 p in points)
                {
                    Vector3 v = p - c;
                    float z = Mathf.Max(1e-3f, Vector3.Dot(v, dir));
                    float x = Vector3.Dot(v, r) / z, y = Vector3.Dot(v, u) / z;
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
                needTan = Mathf.Max(Mathf.Max(Mathf.Abs(minY), Mathf.Abs(maxY)), Mathf.Max(Mathf.Abs(minX), Mathf.Abs(maxX)) / aspect);
                if (iter == 3) break;
                // 往畫面框的中心轉
                float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f;
                dir = (dir + r * cx + u * cy).normalized;
            }
            dir = ClampPitch(dir, minPitch, maxPitch);
            // 夾過俯仰之後再量一次（中心可能不在畫面正中間了）
            needTan = NeededTan(points, c, dir, aspect);
            // 剛好擺得進去的視角；實際用的再往外留一圈（FrameMargin），最多 60 度——留不到一整圈時頭會比較靠近邊，但一定在畫面裡
            shot.NeededFov = 2f * Mathf.Atan(needTan) * Mathf.Rad2Deg;
            float comfortable = 2f * Mathf.Atan(needTan * DuoSpec.FrameMargin) * Mathf.Rad2Deg;
            shot.Fov = Mathf.Clamp(Mathf.Max(baseFov, comfortable) + Mathf.Max(0f, extraFov), PhotoSpec.MinFov, DuoSpec.MaxFov);
            shot.CameraRotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        static float NeededTan(List<Vector3> points, Vector3 c, Vector3 dir, float aspect)
        {
            Basis(dir, out Vector3 r, out Vector3 u);
            float need = 0f;
            foreach (Vector3 p in points)
            {
                Vector3 v = p - c;
                float z = Vector3.Dot(v, dir);
                if (z <= 1e-3f) return float.MaxValue;
                need = Mathf.Max(need, Mathf.Abs(Vector3.Dot(v, u) / z), Mathf.Abs(Vector3.Dot(v, r) / z) / aspect);
            }
            return need;
        }

        static void Basis(Vector3 dir, out Vector3 right, out Vector3 up)
        {
            right = Vector3.Cross(Vector3.up, dir);
            right = right.sqrMagnitude > 1e-8f ? right.normalized : Vector3.right;
            up = Vector3.Cross(dir, right).normalized;
        }

        static Vector3 ClampPitch(Vector3 dir, float minPitch, float maxPitch)
        {
            float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float clamped = Mathf.Clamp(pitch, minPitch, maxPitch);
            if (Mathf.Approximately(pitch, clamped)) return dir;
            var flat = new Vector3(dir.x, 0f, dir.z);
            flat = flat.sqrMagnitude > 1e-8f ? flat.normalized : Vector3.forward;
            float rad = clamped * Mathf.Deg2Rad;
            return (flat * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;
        }

        /// <summary>要拍進去的點：兩顆頭（上下左右、前後）；請人拍再加上兩個人的腰；大頭貼加上兩個人的肩膀。</summary>
        public static List<Vector3> Targets(DuoShot shot, DuoBody her, DuoBody him)
        {
            var list = new List<Vector3>(24);
            AddHead(list, shot.HerPosition, shot.FloorY, her);
            AddHead(list, shot.HisPosition, shot.FloorY, him);
            Vector3 right = Vector3.Cross(Vector3.up, shot.Forward);
            if (shot.Kind == DuoKind.Helper)
            {
                list.Add(shot.HerPosition + Vector3.up * her.WaistHeight);
                list.Add(shot.HisPosition + Vector3.up * him.WaistHeight);
            }
            else if (shot.Kind == DuoKind.Booth)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    list.Add(shot.HerPosition + Vector3.up * her.ChestHeight + right * (s * her.ShoulderHalfWidth));
                    list.Add(shot.HisPosition + Vector3.up * him.ChestHeight + right * (s * him.ShoulderHalfWidth));
                }
            }
            return list;
        }

        static void AddHead(List<Vector3> list, Vector3 feet, float floorY, DuoBody b)
        {
            Vector3 head = new Vector3(feet.x, floorY + b.HeadCenterHeight, feet.z);
            float r = b.HeadRadius;
            list.Add(head + Vector3.up * r);
            list.Add(head - Vector3.up * (r * 1.1f)); // 下巴再多一點
            list.Add(head + Vector3.right * r);
            list.Add(head - Vector3.right * r);
            list.Add(head + Vector3.forward * r);
            list.Add(head - Vector3.forward * r);
        }

        /// <summary>
        /// 這個構圖守不守得住規則（每一條都量出來）：鏡頭離她腳下的地 1.2–2.2、往上仰不超過 10 度、到她中軸至少 0.9、到她身體表面至少 0.35
        /// （她的身體當成以肩寬一半為半徑的圓柱，到頭頂；伸出去的手在執行時另外用她真的骨頭量）、鏡頭不在你的身體裡（自拍時拿手機的手例外，
        /// 量的是到你中軸）、兩顆頭都在畫面裡、兩個人的肩膀之間至少留站法要的空隙。
        /// </summary>
        public static DuoCheck Check(DuoShot shot, DuoBody her, DuoBody him, DuoStance stance)
        {
            var check = new DuoCheck { Problems = new List<string>() };
            Vector3 c = shot.CameraPosition;
            check.CameraHeight = c.y - shot.FloorY;
            Vector3 fwd = shot.CameraRotation * Vector3.forward;
            check.PitchUp = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            check.HerDistance = new Vector2(c.x - shot.HerPosition.x, c.z - shot.HerPosition.z).magnitude;
            check.HerSurface = check.CameraHeight <= her.Height + 0.1f ? check.HerDistance - her.ShoulderHalfWidth
                : Mathf.Sqrt(Mathf.Pow(Mathf.Max(0f, check.HerDistance - her.ShoulderHalfWidth), 2f) + Mathf.Pow(check.CameraHeight - her.Height, 2f));
            check.HisDistance = new Vector2(c.x - shot.HisPosition.x, c.z - shot.HisPosition.z).magnitude;
            check.ShoulderGap = shot.AxisDistance - her.ShoulderHalfWidth - him.ShoulderHalfWidth;
            check.HerLead = HerLead(shot);
            check.HerHeadInFrame = HeadInFrame(shot, shot.HerPosition, her);
            check.HisHeadInFrame = HeadInFrame(shot, shot.HisPosition, him);

            if (check.CameraHeight < PhotoSpec.MinCameraHeight - 1e-3f) check.Problems.Add($"鏡頭太低（{check.CameraHeight:F2}）");
            if (check.CameraHeight > PhotoSpec.MaxCameraHeight + 1e-3f) check.Problems.Add($"鏡頭太高（{check.CameraHeight:F2}）");
            if (check.PitchUp > PhotoSpec.MaxPitchUpDegrees + 1e-2f) check.Problems.Add($"往上仰 {check.PitchUp:F1} 度");
            if (check.HerDistance < PhotoSpec.MinDistance - 1e-3f) check.Problems.Add($"到她中軸只有 {check.HerDistance:F2}");
            if (check.HerSurface < PhotoSpec.BodyClearance - 1e-3f) check.Problems.Add($"到她身體只有 {check.HerSurface:F2}");
            if (check.HisDistance < him.ShoulderHalfWidth + DuoSpec.HisBodyClearance - 1e-3f) check.Problems.Add($"鏡頭在你的身體裡（{check.HisDistance:F2}）");
            float gap = (stance ?? DuoStances.Side).ShoulderGap;
            if (check.ShoulderGap < gap - 1e-3f) check.Problems.Add($"肩膀之間只有 {check.ShoulderGap:F3}（這種站法是 {gap:F3}）");
            if (!check.HerHeadInFrame) check.Problems.Add("她的頭不在畫面裡");
            if (!check.HisHeadInFrame) check.Problems.Add("你的頭不在畫面裡");
            if (!shot.Fits) check.Problems.Add($"要 {shot.NeededFov:F0} 度的視角才擺得進去");
            return check;
        }

        /// <summary>這顆頭（上下左右前後六點）在不在這台鏡頭的畫面裡（16:9）。</summary>
        public static bool HeadInFrame(DuoShot shot, Vector3 feet, DuoBody b)
        {
            var points = new List<Vector3>();
            AddHead(points, feet, shot.FloorY, b);
            float aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
            float tanV = Mathf.Tan(shot.Fov * 0.5f * Mathf.Deg2Rad);
            Vector3 dir = shot.CameraRotation * Vector3.forward;
            Basis(dir, out Vector3 r, out Vector3 u);
            foreach (Vector3 p in points)
            {
                Vector3 v = p - shot.CameraPosition;
                float z = Vector3.Dot(v, dir);
                if (z <= 0.05f) return false;
                if (Mathf.Abs(Vector3.Dot(v, u) / z) > tanV + 1e-4f) return false;
                if (Mathf.Abs(Vector3.Dot(v, r) / z) > tanV * aspect + 1e-4f) return false;
            }
            return true;
        }
    }
}
