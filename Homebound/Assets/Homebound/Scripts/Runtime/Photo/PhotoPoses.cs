using System.Collections.Generic;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Photo
{
    /// <summary>拍照的姿勢（站著六種、坐著三種）。id 不要改：相簿的紀錄和測試照名稱找。</summary>
    public enum PhotoPoseId
    {
        StandNatural,
        StandHandsFront,
        StandPeace,
        StandWave,
        StandLookBack,
        StandHair,
        SitNatural,
        SitHandsLap,
        SitPeace,
    }

    /// <summary>拍照的表情（四種）。</summary>
    public enum PhotoExpressionId
    {
        Smile,
        Laugh,
        Shy,
        Surprised,
    }

    /// <summary>一隻手放哪裡（位置都照她自己的身體量：頭、胸口、髖、肩膀、大腿上的通勤包）。</summary>
    public enum HandPlacement
    {
        /// <summary>照動畫原本的樣子（不接管這隻手）。</summary>
        Animated,
        /// <summary>雙手輕輕交疊在身前（小腹前、裙子前面一點點）。</summary>
        FrontClasp,
        /// <summary>舉到臉頰旁邊（比 YA）。</summary>
        Cheek,
        /// <summary>舉到頭的旁邊揮手。</summary>
        WaveHigh,
        /// <summary>手指輕輕碰到耳朵上面的頭髮（把頭髮撥到耳後）。</summary>
        HairSide,
        /// <summary>坐著：手放在大腿上（大腿上有通勤包時放在包包上）。</summary>
        LapRest,
        /// <summary>合照的自拍：拿著手機，手腕在鏡頭後面一點（手剛好在畫面外；鏡頭的位置由 <see cref="PhotoPoser.SetPhone"/> 給）。</summary>
        HoldPhone,
        /// <summary>舉在自己的胸前（比 YA）：合照的自拍裡你空著的那隻手——對方就站在那一邊，舉到臉旁會擋住她的臉。</summary>
        ChestFront,
    }

    /// <summary>手指的樣子（用人形骨架的肌肉值，任何人形骨架都一樣）。</summary>
    public enum FingerShape
    {
        /// <summary>照動畫原本的樣子。</summary>
        Animated,
        /// <summary>放鬆、微微彎著。</summary>
        Relaxed,
        /// <summary>張開（揮手）。</summary>
        Open,
        /// <summary>比 YA：食指、中指伸直張開，無名指、小指彎起來，拇指壓在上面。</summary>
        Peace,
        /// <summary>交疊時輕輕併攏、微彎。</summary>
        Soft,
    }

    /// <summary>一種姿勢：兩隻手、手指、身體轉多少、頭歪多少。數字的方向：她自己的右邊、前面、上面。</summary>
    public sealed class PhotoPoseDef
    {
        public PhotoPoseId Id;
        /// <summary>給人看的名稱。</summary>
        public string Name;
        public bool Seated;
        public HandPlacement Left = HandPlacement.Animated;
        public HandPlacement Right = HandPlacement.Animated;
        public FingerShape LeftFingers = FingerShape.Animated;
        public FingerShape RightFingers = FingerShape.Animated;
        /// <summary>身體從面向鏡頭再轉開幾度（側身回頭；正的是她往自己的左邊轉，右肩對著鏡頭）。</summary>
        public float BodyTurnDegrees;
        /// <summary>頭往她自己的右肩歪幾度（負的往左）。</summary>
        public float HeadTiltDegrees;
        /// <summary>頭往下點幾度（負的是抬頭）。</summary>
        public float HeadNodDegrees;
        /// <summary>上半身往鏡頭扭幾度（側身回頭時肩膀稍微轉回來）。</summary>
        public float ChestTwistDegrees;
        /// <summary>上半身往她自己的右邊側彎幾度（負的往左）：合照依偎時往對方那邊靠。</summary>
        public float BodyLeanDegrees;
        /// <summary>揮手：手會左右輕輕擺動。</summary>
        public bool Waves;
    }

    /// <summary>一種表情：用哪個 VRM 預設表情、多強；模型沒有那個表情時改用備用的。</summary>
    public sealed class PhotoExpressionDef
    {
        public PhotoExpressionId Id;
        public string Name;
        public FaceExpression Face;
        public float Weight = 1f;
        public FaceExpression Fallback = FaceExpression.Happy;
        public float FallbackWeight = 0.5f;
        /// <summary>害羞：看鏡頭時視線落在鏡頭下面一點、旁邊一點（不正眼看）。</summary>
        public bool AvertsGaze;
        /// <summary>表情帶的頭的動作（加在姿勢上）。</summary>
        public float HeadTiltDegrees;
        public float HeadNodDegrees;
    }

    /// <summary>
    /// 拍照的姿勢和表情的清單（第八批 W3-C）。姿勢自然、沒有性暗示：手只在臉旁、頭髮、身前、大腿上的包包上，
    /// 不碰衣服、不強調身體（R16、R17：公共地點只有公共地點的內容）。
    /// </summary>
    public static class PhotoPoses
    {
        public static readonly PhotoPoseDef[] Standing =
        {
            new PhotoPoseDef { Id = PhotoPoseId.StandNatural, Name = "自然站著", HeadTiltDegrees = 3f },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.StandHandsFront, Name = "雙手放在身前",
                Left = HandPlacement.FrontClasp, Right = HandPlacement.FrontClasp,
                LeftFingers = FingerShape.Soft, RightFingers = FingerShape.Soft, HeadTiltDegrees = 4f, HeadNodDegrees = 2f,
            },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.StandPeace, Name = "比 YA",
                Right = HandPlacement.Cheek, RightFingers = FingerShape.Peace, HeadTiltDegrees = 7f,
            },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.StandWave, Name = "揮手",
                Right = HandPlacement.WaveHigh, RightFingers = FingerShape.Open, HeadTiltDegrees = 3f, Waves = true,
            },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.StandLookBack, Name = "側身回頭",
                BodyTurnDegrees = 55f, ChestTwistDegrees = 10f, HeadTiltDegrees = -3f,
            },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.StandHair, Name = "手放在頭髮上",
                Right = HandPlacement.HairSide, RightFingers = FingerShape.Relaxed, HeadTiltDegrees = 6f, HeadNodDegrees = 2f,
            },
        };

        public static readonly PhotoPoseDef[] Seated =
        {
            new PhotoPoseDef { Id = PhotoPoseId.SitNatural, Name = "自然坐著", Seated = true, HeadTiltDegrees = 3f },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.SitHandsLap, Name = "手放在膝上", Seated = true,
                Left = HandPlacement.LapRest, Right = HandPlacement.LapRest,
                LeftFingers = FingerShape.Soft, RightFingers = FingerShape.Soft, HeadTiltDegrees = 4f,
            },
            new PhotoPoseDef
            {
                Id = PhotoPoseId.SitPeace, Name = "坐著比 YA", Seated = true,
                Left = HandPlacement.LapRest, LeftFingers = FingerShape.Soft,
                Right = HandPlacement.Cheek, RightFingers = FingerShape.Peace, HeadTiltDegrees = 7f,
            },
        };

        public static readonly PhotoExpressionDef[] Expressions =
        {
            new PhotoExpressionDef { Id = PhotoExpressionId.Smile, Name = "微笑", Face = FaceExpression.Happy, Weight = 0.6f, Fallback = FaceExpression.Relaxed, FallbackWeight = 0.7f },
            new PhotoExpressionDef { Id = PhotoExpressionId.Laugh, Name = "開心地笑", Face = FaceExpression.Happy, Weight = 1f, Fallback = FaceExpression.Relaxed, FallbackWeight = 1f },
            new PhotoExpressionDef
            {
                Id = PhotoExpressionId.Shy, Name = "害羞", Face = FaceExpression.Happy, Weight = 0.3f, Fallback = FaceExpression.Relaxed, FallbackWeight = 0.3f,
                AvertsGaze = true, HeadNodDegrees = 4f, HeadTiltDegrees = 5f,
            },
            new PhotoExpressionDef { Id = PhotoExpressionId.Surprised, Name = "有點驚訝", Face = FaceExpression.Surprised, Weight = 0.55f, Fallback = FaceExpression.Happy, FallbackWeight = 0.3f, HeadNodDegrees = -2f },
        };

        /// <summary>拍貼機（自動拍一張）會挑的可愛姿勢和表情。</summary>
        public static readonly PhotoPoseId[] BoothPoses = { PhotoPoseId.StandPeace, PhotoPoseId.StandWave, PhotoPoseId.StandHandsFront };
        public static readonly PhotoExpressionId[] BoothExpressions = { PhotoExpressionId.Smile, PhotoExpressionId.Laugh };

        public static IReadOnlyList<PhotoPoseDef> For(bool seated) => seated ? Seated : Standing;

        public static PhotoPoseDef Get(PhotoPoseId id)
        {
            foreach (PhotoPoseDef p in Standing)
                if (p.Id == id) return p;
            foreach (PhotoPoseDef p in Seated)
                if (p.Id == id) return p;
            return Standing[0];
        }

        public static PhotoExpressionDef Get(PhotoExpressionId id)
        {
            foreach (PhotoExpressionDef e in Expressions)
                if (e.Id == id) return e;
            return Expressions[0];
        }

        /// <summary>姿勢、表情一共幾種（回報、測試用）。</summary>
        public static int PoseCount => Standing.Length + Seated.Length;
        public static int ExpressionCount => Expressions.Length;
    }
}
