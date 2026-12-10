using System.Collections.Generic;

namespace Homebound.Runtime.Photo
{
    /// <summary>合照裡你的那一隻空著的手（自拍時另一隻手拿著手機）。</summary>
    public enum DuoHisPose
    {
        /// <summary>自然垂著（照站姿的動畫）。</summary>
        Natural,
        /// <summary>比 YA（外側那隻手；自拍時是不拿手機的那一隻）。</summary>
        Peace,
        /// <summary>揮手（大頭貼）。</summary>
        Wave,
    }

    /// <summary>
    /// 合照的姿勢（第八批 collect2；設計第 6.3 節）。都用拍照模式現有的擺法（<see cref="PhotoPoser"/>：任何人形骨架都能用），
    /// 只多一種「拿著手機」（<see cref="HandPlacement.HoldPhone"/>：手腕在鏡頭後面一點，手剛好在畫面外）。
    /// <list type="bullet">
    /// <item>她：站姿表裡的五種（自然、雙手放在身前、比 YA、揮手、手放在頭髮上），舉起來的那隻手換成<b>外側</b>那一隻（離你遠的那邊）；
    /// 「側身回頭」在合照裡不用（身體轉 55 度，兩個人並排時不是背對你就是轉進你那邊）。</item>
    /// <item>你：自拍時外側的手拿手機、另一隻手自然或比 YA；請人拍、大頭貼時外側的手自然、比 YA 或揮手。</item>
    /// <item>靠多近照站法（<see cref="DuoStance"/>）：肩並肩、貼著並排、依偎（<see cref="WithStance"/> 把歪頭、轉身、上半身靠過去加到姿勢上）。
    /// 手只在自己的臉旁、頭髮、身前；比 YA、揮手一律是外側那隻手（搭肩、牽手這一類的手勢不在這裡）。</item>
    /// </list>
    /// </summary>
    public static class DuoPoses
    {
        /// <summary>她在合照裡可以擺的（id 照站姿表，台詞照站姿表的那幾句）。</summary>
        public static readonly PhotoPoseId[] HerPoseIds =
        {
            PhotoPoseId.StandNatural, PhotoPoseId.StandHandsFront, PhotoPoseId.StandPeace, PhotoPoseId.StandWave, PhotoPoseId.StandHair,
        };

        /// <summary>大頭貼的四種組合（兩個人各一種，輪流）：並排、都比 YA、她比 YA 你揮手、都揮手。</summary>
        public static readonly (PhotoPoseId her, DuoHisPose him)[] BoothCombos =
        {
            (PhotoPoseId.StandNatural, DuoHisPose.Natural),
            (PhotoPoseId.StandPeace, DuoHisPose.Peace),
            (PhotoPoseId.StandPeace, DuoHisPose.Wave),
            (PhotoPoseId.StandWave, DuoHisPose.Wave),
        };

        static readonly Dictionary<(PhotoPoseId, bool), PhotoPoseDef> HerCache = new Dictionary<(PhotoPoseId, bool), PhotoPoseDef>();
        static readonly Dictionary<(DuoHisPose, bool, bool), PhotoPoseDef> HisCache = new Dictionary<(DuoHisPose, bool, bool), PhotoPoseDef>();

        /// <summary>
        /// 她的姿勢：站姿表的那一個，舉起來的手換成外側那一隻（outerIsRight：她的外側是右手，也就是你在她的左手邊）。
        /// 站姿表本來就是右手舉起來的，外側是右手時原樣用。
        /// </summary>
        public static PhotoPoseDef Her(PhotoPoseId id, bool outerIsRight)
        {
            if (HerCache.TryGetValue((id, outerIsRight), out PhotoPoseDef cached)) return cached;
            PhotoPoseDef source = PhotoPoses.Get(id);
            PhotoPoseDef pose = outerIsRight ? source : Mirror(source);
            HerCache[(id, outerIsRight)] = pose;
            return pose;
        }

        /// <summary>
        /// 你的姿勢。holdingPhone：自拍（外側的手拿手機，比 YA 的是另一隻手）；outerIsRight：你的外側是右手（你在她的右手邊，照片裡在左邊）。
        /// </summary>
        public static PhotoPoseDef Him(DuoHisPose pose, bool holdingPhone, bool outerIsRight)
        {
            if (HisCache.TryGetValue((pose, holdingPhone, outerIsRight), out PhotoPoseDef cached)) return cached;
            var def = new PhotoPoseDef { Id = PhotoPoseId.StandNatural, Name = HisName(pose, holdingPhone) };
            HandPlacement outer = HandPlacement.Animated, inner = HandPlacement.Animated;
            FingerShape outerFingers = FingerShape.Animated, innerFingers = FingerShape.Animated;
            if (holdingPhone)
            {
                outer = HandPlacement.HoldPhone;
                outerFingers = FingerShape.Soft;
                if (pose != DuoHisPose.Natural)
                {
                    // 空著的是靠她那一邊的手：舉到臉旁會擋住她的臉（2026-12-10 站近之後實拍看到），所以比在自己的胸前
                    inner = HandPlacement.ChestFront;
                    innerFingers = FingerShape.Peace;
                }
            }
            else if (pose == DuoHisPose.Peace)
            {
                outer = HandPlacement.Cheek;
                outerFingers = FingerShape.Peace;
            }
            else if (pose == DuoHisPose.Wave)
            {
                outer = HandPlacement.WaveHigh;
                outerFingers = FingerShape.Open;
                def.Waves = true;
            }
            if (outerIsRight)
            {
                def.Right = outer; def.RightFingers = outerFingers;
                def.Left = inner; def.LeftFingers = innerFingers;
            }
            else
            {
                def.Left = outer; def.LeftFingers = outerFingers;
                def.Right = inner; def.RightFingers = innerFingers;
            }
            def.HeadTiltDegrees = pose == DuoHisPose.Natural ? 0f : (outerIsRight ? 2f : -2f);
            HisCache[(pose, holdingPhone, outerIsRight)] = def;
            return def;
        }

