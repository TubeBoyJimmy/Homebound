using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Settings
{
    /// <summary>解析度的一個選項：寬 × 高 ＠ 更新率（更新率是分數：例如 59.94 Hz ＝ 60000／1001）。</summary>
    public readonly struct ResolutionChoice : IEquatable<ResolutionChoice>
    {
        public readonly int Width;
        public readonly int Height;
        public readonly uint Numerator;
        public readonly uint Denominator;

        public ResolutionChoice(int width, int height, uint numerator, uint denominator)
        {
            Width = width;
            Height = height;
            Numerator = numerator;
            Denominator = denominator;
        }

        public double Hz => Denominator == 0 ? 0 : (double)Numerator / Denominator;

        /// <summary>去重複用的鍵：寬、高、更新率取到小數點後兩位（同一個更新率常常有好幾種分數寫法）。</summary>
        public long Key => ((long)Width << 40) ^ ((long)Height << 20) ^ (long)Math.Round(Hz * 100);

        /// <summary>畫面上的寫法，例如「2560 × 1440 ＠ 143.97 Hz」；沒有更新率時只寫寬高。</summary>
        public string Label => Denominator == 0 || Numerator == 0 ? $"{Width} × {Height}" : $"{Width} × {Height} @ {Hz:0.##} Hz";

        public RefreshRate Refresh => new RefreshRate { numerator = Numerator, denominator = Denominator };

        public bool Equals(ResolutionChoice other) => Key == other.Key;
        public override bool Equals(object obj) => obj is ResolutionChoice other && Equals(other);
        public override int GetHashCode() => Key.GetHashCode();
        public override string ToString() => Label;

        public static ResolutionChoice From(Resolution r) =>
            new ResolutionChoice(r.width, r.height, r.refreshRateRatio.numerator, r.refreshRateRatio.denominator);
    }

    /// <summary>
    /// 這台螢幕支援的解析度（<c>Screen.resolutions</c>）：去掉重複的（寬、高、更新率都一樣），由大到小排好。
    /// 讀不到時（例如沒有視窗的 Editor）用現在的解析度當唯一的選項。
    /// </summary>
    public static class ResolutionChoices
    {
        /// <summary>去重複、排序（寬 → 高 → 更新率，大的在前）。純函式，EditMode 測試用。</summary>
        public static List<ResolutionChoice> Distinct(IEnumerable<ResolutionChoice> all)
        {
            var seen = new HashSet<long>();
            var list = new List<ResolutionChoice>();
            if (all == null) return list;
            foreach (ResolutionChoice r in all)
            {
                if (r.Width <= 0 || r.Height <= 0) continue;
                if (seen.Add(r.Key)) list.Add(r);
            }
            list.Sort((a, b) =>
            {
                if (a.Width != b.Width) return b.Width.CompareTo(a.Width);
                if (a.Height != b.Height) return b.Height.CompareTo(a.Height);
                return b.Hz.CompareTo(a.Hz);
            });
            return list;
        }

        /// <summary>【可注入】測試用的螢幕清單；null 時讀 Screen.resolutions。</summary>
        public static Func<IEnumerable<ResolutionChoice>> ScreenOverride;

        /// <summary>這台螢幕的選項（去重複、排序）。</summary>
        public static List<ResolutionChoice> FromScreen()
        {
            IEnumerable<ResolutionChoice> source = ScreenOverride != null ? ScreenOverride() : ReadScreen();
            List<ResolutionChoice> list = Distinct(source);
            if (list.Count == 0) list.Add(Current());
            return list;
        }

        static IEnumerable<ResolutionChoice> ReadScreen()
        {
            foreach (Resolution r in Screen.resolutions) yield return ResolutionChoice.From(r);
        }

        /// <summary>現在的解析度（全螢幕時是螢幕的、視窗時是視窗的大小）。</summary>
        public static ResolutionChoice Current()
        {
            Resolution r = Screen.currentResolution;
            int width = Screen.fullScreenMode == FullScreenMode.Windowed ? Screen.width : r.width;
            int height = Screen.fullScreenMode == FullScreenMode.Windowed ? Screen.height : r.height;
            return new ResolutionChoice(width, height, r.refreshRateRatio.numerator, r.refreshRateRatio.denominator);
        }

        /// <summary>清單裡和設定一樣的那一個（沒有時回傳 -1）。</summary>
        public static int IndexOf(List<ResolutionChoice> list, GameSettings settings)
        {
            if (!settings.HasResolution) return -1;
            var wanted = new ResolutionChoice(settings.resolutionWidth, settings.resolutionHeight,
                (uint)Math.Max(0, settings.refreshNumerator), (uint)Math.Max(0, settings.refreshDenominator));
            for (int i = 0; i < list.Count; i++)
                if (list[i].Equals(wanted)) return i;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Width == wanted.Width && list[i].Height == wanted.Height) return i;
            return -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ScreenOverride = null;
        }
    }
}
