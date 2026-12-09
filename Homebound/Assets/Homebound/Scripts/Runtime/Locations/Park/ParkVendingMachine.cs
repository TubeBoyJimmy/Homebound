using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園自動販賣機的機構（M5 第五批，公園約會 E15 的小互動；外觀在 <see cref="ParkVending"/>，那裡只有一行把它掛上去）：
    /// 按 vending_button_1／2／3（罐裝咖啡、綠茶、熱可可），取物口（vending_slot）就掉出一罐那種飲料（<see cref="ParkDrinkCan"/>）。
    /// <list type="bullet">
    /// <item>一次只有一罐：取物口裡那罐被拿起來之前，再按按鈕不會掉第二罐出來。</item>
    /// <item>不用投錢（下班後的約會，不做錢的玩法）。只有咖啡、茶、可可，沒有酒（R8）。</item>
    /// <item>罐子躺在取物口、大半露在機器正面外面（機器本身是一整塊碰撞體，罐子要露出來準心才對得到）。</item>
    /// <item>賣出去的罐子（取物口裡的、掉在地上的、放在她旁邊的）在販賣機刪掉時（換地點）一起刪掉。</item>
    /// </list>
    /// 這個元件放在自己的空物件上，不掛在 vending_slot（合約：vending_slot 是空的 Transform）；建造時不產生任何材質或網格。
    /// </summary>
    public sealed class ParkVendingMachine : MonoBehaviour
    {
        public const string ObjectName = "自動販賣機的機構";
        /// <summary>三個按鈕賣的飲料（和 <see cref="ParkSpec.VendingButtonNames"/>、<see cref="ParkSpec.VendingButtonLabels"/> 一一對應）：台詞的 held_drink()。</summary>
        public static readonly string[] DrinkIds = { "coffee", "green_tea", "cocoa" };
        /// <summary>按鈕沒有材質時的罐子顏色（和 ParkMaterials 的按鈕顏色一樣）。</summary>
        static readonly Color[] FallbackColors =
        {
            new Color(0.36f, 0.22f, 0.13f), new Color(0.22f, 0.50f, 0.24f), new Color(0.62f, 0.20f, 0.16f),
        };

        PressButton[] _buttons = new PressButton[0];
        Action[] _handlers = new Action[0];
        Transform _slot;
        ParkDrinkCan _last;
        readonly List<ParkDrinkCan> _sold = new List<ParkDrinkCan>();

        /// <summary>三個按鈕（順序同 <see cref="DrinkIds"/>）。</summary>
        public IReadOnlyList<PressButton> Buttons => _buttons;
        /// <summary>取物口開口中央的空 Transform（vending_slot）。</summary>
        public Transform Slot => _slot;
        /// <summary>取物口裡還沒被拿走的那一罐；沒有就是 null（這時候才能再買）。</summary>
        public ParkDrinkCan WaitingInOutlet => _last != null && _last.InOutlet ? _last : null;
        /// <summary>賣出去、還在的罐子。</summary>
        public IReadOnlyList<ParkDrinkCan> Sold
        {
            get
            {
                _sold.RemoveAll(c => c == null);
                return _sold;
            }
        }

        /// <summary>把機構掛到販賣機上（<see cref="ParkVending.Build"/> 的那一行）：自己的空物件放在 parent 底下。</summary>
        public static ParkVendingMachine Attach(Transform parent, PressButton[] buttons, Transform slot)
        {
            var go = new GameObject(ObjectName);
            go.transform.SetParent(parent, false);
            var machine = go.AddComponent<ParkVendingMachine>();
            machine.Configure(buttons, slot);
            return machine;
        }

        void Configure(PressButton[] buttons, Transform slot)
        {
            Unsubscribe();
            _buttons = buttons ?? new PressButton[0];
            _slot = slot;
            _handlers = new Action[_buttons.Length];
            for (int i = 0; i < _buttons.Length; i++)
            {
                int k = i;
                _handlers[i] = () => Dispense(k);
                if (_buttons[i] != null) _buttons[i].Pressed += _handlers[i];
            }
        }

        /// <summary>
        /// 按了第 k 個按鈕：取物口是空的時候掉一罐那種飲料出來，回傳那一罐；取物口裡還有一罐沒拿走時什麼都不做，回傳 null。
        /// </summary>
        public ParkDrinkCan Dispense(int k)
        {
            if (k < 0 || k >= DrinkIds.Length || _slot == null) return null;
            if (WaitingInOutlet != null) return null;
            _sold.RemoveAll(c => c == null);
            string label = k < ParkSpec.VendingButtonLabels.Length ? ParkSpec.VendingButtonLabels[k] : DrinkIds[k];
            // 躺著（罐子的軸沿著機器的寬），放在取物口的底上
            _last = ParkDrinkCan.Create(DrinkIds[k], label, DrinkColor(k), transform, OutletPosition(_slot), _slot.rotation * Quaternion.Euler(0f, 0f, 90f));
            _sold.Add(_last);
            return _last;
        }

        /// <summary>
        /// 罐子在取物口的位置：躺在開口的底上，中心比 vending_slot 往外 6 公分（vending_slot 在機器正面裡面 4 公分，所以罐子的大半露在正面外面）。
        /// 販賣機本身是一整塊碰撞體，罐子要露出來，站在前面往下看時準心才會先碰到罐子。
        /// </summary>
        public static Vector3 OutletPosition(Transform slot)
        {
            return slot.position + slot.forward * 0.06f + Vector3.up * (ParkDrinkCan.Diameter / 2f - ParkSpec.VendingSlotOpening / 2f);
        }

        /// <summary>罐子的顏色：和那個按鈕同一個顏色（按鈕沒有材質時用預設的顏色）。</summary>
        Color DrinkColor(int k)
        {
            Renderer renderer = k < _buttons.Length && _buttons[k] != null ? _buttons[k].GetComponent<Renderer>() : null;
            Material material = renderer != null ? renderer.sharedMaterial : null;
            return material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : FallbackColors[k];
        }

        void Unsubscribe()
        {
            for (int i = 0; i < _buttons.Length && i < _handlers.Length; i++)
                if (_buttons[i] != null) _buttons[i].Pressed -= _handlers[i];
        }

        void OnDestroy()
        {
            Unsubscribe();
            foreach (ParkDrinkCan can in _sold)
            {
                if (can == null) continue;
                if (Application.isPlaying) Destroy(can.gameObject);
                else DestroyImmediate(can.gameObject);
            }
            _sold.Clear();
        }
    }
}