        static string HisName(DuoHisPose pose, bool holdingPhone)
        {
            string hand = pose == DuoHisPose.Peace ? "比 YA" : pose == DuoHisPose.Wave ? "揮手" : "自然";
            return holdingPhone ? "拿著手機、" + hand : hand;
        }

        /// <summary>左右鏡像：左右手對調，頭歪、身體轉的方向相反。</summary>
        public static PhotoPoseDef Mirror(PhotoPoseDef p) => new PhotoPoseDef
        {
            Id = p.Id,
            Name = p.Name,
            Seated = p.Seated,
            Left = p.Right,
            Right = p.Left,
            LeftFingers = p.RightFingers,
            RightFingers = p.LeftFingers,
            BodyTurnDegrees = -p.BodyTurnDegrees,
            HeadTiltDegrees = -p.HeadTiltDegrees,
            HeadNodDegrees = p.HeadNodDegrees,
            ChestTwistDegrees = -p.ChestTwistDegrees,
            BodyLeanDegrees = -p.BodyLeanDegrees,
            Waves = p.Waves,
        };

        static readonly Dictionary<(PhotoPoseDef, DuoStance, int, bool), PhotoPoseDef> StanceCache = new Dictionary<(PhotoPoseDef, DuoStance, int, bool), PhotoPoseDef>();

        /// <summary>
        /// 把站法加到姿勢上：頭往對方那邊歪、身體往對方那邊轉、上半身往對方那邊靠（依偎）。
        /// partnerSide：對方在自己的哪一邊（+1 右手邊、-1 左手邊）；her：這是她的姿勢（不是你的）。
        /// 姿勢原本的歪頭只留一部分（<see cref="DuoSpec.PoseTiltKeep"/>）：舉手那一邊的歪頭會把頭帶離對方。
        /// </summary>
        public static PhotoPoseDef WithStance(PhotoPoseDef pose, DuoStance stance, int partnerSide, bool her)
        {
            if (pose == null || stance == null) return pose;
            partnerSide = partnerSide < 0 ? -1 : 1;
            var key = (pose, stance, partnerSide, her);
            if (StanceCache.TryGetValue(key, out PhotoPoseDef cached)) return cached;
            float head = her ? stance.HerHeadLeanDegrees : stance.HisHeadLeanDegrees;
            float turn = her ? stance.HerTurnDegrees : stance.HisTurnDegrees;
            float lean = her ? stance.HerBodyLeanDegrees : stance.HisBodyLeanDegrees;
            var def = new PhotoPoseDef
            {
                Id = pose.Id,
                Name = pose.Name,
                Seated = pose.Seated,
                Left = pose.Left,
                Right = pose.Right,
                LeftFingers = pose.LeftFingers,
                RightFingers = pose.RightFingers,
                // 正的 BodyTurn 是往自己的左邊轉：對方在右手邊時要往右轉（負的）
                BodyTurnDegrees = pose.BodyTurnDegrees - partnerSide * turn,
                // 正的歪頭、側彎是往自己的右邊
                HeadTiltDegrees = pose.HeadTiltDegrees * DuoSpec.PoseTiltKeep + partnerSide * head,
                HeadNodDegrees = pose.HeadNodDegrees,
                ChestTwistDegrees = pose.ChestTwistDegrees,
                BodyLeanDegrees = pose.BodyLeanDegrees + partnerSide * lean,
                Waves = pose.Waves,
            };
            StanceCache[key] = def;
            return def;
        }

        /// <summary>
        /// 他的表情（VRM 的預設表情 joy／fun；三個男性母版都有）：照她的表情配，預設微笑。
        /// 微笑用 fun（<see cref="Characters.FaceExpression.Relaxed"/>）：閉著嘴、眼睛放鬆的笑。joy（Happy）不管多輕都會張嘴露出虎牙
        /// （2026-12-10 在主專案用特寫比過 0.25／0.45／0.85），留給「笑」。
        /// </summary>
        public static PhotoExpressionDef HisExpression(PhotoExpressionId hers)
        {
            switch (hers)
            {
                case PhotoExpressionId.Laugh: return HisLaugh;
                case PhotoExpressionId.Surprised: return HisSurprised;
                default: return HisSmile;
            }
        }

        static readonly PhotoExpressionDef HisSmile = new PhotoExpressionDef
        {
            Id = PhotoExpressionId.Smile, Name = "微笑", Face = Characters.FaceExpression.Relaxed, Weight = 0.7f,
            Fallback = Characters.FaceExpression.Happy, FallbackWeight = 0.3f,
        };
        static readonly PhotoExpressionDef HisLaugh = new PhotoExpressionDef
        {
            Id = PhotoExpressionId.Laugh, Name = "笑", Face = Characters.FaceExpression.Happy, Weight = 0.85f,
            Fallback = Characters.FaceExpression.Relaxed, FallbackWeight = 0.9f,
        };
        static readonly PhotoExpressionDef HisSurprised = new PhotoExpressionDef
        {
            Id = PhotoExpressionId.Surprised, Name = "有點驚訝", Face = Characters.FaceExpression.Surprised, Weight = 0.35f,
            Fallback = Characters.FaceExpression.Happy, FallbackWeight = 0.3f,
        };
    }
}
