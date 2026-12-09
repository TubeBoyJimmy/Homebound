using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 「遊戲設定」的六頁：音效、顯示、解析度、特效、語言、操作。每一頁最後有「恢復預設值」；離開設定頁就存檔。
    /// 值都存在 <see cref="GameSettings"/>，改了就發事件，由 <see cref="SettingsRuntime"/> 和各系統套用。
    /// </summary>
    public static class SettingsPages
    {
        public static readonly string[] TabIds = { "audio", "display", "resolution", "effects", "language", "controls" };

        /// <summary>解析度要確認的秒數（沒有確認就還原）。</summary>
        public const float ResolutionConfirmSeconds = 15f;

        static string S(string key) => MenuStrings.Get(key);
        static GameSettings Cur => GameSettings.Current;

        public static MenuScreen Build(MenuContext ctx)
        {
            var screen = new MenuScreen
            {
                Id = "settings",
                Title = () => S("settings.title"),
                Tabs = new List<MenuTab>
                {
                    new MenuTab { Id = "audio", Label = () => S("settings.tab.audio"), Build = () => Audio(ctx) },
                    new MenuTab { Id = "display", Label = () => S("settings.tab.display"), Build = () => Display(ctx) },
                    new MenuTab { Id = "resolution", Label = () => S("settings.tab.resolution"), Build = () => Resolution(ctx) },
                    new MenuTab { Id = "effects", Label = () => S("settings.tab.effects"), Build = () => Effects(ctx) },
                    new MenuTab { Id = "language", Label = () => S("settings.tab.language"), Build = () => Language(ctx) },
                    new MenuTab { Id = "controls", Label = () => S("settings.tab.controls"), Build = () => Controls(ctx) },
                },
                // 離開設定頁就存檔
                OnLeave = () => GameSettings.SaveIfDirty(),
            };
            screen.Footer = () => Footer(screen);
            return screen;
        }

        static string Footer(MenuScreen screen)
        {
            string tab = screen.CurrentTab != null ? screen.CurrentTab.Id : string.Empty;
            if ((tab == "display" || tab == "resolution") && Application.isEditor) return S("settings.footer.editor");
            if (tab == "controls") return S("settings.footer.controls");
            if (tab == "language") return S("settings.footer.language");
            return S("settings.footer.saved");
        }

        static string EditorNote() => Application.isEditor ? S("settings.editor_not_applied") : string.Empty;

        static void Edit(SettingsCategory category, Action<GameSettings> change) => GameSettings.Edit(category, change);

        static MenuItem Reset(MenuContext ctx, SettingsCategory category)
        {
            return MenuItem.Button("reset", () => S("settings.reset"), () =>
            {
                GameSettings.ResetToDefaults(category);
                if (category == SettingsCategory.Controls)
                {
                    VrComfortBridge.PushSmoothTurn(Cur.vrSmoothTurn);
                    VrComfortBridge.PushFastWalk(Cur.vrFastWalk);
                }
                ctx.Controller.Refresh();
            }, help: () => S("settings.reset.help"));
        }

        static List<string> Keys(params string[] keys)
        {
            var list = new List<string>(keys.Length);
            foreach (string k in keys) list.Add(S(k));
            return list;
        }

        // ================= 音效 =================

        static List<MenuItem> Audio(MenuContext ctx)
        {
            return new List<MenuItem>
            {
                Volume("master", "settings.audio.master", AudioChannel.Master, "settings.audio.master.help"),
                Volume("music", "settings.audio.music", AudioChannel.Music, "settings.audio.music.help"),
                Volume("ambience", "settings.audio.ambience", AudioChannel.Ambience, "settings.audio.ambience.help"),
                Volume("effects", "settings.audio.effects", AudioChannel.Effects, "settings.audio.effects.help"),
                Volume("interface", "settings.audio.interface", AudioChannel.Interface, "settings.audio.interface.help"),
                MenuItem.Toggle("mute", () => S("settings.audio.mute"), () => Cur.muted, v => Edit(SettingsCategory.Audio, s => s.muted = v),
                    () => S("settings.audio.mute.help")),
                Reset(ctx, SettingsCategory.Audio),
            };
        }

        static MenuItem Volume(string id, string key, AudioChannel channel, string helpKey)
        {
            return MenuItem.Slider(id, () => S(key), () => Cur.VolumeOf(channel), v => Edit(SettingsCategory.Audio, s => s.SetVolume(channel, v)),
                GameSettings.VolumeMin, GameSettings.VolumeMax, GameSettings.VolumeStep, () => S(helpKey));
        }

        // ================= 顯示 =================

        static List<MenuItem> Display(MenuContext ctx)
        {
            MenuItem window = MenuItem.Choice("window_mode", () => S("settings.display.window"),
                () => Keys("settings.display.window.fullscreen", "settings.display.window.borderless", "settings.display.window.windowed"),
                () => (int)Cur.windowMode, i => Edit(SettingsCategory.Display, s => s.windowMode = (WindowModeSetting)i),
                () => S("settings.display.window.help"));
            window.Note = EditorNote;

            MenuItem vsync = MenuItem.Toggle("vsync", () => S("settings.display.vsync"), () => Cur.vSync,
                v => Edit(SettingsCategory.Display, s => s.vSync = v), () => S("settings.display.vsync.help"));
            vsync.Note = EditorNote;

            MenuItem fps = MenuItem.Choice("frame_rate", () => S("settings.display.fps"), FrameRateNames,
                () => Array.IndexOf(GameSettings.FrameRateChoices, Cur.frameRateLimit),
                i => Edit(SettingsCategory.Display, s => s.frameRateLimit = GameSettings.FrameRateChoices[i]),
                () => S("settings.display.fps.help"));
            fps.Note = EditorNote;

            MenuItem ui = MenuItem.Choice("ui_scale", () => S("settings.display.ui_scale"), UiScaleNames,
                () => Array.IndexOf(GameSettings.UiScaleChoices, Cur.uiScalePercent),
                i => Edit(SettingsCategory.Display, s => s.uiScalePercent = GameSettings.UiScaleChoices[i]),
                () => S("settings.display.ui_scale.help"));

            return new List<MenuItem> { window, vsync, fps, ui, Reset(ctx, SettingsCategory.Display) };
        }

        static IReadOnlyList<string> FrameRateNames()
        {
            var list = new List<string>();
            foreach (int fps in GameSettings.FrameRateChoices)
                list.Add(fps == 0 ? S("settings.display.fps.unlimited") : MenuStrings.Format("settings.display.fps.value", fps));
            return list;
        }

        static IReadOnlyList<string> UiScaleNames()
        {
            var list = new List<string>();
            foreach (int p in GameSettings.UiScaleChoices) list.Add(p + "%");
            return list;
        }

        // ================= 解析度 =================

        sealed class PendingResolution
        {
            public List<ResolutionChoice> Choices;
            public int Index;
        }

        static List<MenuItem> Resolution(MenuContext ctx)
        {
            var pending = new PendingResolution { Choices = ResolutionChoices.FromScreen() };
            int index = ResolutionChoices.IndexOf(pending.Choices, Cur);
            if (index < 0) index = pending.Choices.IndexOf(ResolutionChoices.Current());
            pending.Index = Mathf.Max(0, index);

            MenuItem choice = MenuItem.Choice("resolution", () => S("settings.resolution.choice"), () => Labels(pending.Choices),
                () => pending.Index, i => pending.Index = i, () => S("settings.resolution.choice.help"));
            choice.Note = EditorNote;

            MenuItem current = MenuItem.Info("resolution_current", () => S("settings.resolution.current"), () =>
            {
                if (!Cur.HasResolution) return S("settings.resolution.native");
                int i = ResolutionChoices.IndexOf(pending.Choices, Cur);
                return i >= 0 ? pending.Choices[i].Label : $"{Cur.resolutionWidth} × {Cur.resolutionHeight}";
            });

            MenuItem apply = MenuItem.Button("resolution_apply", () => S("settings.resolution.apply"),
                () => ApplyResolution(ctx, pending.Choices[pending.Index]),
                () => pending.Choices.Count > 0 && !IsCurrent(pending.Choices[pending.Index]),
                help: () => S("settings.resolution.apply.help"));

            return new List<MenuItem> { choice, current, apply, Reset(ctx, SettingsCategory.Resolution) };
        }

        static List<string> Labels(List<ResolutionChoice> choices)
        {
            var list = new List<string>(choices.Count);
            foreach (ResolutionChoice c in choices) list.Add(c.Label);
            return list;
        }

        static bool IsCurrent(ResolutionChoice choice)
        {
            GameSettings s = Cur;
            return s.HasResolution && s.resolutionWidth == choice.Width && s.resolutionHeight == choice.Height
                && (uint)s.refreshNumerator == choice.Numerator && (uint)s.refreshDenominator == choice.Denominator;
        }

        /// <summary>套用一個解析度，跳出「15 秒內確認，否則還原」。</summary>
        public static MenuDialog ApplyResolution(MenuContext ctx, ResolutionChoice choice)
        {
            GameSettings before = Cur.Clone();
            Edit(SettingsCategory.Resolution, s =>
            {
                s.resolutionWidth = choice.Width;
                s.resolutionHeight = choice.Height;
                s.refreshNumerator = (int)choice.Numerator;
                s.refreshDenominator = (int)choice.Denominator;
            });
            void Revert()
            {
                Edit(SettingsCategory.Resolution, s =>
                {
                    s.resolutionWidth = before.resolutionWidth;
                    s.resolutionHeight = before.resolutionHeight;
                    s.refreshNumerator = before.refreshNumerator;
                    s.refreshDenominator = before.refreshDenominator;
                });
                ctx.Controller.Refresh();
            }
            var dialog = new MenuDialog
            {
                Id = "resolution_confirm",
                Title = () => S("dialog.resolution.title"),
                TimeoutSeconds = ResolutionConfirmSeconds,
                OnTimeout = Revert,
                OnCancel = Revert,
            };
            dialog.Message = () => MenuStrings.Format(Application.isEditor ? "dialog.resolution.message_editor" : "dialog.resolution.message",
                choice.Label, Mathf.CeilToInt(dialog.SecondsLeft));
            dialog.Buttons.Add(MenuItem.Button("revert", () => S("dialog.resolution.revert"), Revert));
            dialog.Buttons.Add(MenuItem.Button("keep", () => S("dialog.resolution.keep"), () =>
            {
                GameSettings.Save();
                ctx.Controller.Refresh();
            }));
            dialog.Focus = 1;
            ctx.Controller.ShowDialog(dialog);
            return dialog;
        }

        // ================= 特效 =================

        static List<MenuItem> Effects(MenuContext ctx)
        {
            var items = new List<MenuItem>();
            // 顯示的順序：關 → 原生解析度的抗鋸齒 → 品質 → 平衡 → 效能（列舉的數值不是這個順序：NativeAA 是後來加的 4）；之後新加的檔位照數值排在後面
            var modes = (UpscalingMode[])Enum.GetValues(typeof(UpscalingMode));
            Array.Sort(modes, (a, b) => ModeOrder(a).CompareTo(ModeOrder(b)));
            items.Add(MenuItem.Choice("upscaling", () => S("settings.effects.upscaling"), () => ModeNames(modes),
                () => Array.IndexOf(modes, Cur.UpscalingModeValue),
                i => Edit(SettingsCategory.Effects, s => s.upscalingMode = modes[i].ToString()),
                () => S("settings.effects.upscaling.help")));

            // 方法的清單照現在這一檔列（MethodsFor）：存的方法這一檔不能用時顯示成「自動」（實際套用時也是用自動的，見 UpscalingSettings.ResolveMethod）
            MenuItem method = MenuItem.Choice("upscaling_method", () => S("settings.effects.method"), MethodNames,
                () =>
                {
                    List<string> methods = UpscalingSettings.MethodsFor(Cur.UpscalingModeValue);
                    int i = methods.IndexOf(Cur.upscalingMethod);
                    return i < 0 ? 0 : i + 1;
                },
                i =>
                {
                    List<string> methods = UpscalingSettings.MethodsFor(Cur.UpscalingModeValue);
                    Edit(SettingsCategory.Effects, s => s.upscalingMethod = i <= 0 || i > methods.Count ? "" : methods[i - 1]);
                },
                () => S("settings.effects.method.help"));
            method.Enabled = () => Cur.UpscalingModeValue != UpscalingMode.Off && Cur.UpscalingModeValue != UpscalingMode.Auto;
            items.Add(method);

            items.Add(MenuItem.Toggle("post_processing", () => S("settings.effects.post"), () => Cur.postProcessing,
                v => Edit(SettingsCategory.Effects, s => s.postProcessing = v), () => S("settings.effects.post.help")));

            items.Add(MenuItem.Choice("shadow_distance", () => S("settings.effects.shadow"),
                () => new List<string>
                {
                    MenuStrings.Format("settings.effects.shadow.near", GameSettings.ShadowDistanceMeters[0]),
                    MenuStrings.Format("settings.effects.shadow.medium", GameSettings.ShadowDistanceMeters[1]),
                    MenuStrings.Format("settings.effects.shadow.far", GameSettings.ShadowDistanceMeters[2]),
                },
                () => (int)Cur.shadowDistance, i => Edit(SettingsCategory.Effects, s => s.shadowDistance = (ShadowDistanceSetting)i),
                () => S("settings.effects.shadow.help")));

            // 實驗功能：主線上沒有人登記時，這一區整個不出現
            items.Add(new MenuItem
            {
                Id = "experimental",
                Kind = MenuItemKind.Header,
                Label = () => S("settings.effects.experimental"),
                Visible = () => ExperimentalFeatures.Any,
            });
            foreach (ExperimentalFeatures.Feature feature in ExperimentalFeatures.All)
            {
                ExperimentalFeatures.Feature f = feature;
                MenuItem row = MenuItem.Toggle("exp:" + f.Id, () => MenuStrings.GetOr("settings.experimental." + f.Id, f.Name),
                    () => SafeGet(f), on => ExperimentalFeatures.Toggle(f, on), () => S("settings.effects.experimental.help"));
                row.Enabled = () => f.WhyUnavailable == null;
                row.Note = () => f.WhyUnavailable ?? string.Empty;
                items.Add(row);
            }
            items.Add(Reset(ctx, SettingsCategory.Effects));
            return items;
        }

        static bool SafeGet(ExperimentalFeatures.Feature f)
        {
            try
            {
                return f.Get();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>超解析度的檔位名稱：字串表有就用，沒有（之後新加的檔位）顯示原名。</summary>
        // 顯示的順序（2026-12-10）：自動（預設）→ 原生抗鋸齒 → 品質 → 平衡 → 效能 → 關（MSAA 4×）；之後新加的檔位排在「關」前面
        static int ModeOrder(UpscalingMode mode) =>
            mode == UpscalingMode.Auto ? -2 : mode == UpscalingMode.NativeAA ? -1 : mode == UpscalingMode.Off ? 1000 : (int)mode;

        public static List<string> ModeNames(UpscalingMode[] modes)
        {
            var list = new List<string>(modes.Length);
            foreach (UpscalingMode m in modes) list.Add(m == UpscalingMode.Auto ? AutoModeName() : MenuStrings.GetOr("settings.upscaling.mode." + m, m.ToString()));
            return list;
        }

        /// <summary>「自動」這一檔的名稱：後面寫出這台電腦實際用的是哪一檔、哪個方法（還不知道時只寫「自動」）。</summary>
        public static string AutoModeName()
        {
            string plain = MenuStrings.GetOr("settings.upscaling.mode.Auto", "Auto");
            if (!UpscalingSettings.TryResolveAuto(out UpscalingMode actual)) return plain;
            string method = UpscalingSettings.ChooseMethod(actual);
            if (method.Length == 0) return plain;
            return MenuStrings.Format("settings.upscaling.mode.Auto_is", MenuStrings.GetOr("settings.upscaling.mode." + actual, actual.ToString()), MethodName(method, actual));
        }

        /// <summary>
        /// 抗鋸齒／放大的方法：第一個是「自動」（後面寫出這台電腦現在會用哪一個），其他是現在這一檔可以用的
        /// （<see cref="UpscalingSettings.MethodsFor"/>，現場列出來）：原生抗鋸齒有 TAA、沒有 FSR 1.0；放大的檔位相反。
        /// 關的時候只有一個「—」（這一列不能選）。沒有中文名稱的顯示原名。
        /// </summary>
        public static IReadOnlyList<string> MethodNames()
        {
            UpscalingMode mode = Cur.UpscalingModeValue;
            if (mode == UpscalingMode.Off) return new List<string> { S("settings.effects.method.off") };
            if (mode == UpscalingMode.Auto)
            {
                // 自動：方法跟著檔位一起決定，這一列只顯示、不能選
                string chosen = UpscalingSettings.TryResolveAuto(out UpscalingMode actual) ? UpscalingSettings.ChooseMethod(actual) : "";
                return new List<string> { chosen.Length > 0 ? MenuStrings.Format("settings.effects.method.auto_is", MethodName(chosen, actual)) : S("settings.effects.method.auto") };
            }
            string auto = UpscalingSettings.ChooseMethod(mode);
            var list = new List<string>
            {
                auto.Length > 0 ? MenuStrings.Format("settings.effects.method.auto_is", MethodName(auto, mode)) : S("settings.effects.method.auto"),
            };
            foreach (string method in UpscalingSettings.MethodsFor(mode)) list.Add(MethodName(method, mode));
            return list;
        }

        /// <summary>方法在這一檔的名稱：原生抗鋸齒的 DLSS 就是 DLAA，寫出來。</summary>
        public static string MethodName(string method, UpscalingMode mode) =>
            method == UpscalingSettings.Dlss && mode == UpscalingMode.NativeAA ? MenuStrings.GetOr("settings.upscaling.method.dlaa", "DLSS (DLAA)") : MethodName(method);

        public static string MethodName(string method)
        {
            string key = method == UpscalingSettings.Dlss ? "dlss"
                : method == UpscalingSettings.Fsr2 ? "fsr2"
                : method == UpscalingSettings.Stp ? "stp"
                : method == UpscalingSettings.Fsr1 ? "fsr1"
                : method == UpscalingSettings.Bilinear ? "bilinear"
                : method == UpscalingSettings.Taa ? "taa"
                : null;
            return key != null ? MenuStrings.GetOr("settings.upscaling.method." + key, method) : method;
        }

        // ================= 語言 =================

        static List<MenuItem> Language(MenuContext ctx)
        {
            var items = new List<MenuItem>();
            foreach (MenuStrings.Language language in MenuStrings.Languages)
            {
                MenuStrings.Language l = language;
                items.Add(new MenuItem
                {
                    Id = "lang:" + l.Code,
                    Kind = MenuItemKind.Action,
                    Label = () => l.Name,
                    // 繁體中文以外的語言：寫清楚「目前只有選單翻譯」
                    Detail = () => l.Code == GameSettings.DefaultLanguage ? string.Empty : S("settings.language.menus_only"),
                    Checked = () => MenuStrings.CurrentCode == l.Code,
                    Run = () =>
                    {
                        Edit(SettingsCategory.Language, s => s.language = l.Code);
                        ctx.Controller.Refresh();
                    },
                    Help = () => S("settings.language.help"),
                });
            }
            items.Add(Reset(ctx, SettingsCategory.Language));
            return items;
        }

        // ================= 操作 =================

        static List<MenuItem> Controls(MenuContext ctx)
        {
            MenuItem sensitivity = MenuItem.Slider("mouse_sensitivity", () => S("settings.controls.sensitivity"), () => Cur.mouseSensitivity,
                v => Edit(SettingsCategory.Controls, s => s.mouseSensitivity = v),
                GameSettings.SensitivityMin, GameSettings.SensitivityMax, GameSettings.SensitivityStep, () => S("settings.controls.sensitivity.help"));
            sensitivity.ValueText = () => Cur.mouseSensitivity + "%";

            MenuItem invert = MenuItem.Toggle("invert_y", () => S("settings.controls.invert_y"), () => Cur.invertY,
                v => Edit(SettingsCategory.Controls, s => s.invertY = v), () => S("settings.controls.invert_y.help"));

            MenuItem turn = MenuItem.Choice("vr_turn", () => S("settings.controls.vr_turn"),
                () => Keys("settings.controls.vr_turn.snap", "settings.controls.vr_turn.smooth"),
                () => Cur.vrSmoothTurn ? 1 : 0,
                i =>
                {
                    Edit(SettingsCategory.Controls, s => s.vrSmoothTurn = i == 1);
                    VrComfortBridge.PushSmoothTurn(i == 1);
                },
                () => S("settings.controls.vr_turn.help"));

            MenuItem snap = MenuItem.Choice("vr_snap", () => S("settings.controls.vr_snap"), SnapNames,
                () => Array.IndexOf(GameSettings.SnapTurnChoices, Cur.vrSnapTurnDegrees),
                i => Edit(SettingsCategory.Controls, s => s.vrSnapTurnDegrees = GameSettings.SnapTurnChoices[i]),
                () => S("settings.controls.vr_snap.help"));
            snap.Enabled = () => !Cur.vrSmoothTurn;

            MenuItem walk = MenuItem.Choice("vr_walk", () => S("settings.controls.vr_walk"),
                () => Keys("settings.controls.vr_walk.normal", "settings.controls.vr_walk.fast"),
                () => VrComfortBridge.FastWalk ? 1 : 0,
                i =>
                {
                    Edit(SettingsCategory.Controls, s => s.vrFastWalk = i == 1);
                    VrComfortBridge.PushFastWalk(i == 1);
                },
                () => S("settings.controls.vr_walk.help"));

            var items = new List<MenuItem>
            {
                sensitivity,
                invert,
                MenuItem.Header("vr", () => S("settings.controls.vr")),
                turn,
                snap,
                walk,
                Reset(ctx, SettingsCategory.Controls),
                MenuItem.Header("keys_desktop", () => S("settings.controls.keys_desktop")),
            };
            // 按鍵一覽（唯讀）：現在的按鍵是各個系統直接讀鍵盤（重新指定要先重寫輸入層，見報告）
            foreach (string key in DesktopKeys) items.Add(KeyRow("desktop", key));
            items.Add(MenuItem.Header("keys_vr", () => S("settings.controls.keys_vr")));
            foreach (string key in VrKeys) items.Add(KeyRow("vr", key));
            return items;
        }

        static readonly string[] DesktopKeys =
        {
            "move", "look", "action", "release", "wave", "choose", "phone", "menu", "vr_toggle",
        };

        static readonly string[] VrKeys =
        {
            "move", "turn", "trigger", "grip", "stand", "menu", "walk_speed",
        };

        /// <summary>按鍵一覽的一行：左邊是動作、右邊是按鍵（字串表 keys.&lt;desktop|vr&gt;.&lt;id&gt;.action／.key）。</summary>
        static MenuItem KeyRow(string group, string id)
        {
            string prefix = "keys." + group + "." + id;
            return MenuItem.Info("key:" + group + "." + id, () => S(prefix + ".action"), () => S(prefix + ".key"), selectable: true);
        }

        /// <summary>按鍵一覽用到的字串表鍵（EditMode 測試確認兩種語言都有）。</summary>
        public static IEnumerable<string> KeyListStringKeys()
        {
            foreach (string id in DesktopKeys)
            {
                yield return "keys.desktop." + id + ".action";
                yield return "keys.desktop." + id + ".key";
            }
            foreach (string id in VrKeys)
            {
                yield return "keys.vr." + id + ".action";
                yield return "keys.vr." + id + ".key";
            }
        }

        static IReadOnlyList<string> SnapNames()
        {
            var list = new List<string>();
            foreach (int d in GameSettings.SnapTurnChoices) list.Add(MenuStrings.Format("settings.controls.vr_snap.value", d));
            return list;
        }
    }
}
