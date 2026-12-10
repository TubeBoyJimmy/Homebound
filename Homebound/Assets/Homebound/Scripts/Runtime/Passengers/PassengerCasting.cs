using System;
using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Passengers
{
    /// <summary>
    /// 「選角」：決定每一位乘客的外觀（臉、髮型、髮色、衣服、配色、身高），避免車上出現「複製人」
    /// （docs/passenger-integration-plan.md §3.4；你 2026-12-07 交代要避免太多複製人）。
    /// 只有邏輯，不碰 Unity 的物件：輸入是「有哪些部件」和「誰和誰相鄰」，輸出是每個位置的外觀。
    /// <para>規則（產生時就照規則排，不是事後才檢查）：</para>
    /// <list type="number">
    /// <item>同一節車廂裡，「臉＋髮型＋髮色＋衣服」的組合盡量不重複：先把所有組合洗成一副牌，一張一張發，整副發完才會重複。
    /// 配色不算在內（只換顏色不算不同的人）。
    /// 髮色其實也只是顏色：所以牌的順序是「每一種臉＋髮型＋衣服款式先各發一張，全部輪過一遍才發第二張」，
    /// 人數不超過款式的種數時，每個人的臉、髮型、衣服款式至少有一項和別人不同。</item>
    /// <item>相鄰的人（隔壁座位、站得很近）：衣服的款式不同；同性別的話，臉和髮型至少一項不同。
    /// 款式不夠用時（一個人周圍的人已經把所有款式都穿了）才會撞款，這時配色一定不同。</item>
    /// <item>同一張臉最多占同性別的 <c>ceil(人數 ÷ 臉的數量 × 1.5)</c> 人。</item>
    /// <item>同一款衣服的配色輪流用，整車的顏色盡量分散。</item>
    /// </list>
    /// 同樣的種子一定排出同樣的結果（<see cref="DeterministicRandom"/>）。
    /// <para>男主角（你）在合照裡入鏡之後（第八批 collect2；設計第 7.4 節）：牌堆裡拿掉和男主角「同一張臉、同一個髮型」的每一張牌
    /// （<see cref="Pool.ExcludedFaceHair"/>，不管髮色、衣服、配色），背景裡不會有一個和你一模一樣的人。衣服一樣、臉不一樣的照樣可以出現。</para>
    /// </summary>
    public static class PassengerCasting
    {
        /// <summary>一個部件來源（一個母版）：它的臉、髮型、衣服各算一個部件。</summary>
        public sealed class Part
        {
            public string Id;
            public PassengerSex Sex;
            /// <summary>臉的年齡段上限（決定能不能配灰髮、銀髮）。</summary>
            public int MaxAge;
            /// <summary>這套衣服可以上場（裙裝沒過 R16 的檢查時是 false：只借出臉和頭髮）。</summary>
            public bool OutfitUsable = true;
            /// <summary>這套衣服有幾種配色（至少 1）。</summary>
            public int PaletteCount = 1;
        }

        public sealed class HairColor
        {
            public string Id;
            public int MinAge;
        }

        /// <summary>可以用的部件。</summary>
        public sealed class Pool
        {
            public List<Part> Parts = new List<Part>();
            public List<HairColor> HairColors = new List<HairColor>();
            public float MaleShare = 0.55f;
            /// <summary>
            /// 男主角的臉和髮型是哪兩個母版的（<see cref="Part.Id"/>）：臉是這個、髮型是這個的牌一張都不發。兩個都是空的（預設）時不拿掉任何牌；
            /// 拿掉之後某個性別一張牌都不剩時照原本的發（不會壞）。
            /// </summary>
            public (string Face, string Hair) ExcludedFaceHair;

            /// <summary>這一張牌是不是男主角的臉＋髮型。</summary>
            public bool IsExcluded(int face, int hair) =>
                !string.IsNullOrEmpty(ExcludedFaceHair.Face) && !string.IsNullOrEmpty(ExcludedFaceHair.Hair)
                && face >= 0 && face < Parts.Count && hair >= 0 && hair < Parts.Count
                && Parts[face].Id == ExcludedFaceHair.Face && Parts[hair].Id == ExcludedFaceHair.Hair;

            public bool HasOutfit(PassengerSex sex)
            {
                foreach (Part p in Parts)
                    if (p.Sex == sex && p.OutfitUsable) return true;
                return false;
            }
        }

        /// <summary>一位乘客的外觀。Outfit、Hair、Face 是 <see cref="Pool.Parts"/> 的索引，HairColor 是 <see cref="Pool.HairColors"/> 的索引。</summary>
        public struct Look
        {
            public PassengerSex Sex;
            public int Outfit;
            public int Hair;
            public int Face;
            public int HairColor;
            public int Palette;
            /// <summary>身高在這個人可用範圍裡的位置（0–1）。</summary>
            public float HeightT;
            /// <summary>坐著時膝蓋開多少（0–1，在性別各自的範圍裡）。</summary>
            public float KneeT;
            /// <summary>站著時用哪一種站姿（0–1）。</summary>
            public float PoseT;

            /// <summary>「是不是同一個人」的鍵：臉、髮型、髮色、衣服（不含配色）。</summary>
            public (int, int, int, int) Key => (Face, Hair, HairColor, Outfit);

            /// <summary>不看任何顏色的樣子：臉、髮型、衣服款式。</summary>
            public (int, int, int) Shape => (Face, Hair, Outfit);
        }

        public sealed class Stats
        {
            /// <summary>相鄰的人穿同一款衣服的次數（款式不夠用時才會發生；這時配色不同）。</summary>
            public int NeighbourSameOutfit;
            /// <summary>相鄰的人穿同一款、同一個配色的次數（應該是 0）。</summary>
            public int NeighbourSameOutfitAndPalette;
            /// <summary>相鄰的同性別的人臉和髮型都一樣的次數。</summary>
            public int NeighbourSameFaceAndHair;
            /// <summary>整副牌發完、重新洗牌的次數（大於 0 表示開始出現同樣的組合）。</summary>
            public int Reshuffles;
            /// <summary>超過「同一張臉的上限」的次數。</summary>
            public int FaceCapExceeded;
            public int Male;
            public int Female;
            /// <summary>有幾種不同的「臉＋髮型＋髮色＋衣服」。</summary>
            public int DistinctKeys;
            /// <summary>有幾種不同的「臉＋髮型＋衣服款式」（不看髮色和配色）。款式的種數有限：人數超過時一定有人款式相同、只差顏色。</summary>
            public int DistinctShapes;
        }

        /// <summary>
        /// 替 count 個位置選角。neighbours[i] 是和第 i 個位置相鄰的位置（索引）；只看排在前面、已經選好的人。
        /// 沒有可以上場的衣服時回傳空的清單。
        /// </summary>
        public static List<Look> Cast(Pool pool, int count, IReadOnlyList<IReadOnlyList<int>> neighbours, DeterministicRandom rng, out Stats stats)
        {
            if (pool == null) throw new ArgumentNullException(nameof(pool));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            stats = new Stats();
            var looks = new List<Look>(count);
            bool male = pool.HasOutfit(PassengerSex.Male);
            bool female = pool.HasOutfit(PassengerSex.Female);
            if (count <= 0 || (!male && !female)) return looks;

            // 先決定每個位置的性別（之後算「同一張臉的上限」要用）
            var sexes = new PassengerSex[count];
            for (int i = 0; i < count; i++)
            {
                bool isMale = male && (!female || rng.Chance(pool.MaleShare));
                sexes[i] = isMale ? PassengerSex.Male : PassengerSex.Female;
                if (isMale) stats.Male++;
                else stats.Female++;
            }

            var decks = new Dictionary<PassengerSex, List<Look>>();
            var faceCap = new Dictionary<PassengerSex, int>();
            foreach (PassengerSex sex in new[] { PassengerSex.Female, PassengerSex.Male })
            {
                decks[sex] = new List<Look>();
                int faces = 0;
                foreach (Part p in pool.Parts)
                    if (p.Sex == sex) faces++;
                int people = sex == PassengerSex.Male ? stats.Male : stats.Female;
                faceCap[sex] = faces > 0 ? (int)Math.Ceiling(people / (double)faces * 1.5) : 0;
            }
            var faceCount = new int[pool.Parts.Count];
            var paletteNext = new int[pool.Parts.Count];
            var paletteOrder = new int[pool.Parts.Count][];
            for (int p = 0; p < pool.Parts.Count; p++)
            {
                int n = Math.Max(1, pool.Parts[p].PaletteCount);
                paletteOrder[p] = new int[n];
                for (int k = 0; k < n; k++) paletteOrder[p][k] = k;
                Shuffle(paletteOrder[p], rng);
            }
            var keys = new HashSet<(int, int, int, int)>();
            var shapes = new HashSet<(int, int, int)>();

            for (int i = 0; i < count; i++)
            {
                PassengerSex sex = sexes[i];
                IReadOnlyList<int> near = neighbours != null && i < neighbours.Count ? neighbours[i] : null;

                // 找第一張完全合規的牌（自己的性別找不到就換另一個性別試一次；例如旁邊的人已經把這個性別的衣服款式穿完了）。
                // 還是沒有：周圍的人已經把所有款式都穿了。這時寧可撞款（配色會錯開），也不要「同一張臉、同一個髮型」坐在一起——
                // 人看的是臉和頭髮。所以放寬的順序是：臉的上限 → 衣服款式 → 最後才是臉和髮型。
                PassengerSex other = sex == PassengerSex.Male ? PassengerSex.Female : PassengerSex.Male;
                bool both = male && female;
                int pick = PickCard(pool, sex, decks, looks, near, faceCount, faceCap, rng, stats, needOutfit: true);
                if (pick < 0 && both)
                {
                    int second = PickCard(pool, other, decks, looks, near, faceCount, faceCap, rng, stats, needOutfit: true);
                    if (second >= 0) pick = SwitchSex(ref sex, other, second, stats);
                }
                if (pick < 0) pick = PickCard(pool, sex, decks, looks, near, faceCount, faceCap, rng, stats, needOutfit: false);
                if (pick < 0 && both)
                {
                    int second = PickCard(pool, other, decks, looks, near, faceCount, faceCap, rng, stats, needOutfit: false);
                    if (second >= 0) pick = SwitchSex(ref sex, other, second, stats);
                }
                List<Look> deck = decks[sex];
                // 連「臉和髮型不同」都做不到（牌快發完了）：挑撞款最少的
                if (pick < 0) pick = LeastClashing(deck, looks, near, faceHairOnly: false);
                Look look = deck[pick];
                deck.RemoveAt(pick);

                if (near != null)
                    foreach (int j in near)
                    {
                        if (j < 0 || j >= looks.Count) continue;
                        if (looks[j].Outfit == look.Outfit) stats.NeighbourSameOutfit++;
                        if (looks[j].Sex == look.Sex && looks[j].Face == look.Face && looks[j].Hair == look.Hair) stats.NeighbourSameFaceAndHair++;
                    }
                if (faceCount[look.Face] >= faceCap[sex]) stats.FaceCapExceeded++;
                faceCount[look.Face]++;

                // 配色輪流用；穿同一款的鄰居用過的配色先跳過
                int[] order = paletteOrder[look.Outfit];
                int chosen = order[paletteNext[look.Outfit] % order.Length];
                for (int step = 0; step < order.Length; step++)
                {
                    int candidate = order[(paletteNext[look.Outfit] + step) % order.Length];
                    if (!NeighbourWears(looks, near, look.Outfit, candidate))
                    {
                        chosen = candidate;
                        paletteNext[look.Outfit] += step;
                        break;
                    }
                }
                look.Palette = chosen;
                paletteNext[look.Outfit]++;
                if (NeighbourWears(looks, near, look.Outfit, look.Palette)) stats.NeighbourSameOutfitAndPalette++;
                look.HeightT = (float)rng.NextDouble();
                look.KneeT = (float)rng.NextDouble();
                look.PoseT = (float)rng.NextDouble();
                looks.Add(look);
                keys.Add(look.Key);
                shapes.Add(look.Shape);
            }
            stats.DistinctKeys = keys.Count;
            stats.DistinctShapes = shapes.Count;
            return looks;
        }

        /// <summary>
        /// 洗好的牌重新排：每一種「臉＋髮型＋衣服款式」的第一張，都排在任何一種的第二張前面（同一輪裡照洗牌的順序）。
        /// 這樣款式會先全部輪過一遍，才開始出現「款式相同、只差髮色」的人。
        /// </summary>
        static void SpreadShapes(List<Look> deck)
        {
            var seen = new Dictionary<(int, int, int), int>();
            var order = new List<(int round, int index)>(deck.Count);
            for (int i = 0; i < deck.Count; i++)
            {
                seen.TryGetValue(deck[i].Shape, out int round);
                seen[deck[i].Shape] = round + 1;
                order.Add((round, i));
            }
            order.Sort((a, b) => a.round != b.round ? a.round.CompareTo(b.round) : a.index.CompareTo(b.index));
            var copy = new List<Look>(deck);
            for (int i = 0; i < order.Count; i++) deck[i] = copy[order[i].index];
        }

        static int SwitchSex(ref PassengerSex sex, PassengerSex other, int pick, Stats stats)
        {
            if (sex == PassengerSex.Male) { stats.Male--; stats.Female++; }
            else { stats.Female--; stats.Male++; }
            sex = other;
            return pick;
        }

        /// <summary>
        /// 從這個性別的牌堆找一張牌（牌堆空了先重新洗一副）；找不到回傳 -1。
        /// needOutfit = true：相鄰的人衣服款式不同、同性別的臉和髮型不全同（先守住臉的上限，守不住再放寬上限）。
        /// needOutfit = false：只要求臉和髮型不全同，從裡面挑撞款最少的。
        /// </summary>
        static int PickCard(Pool pool, PassengerSex sex, Dictionary<PassengerSex, List<Look>> decks, List<Look> looks, IReadOnlyList<int> near,
            int[] faceCount, Dictionary<PassengerSex, int> faceCap, DeterministicRandom rng, Stats stats, bool needOutfit)
        {
            List<Look> deck = decks[sex];
            if (deck.Count == 0)
            {
                FillDeck(pool, sex, deck);
                Shuffle(deck, rng);
                SpreadShapes(deck);
                if (looks.Exists(l => l.Sex == sex)) stats.Reshuffles++;
            }
            if (!needOutfit) return LeastClashing(deck, looks, near, faceHairOnly: true);
            int cap = faceCap[sex];
            int pick = FindCard(deck, looks, near, faceCount, cap, needOutfit: true, needFaceHair: true, needCap: true);
            if (pick < 0) pick = FindCard(deck, looks, near, faceCount, cap, needOutfit: true, needFaceHair: true, needCap: false);
            return pick;
        }

        /// <summary>
        /// 撞款的鄰居最少的那張牌。faceHairOnly = true 時只看「和同性別的鄰居臉、髮型不全同」的牌，一張都沒有回傳 -1；
        /// false 時每張牌都算（一定回傳一張）。
        /// </summary>
        static int LeastClashing(List<Look> deck, List<Look> looks, IReadOnlyList<int> near, bool faceHairOnly)
        {
            int best = faceHairOnly ? -1 : 0;
            int bestClashes = int.MaxValue;
            for (int c = 0; c < deck.Count && bestClashes > 0; c++)
            {
                Look card = deck[c];
                int clashes = 0;
                bool twin = false;
                if (near != null)
                    foreach (int j in near)
                    {
                        if (j < 0 || j >= looks.Count) continue;
                        Look o = looks[j];
                        if (o.Outfit == card.Outfit) clashes++;
                        if (o.Sex == card.Sex && o.Face == card.Face && o.Hair == card.Hair) twin = true;
                    }
                if (faceHairOnly && twin) continue;
                if (clashes < bestClashes)
                {
                    bestClashes = clashes;
                    best = c;
                }
            }
            return best;
        }

        static bool NeighbourWears(List<Look> looks, IReadOnlyList<int> near, int outfit, int palette)
        {
            if (near == null) return false;
            foreach (int j in near)
                if (j >= 0 && j < looks.Count && looks[j].Outfit == outfit && looks[j].Palette == palette) return true;
            return false;
        }

        /// <summary>一個性別所有的「臉＋髮型＋髮色＋衣服」組合（男主角的臉＋髮型那幾張不放；放了之後一張都不剩時照原本的放）。</summary>
        static void FillDeck(Pool pool, PassengerSex sex, List<Look> deck)
        {
            FillDeck(pool, sex, deck, exclude: true);
            if (deck.Count == 0) FillDeck(pool, sex, deck, exclude: false);
        }

        static void FillDeck(Pool pool, PassengerSex sex, List<Look> deck, bool exclude)
        {
            for (int outfit = 0; outfit < pool.Parts.Count; outfit++)
            {
                Part o = pool.Parts[outfit];
                if (o.Sex != sex || !o.OutfitUsable) continue;
                for (int face = 0; face < pool.Parts.Count; face++)
                {
                    Part f = pool.Parts[face];
                    if (f.Sex != sex) continue;
                    for (int hair = 0; hair < pool.Parts.Count; hair++)
                    {
                        if (pool.Parts[hair].Sex != sex) continue;
                        if (exclude && pool.IsExcluded(face, hair)) continue;
                        int colours = Math.Max(1, pool.HairColors.Count);
                        for (int colour = 0; colour < colours; colour++)
                        {
                            if (pool.HairColors.Count > 0 && f.MaxAge < pool.HairColors[colour].MinAge) continue;
                            deck.Add(new Look { Sex = sex, Outfit = outfit, Hair = hair, Face = face, HairColor = pool.HairColors.Count > 0 ? colour : -1 });
                        }
                    }
                }
            }
        }

        static int FindCard(List<Look> deck, List<Look> looks, IReadOnlyList<int> near, int[] faceCount, int cap,
            bool needOutfit, bool needFaceHair, bool needCap)
        {
            for (int c = 0; c < deck.Count; c++)
            {
                Look card = deck[c];
                if (needCap && faceCount[card.Face] >= cap) continue;
                bool ok = true;
                if (near != null)
                    foreach (int j in near)
                    {
                        if (j < 0 || j >= looks.Count) continue;
                        Look other = looks[j];
                        if (needOutfit && other.Outfit == card.Outfit) { ok = false; break; }
                        if (needFaceHair && other.Sex == card.Sex && other.Face == card.Face && other.Hair == card.Hair) { ok = false; break; }
                    }
                if (ok) return c;
            }
            return -1;
        }

        static void Shuffle<T>(IList<T> list, DeterministicRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
