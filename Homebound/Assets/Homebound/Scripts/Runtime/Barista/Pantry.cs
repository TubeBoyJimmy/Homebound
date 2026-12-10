using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 可可粉罐（吧台第二輪 B 段；設計 §2.2、§2.4、§2.8：「你為她做一杯熱可可」）：後櫃糖罐旁邊、深棕色、沒有字。
    /// 熱可可的店裡做法：先用一點熱水把粉攪成糊，再加蒸好的牛奶（Ringtons 的店員訓練、Veneziano 的食譜）。
    /// <list type="bullet">
    /// <item>桌面：拿著杯子對準它按 E＝加一匙（<see cref="MilkSettings.cocoaScoopG"/> 公克）。</item>
    /// <item>VR：拿量匙伸進罐子（舀到一匙），在杯子上方把匙翻過來（<see cref="CocoaScoop"/>）。</item>
    /// </list>
    /// 罐子本身不會動（外觀在吧台後櫃的網格裡）：這裡只有一個碰撞體。原點在罐底中心。
    /// </summary>
    public sealed class CocoaCanister : MonoBehaviour, IToolTarget
    {
        BarStation _station;

        public string InteractableName => "可可粉罐";
        /// <summary>舀過幾匙（測試用）。</summary>
        public int Scoops { get; private set; }
        /// <summary>罐口的中心（VR 的量匙伸進去的地方）。</summary>
        public Vector3 MouthPoint => transform.position + transform.up * BaristaLayout.CocoaCanisterHeight;

        public void Setup(BarStation station)
        {
            _station = station;
        }

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (tool is CocoaScoop scoop)
            {
                reason = scoop.Loaded ? "量匙裡已經有一匙了" : null;
                return !scoop.Loaded;
            }
            if (!(tool is Cup cup)) return false;
            if (cup.HasDrink && cup.Ingredients.CocoaG < 0.5f)
            {
                reason = "杯子裡已經有東西了：可可粉要先放進空杯子";
                return false;
            }
            reason = null;
            return true;
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            if (_station == null) return;
            if (tool is CocoaScoop scoop)
            {
                scoop.Load();
                return;
            }
            if (tool is Cup cup) AddScoop(cup);
        }

        public string UseVerb(IGrabbable tool)
        {
            if (tool is CocoaScoop) return "舀一匙可可粉";
            int scoops = tool is Cup cup && _station != null ? Mathf.RoundToInt(cup.Ingredients.CocoaG / Mathf.Max(0.1f, _station.Milk.cocoaScoopG)) : 0;
            return $"加一匙可可粉（杯子裡現在 {scoops} 匙）";
        }

        /// <summary>舀一匙到這個杯子。</summary>
        public void AddScoop(Cup cup)
        {
            if (cup == null || _station == null) return;
            cup.AddCocoa(_station.Milk.cocoaScoopG);
            Scoops++;
            _station.Sound.Raise(BarCue.CocoaScoop, MouthPoint, cup.InteractableName, _station.Milk.cocoaScoopG);
        }
    }

    /// <summary>
    /// 量匙（VR 舀可可粉用；桌面直接拿杯子對準罐子按 E）：伸進可可粉罐舀一匙，在杯子上方翻過來倒進去。原點在匙的碗的中心，握柄往 −Z。
    /// 桌面拿著它也可以：對準罐子按 E 舀、對準杯子按住左鍵倒。
    /// </summary>
    public sealed class CocoaScoop : CarryItem, IHandDriven
    {
        BarStation _station;
        Transform _powder;

        /// <summary>匙裡有一匙可可粉。</summary>
        public bool Loaded { get; private set; }

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => Loaded ? "對準杯子按一下左鍵：倒進去" : "對準可可粉罐按 E：舀一匙";

        public void SetupScoop(BarStation station, Transform powder)
        {
            _station = station;
            _powder = powder;
            ShowPowder();
        }

        public void Load()
        {
            if (Loaded) return;
            Loaded = true;
            ShowPowder();
            if (_station != null) _station.Sound.Raise(BarCue.CocoaScoop, transform.position, InteractableName, _station.Milk.cocoaScoopG);
        }

        void Dump(Cup cup)
        {
            if (!Loaded || cup == null || _station == null) return;
            Loaded = false;
            cup.AddCocoa(_station.Milk.cocoaScoopG);
            ShowPowder();
        }

        public override void Detach()
        {
            Loaded = false;
            ShowPowder();
            base.Detach();
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (pointer.UseDown && pointer.Aimed is Cup cup && !cup.IsHeld && !cup.IsUpsideDown) Dump(cup);
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null) return;
            MilkSettings s = _station.Milk;
            Vector3 bowl = transform.position;
            CocoaCanister canister = _station.Cocoa;
            if (!Loaded && canister != null)
            {
                Vector3 mouth = canister.MouthPoint;
                float sideways = Vector2.Distance(new Vector2(bowl.x, bowl.z), new Vector2(mouth.x, mouth.z));
                if (sideways < BaristaLayout.CocoaCanisterRadius - 0.008f && bowl.y < mouth.y - s.scoopDipDepthM && bowl.y > mouth.y - BaristaLayout.CocoaCanisterHeight)
                {
                    Load();
                    _station.Pulse(hand, _station.Feel.hapticClick);
                }
                return;
            }
            // 匙面翻過來：匙的 +Y（碗口朝上的方向）往下
            if (Loaded && Vector3.Angle(transform.up, Vector3.up) >= s.scoopDumpTilt)
            {
                // 杯子放著、或拿在另一隻手上都可以
                foreach (Cup cup in _station.Cups)
                {
                    if (cup == null || cup.IsUpsideDown) continue;
                    Vector3 cupMouth = cup.transform.position + cup.transform.up * cup.Height;
                    float sideways = Vector2.Distance(new Vector2(bowl.x, bowl.z), new Vector2(cupMouth.x, cupMouth.z));
                    if (sideways > cup.MouthRadius || bowl.y < cupMouth.y - 0.03f || bowl.y > cupMouth.y + 0.15f) continue;
                    Dump(cup);
                    _station.Pulse(hand, _station.Feel.hapticClick);
                    return;
                }
                // 不在杯子上方就翻過來：粉灑掉了
                Loaded = false;
                ShowPowder();
            }
        }

        void ShowPowder()
        {
            if (_powder != null && _powder.gameObject.activeSelf != Loaded) _powder.gameObject.SetActive(Loaded);
        }
    }

    /// <summary>
    /// 攪拌匙（吧台第二輪 B 段）：把可可粉和一點熱水攪成糊（攪 <see cref="MilkSettings.cocoaStirTurns"/> 圈才算攪開；沒攪開是「可惜：底下有粉沒化開」）。
    /// 桌面：拿著它對準杯子按住左鍵、移動滑鼠畫圈。VR：匙伸進杯子裡繞著畫圈。原點在匙尖，握柄往 +Y。
    /// </summary>
    public sealed class StirSpoon : CarryItem, IHandDriven
    {
        BarStation _station;
        Cup _stirring;
        float _lastAngle;
        bool _desktopStirring;

        /// <summary>攪了幾圈（全部的杯子加起來，測試用）。</summary>
        public float Turns { get; private set; }

        /// <summary>桌面：按住左鍵攪拌的時候鏡頭不轉（滑鼠拿去畫圈，準心留在杯子上）。</summary>
        public bool LocksLook => _desktopStirring;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => "對準杯子按住左鍵，移動滑鼠畫圈：攪拌";

        public void SetupSpoon(BarStation station)
        {
            _station = station;
        }

        void Stir(Cup cup, float turns)
        {
            if (cup == null || turns <= 0f) return;
            cup.Stir(turns);
            Turns += turns;
        }

        public override void OnReleased(HandSide hand)
        {
            _stirring = null;
            _desktopStirring = false;
            Sound(false, Vector3.zero, 0f);
            base.OnReleased(hand);
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (_station == null) return;
            if (pointer.Use && pointer.Aimed is Cup cup && !cup.IsHeld && !cup.IsUpsideDown && pointer.DeltaTime > 0f)
            {
                _desktopStirring = true;
                float turns = pointer.Delta.magnitude / _station.Milk.desktopStirDegreesPerTurn;
                Stir(cup, turns);
                Sound(turns > 0f, cup.transform.position, turns / pointer.DeltaTime);
                return;
            }
            _desktopStirring = false;
            Sound(false, Vector3.zero, 0f);
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || deltaTime <= 0f) return;
            Vector3 tip = transform.position;
            Cup inside = null;
            foreach (Cup cup in _station.Cups)
            {
                if (cup == null || cup.IsHeld || cup.IsUpsideDown) continue;
                Vector3 bottom = cup.transform.position;
                float sideways = Vector2.Distance(new Vector2(tip.x, tip.z), new Vector2(bottom.x, bottom.z));
                if (sideways > cup.MouthRadius || tip.y < bottom.y || tip.y > bottom.y + cup.Height + 0.01f) continue;
                inside = cup;
                break;
            }
            if (inside == null)
            {
                _stirring = null;
                Sound(false, Vector3.zero, 0f);
                return;
            }
            Vector3 c = inside.transform.position;
            float angle = Mathf.Atan2(tip.z - c.z, tip.x - c.x) * Mathf.Rad2Deg;
            if (_stirring == inside)
            {
                float turns = Mathf.Abs(Mathf.DeltaAngle(_lastAngle, angle)) / 360f;
                Stir(inside, turns);
                Sound(turns > 0f, c, turns / deltaTime);
            }
            _stirring = inside;
            _lastAngle = angle;
        }

        void Sound(bool on, Vector3 at, float turnsPerSecond)
        {
            if (_station == null) return;
            _station.Sound.Level(BarLoop.Stir, InteractableName, at, on, turnsPerSecond);
        }
    }
}
