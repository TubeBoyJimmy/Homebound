using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Content;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 聲音的產生器（M5 第七批）：把 <see cref="SoundRecipes"/> 的每個聲音算出來、寫成 16 位元 PCM 的 WAV（44.1 kHz），
    /// 存到 <see cref="GeneratedFolder"/>，設定匯入方式，更新聲音表（<see cref="BankPath"/>）並接到內容清單。
    /// 選單：Homebound → 聲音 → 重新產生全部；命令列：<c>-executeMethod Homebound.Editor.Audio.SoundBuilder.BuildAll</c>。
    /// <list type="bullet">
    /// <item>固定的亂數種子：重跑出來的檔案逐位元組相同；內容沒變的檔不重寫（git 不會有差異、Unity 不會重新匯入）。</item>
    /// <item>匯入：短的 Decompress On Load（PCM，原樣）；長的循環（超過 <see cref="CompressAbove"/> 秒）Compressed In Memory（Vorbis）；
    /// 3D 的強制單聲道。</item>
    /// <item>聲音表：每個 id 一筆。已經有的那一筆，音量、音高範圍、距離、群組保留（在 Inspector 調過的不會被蓋掉）；
    /// 檔案、循環、2D／3D、屬不屬於地點、備註照產生器。要回到程式的預設：刪掉 SoundBank.asset 再重新產生。</item>
    /// <item>不進版本控制的長循環（<see cref="SoundRecipe.Untracked"/>：交談聲、電影院的配樂，每個 20 秒以上）：存在 <see cref="UntrackedFolder"/>
    /// （專案根目錄的 .gitignore 有一行），.meta 要進版本控制、GUID 由檔名算出來（<see cref="GuidFor"/>，和 MusicBuilder 一樣）——
    /// 還沒有 .meta 時這裡先寫一個只有 GUID 的再匯入，所以在新的電腦上重新產生，聲音表的引用照樣接得上。</item>
    /// </list>
    /// </summary>
    public static class SoundBuilder
    {
        public const string GeneratedFolder = "Assets/Homebound/Audio/Generated";
        /// <summary>不進版本控制的長循環放這裡（.gitignore 有一行：只有 .wav 不進，.meta 要進）。</summary>
        public const string UntrackedFolder = "Assets/Homebound/Audio/Ambience/Generated";
        public const string BankFolder = "Assets/Homebound/Content/Audio";
        public const string BankPath = BankFolder + "/SoundBank.asset";
        public const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        /// <summary>循環的檔長於這麼多秒就用 Compressed In Memory（Vorbis）。</summary>
        public const float CompressAbove = 3f;
        /// <summary>
        /// Vorbis 的品質（0–1）。2026-12-09 量過（AgentScripts/VorbisProbe）：高頻都留著（8 kHz 以上的能量幾乎不變），
        /// 但環境聲是雜訊為主（壓縮最難的那種），0.6 時波形的訊號雜訊比只有 17–24 dB；0.8 多 2–3.5 dB，循環的檔都很短，記憶體多一點點而已。
        /// </summary>
        public const float VorbisQuality = 0.8f;

        /// <summary>
        /// 每個 id 的預設（群組、音量、音高範圍、3D 的距離……）。保守：環境聲在那裡但不吵、介面最小。
        /// 檔案的最大值都是 −6 dBFS，但聽起來的大小（A 加權）差很多：行駛聲的能量大多在 200 Hz 以下（A 加權約 −32 dB），
        /// 停站的低鳴、月台的底噪在中頻（約 −25 dB）。所以音量照「聽起來」定：行駛中的車廂最大，月台小約 5 dB、停站小約 8 dB；
        /// 月台上列車經過比月台的底噪大約 10 dB；車內的提示音比行駛聲大約 3 dB；介面的短音最小（量法：tools-audio1/aweight.py）。
        /// </summary>
        public sealed class Mix
        {
            public SoundGroup Group = SoundGroup.Effects;
            public float Volume = 0.5f;
            public float PitchMin = 1f;
            public float PitchMax = 1f;
            public bool Spatial;
            public float MinDistance = 1f;
            public float MaxDistance = 15f;
            public bool FollowsLocation = true;
            public ClipOrder Order = ClipOrder.RandomNoRepeat;
        }

        public static readonly IReadOnlyDictionary<string, Mix> Defaults = new Dictionary<string, Mix>
        {
            { Sounds.AmbTrainRun, new Mix { Group = SoundGroup.Ambience, Volume = 0.8f } },
            { Sounds.AmbTrainIdle, new Mix { Group = SoundGroup.Ambience, Volume = 0.15f } },
            { Sounds.AmbPlatform, new Mix { Group = SoundGroup.Ambience, Volume = 0.25f } },
            // 列車：3–60 公尺
            { Sounds.TrainRoll, new Mix { Volume = 0.75f, Spatial = true, MinDistance = 3f, MaxDistance = 60f } },
            { Sounds.TrainBrake, new Mix { Volume = 0.25f, PitchMin = 0.97f, PitchMax = 1.03f, Spatial = true, MinDistance = 3f, MaxDistance = 60f } },
            { Sounds.TrainDepart, new Mix { Volume = 0.35f, Spatial = true, MinDistance = 3f, MaxDistance = 60f } },
            // 門：1–15 公尺（提示音在車內用 Play，2D）
            { Sounds.DoorChime, new Mix { Volume = 0.22f, Spatial = true, MinDistance = 1.5f, MaxDistance = 15f } },
            { Sounds.DoorOpen, new Mix { Volume = 0.4f, PitchMin = 0.98f, PitchMax = 1.02f, Spatial = true, MinDistance = 1f, MaxDistance = 15f } },
            { Sounds.DoorClose, new Mix { Volume = 0.45f, PitchMin = 0.98f, PitchMax = 1.02f, Spatial = true, MinDistance = 1f, MaxDistance = 15f } },
            // 快到站的提示音：2026-12-10 起從頭上的天花板喇叭來（3D）
            { Sounds.CarArrival, new Mix { Volume = 0.22f, Spatial = true, MinDistance = 1.5f, MaxDistance = 15f } },
            // 玩家自己的腳步：不屬於地點。2026-12-10 聲音第三輪：七種地面（第四輪加到十種）、3D（在腳的位置，聽者下方約 1.5 公尺：最近距離 2 公尺以內不衰減）、經過地點的殘響。
            // 檔案的大小照 A 加權對齊（硬地板的腳跟＋前腳掌＝第二輪的一步），所以音量照舊 0.24；地面之間的差在檔案裡（地毯小 11 dB……）
            { Sounds.StepHard, Step() }, { Sounds.StepTrain, Step() }, { Sounds.StepWood, Step() }, { Sounds.StepCarpet, Step() },
            { Sounds.StepAsphalt, Step() }, { Sounds.StepGravel, Step() }, { Sounds.StepElevator, Step() },
            { Sounds.StepBoardwalk, Step() }, { Sounds.StepSand, Step() }, { Sounds.StepLeaves, Step() },
            // 坐下、站起來：在座位（3D），不屬於地點
            { Sounds.SeatSit, new Mix { Volume = 0.3f, PitchMin = 0.97f, PitchMax = 1.03f, Spatial = true, MinDistance = 1.5f, MaxDistance = 15f, FollowsLocation = false } },
            { Sounds.SeatStand, new Mix { Volume = 0.3f, PitchMin = 0.97f, PitchMax = 1.03f, Spatial = true, MinDistance = 1.5f, MaxDistance = 15f, FollowsLocation = false } },
            // 咖啡廳、餐廳的交談聲（2D 的環境底，自己帶著房間的殘響）：襯底——預設的設定下「有空位」的人數時比背景音樂小約 3 dB（A 加權）；
            // 沒有人時只剩底噪（更小）。大小的算法見 results/audio3.md
            // （A 加權、預設的設定：「有空位」約 -47.5 dBA，背景音樂約 -44.4；人很少約 -55；擁擠約 -45；底噪約 -55）
            { Sounds.AmbCafeChatter, Bed(0.22f) }, { Sounds.AmbCafeCrowd, Bed(0.22f) }, { Sounds.AmbCafeRoom, Bed(0.05f) },
            { Sounds.AmbRestaurantChatter, Bed(0.22f) }, { Sounds.AmbRestaurantCrowd, Bed(0.22f) }, { Sounds.AmbRestaurantRoom, Bed(0.06f) },
            // 水族館的水循環和氣泡（2D 的環境底）：比水族館的背景音樂小
            { Sounds.AmbAquarium, Bed(0.24f) },
            // 電影院的配樂：銀幕後面左右兩個 3D 音源；最近距離 8 公尺（整個廳差不多一樣大，電影院的喇叭本來就照顧整個廳）。
            // 「一點」配樂：約 -48 dBA（比咖啡廳的背景音樂小約 3–4 dB；三種氣氛的 A 加權音量在檔案裡對齊了）
            { Sounds.AmbCinemaCalmL, Cinema() }, { Sounds.AmbCinemaCalmR, Cinema() }, { Sounds.AmbCinemaBrightL, Cinema() },
            { Sounds.AmbCinemaBrightR, Cinema() }, { Sounds.AmbCinemaTenseL, Cinema() }, { Sounds.AmbCinemaTenseR, Cinema() },
            // ---- 第四輪（2026-12-10）：五個新去處（大小的算法、量到的 A 加權見 tools-audio4/results/audio4.md 的音量表）----
            // 海邊：沒有背景音樂，海浪就是主角——看夕陽的展望台整體約 -44 dBA（和別的地方的背景音樂一樣大），海浪比底（遠處的海＋風）大約 5 dB；
            // 海浪 3D（最近 10 m、最遠 120 m：步道約 22 m、濱崖約 14 m、松林的小路約 32 m）；海鳥在 40–85 m 外，叫的那一秒約 -51 dBA
            { Sounds.AmbBeachBed, Bed(0.19f) },
            { Sounds.AmbBeachWavesW, Loop3D(0.55f, 10f, 120f) }, { Sounds.AmbBeachWavesC, Loop3D(0.55f, 10f, 120f) }, { Sounds.AmbBeachWavesE, Loop3D(0.55f, 10f, 120f) },
            { Sounds.AmbBeachPinesW, Loop3D(0.30f, 5f, 50f) }, { Sounds.AmbBeachPinesE, Loop3D(0.30f, 5f, 50f) },
            { Sounds.SfxBeachGull, OneShot3D(0.70f, 10f, 150f) },
            // 遊樂園：廣場約 -44 dBA（人和園區的底是襯底）；鞦韆塔的音樂盒在約 60 m 外（最近 15 m → 約 -12 dB）；鐵板（站在攤子前約 -48）、驅動（排隊的地方約 -52）靠近才明顯
            { Sounds.AmbAmuseCrowd, Bed(0.37f) }, { Sounds.AmbAmuseBed, Bed(0.25f) },
            { Sounds.AmbAmuseMusicBox, Loop3D(0.78f, 15f, 200f) }, { Sounds.AmbAmuseGriddle, Loop3D(0.47f, 1.2f, 25f) },
            { Sounds.AmbAmuseWheel, Loop3D(0.62f, 6f, 80f) }, { Sounds.AmbAmuseGondola, Bed(0.16f) },
            { Sounds.SfxAmuseCork, OneShot3D(0.70f, 4f, 40f) },
            // 電玩場所：「聽得出是電玩場所」但不吵到不想待——機台前約 -39 dBA（和行駛中的車廂一樣大；比咖啡廳的交談聲大約 8–9 dB，真實的店大 18 dB）；拍貼機裡約 -46
            { Sounds.AmbArcadeBed, Bed(0.22f) },
            { Sounds.AmbArcadeCranesW, Loop3D(0.27f, 2f, 25f) }, { Sounds.AmbArcadeCranesE, Loop3D(0.27f, 2f, 25f) },
            { Sounds.AmbArcadeRhythmA, Loop3D(0.53f, 2.5f, 30f) }, { Sounds.AmbArcadeRhythmB, Loop3D(0.62f, 2.5f, 30f) },
            { Sounds.AmbArcadePhoto, Loop3D(0.40f, 2f, 25f) }, { Sounds.AmbArcadeBooth, Bed(0.31f) },
            { Sounds.SfxArcadeCoin, OneShot3D(0.42f, 1.6f, 20f) },
            // 百貨：主走道約 -46 dBA、書店角約 -49；賣場的底、賣場音樂都是襯底（賣場音樂只比底大一點：「背景音樂比背景噪音大 3 dB」的店家做法）；
            // 電扶梯（站在電扶梯口約 -53）、展示櫃（站在櫃前約 -55）靠近才聽得到
            { Sounds.AmbDeptBed, Bed(0.24f) }, { Sounds.AmbDeptMusic, Bed(0.16f) },
            { Sounds.AmbDeptEscalator, Loop3D(0.50f, 2f, 25f) }, { Sounds.AmbDeptFridge, Loop3D(0.50f, 0.8f, 8f) },
            // 山上的步道：最安靜的去處——樹林裡約 -52 dBA、觀景台約 -49（風大一點）；鳥在 12–35 m 外，叫的那一秒約 -43 到 -58（鵯最大、烏鴉最小）
            { Sounds.AmbHillForest, Bed(0.17f) }, { Sounds.AmbHillLookout, Bed(0.26f) },
            { Sounds.SfxHillBird, OneShot3D(0.20f, 6f, 80f) },
            { Sounds.UiAdvance, new Mix { Group = SoundGroup.Interface, Volume = 0.15f, FollowsLocation = false } },
            { Sounds.UiChoice, new Mix { Group = SoundGroup.Interface, Volume = 0.15f, FollowsLocation = false } },
            { Sounds.PhoneMessage, new Mix { Group = SoundGroup.Interface, Volume = 0.22f, FollowsLocation = false } },
            // ---- 第八批（2026-12-10）：咖啡吧台（barsound 合成；音量照 tools-barsound/results/levels.tsv 的 volume 欄：A 加權的目標 − 檔案的大小，
            //      預設設定 0.8 × 0.85、3D 正前方 −3 dB）。全部是音效的群組（不是環境聲）、3D、1–12 公尺、屬於地點。
            //      同一台機器（家族）的幾段用同一個增益合成：音量一定要一樣，不然段和段接起來會跳（EditMode 測試看住）。
            // EK43：磨豆約 −42 dBA（和對話的提示音一樣大；說話時 BarAudio 把吧台的循環壓低 4 dB）
            { Sounds.BarEk43StartA, Bar(0.252f) }, { Sounds.BarEk43IdleA, Bar(0.252f) }, { Sounds.BarEk43GrindA, Bar(0.252f) },
            { Sounds.BarEk43LastA, Bar(0.252f) }, { Sounds.BarEk43StopA, Bar(0.252f) },
            { Sounds.BarEk43StartB, Bar(0.220f) }, { Sounds.BarEk43IdleB, Bar(0.220f) }, { Sounds.BarEk43GrindB, Bar(0.220f) },
            { Sounds.BarEk43LastB, Bar(0.220f) }, { Sounds.BarEk43StopB, Bar(0.220f) },
            // E80S：磨豆約 −43 dBA
            { Sounds.BarE80sDoseA, Bar(0.230f) }, { Sounds.BarE80sStartA, Bar(0.230f) }, { Sounds.BarE80sGrindA, Bar(0.230f) }, { Sounds.BarE80sStopA, Bar(0.230f) },
            { Sounds.BarE80sDoseB, Bar(0.197f) }, { Sounds.BarE80sStartB, Bar(0.197f) }, { Sounds.BarE80sGrindB, Bar(0.197f) }, { Sounds.BarE80sStopB, Bar(0.197f) },
            // 注水：5 g/s 約 −49 dBA（和咖啡廳的交談聲差不多）；下壺的細流 −53；水滴 −54 到 −63（只在安靜時聽得到，真的也是）
            { Sounds.BarPourLowA, Bar(0.152f) }, { Sounds.BarPourMidA, Bar(0.152f) }, { Sounds.BarPourHighA, Bar(0.152f) },
            { Sounds.BarPourLowB, Bar(0.152f) }, { Sounds.BarPourMidB, Bar(0.152f) }, { Sounds.BarPourHighB, Bar(0.152f) },
            { Sounds.BarPourBloom, Bar(0.152f) }, { Sounds.BarPourStart, Bar(0.152f) }, { Sounds.BarPourStop, Bar(0.152f) },
            { Sounds.BarServerStream1, Bar(0.107f) }, { Sounds.BarServerStream2, Bar(0.107f) }, { Sounds.BarServerStream3, Bar(0.107f) },
            { Sounds.BarServerDrop, Bar(0.107f, 6) },
            // Strada：幫浦全壓約 −49 dBA（版本 a）；咖啡流進杯子 −55（很小聲，真的也是）
            { Sounds.BarStradaValve, Bar(0.217f) }, { Sounds.BarStradaPumpA, Bar(0.217f) }, { Sounds.BarStradaPumpB, Bar(0.217f) },
            { Sounds.BarStradaPumpStartB, Bar(0.217f) }, { Sounds.BarStradaPumpStopB, Bar(0.217f) }, { Sounds.BarStradaLine, Bar(0.217f) },
            { Sounds.BarStradaRelease, Bar(0.217f) },
            { Sounds.BarEspressoStream, Bar(0.060f) }, { Sounds.BarEspressoDrips, Bar(0.060f) },
            // Leva：拉下來約 −46 dBA
            { Sounds.BarLevaPullA, Bar(0.162f) }, { Sounds.BarLevaPullB, Bar(0.162f) }, { Sounds.BarLevaRise, Bar(0.162f) }, { Sounds.BarLevaTop, Bar(0.162f) },
            // 手上的小動作：各自照 sounds.md 的「建議音量」（鎖把手 −47、敲渣 −42、杯子 −47、出杯的鈴 −45 dBA…）
            { Sounds.BarPfLock, Bar(0.201f) }, { Sounds.BarPfUnlock, Bar(0.168f) }, { Sounds.BarTampPress, Bar(0.159f) }, { Sounds.BarTampTap, Bar(0.131f) },
            { Sounds.BarKnock, Bar(0.721f, 3) }, { Sounds.BarCupTray, Bar(0.167f, 2) }, { Sounds.BarCupCounter, Bar(0.265f, 2) }, { Sounds.BarCupWarmer, Bar(0.142f, 2) },
            { Sounds.BarBeansHopper, Bar(0.081f) }, { Sounds.BarGroundsPour, Bar(0.064f) }, { Sounds.BarFilterFold, Bar(0.081f) }, { Sounds.BarFilterPlace, Bar(0.051f) },
            { Sounds.BarFilterToss, Bar(0.130f) }, { Sounds.BarTowelWipe, Bar(0.033f) }, { Sounds.BarEk43Switch, Bar(0.122f) }, { Sounds.BarEk43Knock, Bar(0.222f, 2) },
            { Sounds.BarReadyBell, Bar(0.045f) },
            // 打奶泡：進氣 −44、捲入 −45、噴濺 −42、太深 −48、放蒸氣 −40 dBA（同一個家族）；其他各自照建議音量
            { Sounds.BarSteamPurge, Bar(0.503f) }, { Sounds.BarSteamStretch, Bar(0.503f) }, { Sounds.BarSteamRoll, Bar(0.503f) },
            { Sounds.BarSteamSpit, Bar(0.503f) }, { Sounds.BarSteamDeep, Bar(0.503f) }, { Sounds.BarSteamOff, Bar(0.503f) },
            { Sounds.BarSteamLever, Bar(0.144f) }, { Sounds.BarTowelWand, Bar(0.035f) }, { Sounds.BarPitcherSwirl, Bar(0.107f) }, { Sounds.BarHotWater, Bar(0.083f) },
            { Sounds.BarMilkBottle, Bar(0.101f) }, { Sounds.BarSpoonStir, Bar(0.173f) }, { Sounds.BarOrderBell, Bar(0.046f) }, { Sounds.BarCaseOpen, Bar(0.073f) },
            { Sounds.BarCaseClose, Bar(0.130f) }, { Sounds.BarCappaSaucer, Bar(0.218f, 2) }, { Sounds.BarMilkPour, Bar(0.086f) }, { Sounds.BarPitcherTap, Bar(0.296f, 2) },
            { Sounds.BarIceGlass, Bar(0.095f) }, { Sounds.BarFridgeOpen, Bar(0.199f) }, { Sounds.BarFridgeClose, Bar(0.394f) }, { Sounds.BarPlateCounter, Bar(0.209f, 2) },
        };

        /// <summary>
        /// 咖啡吧台的聲音（第八批 barsfx；tools-barsound/results/hookup.md 第 1 節）：音效的群組（不是 <see cref="Loop3D"/> 那種環境聲）、3D、1–12 公尺、屬於地點。
        /// 有好幾個變化的單次聲音音高 ±3%；循環和只有一個檔的不加隨機音高（循環的音高由 BarAudio 每一幀設）。
        /// </summary>
        static Mix Bar(float volume, int variants = 1) => new Mix
        {
            Volume = volume, Spatial = true, MinDistance = 1f, MaxDistance = 12f, FollowsLocation = true,
            PitchMin = variants > 1 ? 0.97f : 1f, PitchMax = variants > 1 ? 1.03f : 1f,
        };

        static Mix Step() => new Mix { Volume = 0.24f, PitchMin = 0.97f, PitchMax = 1.03f, Spatial = true, MinDistance = 2f, MaxDistance = 20f, FollowsLocation = false };
        static Mix Bed(float volume) => new Mix { Group = SoundGroup.Ambience, Volume = volume };
        static Mix Cinema() => new Mix { Group = SoundGroup.Ambience, Volume = 0.26f, Spatial = true, MinDistance = 8f, MaxDistance = 30f };
        /// <summary>地點的 3D 循環（環境聲：屬於地點）。</summary>
        static Mix Loop3D(float volume, float min, float max) => new Mix { Group = SoundGroup.Ambience, Volume = volume, Spatial = true, MinDistance = min, MaxDistance = max };
        /// <summary>地點裡偶爾響一下的 3D 聲音（海鳥、軟木塞槍、硬幣、鳥）：環境聲、屬於地點、音高 ±4%。</summary>
        static Mix OneShot3D(float volume, float min, float max) => new Mix
        {
            Group = SoundGroup.Ambience, Volume = volume, PitchMin = 0.96f, PitchMax = 1.04f, Spatial = true, MinDistance = min, MaxDistance = max,
        };

        /// <summary>不進版本控制的長循環的 .meta 用的 GUID：由檔名算出來（MD5），每台電腦都一樣。</summary>
        public static string GuidFor(string fileName)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("homebound.sound." + fileName));
                var sb = new StringBuilder(32);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        [MenuItem("Homebound/聲音/重新產生全部")]
        static void BuildFromMenu()
        {
            Debug.Log("[聲音] " + BuildAll());
        }

        /// <summary>檔案的路徑（Assets/…/id[_n].wav）。</summary>
        public static string ClipPath(SoundRecipe recipe, int variant) => $"{(recipe.Untracked ? UntrackedFolder : GeneratedFolder)}/{recipe.FileName(variant)}.wav";

        /// <summary>算出一個檔的位元組（測試也用：同一個函式跑兩次要逐位元組相同、和存著的檔相同）。</summary>
        public static byte[] Encode(SoundRecipe recipe, int variant)
        {
            SynthClip clip = recipe.Render(variant);
            return WavFile.Encode(Synth.ToPcm16(clip.Samples), clip.Channels, Synth.SampleRate);
        }

        /// <summary>重新產生全部：寫檔、匯入設定、聲音表、內容清單。回傳一段摘要。</summary>
        public static string BuildAll() => Build(SoundRecipes.All);

        [MenuItem("Homebound/聲音/重新產生吧台的聲音")]
        static void BuildBaristaFromMenu()
        {
            Debug.Log("[聲音] " + BuildBarista());
        }

        /// <summary>
        /// 只重新產生咖啡吧台的聲音（第八批 barsfx：id 是 bar_ 開頭的，<see cref="BaristaRecipes"/>）：其他的檔不重算、不重寫
        /// （不會碰到不進版本控制的長循環和音樂）；聲音表照樣整張更新（已經有的條目保留音量，沒有的照 <see cref="Defaults"/> 新增）。
        /// </summary>
        public static string BuildBarista() => Build(SoundRecipes.All.Where(r => r.Id.StartsWith("bar_", StringComparison.Ordinal)).ToList());

        /// <summary>寫 recipes 的檔、設定它們的匯入方式，再更新聲音表（全部的 id）和內容清單。</summary>
        static string Build(IReadOnlyList<SoundRecipe> recipes)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var report = new StringBuilder();
            EnsureFolder(GeneratedFolder);
            EnsureFolder(UntrackedFolder);
            EnsureFolder(BankFolder);
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            int written = 0, same = 0;
            var paths = new List<string>();
            foreach (SoundRecipe recipe in recipes)
            {
                for (int v = 0; v < recipe.Variants; v++)
                {
                    string path = ClipPath(recipe, v);
                    string full = Path.Combine(projectRoot, path);
                    byte[] bytes = Encode(recipe, v);
                    // 不進版本控制的：還沒有 .meta 時先寫一個只有 GUID 的（由檔名算出來），匯入時 Unity 會補上其他的欄位
                    string meta = full + ".meta";
                    if (recipe.Untracked && !File.Exists(meta)) File.WriteAllText(meta, $"fileFormatVersion: 2\nguid: {GuidFor(recipe.FileName(v))}\n");
                    if (File.Exists(full) && File.ReadAllBytes(full).SequenceEqual(bytes)) same++;
                    else
                    {
                        File.WriteAllBytes(full, bytes);
                        written++;
                    }
                    paths.Add(path);
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int reimported = 0;
            foreach (SoundRecipe recipe in recipes)
                for (int v = 0; v < recipe.Variants; v++)
                    if (ApplyImportSettings(recipe, ClipPath(recipe, v))) reimported++;
            // 吧台音效包（BarPackSounds）：檔案是剪好放進去的（不產生），只設定匯入方式
            foreach (BarPackSounds.Entry pack in BarPackSounds.All)
                if (File.Exists(Path.Combine(projectRoot, pack.Path)) && ApplyImportSettings(pack.Loop, true, pack.Path)) reimported++;
            report.Append($"寫了 {written} 個檔、{same} 個沒變；重新設定匯入 {reimported} 個。");

            SoundBank bank = UpdateBank(report);
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            if (library != null && library.sounds != bank)
            {
                library.sounds = bank;
                EditorUtility.SetDirty(library);
                report.Append(" 內容清單接上了聲音表。");
            }
            AssetDatabase.SaveAssets();
            List<string> problems = bank.Validate();
            report.Append(problems.Count == 0 ? " 聲音表檢查沒有問題。" : " 聲音表的問題：" + string.Join("；", problems));
            List<string> missing = bank.MissingClips();
            if (missing.Count > 0) report.Append(" 沒有檔的：" + string.Join("、", missing));
            report.Append($" 花了 {watch.Elapsed.TotalSeconds:F1} 秒。");
            return report.ToString();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>這個聲音該用的匯入方式：長的循環 Compressed In Memory（Vorbis），其他 Decompress On Load（PCM）。</summary>
        public static AudioClipLoadType LoadTypeFor(SoundRecipe recipe, double seconds) => LoadTypeFor(recipe.Loop, seconds);

        /// <summary>同上（第八批 barsfx：吧台音效包的檔沒有合成函式，照它是不是循環）。</summary>
        public static AudioClipLoadType LoadTypeFor(bool loop, double seconds) =>
            loop && seconds > CompressAbove ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;

        /// <summary>設定一個檔的匯入方式；有改才重新匯入（回傳 true）。</summary>
        static bool ApplyImportSettings(SoundRecipe recipe, string path)
        {
            Mix mix = Defaults.TryGetValue(recipe.Id, out Mix m) ? m : new Mix();
            return ApplyImportSettings(recipe.Loop, mix.Spatial, path);
        }

        /// <summary>設定一個檔的匯入方式（循環、3D 強制單聲道）；有改才重新匯入（回傳 true）。</summary>
        static bool ApplyImportSettings(bool loop, bool spatial, string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) throw new InvalidOperationException($"{path} 沒有匯入成聲音");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            double seconds = clip != null ? clip.length : 0.0;
            AudioClipLoadType loadType = LoadTypeFor(loop, seconds);
            AudioImporterSampleSettings wanted = importer.defaultSampleSettings;
            wanted.loadType = loadType;
            wanted.compressionFormat = loadType == AudioClipLoadType.CompressedInMemory ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            wanted.quality = VorbisQuality;
            wanted.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            wanted.preloadAudioData = true;
            AudioImporterSampleSettings now = importer.defaultSampleSettings;
            // 「強制單聲道」時 Unity 預設會順便正規化（把最大值拉到 0 dBFS）：關掉，檔案本身已經調好 −6 dBFS
            var serialized = new SerializedObject(importer);
            SerializedProperty normalize = serialized.FindProperty("m_Normalize");
            bool normalizeOn = normalize != null && normalize.boolValue;
            bool changed = now.loadType != wanted.loadType || now.compressionFormat != wanted.compressionFormat
                || Math.Abs(now.quality - wanted.quality) > 1e-4f || now.sampleRateSetting != wanted.sampleRateSetting
                || now.preloadAudioData != wanted.preloadAudioData
                || importer.forceToMono != spatial || importer.loadInBackground || normalizeOn;
            if (!changed) return false;
            if (normalizeOn)
            {
                normalize.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.defaultSampleSettings = wanted;
            importer.forceToMono = spatial;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>建立或更新聲音表：每個 id 一筆（照 <see cref="Sounds.All"/> 的順序，最後是吧台音效包 <see cref="BarPackSounds"/>），不認得的舊條目拿掉。</summary>
        static SoundBank UpdateBank(StringBuilder report)
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
                report.Append(" 建了新的聲音表。");
            }
            var old = bank.entries.Where(e => e != null && !string.IsNullOrEmpty(e.id)).GroupBy(e => e.id).ToDictionary(g => g.Key, g => g.First());
            var entries = new List<SoundEntry>();
            foreach (string id in Sounds.All)
            {
                SoundRecipe recipe = SoundRecipes.Find(id);
                if (recipe == null)
                {
                    report.Append($" 沒有「{id}」的合成函式！");
                    continue;
                }
                Mix mix = Defaults.TryGetValue(id, out Mix m) ? m : new Mix();
                bool existed = old.TryGetValue(id, out SoundEntry entry);
                if (!existed)
                {
                    entry = new SoundEntry
                    {
                        id = id,
                        volume = mix.Volume,
                        pitchMin = mix.PitchMin,
                        pitchMax = mix.PitchMax,
                        minDistance = mix.MinDistance,
                        maxDistance = mix.MaxDistance,
                        group = mix.Group,
                        order = mix.Order,
                    };
                }
                entry.clips = new List<AudioClip>();
                for (int v = 0; v < recipe.Variants; v++) entry.clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath(recipe, v)));
                // 原本是 2D、現在改成 3D 的（2026-12-10：腳步、快到站的提示音）：距離照新的預設（原本的距離是 2D 時沒有意義的預設值）
                if (existed && !entry.spatial && mix.Spatial)
                {
                    entry.minDistance = mix.MinDistance;
                    entry.maxDistance = mix.MaxDistance;
                }
                entry.loop = recipe.Loop;
                entry.untracked = recipe.Untracked;
                entry.spatial = mix.Spatial;
                entry.followsLocation = mix.FollowsLocation;
                entry.note = recipe.Method;
                entries.Add(entry);
            }
            // 吧台音效包（第八批 barsfx；BarPackSounds）：沒有合成函式，檔案在 BarPack/Cuts；和合成的吧台聲音一樣是音效、3D、屬於地點。
            // 檔案不在（要發行到限制的地區、把 BarPack 刪掉了）就不加：聲音表不再引用它們
            foreach (BarPackSounds.Entry pack in BarPackSounds.All)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(pack.Path);
                if (clip == null)
                {
                    report.Append($" 吧台音效包沒有「{pack.Id}」的檔（不加進聲音表）。");
                    continue;
                }
                if (!old.TryGetValue(pack.Id, out SoundEntry entry))
                {
                    entry = new SoundEntry
                    {
                        id = pack.Id, volume = pack.Volume, pitchMin = 1f, pitchMax = 1f, minDistance = 1f, maxDistance = 12f,
                        group = SoundGroup.Effects, order = ClipOrder.RandomNoRepeat,
                    };
                }
                entry.clips = new List<AudioClip> { clip };
                entry.loop = pack.Loop;
                entry.untracked = false;
                entry.spatial = true;
                entry.followsLocation = true;
                entry.note = pack.Note;
                entries.Add(entry);
            }
            bank.entries = entries;
            bank.RebuildIndex();
            EditorUtility.SetDirty(bank);
            return bank;
        }
    }
}
