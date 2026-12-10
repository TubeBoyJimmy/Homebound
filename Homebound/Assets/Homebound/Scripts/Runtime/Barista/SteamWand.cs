using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 一支蒸氣管（吧台第二輪 B 段；設計 §2.2–§2.5）：管口的位置、蒸氣閥（Strada 頂上的翼形撥片、Leva 頂上的撥桿，都是比例式：
    /// 開越大蒸氣越大——La Marzocco 的型錄）、放過蒸氣了沒、擦過了沒。
    /// <list type="bullet">
    /// <item>蒸氣閥是一個 <see cref="HingeControl"/>：VR 握住撥過去、桌面按住左鍵往下拖（拉向自己）就是開，放手停在那裡；
    /// 桌面點一下（沒有拖）＝放一下蒸氣（<see cref="MilkSettings.purgeClickSeconds"/> 秒後自己關）。</item>
    /// <item>管口下面沒有牛奶時開蒸氣＝放蒸氣（清管子）：放夠 <see cref="MilkSettings.purgeMinSeconds"/> 秒就算清過了。</item>
    /// <item>打過牛奶之後管子是髒的：拿著濕毛巾對它按 E（VR：握著濕毛巾往下抹）就擦乾淨了。沒擦不扣分，下一次打奶泡時提醒一句。</item>
    /// <item>桌面：拿著奶缸對它按 E＝掛上（<see cref="MilkPitcher"/>），再按一次拿開。</item>
    /// </list>
    /// 打奶泡的模擬在奶缸那一邊（管口在牛奶裡的時候由奶缸每一幀走一步）；這裡只交出「蒸氣開多大」。
    /// </summary>
    public sealed class SteamWand : MonoBehaviour, IToolTarget
    {
        BarStation _station;
        Transform _tip;
        Transform _plume;
        HingeControl _valve;
        string _displayName = "蒸氣管";
        float _desktopSteam = -1f;
        float _purgeUntil = -1f;
        float _grabbedAt = -10f;
        float _grabAngle;
        bool _overrideShown;
        bool _wasOn;
        float _purgeRun;
        int _steamedFrame = -10;
        MilkSteam _dirtyFrom;

        public string InteractableName => _displayName;
        /// <summary>哪一台（<see cref="DrinkSources.Strada"/>、<see cref="DrinkSources.Leva"/>）。</summary>
        public string Machine { get; private set; } = string.Empty;
        /// <summary>管口（噴嘴的尖端）。</summary>
        public Vector3 TipPoint => _tip != null ? _tip.position : transform.position;
        public HingeControl Valve => _valve;
        /// <summary>蒸氣閥的角度換算成的蒸氣（0–1）：一開始的幾度是空的。</summary>
        public float ValveSteam
        {
            get
            {
                if (_valve == null || _station == null) return 0f;
                MilkSettings s = _station.Milk;
                return Mathf.Clamp01((_valve.Angle - s.steamValveDeadDegrees) / Mathf.Max(0.01f, s.steamValveMaxDegrees - s.steamValveDeadDegrees));
            }
        }
        /// <summary>現在蒸氣開多大（0–1）：蒸氣閥的角度、桌面掛著奶缸時按住左鍵、桌面點一下放蒸氣，取最大的。</summary>
        public float Steam01 => Mathf.Max(ValveSteam, Mathf.Max(_desktopSteam, Time.time < _purgeUntil ? 1f : 0f));
        public bool IsOn => Steam01 > MilkSteam.NoSteam;
        /// <summary>最近一次打牛奶之後放過蒸氣（清過管子）。</summary>
        public bool Purged { get; private set; }
        /// <summary>放蒸氣的次數（每一次放夠秒數算一次）。</summary>
        public int PurgeCount { get; private set; }
        /// <summary>打過牛奶、還沒擦。</summary>
        public bool Dirty { get; private set; }
        public int Wipes { get; private set; }
        /// <summary>這一幀（或上一幀）蒸氣打進了牛奶裡。</summary>
        public bool InMilk => _steamedFrame >= Time.frameCount - 1;
        /// <summary>最後在這裡打牛奶的奶缸。</summary>
        public MilkPitcher LastPitcher { get; private set; }

        public event Action<SteamWand> Wiped;

        public void Setup(BarStation station, string displayName, string machine, Transform tip, HingeControl valve, Transform plume)
        {
            _station = station;
            _displayName = displayName;
            Machine = machine ?? string.Empty;
            _tip = tip;
            _valve = valve;
            _plume = plume;
            if (_plume != null) _plume.gameObject.SetActive(false);
            if (_valve != null)
            {
                _valve.Grabbed += OnValveGrabbed;
                _valve.Released += OnValveReleased;
            }
        }

        void OnDestroy()
        {
            if (_valve == null) return;
            _valve.Grabbed -= OnValveGrabbed;
            _valve.Released -= OnValveReleased;
        }

        /// <summary>桌面：掛著的奶缸按住左鍵（0–1）；-1 是沒有在用（蒸氣照閥的角度）。</summary>
        internal void SetDesktopSteam(float steam)
        {
            _desktopSteam = steam;
        }

        /// <summary>放一下蒸氣（桌面點一下蒸氣開關）。</summary>
        public void Purge()
        {
            if (_station == null) return;
            _purgeUntil = Time.time + _station.Milk.purgeClickSeconds;
        }

        void OnValveGrabbed()
        {
            _grabbedAt = Time.time;
            _grabAngle = _valve.Angle;
        }

        void OnValveReleased()
        {
            if (_station == null || BarGuide.IsVr) return;
            // 桌面：點一下（很快放開、沒有拖）＝放一下蒸氣
            if (Time.time - _grabbedAt <= _station.Milk.purgeClickMaxHoldSeconds && Mathf.Abs(_valve.Angle - _grabAngle) < 2f) Purge();
        }

        /// <summary>奶缸這一幀在這裡打牛奶（奶缸呼叫）。</summary>
        internal void NotifySteamedMilk(MilkPitcher pitcher)
        {
            if (Dirty && pitcher != null && pitcher.Steam != null && _dirtyFrom != null && !ReferenceEquals(_dirtyFrom, pitcher.Steam))
            {
                // 上一缸打完沒擦：這一次提醒一句（不扣分；設計 §2.4，實際店裡會扣，這裡寬鬆）
                _station.ShowHint("蒸氣管上次打完沒擦：打完記得用濕毛巾擦一下，再放一下蒸氣。");
            }
            _steamedFrame = Time.frameCount;
            LastPitcher = pitcher;
            Dirty = true;
            Purged = false;
            _purgeRun = 0f;
            if (pitcher != null) _dirtyFrom = pitcher.Steam;
        }

        // ---- 濕毛巾、掛上奶缸（拿著東西對它按 E） ----

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            switch (tool)
            {
                case MilkPitcher p:
                    if (p.Docked == this)
                    {
                        reason = null;
                        return true;
                    }
                    if (p.Docked != null)
                    {
                        reason = "奶缸掛在另一支蒸氣管上";
                        return false;
                    }
                    if (!p.HasMilk)
                    {
                        reason = "奶缸是空的：先從冰箱拿牛奶倒進去";
                        return false;
                    }
                    reason = null;
                    return true;
                case SteamTowel _:
                    reason = null;
                    return true;
                default:
                    return false;
            }
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            switch (tool)
            {
                case MilkPitcher p:
                    if (p.Docked == this) p.Undock();
                    else p.Dock(this);
                    break;
                case SteamTowel _:
                    Wipe();
                    break;
            }
        }

        public string UseVerb(IGrabbable tool)
        {
            switch (tool)
            {
                case MilkPitcher p: return p.Docked == this ? "把奶缸拿開" : "把奶缸掛到蒸氣管下";
                case SteamTowel _: return "用濕毛巾擦蒸氣管";
                default: return string.Empty;
            }
        }

        /// <summary>擦乾淨（濕毛巾）。</summary>
        public void Wipe()
        {
            Dirty = false;
            _dirtyFrom = null;
            Wipes++;
            if (_station != null) _station.Sound.Raise(BarCue.WandWipe, TipPoint, _displayName);
            Wiped?.Invoke(this);
        }

        /// <summary>重新開店：乾淨、沒放過蒸氣、閥關著。</summary>
        public void ResetClean()
        {
            Dirty = false;
            Purged = false;
            _dirtyFrom = null;
            _desktopSteam = -1f;
            _purgeUntil = -1f;
            if (_valve != null && !_valve.IsHeld) _valve.SetAngle(_valve.MinAngle);
        }

        void Update()
        {
            if (_station == null) return;
            float dt = Time.deltaTime;
            MilkSettings s = _station.Milk;

            // 桌面按住左鍵、點一下放蒸氣：閥跟著轉（看得到開了）；放開時轉回去
            float driven = Mathf.Max(_desktopSteam, Time.time < _purgeUntil ? 1f : 0f);
            if (_valve != null && !_valve.IsHeld)
            {
                if (driven > 0f)
                {
                    _valve.SetAngle(s.steamValveDeadDegrees + driven * (s.steamValveMaxDegrees - s.steamValveDeadDegrees));
                    _overrideShown = true;
                }
                else if (_overrideShown)
                {
                    _valve.SetAngle(_valve.MinAngle);
                    _overrideShown = false;
                }
            }

            float steam = Steam01;
            bool on = steam > MilkSteam.NoSteam;
            bool purging = on && !InMilk;
            if (purging)
            {
                _purgeRun += dt;
                if (_purgeRun >= s.purgeMinSeconds && !Purged)
                {
                    Purged = true;
                    PurgeCount++;
                }
            }
            else if (!on)
            {
                _purgeRun = 0f;
            }

            if (_plume != null && _plume.gameObject.activeSelf != purging) _plume.gameObject.SetActive(purging);
            BarSoundEvents sound = _station.Sound;
            if (on && !_wasOn) sound.Raise(BarCue.SteamOpen, TipPoint, _displayName, steam);
            if (!on && _wasOn) sound.Raise(BarCue.SteamClose, TipPoint, _displayName);
            sound.Level(BarLoop.SteamPurge, _displayName, TipPoint, purging, steam);
            _wasOn = on;
        }
    }

    /// <summary>
    /// 擦蒸氣管的濕毛巾（吧台第二輪 B 段；和擦粉碗的乾毛巾分開——La Marzocco「Pro Tips for the Home Barista」）。拿得起來的工具，平常摺好放在 Strada 右邊蒸氣管旁的檯面上。
    /// 桌面：拿著它對準蒸氣管按 E。VR：拿著它握住管子往下抹（毛巾靠近管口、往下動）。
    /// </summary>
    public sealed class SteamTowel : CarryItem, IHandDriven
    {
        BarStation _station;
        float _lastWipe = -10f;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => "對準蒸氣管按 E：擦一下";

        public void SetupTowel(BarStation station)
        {
            _station = station;
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || Time.time - _lastWipe < 0.4f) return;
            MilkSettings s = _station.Milk;
            if (Velocity.y > -s.wipeSpeed) return;
            foreach (SteamWand wand in _station.SteamWands)
            {
                if (wand == null) continue;
                // 管口往上 8 公分那一段（握著管子往下抹）
                Vector3 tip = wand.TipPoint;
                Vector3 p = transform.position;
                float along = Mathf.Clamp(p.y - tip.y, 0f, 0.08f);
                if (Vector3.Distance(p, tip + Vector3.up * along) > s.wipeRadius) continue;
                _lastWipe = Time.time;
                if (_station.Submit(Intent.Use(hand, wand)).Accepted) _station.Pulse(hand, _station.Feel.hapticClick);
                return;
            }
        }
    }
}
