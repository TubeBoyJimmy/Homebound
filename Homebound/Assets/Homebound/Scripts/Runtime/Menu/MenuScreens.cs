using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Menu
{
    /// <summary>建選單畫面時要用的東西：在標題還是遊戲中、地點清單、回到遊戲的方法。</summary>
    public sealed class MenuContext
    {
        public MenuController Controller;
        /// <summary>遊戲中的暫停選單（不是標題）。</summary>
        public bool InGame;
        /// <summary>遊戲中的 GameRoot（標題時是 null）。</summary>
        public GameRoot Root;
        /// <summary>內容清單裡登記的地點（場景選擇用）。</summary>
        public IReadOnlyList<LocationDefinition> Locations;
        /// <summary>暫停選單：回到遊戲。</summary>
        public Action Resume;
        /// <summary>在 VR 裡（世界空間的面板）。</summary>
        public bool InVr;
    }

    /// <summary>
    /// 選單的各個畫面（資料和邏輯；長怎樣由畫面決定）。主選單的順序照使用者要的：
    /// 繼續遊戲、開始遊戲、場景選擇、遊戲設定、銘謝、遊戲退出。暫停選單：回到遊戲、遊戲設定、（參觀時）換地點、回主選單、遊戲退出。
    /// </summary>
    public static class MenuScreens
    {
        public static readonly string[] TitleItemIds = { "continue", "start", "tour", "settings", "credits", "quit" };

        static string S(string key) => MenuStrings.Get(key);

        // ================= 標題 =================

        public static MenuScreen TitleMain(MenuContext ctx)
        {
            var screen = new MenuScreen
            {
                Id = "title",
                Layout = MenuLayout.Main,
                Title = () => "Homebound",
                Subtitle = () => S("title.tagline"),
            };
            screen.Build = () =>
            {
                SaveSummary save = SaveSummary.Read();
                return new List<MenuItem>
                {
                    MenuItem.Button("continue", () => S("title.continue"), () => Continue(ctx), () => save.Readable,
                        () => save.Readable ? save.Text : save.Exists ? S("title.continue.unreadable") : S("title.continue.none")),
                    MenuItem.Button("start", () => S("title.start"), () => StartNew(ctx, save), detail: () => S("title.start.detail")),
                    MenuItem.Button("tour", () => S("title.tour"), () => ctx.Controller.Push(Tour(ctx)), detail: () => S("title.tour.detail")),
                    MenuItem.Button("settings", () => S("title.settings"), () => ctx.Controller.Push(SettingsPages.Build(ctx)), detail: () => S("title.settings.detail")),
                    MenuItem.Button("credits", () => S("title.credits"), () => ctx.Controller.Push(Credits(ctx)), detail: () => S("title.credits.detail")),
                    MenuItem.Button("quit", () => S("title.quit"), () => ConfirmQuit(ctx)),
                };
            };
            return screen;
        }

        static void Continue(MenuContext ctx)
        {
            if (GameLaunch.ContinueGame(out string why)) return;
            ShowNotice(ctx, "continue_failed", () => S("dialog.continue_failed.title"), () => MenuStrings.Format("dialog.continue_failed.message", why));
            ctx.Controller.Refresh();
        }

        static void StartNew(MenuContext ctx, SaveSummary save)
        {
            if (!save.Exists)
            {
                GameLaunch.StartNewGame();
                return;
            }
            Confirm(ctx, "new_game", () => S("dialog.new_game.title"),
                () => save.Readable ? MenuStrings.Format("dialog.new_game.message", save.Text) : S("dialog.new_game.message_unreadable"),
                () => S("dialog.new_game.confirm"), GameLaunch.StartNewGame);
        }

        static void ConfirmQuit(MenuContext ctx)
        {
            Confirm(ctx, "quit", () => S("dialog.quit.title"),
                () => CommuteInProgress(ctx) ? S("dialog.quit.message_commute") : S("dialog.quit.message"),
                () => S("dialog.quit.confirm"), GameLaunch.Quit);
        }

        // ================= 暫停 =================

        public static MenuScreen PauseMain(MenuContext ctx)
        {
            var screen = new MenuScreen
            {
                Id = "pause",
                Layout = MenuLayout.Main,
                Title = () => S("pause.title"),
                Subtitle = () => PauseSubtitle(ctx),
            };
            screen.Build = () =>
            {
                var items = new List<MenuItem>
                {
                    MenuItem.Button("resume", () => S("pause.resume"), () => ctx.Resume?.Invoke()),
                    MenuItem.Button("settings", () => S("pause.settings"), () => ctx.Controller.Push(SettingsPages.Build(ctx))),
                };
                // 第八批 W4-G：她的造型和衣櫃。只有桌面有（造型畫面是桌面的畫面）；參觀模式沒有進度，不放。
                if (!ctx.InVr && !GameLaunch.IsTour)
                    items.Add(MenuItem.Button("look", () => S("pause.look"), () => OpenLook(ctx), detail: () => S("pause.look.detail")));
                // 第八批 collect3：你的造型（男主角），在「她的造型」旁邊，條件和她的一樣（合併時把 MenuGamePlayTests 寫死的那一行加上 "you_look"，這裡不再分自動測試）。
                if (!ctx.InVr && !GameLaunch.IsTour)
                    items.Add(MenuItem.Button("you_look", () => S("pause.you_look"), () => OpenPlayerLook(ctx), detail: () => S("pause.you_look.detail")));
                if (GameLaunch.IsTour)
                    items.Add(MenuItem.Button("tour", () => S("pause.change_location"), () => ctx.Controller.Push(Tour(ctx)), detail: () => S("pause.change_location.detail")));
                items.Add(MenuItem.Button("title", () => S("pause.to_title"), () => ReturnToTitle(ctx),
                    detail: () => CommuteInProgress(ctx) ? S("pause.to_title.detail_commute") : string.Empty));
                items.Add(MenuItem.Button("quit", () => S("pause.quit"), () => ConfirmQuit(ctx)));
                return items;
            };
            return screen;
        }

        /// <summary>
        /// 暫停選單的「她的造型」：先關暫停選單（開著時造型畫面不讓開；造型畫面自己會再讓遊戲停著），下一幀才打開造型畫面——
        /// 暫停關上的那一幀遊戲的輸入還擋著（同一個按鍵不會被選單和遊戲各用一次）。打不開時造型那邊會用提示說原因。
        /// </summary>
        static void OpenLook(MenuContext ctx)
        {
            ctx.Resume?.Invoke();
            Homebound.Runtime.Look.LookService.OpenScreenNextFrame();
        }

        /// <summary>暫停選單的「你的造型」（第八批 collect3）：和「她的造型」一樣先關暫停選單，下一幀才打開（打不開時用提示說原因）。</summary>
        static void OpenPlayerLook(MenuContext ctx)
        {
            ctx.Resume?.Invoke();
            Homebound.Runtime.Look.PlayerLookService.OpenScreenNextFrame();
        }

        static string PauseSubtitle(MenuContext ctx)
        {
            LocationRoot here = ctx.Root != null ? ctx.Root.Location : null;
            string name = here != null && here.Definition != null ? LocationName(here.Definition) : string.Empty;
            if (GameLaunch.IsTour) return MenuStrings.Format("pause.subtitle.tour", name);
            return name;
        }

        /// <summary>有進行中的通勤（不是參觀、不是沙盒）。回主選單、退出前要先問。</summary>
        public static bool CommuteInProgress(MenuContext ctx)
        {
            if (ctx == null || !ctx.InGame || ctx.Root == null || ctx.Root.Commute == null || GameLaunch.IsTour) return false;
            return ctx.Root.Commute.Phase != CommutePhase.Off;
        }

        static void ReturnToTitle(MenuContext ctx)
        {
            if (!CommuteInProgress(ctx))
            {
                GameLaunch.ReturnToTitle();
                return;
            }
            Confirm(ctx, "to_title", () => S("dialog.to_title.title"), () => S("dialog.to_title.message"),
                () => S("dialog.to_title.confirm"), GameLaunch.ReturnToTitle);
        }

        // ================= 場景選擇（參觀模式）=================

        /// <summary>咖啡廳「吧台開放」那一項的 id 尾巴。</summary>
        public const string BarSuffix = "+bar";

        /// <summary>場景選擇要列的地點：內容清單裡登記的每個地點（有 prefab 的；同一個 id 只列一次，順序照內容清單）。</summary>
        public static List<LocationDefinition> TourLocations(IReadOnlyList<LocationDefinition> all)
        {
            var list = new List<LocationDefinition>();
            if (all == null) return list;
            var seen = new HashSet<string>();
            foreach (LocationDefinition d in all)
                if (d != null && d.prefab != null && !string.IsNullOrEmpty(d.id) && seen.Add(d.id)) list.Add(d);
            return list;
        }

        public static MenuScreen Tour(MenuContext ctx)
        {
            var screen = new MenuScreen
            {
                Id = "tour",
                Title = () => S("tour.title"),
                Subtitle = () => S("tour.subtitle"),
                Footer = () => S("tour.footer"),
            };
            screen.Build = () =>
            {
                var items = new List<MenuItem>();
                foreach (LocationDefinition definition in TourLocations(ctx.Locations))
                {
                    LocationDefinition d = definition;
                    items.Add(MenuItem.Button("loc:" + d.id, () => LocationName(d), () => GoTo(ctx, d.id, false), detail: () => LocationTag(d)));
                    // 加分項：咖啡廳可以「吧台開放」，直接練習沖咖啡（除錯鍵 Shift+F8 的功能：矮門打開、吧台裡面走得進去）
                    if (d.id == CommuteLoop.CafeId)
                        items.Add(MenuItem.Button("loc:" + d.id + BarSuffix, () => MenuStrings.Format("tour.cafe_bar", LocationName(d)),
                            () => GoTo(ctx, d.id, true), detail: () => S("tour.cafe_bar.detail")));
                }
                return items;
            };
            screen.Preview = item => PreviewFor(ctx, item);
            return screen;
        }

        static MenuPreview PreviewFor(MenuContext ctx, MenuItem item)
        {
            if (item == null || !item.Id.StartsWith("loc:")) return null;
            string id = item.Id.Substring(4);
            bool bar = id.EndsWith(BarSuffix);
            if (bar) id = id.Substring(0, id.Length - BarSuffix.Length);
            LocationDefinition d = TourLocations(ctx.Locations).Find(l => l.id == id);
            if (d == null) return null;
            bool isPrivate = d.privacy == Homebound.Core.LocationPrivacy.Private;
            string body = isPrivate ? S("tour.preview.private")
                : d.hasPassengers ? S("tour.preview.public_passengers") : S("tour.preview.public");
            if (bar) body += "\n\n" + S("tour.preview.bar");
            body += "\n\n" + S("tour.preview.rules");
            return new MenuPreview { Title = bar ? item.LabelText : LocationName(d), Tag = LocationTag(d), Body = body, Private = isPrivate };
        }

        static void GoTo(MenuContext ctx, string locationId, bool openBar)
        {
            if (!ctx.InGame)
            {
                GameLaunch.StartTour(locationId, openBar);
                return;
            }
            // 遊戲中（參觀模式的暫停選單）：回到遊戲再換地點（淡出淡入，同一個參觀的狀態）
            if (TourSession.TrySwitch(ctx.Root, locationId, openBar, out string why))
            {
                ctx.Resume?.Invoke();
                return;
            }
            ShowNotice(ctx, "switch_failed", () => S("dialog.switch_failed.title"), () => MenuStrings.Format("dialog.switch_failed.message", why));
        }

        /// <summary>地點的名稱：字串表有 <c>location.&lt;id&gt;</c> 時用字串表的（跟著語言換），沒有就用定義檔的顯示名稱。</summary>
        public static string LocationName(LocationDefinition d)
        {
            if (d == null) return string.Empty;
            string fallback = string.IsNullOrEmpty(d.displayName) ? d.id : d.displayName;
            return MenuStrings.GetOr("location." + d.id, fallback);
        }

        public static string LocationTag(LocationDefinition d)
        {
            if (d == null) return string.Empty;
            if (d.privacy == Homebound.Core.LocationPrivacy.Private) return S("tour.tag.private");
            return d.hasPassengers ? S("tour.tag.public_passengers") : S("tour.tag.public");
        }

        // ================= 銘謝 =================

        public static MenuScreen Credits(MenuContext ctx)
        {
            var screen = new MenuScreen
            {
                Id = "credits",
                Title = () => S("credits.title"),
                Subtitle = () => S("credits.subtitle"),
            };
            screen.Build = () =>
            {
                var items = new List<MenuItem>();
                CreditsData data = CreditsData.Load();
                foreach (CreditsData.Section section in data.sections)
                {
                    var visible = new List<CreditsData.Entry>();
                    foreach (CreditsData.Entry e in section.entries)
                        if (e != null && !e.hidden) visible.Add(e);
                    if (visible.Count == 0) continue;
                    CreditsData.Section s = section;
                    items.Add(MenuItem.Header("section:" + s.id, () => MenuStrings.GetOr(s.titleKey, s.id)));
                    foreach (CreditsData.Entry entry in visible)
                    {
                        CreditsData.Entry e = entry;
                        items.Add(new MenuItem
                        {
                            Id = "credit:" + e.id,
                            Kind = MenuItemKind.Info,
                            InfoSelectable = true,
                            TwoLine = true,
                            Label = e.DisplayTitle,
                            Detail = e.DisplayDetail,
                        });
                    }
                }
                return items;
            };
            return screen;
        }

        // ================= 對話框 =================

        /// <summary>確認的對話框：取消（預設的焦點，比較安全）＋確定。</summary>
        public static MenuDialog Confirm(MenuContext ctx, string id, Func<string> title, Func<string> message, Func<string> confirmLabel, Action onConfirm)
        {
            var dialog = new MenuDialog { Id = id, Title = title, Message = message, Focus = 0 };
            dialog.Buttons.Add(MenuItem.Button("cancel", () => S("common.cancel"), null));
            MenuItem ok = MenuItem.Button("confirm", confirmLabel, onConfirm);
            ok.Caution = true;
            dialog.Buttons.Add(ok);
            ctx.Controller.ShowDialog(dialog);
            return dialog;
        }

        /// <summary>只有「知道了」的提示。</summary>
        public static MenuDialog ShowNotice(MenuContext ctx, string id, Func<string> title, Func<string> message)
        {
            var dialog = new MenuDialog { Id = id, Title = title, Message = message };
            dialog.Buttons.Add(MenuItem.Button("ok", () => S("common.ok"), null));
            ctx.Controller.ShowDialog(dialog);
            return dialog;
        }
    }
}
