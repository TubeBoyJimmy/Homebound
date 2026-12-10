using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 後櫃的牛奶冰箱（吧台第二輪 B 段，使用者 2026-12-10 第 6 點「吧台後方可以放一些備料的（如牛奶…）」；設計 §2.2、§2.4、§3.3）：
    /// 後櫃一格的檯下冷藏櫃，不鏽鋼門、橫向把手；門內側的門架上兩瓶牛奶（沒有字），下層是布丁、包好的三明治（第三段才會用，現在是外觀）。
    /// <list type="bullet">
    /// <item>門是一個 <see cref="HingeControl"/>（鉸鏈在右邊，門往工作走道那一側開）：VR 握住把手往外拉；桌面對準門按 E 開、再按一次關
    /// （<see cref="FridgeDoorPanel"/>；對準把手按住左鍵拖也可以）。</item>
    /// <item>門開著超過 <see cref="MilkSettings.fridgeAutoCloseSeconds"/> 秒（設計：20 秒）、沒有人握著，會自己慢慢關上。</item>
    /// <item>牛奶瓶放在門架上：門關著的時候拿不到。拿出來倒進奶缸，再放回門架（放開它也會自己飛回去）。</item>
    /// </list>
    /// 位置照咖啡廳的 <c>CafeSpec.MilkFridgeDoor</c>（換算成吧台座標，<see cref="BaristaLayout.FridgeHinge"/>）。
    /// </summary>
    public sealed class MilkFridge : MonoBehaviour
    {
        BarStation _station;
        HingeControl _door;
        float _target = -1f;
        float _openFor;
        bool _wasOpen;

        public HingeControl Door => _door;
        public FridgeDoorPanel Panel { get; private set; }
        public readonly List<MilkBottle> Bottles = new List<MilkBottle>();
        public readonly List<ItemSocket> Shelves = new List<ItemSocket>();
        /// <summary>門開著（開到 <see cref="MilkSettings.fridgeOpenDegrees"/> 度以上）。</summary>
        public bool IsOpen => _door != null && _station != null && _door.Angle >= _station.Milk.fridgeOpenDegrees;
        /// <summary>還有牛奶（任何一瓶）。</summary>
        public bool HasMilk
        {
            get
            {
                foreach (MilkBottle b in Bottles)
                    if (b != null && b.HasMilk) return true;
                return false;
            }
        }
        /// <summary>開過幾次（測試用）。</summary>
        public int OpenCount { get; private set; }

        public void Setup(BarStation station, HingeControl door, FridgeDoorPanel panel)
        {
            _station = station;
            _door = door;
            Panel = panel;
            if (panel != null) panel.Setup(this);
        }

        /// <summary>桌面按 E：關著就打開、開著就關上（照 <see cref="MilkSettings.fridgeSwingDegreesPerSecond"/> 轉過去）。</summary>
        public void Toggle()
        {
            if (_door == null || _station == null) return;
            _target = IsOpen ? _door.MinAngle : _station.Milk.fridgeDoorMaxDegrees;
        }

        public void Close()
        {
            if (_door != null) _target = _door.MinAngle;
        }

        /// <summary>馬上關好（重新開店、收店）。</summary>
        public void CloseNow()
        {
            if (_door == null || _door.IsHeld) return;
            _door.SetAngle(_door.MinAngle);
            _target = -1f;
            _openFor = 0f;
        }

        void Update()
        {
            if (_station == null || _door == null) return;
            MilkSettings s = _station.Milk;
            float dt = Time.deltaTime;
            if (_door.IsHeld) _target = -1f;
            else if (_target >= 0f)
            {
                float speed = s.fridgeSwingDegreesPerSecond * (_target <= _door.MinAngle && _openFor >= s.fridgeAutoCloseSeconds ? 0.35f : 1f);
                _door.SetAngle(Mathf.MoveTowards(_door.Angle, _target, speed * dt));
                if (Mathf.Abs(_door.Angle - _target) < 0.01f) _target = -1f;
            }

            bool open = IsOpen;
            if (open && !_door.IsHeld)
            {
                _openFor += dt;
                // 開著太久、沒有人在用：自己慢慢關上（拿出來的牛奶瓶還在手上就等一下）
                bool bottleOut = false;
                foreach (MilkBottle b in Bottles)
                    if (b != null && b.IsHeld) bottleOut = true;
                if (_openFor >= s.fridgeAutoCloseSeconds && !bottleOut && _target < 0f) _target = _door.MinAngle;
            }
            else if (!open) _openFor = 0f;

            if (open && !_wasOpen)
            {
                OpenCount++;
                _station.Sound.Raise(BarCue.FridgeOpen, _door.transform.position, "牛奶冰箱");
            }
            if (!open && _wasOpen) _station.Sound.Raise(BarCue.FridgeClose, _door.transform.position, "牛奶冰箱");
            _wasOpen = open;
        }
    }

    /// <summary>牛奶冰箱的門板（桌面對準它按 E：開、關）。VR 握的是門上的把手（<see cref="MilkFridge.Door"/>）。</summary>
    public sealed class FridgeDoorPanel : MonoBehaviour, IPressable
    {
        MilkFridge _fridge;

        public string InteractableName => _fridge != null && _fridge.IsOpen ? "牛奶冰箱（關上）" : "牛奶冰箱（打開）";

        public void Setup(MilkFridge fridge)
        {
            _fridge = fridge;
        }

        public void OnPressed()
        {
            if (_fridge != null) _fridge.Toggle();
        }
    }

    /// <summary>
    /// 牛奶瓶（吧台第二輪 B 段）：放在牛奶冰箱的門架上，一瓶 <see cref="MilkSettings.bottleMilkG"/> 公克的冰牛奶（<see cref="MilkSettings.fridgeTempC"/>）。瓶子上沒有字。
    /// <list type="bullet">
    /// <item>桌面：拿著它對準檯面上的奶缸按住左鍵（每秒 <see cref="MilkSettings.bottlePourGPerSecond"/> 公克）。</item>
    /// <item>VR：拿著它在奶缸上方傾斜（倒得越斜越快）；另一隻手拿著奶缸也可以。</item>
    /// </list>
    /// 原點在瓶底中心，瓶口朝 +Y。
    /// </summary>
    public sealed class MilkBottle : CarryItem, IHandDriven, IGrabGate, Homebound.Runtime.Locations.IAuditAimTarget
    {
        BarStation _station;
        MilkFridge _fridge;
        Transform _stream;
        bool _wasPouring;

        /// <summary>瓶子裡還有幾公克。</summary>
        public float MilkG { get; private set; }
        public bool HasMilk => MilkG > 0.5f;

        public event Action<MilkBottle> Changed;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint
        {
            get
            {
                MilkPitcher p = _station != null ? _station.Pitcher : null;
                return HasMilk ? $"對準奶缸按住左鍵：倒牛奶（奶缸裡 {(p != null ? p.MilkG : 0f):0} 公克）" : "這一瓶空了";
            }
        }

        /// <summary>瓶口（倒的時候牛奶從這裡出去）。</summary>
        public Vector3 MouthPoint => transform.TransformPoint(new Vector3(0f, BaristaLayout.MilkBottleHeight, 0f));

        public void SetupBottle(BarStation station, MilkFridge fridge, Transform stream)
        {
            _station = station;
            _fridge = fridge;
            _stream = stream;
            if (_stream != null) _stream.gameObject.SetActive(false);
            Refill();
        }

        /// <summary>換一瓶新的（重新開店）。</summary>
        public void Refill()
        {
            MilkG = _station != null ? _station.Milk.bottleMilkG : 1000f;
            Changed?.Invoke(this);
        }

        /// <summary>還放在冰箱的門架上（門關著時拿不到，要先開門）。</summary>
        public bool OnShelf => _fridge != null && Socket != null && _fridge.Shelves.Contains(Socket);

        /// <summary>地點的共通檢查：門關著的時候，準心要對的是冰箱的門（先開門才拿得到牛奶）。</summary>
        public Component AuditAimTarget => OnShelf && !_fridge.IsOpen ? _fridge.Panel : null;

        public bool CanGrab(HandSide hand, out string reason)
        {
            if (OnShelf && !_fridge.IsOpen)
            {
                reason = "冰箱的門關著";
                return false;
            }
            reason = null;
            return true;
        }

        public override void OnReleased(HandSide hand)
        {
            Stream(false, Vector3.zero, null, 0f);
            base.OnReleased(hand);
        }

        /// <summary>倒 grams 公克進奶缸（奶缸滿了就倒不進去）。回傳倒了多少。</summary>
        public float PourInto(MilkPitcher pitcher, float grams)
        {
            if (pitcher == null || !HasMilk || grams <= 0f) return 0f;
            float g = pitcher.AddMilk(Mathf.Min(grams, MilkG), _station.Milk.fridgeTempC);
            MilkG -= g;
            if (MilkG < 0.5f) MilkG = 0f;
            if (g > 0f) Changed?.Invoke(this);
            return g;
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (_station == null) return;
            MilkPitcher pitcher = pointer.Aimed as MilkPitcher;
            if (pointer.Use && pitcher != null && !pitcher.IsHeld && HasMilk)
            {
                float g = PourInto(pitcher, _station.Milk.bottlePourGPerSecond * pointer.DeltaTime);
                Stream(g > 0f, pitcher.transform.position + pitcher.transform.up * BaristaLayout.PitcherHeight, pitcher, pointer.DeltaTime > 0f ? g / pointer.DeltaTime : 0f);
                return;
            }
            Stream(false, Vector3.zero, null, 0f);
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || deltaTime <= 0f) return;
            MilkSettings s = _station.Milk;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            MilkPitcher pitcher = _station.Pitcher;
            if (HasMilk && pitcher != null && tilt >= s.bottlePourStartTilt)
            {
                Vector3 lip = MouthPoint;
                Vector3 mouth = pitcher.transform.position + pitcher.transform.up * BaristaLayout.PitcherHeight;
                float sideways = Vector2.Distance(new Vector2(lip.x, lip.z), new Vector2(mouth.x, mouth.z));
                if (sideways <= BaristaLayout.PitcherRadius + 0.01f && lip.y >= mouth.y - 0.01f && lip.y <= mouth.y + 0.25f)
                {
                    float rate = s.bottlePourGPerSecond * Mathf.InverseLerp(s.bottlePourStartTilt, s.bottlePourFullTilt, tilt);
                    float g = PourInto(pitcher, rate * deltaTime);
                    Stream(g > 0f, mouth, pitcher, g / deltaTime);
                    return;
                }
            }
            Stream(false, Vector3.zero, null, 0f);
        }

        void Stream(bool on, Vector3 into, MilkPitcher pitcher, float gPerSecond)
        {
            if (_stream != null)
            {
                if (_stream.gameObject.activeSelf != on) _stream.gameObject.SetActive(on);
                if (on)
                {
                    const float height = 0.10f;
                    _stream.SetPositionAndRotation(into + Vector3.up * height, Quaternion.identity);
                    Vector3 scale = _stream.localScale;
                    scale.y = height;
                    _stream.localScale = scale;
                }
            }
            if (_station == null) return;
            if (on && !_wasPouring) _station.Sound.Raise(BarCue.MilkIntoPitcherStart, into, InteractableName, gPerSecond);
            float fill = pitcher != null && pitcher.Steam != null ? pitcher.Steam.VolumeMl / Mathf.Max(1f, _station.Milk.pitcherMl) : 0f;
            _station.Sound.Level(BarLoop.MilkIntoPitcher, InteractableName, into, on, gPerSecond, fill);
            _wasPouring = on;
        }
    }
}
