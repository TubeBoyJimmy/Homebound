using UnityEngine;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Look;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 你（男主角）的年齡給對話用的函式（第八批 collect3；設計 collection-design.md 第 8.4 節）。和其他 *YarnActions 一樣只負責「讓 Yarn 認得」：
    /// 年齡存在存檔（<c>GameState.Protagonist</c>），在「你的造型」改（<see cref="PlayerLookService"/>）。
    /// <list type="bullet">
    /// <item><c>you_age()</c>：你幾歲（20 歲起，R1）。</item>
    /// <item><c>you_vs_her()</c>：和她比（她 24 歲）：<c>younger</c>（22 以下）、<c>same</c>（23–25）、<c>older</c>（26 以上）。見 <see cref="PlayerLookSpec.Compare"/>。</item>
    /// <item><c>you_age_gap()</c>：你比她大幾歲（比她小是負的；告白時「差了好幾歲」那一句用）。</item>
    /// </list>
    /// <b>這裡沒有任何一個會改她的數值</b>。
    /// </summary>
    public static class PlayerYarnActions
    {
        static GameState State
        {
            get
            {
                DialogueBridge bridge = DialogueBridge.Current;
                if (bridge != null && bridge.Session != null && bridge.Session.State != null) return bridge.Session.State;
                GameRoot root = Object.FindAnyObjectByType<GameRoot>();
                return root != null ? root.State : null;
            }
        }

        static int HerAge() => PlayerLookService.HerAge(Object.FindAnyObjectByType<GameRoot>());

        [YarnFunction("you_age")]
        public static int YouAge() => PlayerLookService.AgeOf(State);

        [YarnFunction("you_vs_her")]
        public static string YouVsHer() => PlayerLookSpec.Compare(YouAge(), HerAge());

        [YarnFunction("you_age_gap")]
        public static int YouAgeGap() => YouAge() - HerAge();

        /// <summary>
        /// <c>you_height_vs_her()</c>：你和她的身高（她約 154 公分）：<c>shorter</c>（你比她矮 3 公分以上）、<c>same</c>、<c>taller</c>（高 8 公分以上）。
        /// 你的身高照「你的造型」選的；沒有選時是模型原本的身高（載好時量的，沒有就是 177）。名稱是 CollectionYarnActions 保留的那一個；台詞之後再加。
        /// </summary>
        [YarnFunction("you_height_vs_her")]
        public static string YouHeightVsHer() => PlayerLookSpec.CompareHeight(YouHeightCm(), PlayerLookSpec.HerHeightCm);

        static int YouHeightCm()
        {
            if (PlayerLookService.Data.heightCm > 0) return PlayerLookService.Data.heightCm;
            Protagonist.ProtagonistBody body = Protagonist.ProtagonistBody.Current;
            if (body != null && body.NaturalHeight > 0.3f) return Mathf.RoundToInt(body.NaturalHeight * 100f);
            return PlayerLookSpec.DefaultHeightCm;
        }
    }
}
