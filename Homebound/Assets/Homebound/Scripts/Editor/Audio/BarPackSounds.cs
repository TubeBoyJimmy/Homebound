using System.Collections.Generic;
using Homebound.Runtime.Audio;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 吧台音效包（第八批 barsfx，2026-12-10）：使用者親自試聽、確認過的吧台器材音效（MOSS-SoundEffect v2.0 在本機生成並後製），
    /// 從交接包剪出來的循環和片段放在 <see cref="CutsFolder"/>（和產生器的 <see cref="SoundBuilder.GeneratedFolder"/> 分開：重新產生聲音不會刪掉、蓋掉），
    /// 原檔放在 <see cref="OriginalFolder"/>（比對的基準）。每一個檔的取段、淡接、增益、SHA-256：Audio/BarPack/README.md、cuts.tsv。
    /// <list type="bullet">
    /// <item>產生器更新聲音表時（<see cref="SoundBuilder.BuildAll"/>、<see cref="SoundBuilder.BuildBarista"/>）照這裡加進聲音表：音效的群組、3D、1–12 公尺、屬於地點
    /// （和合成的吧台聲音一樣）。已經在表裡的條目保留音量（在 Inspector 調過的不會被蓋掉）。檔案不在（例如要發行到限制的地區、把 BarPack 刪掉了）就不加。</item>
    /// <item>音量：同一個家族（同步分軌、同一個原檔剪的）一個音量，照遊戲裡的目標大小算的（A 加權；和 barsound 的 levels.tsv 同一個算法，
    /// 數字在 tools-barsfx/results/barpack-cuts.txt）：EK43 空轉＋研磨 −42、E80S −43、Strada 出液 −48、Leva 機身低鳴 −50、進氣 −40.5、旋奶 −50 dBA。</item>
    /// <item>授權和發行地區的限制：Assets/ThirdParty/BarSfx/README.md（歐盟、英國、南韓不能用：<c>BarAudioSpec.UseGeneratedPack = false</c>）。</item>
    /// </list>
    /// </summary>
    public static class BarPackSounds
    {
        public const string Folder = "Assets/Homebound/Audio/BarPack";
        public const string CutsFolder = Folder + "/Cuts";
        public const string OriginalFolder = Folder + "/Original";
        /// <summary>來源紀錄（tab 分隔：id、原檔、種類、取段、淡接、增益…、sha256；EditMode 測試照它檢查每一個檔）。</summary>
        public const string CutsTable = Folder + "/cuts.tsv";

        public sealed class Entry
        {
            public string Id;
            public bool Loop;
            public float Volume;
            public string Note;
            public string Path => CutsFolder + "/" + Id + ".wav";
        }

        const string Source = "（吧台音效包：MOSS-SoundEffect v2.0 在本機生成並後製；來源紀錄 Audio/BarPack/README.md；授權 Assets/ThirdParty/BarSfx）";

        public static readonly Entry[] All =
        {
            new Entry { Id = Sounds.BarPackEk43Idle, Loop = true, Volume = 0.195f, Note = "EK43 空轉的循環：空轉分軌 1.48–4.50 秒、0.3 秒淡接" + Source },
            new Entry { Id = Sounds.BarPackEk43Grind, Loop = true, Volume = 0.195f, Note = "EK43 研磨的循環（疊在空轉上）：純研磨中段 0.34–2.20 秒、0.25 秒淡接、照研磨分軌校準 −2.85 dB" + Source },
            new Entry { Id = Sounds.BarPackE80sStart, Loop = false, Volume = 0.188f, Note = "E80S 起聲：定量檔 0.00–0.50 秒" + Source },
            new Entry { Id = Sounds.BarPackE80sGrind, Loop = true, Volume = 0.188f, Note = "E80S 研磨的循環：原檔（已經是循環）" + Source },
            new Entry { Id = Sounds.BarPackE80sStop, Loop = false, Volume = 0.188f, Note = "E80S 停：定量檔 3.35–3.90 秒" + Source },
            new Entry { Id = Sounds.BarPackStradaFlow, Loop = true, Volume = 0.196f, Note = "Strada 出液中（幫浦、機械聲、落杯的細流）：Manual 段 3.9–6.4 秒附近、0.3 秒淡接" + Source },
            new Entry { Id = Sounds.BarPackStradaRelease, Loop = false, Volume = 0.196f, Note = "Strada 撥回的收尾：Manual 段 6.70–8.00 秒（嗡聲收掉、短響）" + Source },
            new Entry { Id = Sounds.BarPackLevaPress, Loop = false, Volume = 0.813f, Note = "Leva 下壓的接觸聲：接觸聲分軌 0.20–0.95 秒" + Source },
            new Entry { Id = Sounds.BarPackLevaBody, Loop = true, Volume = 0.813f, Note = "Leva 保持時的機身低鳴：機身分軌 1.6–5.1 秒附近、0.3 秒淡接" + Source },
            new Entry { Id = Sounds.BarPackLevaReturn, Loop = false, Volume = 0.813f, Note = "Leva 手帶回位的接觸聲：接觸聲分軌 5.30–6.00 秒" + Source },
            new Entry { Id = Sounds.BarPackLevaTap, Loop = false, Volume = 0.813f, Note = "Leva 回到頂的輕點：接觸聲分軌 6.02–6.55 秒" + Source },
            new Entry { Id = Sounds.BarPackSteamStretch, Loop = true, Volume = 0.856f, Note = "打奶泡（近拍版）進氣的循環：0.7–4.7 秒附近、0.2 秒淡接" + Source },
            new Entry { Id = Sounds.BarPackSteamRoll, Loop = true, Volume = 0.636f, Note = "打奶泡（近拍版）旋奶的循環：原本的循環＋12 dB" + Source },
            new Entry { Id = Sounds.BarPackSteamOff, Loop = false, Volume = 0.856f, Note = "打奶泡（近拍版）關汽：13.05–14.69 秒" + Source },
            new Entry { Id = Sounds.BarPackSteam2Stretch, Loop = true, Volume = 0.334f, Note = "打奶泡（Linea Micra 版）進氣的循環：0.3–2.5 秒附近、0.2 秒淡接" + Source },
            new Entry { Id = Sounds.BarPackSteam2Roll, Loop = true, Volume = 0.605f, Note = "打奶泡（Linea Micra 版）旋奶的循環：原本的循環＋6 dB" + Source },
            new Entry { Id = Sounds.BarPackSteam2Off, Loop = false, Volume = 0.334f, Note = "打奶泡（Linea Micra 版）關汽：12.40–13.20 秒" + Source },
        };

        /// <summary>同一個家族（同步分軌、同一個原檔剪的）：聲音表的音量要一樣（保留原本的比例）。</summary>
        public static readonly string[][] Families =
        {
            new[] { Sounds.BarPackEk43Idle, Sounds.BarPackEk43Grind },
            new[] { Sounds.BarPackE80sStart, Sounds.BarPackE80sGrind, Sounds.BarPackE80sStop },
            new[] { Sounds.BarPackStradaFlow, Sounds.BarPackStradaRelease },
            new[] { Sounds.BarPackLevaPress, Sounds.BarPackLevaBody, Sounds.BarPackLevaReturn, Sounds.BarPackLevaTap },
            new[] { Sounds.BarPackSteamStretch, Sounds.BarPackSteamOff },
            new[] { Sounds.BarPackSteam2Stretch, Sounds.BarPackSteam2Off },
        };

        public static Entry Find(string id)
        {
            foreach (Entry e in All)
                if (e.Id == id) return e;
            return null;
        }

        public static IEnumerable<string> Ids()
        {
            foreach (Entry e in All) yield return e.Id;
        }
    }
}
