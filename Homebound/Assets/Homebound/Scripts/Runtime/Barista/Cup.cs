using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 杯子（DESIGN.md §5 M5 第五批）：放在沖煮頭下面接咖啡、放到出杯的位置。裡面有多少、是哪一種、做得怎麼樣都記在它身上。
    /// 原點在杯底中心。有兩種：濃縮杯（放得進沖煮頭下面）和馬克杯（裝手沖；太高，放不進沖煮頭下面）。
    /// 手沖是從下壺倒進來的：拿著下壺對它「使用」（桌面按 E；VR 是在它上面傾斜下壺，見 <see cref="Server"/>）。
    /// </summary>
    public sealed class Cup : CarryItem, IToolTarget
    {
        Transform _liquid;
        float _capacityG = 90f;
        float _innerHeight = 0.05f;

        /// <summary>杯子的高度（公尺）：沖煮頭下面只放得下矮的。</summary>
        public float Height { get; private set; } = 0.058f;

        /// <summary>裡面有幾公克。</summary>
        public float LiquidG { get; private set; }
        public float CapacityG => _capacityG;
        public bool HasDrink => LiquidG > 0.5f;
        public DrinkKind Contents { get; private set; }
        /// <summary>這一杯的結果（做完才有；還在接、或是空的時候是 null）。</summary>
        public DrinkResult Result { get; private set; }
        /// <summary>這一杯是哪裡做的（<see cref="DrinkSources"/>；和 <see cref="Result"/> 一起設定、一起清掉）。</summary>
        public string Source { get; private set; } = string.Empty;

        public event Action<Cup> Changed;

        /// <summary>liquid 是代表液面的物件（底在杯底內側、往上長）；innerHeight 是裝滿時液面的高度（公尺）。</summary>
        public void SetupCup(Transform liquid, float capacityG, float innerHeight, float height)
        {
            _liquid = liquid;
            _capacityG = Mathf.Max(1f, capacityG);
            _innerHeight = innerHeight;
            Height = height;
            ShowLevel();
        }

        // ---- 從下壺倒進來（拿著下壺對杯子「使用」）----

        public bool CanUse(IGrabbable tool, out string reason)
        {
            // 手上拿的不是下壺：不關這個杯子的事（不顯示提示）
            reason = string.Empty;
            if (!(tool is Server server)) return false;
            if (IsHeld)
            {
                reason = "先把杯子放好";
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
            ((Server)tool).PourInto(this, float.MaxValue);
        }

        public string UseVerb(IGrabbable tool) => "倒進 " + InteractableName;

        /// <summary>接到 grams 公克（超過容量的滿出來，不算）。</summary>
        public void AddLiquid(float grams, DrinkKind kind)
        {
            if (grams <= 0f) return;
            // 做好的那一杯又拿去接：結果作廢，等這一次做完重新算
            Result = null;
            Source = string.Empty;
            Contents = kind;
            LiquidG = Mathf.Min(_capacityG, LiquidG + grams);
            ShowLevel();
            Changed?.Invoke(this);
        }

        public void SetResult(DrinkResult result, string source = null)
        {
            Result = result;
            Source = result != null && source != null ? source : string.Empty;
            Changed?.Invoke(this);
        }

        /// <summary>喝掉一部分（她試喝；0–1 是喝掉的比例）。</summary>
        public void Sip(float fraction)
        {
            LiquidG *= 1f - Mathf.Clamp01(fraction);
            ShowLevel();
            Changed?.Invoke(this);
        }

        public void Empty()
        {
            LiquidG = 0f;
            Result = null;
            Source = string.Empty;
            ShowLevel();
            Changed?.Invoke(this);
        }

        void ShowLevel()
        {
            if (_liquid == null) return;
            float fill = Mathf.Clamp01(LiquidG / _capacityG);
            _liquid.gameObject.SetActive(fill > 0.01f);
            Vector3 scale = _liquid.localScale;
            scale.y = Mathf.Max(0.001f, _innerHeight * fill);
            _liquid.localScale = scale;
        }
    }
}
