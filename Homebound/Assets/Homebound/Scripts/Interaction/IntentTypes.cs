namespace Homebound.Interaction
{
    /// <summary>哪一隻手。</summary>
    public enum HandSide { Left = 0, Right = 1 }

    /// <summary>
    /// 玩家能做的動作（DESIGN.md §2.9、§4.4）。
    /// 只描述「做什麼、對誰」，不描述用哪個裝置，所以桌面和 VR 共用。
    /// </summary>
    public enum IntentKind { Grab, Release, Offer, Press, Gesture, Choose, Sit, Stand, Use }

    public enum GestureKind { None, Wave, Nod, Shake }

    /// <summary>一個意圖：做什麼動作、用哪隻手、對哪個目標。</summary>
    public readonly struct Intent
    {
        public readonly IntentKind Kind;
        public readonly HandSide Hand;
        public readonly IInteractable Target;
        public readonly GestureKind GestureType;
        public readonly int ChoiceIndex;

        Intent(IntentKind kind, HandSide hand, IInteractable target, GestureKind gesture, int choiceIndex)
        {
            Kind = kind;
            Hand = hand;
            Target = target;
            GestureType = gesture;
            ChoiceIndex = choiceIndex;
        }

        /// <summary>通用建構，給測試或特殊情況用；一般請用下面各動作的方法。</summary>
        public static Intent Of(IntentKind kind, HandSide hand, IInteractable target)
        {
            return new Intent(kind, hand, target, GestureKind.None, -1);
        }

        public static Intent Grab(HandSide hand, IInteractable target)
        {
            return new Intent(IntentKind.Grab, hand, target, GestureKind.None, -1);
        }

        public static Intent Release(HandSide hand)
        {
            return new Intent(IntentKind.Release, hand, null, GestureKind.None, -1);
        }

        public static Intent Offer(HandSide hand, IInteractable recipient)
        {
            return new Intent(IntentKind.Offer, hand, recipient, GestureKind.None, -1);
        }

        public static Intent Press(HandSide hand, IInteractable target)
        {
            return new Intent(IntentKind.Press, hand, target, GestureKind.None, -1);
        }

        public static Intent Gesture(HandSide hand, GestureKind gesture, IInteractable target)
        {
            return new Intent(IntentKind.Gesture, hand, target, gesture, -1);
        }

        public static Intent Choose(IInteractable target, int choiceIndex)
        {
            return new Intent(IntentKind.Choose, HandSide.Right, target, GestureKind.None, choiceIndex);
        }

        public static Intent Sit(IInteractable seat)
        {
            return new Intent(IntentKind.Sit, HandSide.Right, seat, GestureKind.None, -1);
        }

        public static Intent Stand()
        {
            return new Intent(IntentKind.Stand, HandSide.Right, null, GestureKind.None, -1);
        }

        /// <summary>用這隻手拿著的工具對目標做事（例如拿著沖煮把手敲敲渣桶）；工具留在手上。</summary>
        public static Intent Use(HandSide hand, IInteractable target)
        {
            return new Intent(IntentKind.Use, hand, target, GestureKind.None, -1);
        }

        public override string ToString()
        {
            string verb = InteractionRouter.Describe(Kind);
            return Target == null ? verb : $"{verb} {Target.InteractableName}";
        }
    }

    /// <summary>意圖的處理結果。被拒絕時，Reason 說明原因。</summary>
    public readonly struct IntentResult
    {
        public readonly Intent Intent;
        public readonly bool Accepted;
        public readonly string Reason;

        IntentResult(Intent intent, bool accepted, string reason)
        {
            Intent = intent;
            Accepted = accepted;
            Reason = reason ?? string.Empty;
        }

        public static IntentResult Accept(Intent intent)
        {
            return new IntentResult(intent, true, string.Empty);
        }

        public static IntentResult Reject(Intent intent, string reason)
        {
            return new IntentResult(intent, false, reason);
        }

        public override string ToString()
        {
            return Accepted ? $"{Intent}（成功）" : $"{Intent}（不行：{Reason}）";
        }
    }
}
