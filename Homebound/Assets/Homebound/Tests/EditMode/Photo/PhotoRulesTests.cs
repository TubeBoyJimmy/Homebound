using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode.Photo
{
    /// <summary>
    /// 拍照（第八批 W3-C）的規則和內容：同意的範圍（R7、R11）、照片的檔名和資料夾（跟著存檔走、自動測試不寫進真的資料夾）、
    /// 快門聲、姿勢和表情的清單、她說的話、同意請求的定義檔（R6）、對話檔（被拒絕一定有好好接受）。
    /// </summary>
    public class PhotoRulesTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string YarnPath = "Assets/Homebound/Dialogue/Photo/Photo.yarn";

        // ---- 同意的範圍 ----

        /// <summary>【自動測試】拍照的同意請求（數字和 TakePhoto.asset 一樣）。</summary>
        static ConsentRequestDefinition TakePhoto() => new ConsentRequestDefinition
        {
            id = PhotoPermission.RequestId,
            askMinimumStage = RelationshipStage.Friends,
            minimumStage = RelationshipStage.Dating,
            minimumAffection = 12,
            minimumTrust = 3,
            declineMoods = new List<Mood> { Mood.Tired, Mood.Stressed },
        };

        static GameState StateWithHer(Mood mood, int trust = 10)
        {
            var state = new GameState(1, Array.Empty<EventDefinition>(), new[] { TakePhoto() });
            state.Relationships.Restore(new List<RelationshipState>
            {
                new RelationshipState { characterId = CharacterIds.Heroine, stage = RelationshipStage.Dating, familiarity = 20, affection = 20, trust = trust },
            });
            state.Relationships.SetMood(CharacterIds.Heroine, mood);
            return state;
        }

        static ConsentResolution Ask(GameState state, string instance) =>
            state.Consent.PlayerAsks(instance, state.ConsentRequests.Get(PhotoPermission.RequestId), CharacterIds.Heroine,
                ParticipantCondition.Awake, ParticipantCondition.Awake);

        [Test]
        public void Accepted_CountsForThisDateAndThisPlace_Only()
        {
            GameState state = StateWithHer(Mood.Neutral);
            DateSession date = state.Story.BeginDate("park", 3);
            var permission = new PhotoPermission();
            ConsentResolution yes = Ask(state, "photo_ask@d3#1");
            Assert.IsTrue(yes.IsAccepted);
            permission.Record(date, "park", yes);
            Assert.IsTrue(permission.IsGranted(date, "park"), "這次約會、這個地點：答應了");
            Assert.IsFalse(permission.IsGranted(date, "aquarium"), "換了地點要重問（R11）");
            state.Story.FinishDate();
            DateSession tomorrow = state.Story.BeginDate("park", 4);
            Assert.IsFalse(permission.IsGranted(tomorrow, "park"), "換了一天（新的約會）要重問（R11）");
            Assert.IsFalse(permission.WasRefused(tomorrow));
        }

        [Test]
        public void Refused_CannotAskAgainThisDate_ButANewDateCan()
        {
            GameState state = StateWithHer(Mood.Tired);
            DateSession date = state.Story.BeginDate("cafe", 5);
            var permission = new PhotoPermission();
            ConsentResolution no = Ask(state, "photo_ask@d5#1");
            Assert.AreEqual(ConsentOutcome.NotNow, no.Outcome, "她累的時候：今天不太想拍（R6）");
            permission.Record(date, "cafe", no);
            Assert.IsTrue(permission.WasRefused(date), "同一次約會不能再問（R7）");
            Assert.IsFalse(permission.IsGranted(date, "cafe"));
            state.Story.FinishDate();
            Assert.IsFalse(permission.WasRefused(state.Story.BeginDate("cafe", 6)), "新的約會可以再問");
        }

        [Test]
        public void LowTrust_IsNotYet_AndOtherRequestsAreIgnored()
        {
            GameState state = StateWithHer(Mood.Happy, trust: 0);
            DateSession date = state.Story.BeginDate("park", 1);
            ConsentResolution early = Ask(state, "photo_ask@d1#1");
            Assert.AreEqual(ConsentOutcome.NotYet, early.Outcome, "信任還不夠：還不太習慣被拍");
            var permission = new PhotoPermission();
            permission.Record(date, "park", early);
            Assert.IsTrue(permission.WasRefused(date));
            permission.Clear();
            permission.Record(date, "park", null);
            Assert.IsFalse(permission.WasRefused(date) || permission.IsGranted(date, "park"), "沒有結果：什麼都不記");
        }

        [Test]
        public void TheRequest_AlwaysAllowsNo_R6()
        {
            ConsentRequestDefinition d = TakePhoto();
            CollectionAssert.IsEmpty(d.Validate());
            // 關係好到什麼程度，她累、壓力大的時候都會說不要
            foreach (Mood mood in new[] { Mood.Tired, Mood.Stressed })
            {
                GameState state = StateWithHer(mood, trust: 100);
                Assert.AreEqual(ConsentOutcome.NotNow, Ask(state, "photo_ask@d0#" + mood).Outcome, mood.ToString());
            }
        }

        // ---- 照片放哪裡 ----

        [Test]
        public void Names_HaveTheDayTheVenueAndTheSequence()
        {
            Assert.AreEqual("photo_d12_park", PhotoStore.MemoryIdFor(12, "park"));
            Assert.AreEqual("photo_d12_park_03.png", PhotoStore.FileNameFor("photo_d12_park", 3));
            Assert.AreEqual("photo_d0_amusement_park_12.png", PhotoStore.FileNameFor(PhotoStore.MemoryIdFor(0, "amusement_park"), 12));
        }

        [Test]
        public void Photos_FollowTheSavePath_AndTestsWithoutAnOverrideWriteNothing()
        {
            string savedOverride = SaveSlot.PathOverride;
            bool savedTestMode = GameSettings.TestMode;
            string folder = Path.Combine(Path.GetTempPath(), "【自動測試】photo_store_" + Guid.NewGuid().ToString("N"));
            try
            {
                GameSettings.TestMode = true;
                SaveSlot.PathOverride = null;
                Assert.IsFalse(PhotoStore.WritesAllowed(out string why), "自動測試沒有換掉存檔的路徑：一張都不寫");
                StringAssert.Contains("PathOverride", why);

                SaveSlot.PathOverride = Path.Combine(folder, "save.json");
                Assert.IsTrue(PhotoStore.WritesAllowed(out _));
                Assert.AreEqual(Path.Combine(folder, PhotoStore.FolderName), PhotoStore.Folder, "照片在存檔旁邊的 Photos 資料夾");
                PhotoStore.Reload();

                // 預留、寫檔、收進索引
                PhotoEntry a = PhotoStore.Reserve("photo_d2_park", 2, "park", "StandPeace", "Smile", "【自動測試】");
                Assert.AreEqual(1, PhotoStore.CountFor("photo_d2_park"), "還在背景寫的也算張數");
                WriteDummy(PhotoStore.FullPath(a.file));
                PhotoStore.Complete(a, true);
                PhotoEntry b = PhotoStore.Reserve("photo_d2_park", 2, "park", "StandWave", "Laugh", "");
                WriteDummy(PhotoStore.FullPath(b.file));
                PhotoStore.Complete(b, true);
                Assert.AreEqual(new[] { 1, 2 }, PhotoStore.EntriesFor("photo_d2_park").Select(e => e.seq).ToArray());
                Assert.IsTrue(File.Exists(Path.Combine(PhotoStore.Folder, PhotoStore.IndexFileName)), "索引檔寫好了");

                // 檔案被刪掉：紀錄還在（相簿畫灰格子），不出錯
                File.Delete(PhotoStore.FullPath(a.file));
                Assert.IsFalse(PhotoStore.PhotoExists(a));
                Assert.AreEqual(2, PhotoStore.EntriesFor("photo_d2_park").Count);

                // 索引檔壞掉：照檔名找回來
                File.WriteAllText(Path.Combine(PhotoStore.Folder, PhotoStore.IndexFileName), "{ 這不是 JSON");
                PhotoStore.Reload();
                List<PhotoEntry> recovered = PhotoStore.EntriesFor("photo_d2_park");
                Assert.AreEqual(1, recovered.Count, "還在的那一張照檔名找回來");
                Assert.AreEqual(2, recovered[0].seq);
                Assert.AreEqual(2, recovered[0].day);
                Assert.AreEqual("park", recovered[0].venue);

                // 另一份存檔留下的同一個 id：第一次留下這筆回憶時收走——不刪，搬到 Photos\old\時間\（相簿裡看不到，檔案還在）
                PhotoStore.ResetMemory("photo_d2_park");
                Assert.AreEqual(0, PhotoStore.EntriesFor("photo_d2_park").Count);
                Assert.IsFalse(File.Exists(PhotoStore.FullPath(b.file)), "不在相簿的資料夾裡了");
                string oldRoot = Path.Combine(PhotoStore.Folder, PhotoStore.OldFolderName);
                Assert.IsTrue(Directory.Exists(oldRoot), "有 old 資料夾");
                Assert.AreEqual(1, Directory.GetFiles(oldRoot, b.file, SearchOption.AllDirectories).Length, "那一張搬到 old 底下，沒有被刪掉");
                PhotoStore.Reload();
                Assert.AreEqual(0, PhotoStore.EntriesFor("photo_d2_park").Count, "重新讀資料夾也不會把 old 底下的照片找回相簿");

                // 刪除：檔案和紀錄一起
                PhotoEntry c = PhotoStore.Reserve("photo_d9_cafe", 9, "cafe", "", "", "");
                WriteDummy(PhotoStore.FullPath(c.file));
                PhotoStore.Complete(c, true);
                Assert.IsTrue(PhotoStore.Delete(c));
                Assert.IsFalse(File.Exists(PhotoStore.FullPath(c.file)));
                Assert.AreEqual(0, PhotoStore.EntriesFor("photo_d9_cafe").Count);
            }
            finally
            {
                SaveSlot.PathOverride = savedOverride;
                GameSettings.TestMode = savedTestMode;
                PhotoStore.Reload();
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        static void WriteDummy(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var t = new Texture2D(4, 4);
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        // ---- 快門聲 ----

        [Test]
        public void ShutterSound_IsShort_NotSilent_AndNeverClips()
        {
            float[] samples = ShutterSound.Synthesize();
            Assert.AreEqual(Mathf.CeilToInt(ShutterSound.LengthSeconds * ShutterSound.SampleRate), samples.Length);
            float peak = samples.Max(Mathf.Abs);
            Assert.AreEqual(0.8f, peak, 0.01f, "最大音量 0.8（不會爆音）");
            double rms = Math.Sqrt(samples.Select(x => (double)x * x).Average());
            Assert.Greater(rms, 0.02, "聽得到");
            Assert.Less(Mathf.Abs(samples[0]), 0.05f, "開頭沒有爆音");
            Assert.Less(Mathf.Abs(samples[samples.Length - 1]), 0.01f, "結尾淡出");
            CollectionAssert.AreEqual(samples, ShutterSound.Synthesize(), "每次都一樣");
        }

        // ---- 姿勢、表情、她說的話 ----

        [Test]
        public void Poses_SixStandingThreeSeated_FourExpressions_EachPoseHasTwoOrThreeLines()
        {
            Assert.GreaterOrEqual(PhotoPoses.Standing.Length, 6);
            Assert.GreaterOrEqual(PhotoPoses.Seated.Length, 2);
            Assert.IsTrue(PhotoPoses.Standing.All(p => !p.Seated) && PhotoPoses.Seated.All(p => p.Seated));
            Assert.AreEqual(4, PhotoPoses.ExpressionCount);
            Assert.AreEqual(PhotoPoses.Standing.Length + PhotoPoses.Seated.Length, Enum.GetValues(typeof(PhotoPoseId)).Length);
            foreach (PhotoPoseDef pose in PhotoPoses.Standing.Concat(PhotoPoses.Seated))
            {
                Assert.IsFalse(string.IsNullOrEmpty(pose.Name), pose.Id.ToString());
                Assert.IsTrue(PhotoTexts.PoseLines.TryGetValue(pose.Id, out string[] lines), pose.Id + " 沒有她說的話");
                Assert.That(lines.Length, Is.InRange(2, 3), pose.Id.ToString());
                // 坐著的姿勢只能用坐著的擺法（手放在膝上），站著的不能
                foreach (HandPlacement h in new[] { pose.Left, pose.Right })
                    if (h == HandPlacement.LapRest) Assert.IsTrue(pose.Seated, pose.Id + "：站著不能把手放在膝上");
            }
            Assert.IsTrue(PhotoPoses.BoothPoses.All(id => PhotoPoses.Standing.Any(p => p.Id == id)));
        }

        [Test]
        public void HerLines_UseNi_NotTheFeminineForm_AndNoNames()
        {
            var all = new List<string>();
            foreach (string[] lines in PhotoTexts.PoseLines.Values) all.AddRange(lines);
            all.AddRange(PhotoTexts.ShutterLines);
            all.AddRange(PhotoTexts.ShutterLinesLovers);
            all.Add(File.ReadAllText(YarnPath));
            string feminine = "妳"; // 稱呼一律寫「你」
            foreach (string line in all) Assert.IsFalse(line.Contains(feminine), "稱呼一律寫「你」：" + line.Substring(0, Math.Min(40, line.Length)));
        }

        [Test]
        public void HumanoidMuscles_AllFingerHeadAndChestMusclesExist()
        {
            foreach (bool left in new[] { true, false })
                CollectionAssert.DoesNotContain(PhotoMuscles.Fingers(left), -1, (left ? "左手" : "右手") + "的手指肌肉名稱找不到");
            foreach (int m in new[] { PhotoMuscles.HeadNod, PhotoMuscles.HeadTilt, PhotoMuscles.NeckNod, PhotoMuscles.NeckTilt, PhotoMuscles.ChestTwist, PhotoMuscles.UpperChestTwist })
                Assert.GreaterOrEqual(m, 0);
            foreach (FingerShape shape in Enum.GetValues(typeof(FingerShape)))
            {
                float[] values = PhotoMuscles.Shape(shape);
                if (shape == FingerShape.Animated) Assert.IsNull(values);
                else Assert.AreEqual(20, values.Length, shape.ToString());
            }
        }

        // ---- 內容：同意請求的定義檔、對話檔 ----

        [Test]
        public void TakePhotoRequest_IsInTheContentLibrary_ValidAndAskableOnDates()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library);
            ConsentRequestDefinition d = library.ConsentDefinitions().SingleOrDefault(r => r.id == PhotoPermission.RequestId);
            Assert.IsNotNull(d, "內容清單裡要有 take_photo");
            CollectionAssert.IsEmpty(d.Validate(), "R6：至少一個會說不要的心情，也不能全部都說不要");
            CollectionAssert.IsSubsetOf(new[] { Mood.Tired, Mood.Stressed }, d.declineMoods, "累、壓力大的時候說今天不太想拍");
            Assert.IsFalse(d.isMilestone, "拍照不是里程碑");
            Assert.IsEmpty(d.companionDestination, "拍照不帶她去任何地方（R17）");
            Assert.LessOrEqual(d.askMinimumStage, RelationshipStage.Dating, "約會的時候開得了口");
            Assert.Greater(d.minimumTrust, 0, "關係還淺（信任不夠）時說還不太習慣被拍");
        }

        [Test]
        public void PhotoDialogue_Compiles_AndEveryRefusalOptionRespectsHer()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            CollectionAssert.IsSubsetOf(new[] { PhotoDialogue.AskNode, PhotoDialogue.OfferNode, "Photo_Yes", "Photo_Refused" }, library.dialogue.NodeNames,
                "對話專案要編譯成功、有拍照的節點");
            string text = File.ReadAllText(YarnPath);
            StringAssert.Contains("<<ask \"take_photo\">>", text);
            StringAssert.Contains("<<offer \"take_photo\"", text);
            // 被拒絕的那一段：每一個選項底下都是好好接受（R10）
            Match refused = Regex.Match(text, @"title:\s*Photo_Refused\s*\n---\n(?<body>.*?)\n===", RegexOptions.Singleline);
            Assert.IsTrue(refused.Success);
            string[] options = Regex.Split(refused.Groups["body"].Value, @"\n-> ").Skip(1).ToArray();
            Assert.GreaterOrEqual(options.Length, 1);
            foreach (string option in options) StringAssert.Contains("<<respect_refusal>>", option, "被拒絕之後的每一個選項都要好好接受：" + option.Split('\n')[0]);
            Assert.IsFalse(text.Contains("<<event"), "拍照的對話不需要事件自己的動作");
        }
    }
}
