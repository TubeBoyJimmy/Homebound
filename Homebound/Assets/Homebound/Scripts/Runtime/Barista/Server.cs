using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 下壺（DESIGN.md §5 M5 第五批）：放在電子秤上、濾杯的正下方接手沖。沖好之後拿起來（這一刻算出這一壺的結果），倒進馬克杯。
    /// 原點在壺底中心。
    /// <list type="bullet">
    /// <item>桌面：拿著它對準杯子按 E，整壺倒進去。</item>
    /// <item>VR：拿著它在杯子上方傾斜，慢慢倒進去（傾斜越多倒越快）。</item>
    /// </list>
    /// </summary>
    public sealed class Server : CarryItem, IHandDriven
    {
        /// <summary>VR：傾斜超過這個角度開始倒；到 <see cref="FullTilt"/> 度是最快（每秒 <see cref="MaxPourGPerSecond"/> 公克）。</summary>
        float StartTilt => _station.Feel.serverStartTilt;
        float FullTilt => _station.Feel.serverFullTilt;
        float MaxPourGPerSecond => _station.Feel.serverMaxPourGPerSecond;

        BarStation _station;
        Transform _liquid;
        float _capacityG = 400f;
        float _innerHeight = 0.09f;

        public float LiquidG { get; private set; }
        public bool HasDrink => LiquidG > 0.5f;
        /// <summary>這一壺的結果（從秤上拿起來時算的；空的時候是 null）。</summary>
        public DrinkResult Result { get; private set; }

        public event Action<Server> Changed;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => HasDrink ? "對準杯子按 E：倒進去" : string.Empty;

        public void SetupServer(BarStation station, Transform liquid, float capacityG, float innerHeight)
        {
            _station = station;
            _liquid = liquid;
            _capacityG = capacityG;
            _innerHeight = innerHeight;
            ShowLevel();
        }

        public void AddLiquid(float grams)
        {
            if (grams <= 0f) return;
            Result = null;
            LiquidG = Mathf.Min(_capacityG, LiquidG + grams);
            ShowLevel();
            Changed?.Invoke(this);
        }

        public void SetResult(DrinkResult result)
        {
            Result = result;
            Changed?.Invoke(this);
        }

        public void Empty()
        {
            LiquidG = 0f;
            Result = null;
            ShowLevel();
            Changed?.Invoke(this);
        }

        /// <summary>倒進杯子，最多 maxGrams 公克（也受杯子剩下的容量限制）。回傳倒了多少。</summary>
        public float PourInto(Cup cup, float maxGrams)
        {
            if (cup == null || !HasDrink) return 0f;
            float grams = Mathf.Min(maxGrams, LiquidG, cup.CapacityG - cup.LiquidG);
            if (grams <= 0f) return 0f;
            DrinkResult result = Result;
            cup.AddLiquid(grams, DrinkKind.PourOver);
            if (result != null) cup.SetResult(result, DrinkSources.PourOver);
            LiquidG -= grams;
            if (LiquidG < 0.5f)
            {
                LiquidG = 0f;
                Result = null;
            }
            ShowLevel();
            Changed?.Invoke(this);
            return grams;
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || !HasDrink) return;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            if (tilt < StartTilt) return;
            // 壺口在哪個杯子的正上方（杯子要放好，不在手上）
            Vector3 lip = transform.position + transform.up * _innerHeight;
            foreach (Cup cup in _station.Cups)
            {
                if (cup == null || cup.IsHeld) continue;
                Vector3 mouth = cup.transform.position + Vector3.up * cup.Height;
                float sideways = Vector2.Distance(new Vector2(lip.x, lip.z), new Vector2(mouth.x, mouth.z));
                if (sideways > 0.07f || lip.y < mouth.y - 0.02f || lip.y > mouth.y + 0.30f) continue;
                float rate = MaxPourGPerSecond * Mathf.InverseLerp(StartTilt, FullTilt, tilt);
                PourInto(cup, rate * deltaTime);
                return;
            }
        }

        void ShowLevel()
        {
            if (_liquid == null) return;
            float fill = Mathf.Clamp01(LiquidG / _capacityG);
            _liquid.gameObject.SetActive(fill > 0.005f);
            Vector3 scale = _liquid.localScale;
            scale.y = Mathf.Max(0.001f, _innerHeight * fill);
            _liquid.localScale = scale;
        }
    }
}
