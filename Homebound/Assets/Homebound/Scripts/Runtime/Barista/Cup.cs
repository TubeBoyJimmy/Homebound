using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 杯子（DESIGN.md §5 M5 第五批；吧台第二輪 B 段改成「記成分」）：放在沖煮頭下面接咖啡、放到出杯的位置。裡面有什麼、是哪一種、做得怎麼樣都記在它身上。
    /// 原點在杯底中心。杯型：濃縮杯、馬克杯、卡布奇諾杯、拿鐵杯（<see cref="CupType"/>）。
    /// <list type="bullet">
    /// <item>裡面的東西是成分（<see cref="Ingredients"/>：濃縮、手沖、熱水、牛奶和泡、可可、冰）；是哪一種飲品、幾分由 <see cref="DrinkBuild"/> 算
    /// （<see cref="Built"/>），台詞、點單、指引照舊讀 <see cref="Result"/>（<see cref="DrinkResult"/>）。</item>
    /// <item><see cref="AddLiquid"/>（濃縮、手沖）留著當捷徑：現有的呼叫和測試不用改。接著濃縮、手沖的時候 <see cref="Result"/> 是 null，
    /// 做完（<see cref="SetResult"/>）才有。</item>
    /// <item>手沖是從下壺倒進來的（拿著下壺對它按 E；VR 在它上面傾斜下壺，見 <see cref="Server"/>）；濃縮杯裡的濃縮也可以倒進另一個杯子（美式）。</item>
    /// <item>空的杯子放回溫杯區時倒扣（使用者 2026-12-10 18:55：「咖啡機上的杯子應該要反著蓋住」）；拿起來、放到滴水盤、出杯的位置都是正的。
    /// 卡布奇諾杯放到出杯的位置時自動墊一個杯碟（杯碟不放在咖啡機上）。</item>
    /// </list>
    /// </summary>
    public sealed class Cup : CarryItem, IToolTarget, IHandDriven, IRestsInverted
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        BarStation _station;
        Transform _liquid;
        Renderer[] _liquidRenderers;
        MaterialPropertyBlock _block;
        Transform _saucer;
        float _capacityG = 90f;
        float _innerHeight = 0.05f;
        float _surfaceBottomRadius;
        float _surfaceTopRadius;
        float _surfaceBaseRadius;
        CupContents _ingredients;
        CupKind _kind = CupKind.EspressoCup;
        bool _shotPending;
        bool _pourOverPending;
        float _drunk;
        DrinkResult _override;

        /// <summary>杯子的高度（公尺）：沖煮頭下面只放得下矮的。卡布杯不連杯碟。</summary>
        public float Height { get; private set; } = 0.058f;
        /// <summary>杯口的內半徑（倒東西、攪拌、量匙要在這個範圍裡）。</summary>
        public float MouthRadius { get; private set; } = 0.03f;
        /// <summary>杯型（濃縮杯、馬克杯、卡布杯、拿鐵杯）。和 <see cref="CarryItem.Kind"/>（拿得起來的東西是哪一種）不一樣。</summary>
        public CupKind CupType => _kind;
        /// <summary>裡面的成分（吧台第二輪）。</summary>
        public CupContents Ingredients => _ingredients ??= new CupContents(_kind, Mathf.Max(1f, _capacityG));
        /// <summary>成分算出來的一杯（空杯是 null）。</summary>
        public BuiltDrink Built { get; private set; }

        /// <summary>裡面有幾公克的液體（濃縮、手沖、熱水、冷水、牛奶；她喝掉的扣掉）。</summary>
        public float LiquidG => Ingredients.LiquidG * (1f - _drunk);
        public float CapacityG => _capacityG;
        public bool HasDrink => LiquidG > 0.5f;
        /// <summary>杯子幾成滿（體積 ÷ 容量；牛奶的泡也算）。</summary>
        public float FillRatio => Ingredients.VolumeMl(Milk) * (1f - _drunk) / Mathf.Max(1f, _capacityG);
        /// <summary>最後放進來的是哪一種（舊的說法；做好之後是這一杯算出來的種類）。</summary>
        public DrinkKind Contents { get; private set; }
        /// <summary>這一杯的結果（做完才有；還在接、或是空的時候是 null）。</summary>
        public DrinkResult Result { get; private set; }
        /// <summary>這一杯是哪裡做的（<see cref="DrinkSources"/>；和 <see cref="Result"/> 一起設定、一起清掉）。</summary>
        public string Source { get; private set; } = string.Empty;
        /// <summary>空杯（什麼都沒有）放回溫杯區時倒扣。</summary>
        public bool RestsInverted => Ingredients.IsEmpty(Milk) && !HasDrink;
        public float InvertedHeight => Height;
        /// <summary>倒扣著（溫杯區上的空杯）：倒不進東西，要先拿起來。</summary>
        public bool IsUpsideDown => Vector3.Dot(transform.up, Vector3.up) < 0f;

        public event Action<Cup> Changed;

        MilkSettings Milk => _station != null ? _station.Milk : FallbackMilk;
        static readonly MilkSettings FallbackMilk = new MilkSettings();

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => string.Empty;

        /// <summary>liquid 是代表液面的物件（底在杯底內側、往上長）；innerHeight 是裝滿時液面的高度（公尺）。</summary>
        public void SetupCup(Transform liquid, float capacityG, float innerHeight, float height)
        {
            _liquid = liquid;
            _liquidRenderers = liquid != null ? liquid.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
            _capacityG = Mathf.Max(1f, capacityG);
            _innerHeight = innerHeight;
            Height = height;
            _ingredients = new CupContents(_kind, _capacityG);
            ShowLevel();
        }

        /// <summary>
        /// 吧台第二輪：杯型、杯口的內半徑、吧台（牛奶的數字在吧台的設定裡）；寬口的杯子（拿鐵杯、卡布杯）液面越高越寬：
        /// 液面的外觀照杯子內側在那個高度的半徑放大（surfaceBaseRadius 是液面外觀本身的半徑；0 就是不放大，例如方塊版）。
        /// saucer 是卡布杯的杯碟（放到出杯的位置時才打開；沒有就是 null）。
        /// </summary>
        public void SetupKind(BarStation station, CupKind kind, float mouthRadius, float surfaceBaseRadius, float bottomRadius, float topRadius, Transform saucer)
        {
            _station = station;
            _kind = kind;
            MouthRadius = mouthRadius;
            _surfaceBaseRadius = surfaceBaseRadius;
            _surfaceBottomRadius = bottomRadius;
            _surfaceTopRadius = topRadius;
            _saucer = saucer;
            if (_saucer != null) _saucer.gameObject.SetActive(false);
            _ingredients = new CupContents(_kind, _capacityG);
            Rebuild();
        }

        // ---- 從下壺、濃縮杯倒進來（拿著它們對杯子「使用」） ----

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (tool is Cup source)
            {
                // 濃縮杯裡的濃縮倒進這一杯（美式、冰飲）
                if (source == this || !source.HasDrink || source.Ingredients.EspressoG < 0.5f) return false;
                if (IsHeld)
                {
                    reason = "先把杯子放好";
                    return false;
                }
                if (IsUpsideDown)
                {
                    reason = UpsideDownReason;
                    return false;
                }
                if (source.Result == null)
                {
                    reason = "濃縮還沒做好";
                    return false;
                }
                reason = null;
                return true;
            }
            // 手上拿的不是下壺：不關這個杯子的事（不顯示提示）
            if (!(tool is Server server)) return false;
            if (IsHeld)
            {
                reason = "先把杯子放好";
                return false;
            }
            if (IsUpsideDown)
            {
                reason = UpsideDownReason;
                return false;
            }
            if (!server.HasDrink)
            {
                reason = "下壺是空的";
                return false;
            }
            if (LiquidG >= _capacityG - 1f)
            {
                reason = "杯子已經滿了";
                return false;
            }
            reason = null;
            return true;
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            if (tool is Cup source)
            {
                source.PourEspressoInto(this, float.MaxValue);
                return;
            }
            ((Server)tool).PourInto(this, float.MaxValue);
        }

        internal const string UpsideDownReason = "杯子倒扣著：先拿起來放好";

        public string UseVerb(IGrabbable tool) => tool is Cup ? "把濃縮倒進 " + InteractableName : "倒進 " + InteractableName;

        /// <summary>把這一杯的濃縮倒 maxGrams 公克進另一個杯子（連同結果、哪一台做的）。回傳倒了多少。</summary>
        public float PourEspressoInto(Cup target, float maxGrams)
        {
            if (target == null || target == this) return 0f;
            CupContents mine = Ingredients;
            float grams = Mathf.Min(maxGrams, mine.EspressoG * (1f - _drunk));
            if (grams <= 0f) return 0f;
            DrinkResult result = mine.Espresso;
            string source = mine.EspressoSource;
            target.Ingredients.AddEspresso(grams);
            if (result != null) target.Ingredients.SetEspresso(result, source);
            target.Contents = DrinkKind.Espresso;
            target.Rebuild();
            float left = mine.EspressoG - grams;
            if (left < 0.5f)
            {
                Empty();
            }
            else
            {
                // 剩下的濃縮：成分重新記一次（同一份結果）
                mine.Clear();
                mine.AddEspresso(left);
                if (result != null) mine.SetEspresso(result, source);
                Rebuild();
            }
            if (_station != null) _station.Sound.Raise(BarCue.EspressoIntoCup, target.transform.position, target.InteractableName, grams);
            return grams;
        }

        // ---- 成分 ----

        /// <summary>接到 grams 公克的濃縮或手沖（舊的捷徑；超過容量的滿出來，不算）。接著的時候結果是 null，做完（<see cref="SetResult"/>）才有。</summary>
        public void AddLiquid(float grams, DrinkKind kind)
        {
            if (grams <= 0f) return;
            CupContents c = Ingredients;
            grams = Mathf.Min(grams, Mathf.Max(0f, _capacityG - c.VolumeMl(Milk)));
            Contents = kind;
            if (kind == DrinkKind.PourOver)
            {
                if (!_pourOverPending) c.ClearPourOverResult();
                _pourOverPending = true;
                c.AddPourOver(grams);
            }
            else
            {
                // 做好的那一杯又拿去接：結果作廢，等這一次做完重新算
                if (!_shotPending) c.ClearEspressoResult();
                _shotPending = true;
                c.AddEspresso(grams);
            }
            _override = null;
            Rebuild();
        }

        /// <summary>
        /// 這一次萃取（或這一壺手沖）的結果。舊的捷徑：濃縮、手沖的結果記進成分；其他種類（測試直接設定一杯拿鐵之類）原樣當作這一杯的結果。
        /// </summary>
        public void SetResult(DrinkResult result, string source = null)
        {
            CupContents c = Ingredients;
            _override = null;
            if (result == null)
            {
                c.ClearEspressoResult();
                c.ClearPourOverResult();
            }
            else if (result.Kind == DrinkKind.Espresso)
            {
                c.SetEspresso(result, source ?? string.Empty);
                _shotPending = false;
            }
            else if (result.Kind == DrinkKind.PourOver)
            {
                c.SetPourOver(result);
                _pourOverPending = false;
            }
            else
            {
                _override = result;
            }
            Rebuild();
            if (_override != null)
            {
                Result = _override;
                Source = source ?? string.Empty;
                Contents = result.Kind;
                Changed?.Invoke(this);
            }
        }

        /// <summary>倒進一份牛奶（從奶缸 <see cref="MilkSteam.Pour"/>，或冷牛奶 <see cref="MilkPour.Cold"/>）。滿出來的照樣記（評分時算成滿出來），外觀停在杯口。</summary>
        public void AddMilk(MilkPour pour)
        {
            if (pour.MilkG <= 0f) return;
            Ingredients.AddMilk(pour);
            _override = null;
            Rebuild();
        }

        public void AddHotWater(float grams)
        {
            if (grams <= 0f) return;
            Ingredients.AddHotWater(grams);
            _override = null;
            Rebuild();
        }

        public void AddCocoa(float grams)
        {
            if (grams <= 0f) return;
            Ingredients.AddCocoa(grams);
            _override = null;
            Rebuild();
        }

        /// <summary>用攪拌匙攪了 turns 圈。</summary>
        public void Stir(float turns)
        {
            if (turns <= 0f) return;
            Ingredients.Stir(turns);
            Rebuild();
        }

        /// <summary>喝掉一部分（她試喝；0–1 是喝掉的比例）。結果不變。</summary>
        public void Sip(float fraction)
        {
            _drunk = 1f - (1f - _drunk) * (1f - Mathf.Clamp01(fraction));
            ShowLevel();
            Changed?.Invoke(this);
        }

        public void Empty()
        {
            Ingredients.Clear();
            _shotPending = false;
            _pourOverPending = false;
            _drunk = 0f;
            _override = null;
            Built = null;
            Result = null;
            Source = string.Empty;
            ShowLevel();
            Changed?.Invoke(this);
            if (Socket != null) Socket.Repose(this);
        }

        /// <summary>成分變了：重新算這一杯（一次很便宜），更新外觀。</summary>
        void Rebuild()
        {
            MilkSettings s = Milk;
            CupContents c = Ingredients;
            if (c.IsEmpty(s))
            {
                Built = null;
                Result = _override;
            }
            else
            {
                Built = DrinkBuild.Evaluate(c, s);
                bool pending = (_shotPending && c.Espresso == null) || (_pourOverPending && c.PourOver == null);
                Result = _override ?? (pending ? null : DrinkBuild.AsResult(Built, c, s));
                if (Result != null && _override == null) Contents = Result.Kind;
            }
            Source = Result != null && _override == null ? (Result.Kind == DrinkKind.PourOver ? DrinkSources.PourOver : c.EspressoSource) : Source;
            if (Result == null && _override == null) Source = string.Empty;
            ShowLevel();
            Changed?.Invoke(this);
            // 溫杯區上的杯子：空的倒扣、有東西的正放
            if (Socket != null && Socket.InvertsEmpty) Socket.Repose(this);
        }

        // ---- VR：濃縮杯在另一個杯子上方傾斜，倒進去（美式、冰飲） ----

        public void DriveByPointer(in PointerDrive pointer)
        {
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || deltaTime <= 0f || Ingredients.EspressoG < 0.5f) return;
            if (Vector3.Angle(transform.up, Vector3.up) < 75f) return;
            Vector3 lip = transform.position + transform.up * Height;
            foreach (Cup cup in _station.Cups)
            {
                if (cup == null || cup == this || cup.IsHeld || cup.IsUpsideDown) continue;
                Vector3 mouth = cup.transform.position + cup.transform.up * cup.Height;
                if (Vector2.Distance(new Vector2(lip.x, lip.z), new Vector2(mouth.x, mouth.z)) > cup.MouthRadius + 0.01f) continue;
                if (lip.y < mouth.y - 0.02f || lip.y > mouth.y + 0.20f) continue;
                PourEspressoInto(cup, 60f * deltaTime);
                return;
            }
        }

        // ---- 放上去、拿起來（倒扣、杯碟） ----

        protected internal override void OnPlaced(ItemSocket socket)
        {
            // 卡布奇諾杯放到出杯的位置：墊一個杯碟（杯碟不放在咖啡機上）
            bool saucer = _saucer != null && socket != null && socket.Surface == BarSurface.Serving;
            if (_saucer != null && _saucer.gameObject.activeSelf != saucer) _saucer.gameObject.SetActive(saucer);
        }

        public override void OnGrabbed(HandSide hand)
        {
            if (_saucer != null && _saucer.gameObject.activeSelf) _saucer.gameObject.SetActive(false);
            base.OnGrabbed(hand);
        }

        // ---- 外觀 ----

        void ShowLevel()
        {
            if (_liquid == null) return;
            MilkSettings s = Milk;
            float fill = Mathf.Clamp01(_ingredients != null ? _ingredients.VolumeMl(s) * (1f - _drunk) / _capacityG : 0f);
            _liquid.gameObject.SetActive(fill > 0.01f);
            Vector3 scale = _liquid.localScale;
            scale.y = Mathf.Max(0.001f, _innerHeight * fill);
            if (_surfaceBaseRadius > 0f)
            {
                // 寬口的杯子：液面跟著杯子內側變寬（液面的外觀只畫頂面）
                float r = Mathf.Lerp(_surfaceBottomRadius, _surfaceTopRadius, fill);
                scale.x = scale.z = r / _surfaceBaseRadius;
            }
            _liquid.localScale = scale;
            Tint();
        }

        /// <summary>液面的顏色照裡面是什麼：濃縮的咖啡色、拿鐵和卡布的奶泡、熱可可、美式、牛奶（材質共用，只改這一個 Renderer 的顏色）。</summary>
        void Tint()
        {
            if (_liquidRenderers == null || _liquidRenderers.Length == 0 || _ingredients == null) return;
            Color? color = null;
            CupContents c = _ingredients;
            float trace = Milk.traceG;
            if (c.MilkG >= trace)
            {
                if (c.CocoaG >= trace) color = new Color(0.55f, 0.36f, 0.24f);
                else if (c.EspressoG >= trace) color = c.FoamMl > 5f ? new Color(0.93f, 0.88f, 0.80f) : new Color(0.74f, 0.56f, 0.40f);
                else color = new Color(0.95f, 0.94f, 0.90f);
            }
            else if (c.CocoaG >= trace) color = new Color(0.30f, 0.17f, 0.10f);
            else if (c.HotWaterG >= trace && c.EspressoG < trace && c.PourOverG < trace) color = new Color(0.80f, 0.86f, 0.90f);
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer r in _liquidRenderers)
            {
                if (r == null) continue;
                if (color == null)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color.Value);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
