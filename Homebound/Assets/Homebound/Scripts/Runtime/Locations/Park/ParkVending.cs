using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 入口廣場東側的自動販賣機（沒有任何字和商標，白色的機身）和旁邊的空罐回收箱：
    /// <list type="bullet">
    /// <item>上面一條發光的燈箱（沒有字）、背光的樣品展示窗（純色的罐子，每罐下面一條紅或藍的色條）。</item>
    /// <item>展示窗下面一排三個按鈕（<see cref="PressButton"/>，物件名稱 <see cref="ParkSpec.VendingButtonNames"/>，
    /// 顯示名稱「罐裝咖啡」「綠茶」「熱可可」）：顏色是咖啡、綠茶、可可的顏色，按下時閃黃色。</item>
    /// <item>右邊（從正面看）是投幣、紙鈔的面板；下面是取物口，開口中央有一個空的 Transform（<see cref="ParkSpec.VendingSlotName"/>，forward 朝外）。</item>
    /// <item>機器自己的燈：前面一盞不投影的點光源，照亮販賣機前面的廣場。</item>
    /// </list>
    /// </summary>
    public static class ParkVending
    {
        public const string MachineName = "自動販賣機";
        public const string RecycleName = "回收箱";
        public const string GlowLightName = "販賣機的燈";

        public readonly struct Result
        {
            public readonly PressButton[] Buttons;
            public readonly Transform Slot;

            public Result(PressButton[] buttons, Transform slot)
            {
                Buttons = buttons;
                Slot = slot;
            }
        }

        /// <summary>第 k 個按鈕在販賣機座標裡的 x（從正面看由左到右：咖啡、綠茶、可可；+X 是從正面看的左邊）。</summary>
        public static float ButtonLocalX(int k) => 0.06f + (1 - k) * S.VendingButtonSpacing;

        public static Result Build(ParkContext c)
        {
            ParkMaterials m = c.M;
            Matrix4x4 f = S.VendingFrame;
            Vector3 at = S.VendingCenter;
            float w = S.VendingWidth, d = S.VendingDepth, h = S.VendingHeight;
            float hz = d / 2f;

            // 機身、底座
            c.Mesh(m.VendingBody, at).AddBox(f, new Vector3(0f, (0.06f + h) / 2f, 0f), new Vector3(w, h - 0.06f, d), bottom: false);
            c.Mesh(m.VendingDark, at).AddBox(f, new Vector3(0f, 0.03f, -0.02f), new Vector3(w - 0.04f, 0.06f, d - 0.06f), bottom: false);
            // 上面的燈箱（沒有字）、樣品展示窗（外框和背光的面板）
            c.Mesh(m.VendingHeader, at).AddFacingQuad(f, new Vector3(0f, 1.745f, hz + 0.003f), w - 0.12f, 0.10f, new Rect(0f, 0f, 1f, 1f));
            c.Mesh(m.VendingPanel, at).AddBox(f, new Vector3(0f, 1.39f, hz + 0.004f), new Vector3(w - 0.08f, 0.60f, 0.008f));
            c.Mesh(m.VendingDisplay, at).AddFacingQuad(f, new Vector3(0f, 1.39f, hz + 0.0085f), w - 0.14f, 0.54f, new Rect(0f, 0f, 1f, 1f));
            // 按鈕那一排的深色面板
            c.Mesh(m.VendingPanel, at).AddBox(f, new Vector3(0.06f, S.VendingButtonHeight, hz + 0.004f), new Vector3(0.62f, 0.17f, 0.008f));
            // 投幣、紙鈔的面板（從正面看的右邊）：投幣口、紙鈔口、退幣鈕
            c.Mesh(m.VendingPanel, at).AddBox(f, new Vector3(-0.33f, 0.74f, hz + 0.015f), new Vector3(0.24f, 0.34f, 0.03f));
            HomeStreetMeshBuilder steel = c.Mesh(m.Stainless, at);
            steel.AddBox(f, new Vector3(-0.33f, 0.85f, hz + 0.031f), new Vector3(0.05f, 0.012f, 0.004f));
            steel.AddBox(f, new Vector3(-0.33f, 0.76f, hz + 0.031f), new Vector3(0.15f, 0.01f, 0.004f));
            steel.AddBox(f, new Vector3(-0.33f, 0.65f, hz + 0.031f), new Vector3(0.07f, 0.05f, 0.006f));
            // 取物口：深色的開口、外框、上半部往裡面推的蓋板
            float slotX = S.VendingSlotSide, slotY = S.VendingSlotHeight;
            c.Mesh(m.VendingPanel, at).AddBox(f, new Vector3(slotX, slotY, hz + 0.004f), new Vector3(S.VendingSlotWidth + 0.06f, S.VendingSlotOpening + 0.06f, 0.008f));
            c.Mesh(m.VendingDark, at).AddFacingQuad(f, new Vector3(slotX, slotY, hz + 0.0085f), S.VendingSlotWidth, S.VendingSlotOpening, new Rect(0f, 0f, 1f, 1f));
            c.Mesh(m.VendingBody, at).AddBox(f * Matrix4x4.TRS(new Vector3(slotX, slotY + S.VendingSlotOpening * 0.25f, hz + 0.004f), Quaternion.Euler(-20f, 0f, 0f), Vector3.one),
                Vector3.zero, new Vector3(S.VendingSlotWidth - 0.02f, S.VendingSlotOpening * 0.5f, 0.006f));

            // 三個按鈕：自己的物件和 Renderer（按下時閃黃色），碰撞體就是按鈕本身
            var buttons = new PressButton[S.VendingButtonNames.Length];
            for (int k = 0; k < buttons.Length; k++)
            {
                Vector3 center = f.MultiplyPoint3x4(new Vector3(ButtonLocalX(k), S.VendingButtonHeight, hz));
                GameObject go = ParkContext.Part(c.Objects, S.VendingButtonNames[k], center, S.VendingButtonSize, f.rotation, m.VendingButtons[k], collider: true, shadows: false);
                var button = go.AddComponent<PressButton>();
                button.SetDisplayName(S.VendingButtonLabels[k]);
                buttons[k] = button;
            }

            // 取物口開口中央的空 Transform（forward 朝外）
            var slot = new GameObject(S.VendingSlotName).transform;
            slot.SetParent(c.Objects, false);
            slot.SetPositionAndRotation(f.MultiplyPoint3x4(new Vector3(slotX, slotY, hz - 0.04f)), f.rotation);

            c.Solid(MachineName, f, new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d));
            BuildRecycleBox(c);
            // 機器自己的燈：照亮前面的廣場（離機器 1.1 公尺，不然白色的機身會過曝、展示窗上有一大塊高光）
            c.Point(GlowLightName, f.MultiplyPoint3x4(new Vector3(0f, 1.0f, hz + 1.1f)), 4.5f, 1.2f, new Color(0.9f, 0.95f, 1f));
            ParkVendingMachine.Attach(c.Objects, buttons, slot); // 按按鈕就在取物口掉一罐飲料（M5 第五批，公園的約會 E15）
            return new Result(buttons, slot);
        }

        /// <summary>空罐回收箱（淺灰的箱子、綠色的蓋子、正面上方一個圓的投入口；沒有字）。</summary>
        static void BuildRecycleBox(ParkContext c)
        {
            ParkMaterials m = c.M;
            Matrix4x4 f = Matrix4x4.TRS(S.RecycleCenter, Quaternion.Euler(0f, S.VendingYaw, 0f), Vector3.one);
            Vector3 at = S.RecycleCenter;
            float w = S.RecycleWidth, d = S.RecycleDepth, h = S.RecycleHeight;
            HomeStreetMeshBuilder palette = c.Mesh(m.Props.Material, at);
            palette.AddBoxUv(f, new Vector3(0f, (h - 0.06f) / 2f, 0f), new Vector3(w, h - 0.06f, d), ParkMaterials.Uv(ParkColor.BinGray), bottom: false);
            palette.AddBoxUv(f, new Vector3(0f, h - 0.03f, 0f), new Vector3(w + 0.02f, 0.06f, d + 0.02f), ParkMaterials.Uv(ParkColor.BinLid));
            Vector3 front = f.MultiplyVector(Vector3.forward);
            c.Mesh(m.Dark, at).AddDisc(f.MultiplyPoint3x4(new Vector3(0f, 0.70f, d / 2f + 0.002f)), front, 0.06f, 16);
            c.Solid(RecycleName, f, new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d));
        }
    }
}
