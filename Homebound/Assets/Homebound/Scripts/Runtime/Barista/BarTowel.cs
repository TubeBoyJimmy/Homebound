using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台的乾毛巾（第八批 bar1，使用者 2026-12-10 第 8 點）：敲掉粉餅之後，沖煮把手的粉碗是濕的、沾著殘粉，用它擦乾淨再接下一份粉。
    /// 摺好放在填壓墊和敲渣桶之間（敲完轉身就擦得到；擦蒸氣管的濕毛巾是另一條，在 Strada 的蒸氣管旁邊，第二段才會用）。
    /// <list type="bullet">
    /// <item>桌面：拿著沖煮把手，對準毛巾按 E（「擦乾淨粉碗」）。</item>
    /// <item>VR：拿著沖煮把手，把濾杯在毛巾上抹一下（濾杯靠近毛巾、手在動；見 <see cref="Portafilter"/>）。</item>
    /// <item>毛巾固定在檯面上（不是拿得起來的工具）：咖啡廳的繪製數量有上限（每多一個能拿的東西就多一個要畫的物件），外觀併在敲渣桶的網格裡。</item>
    /// <item>沒擦就接粉：照樣做得出來，這一杯多一個小小的扣分和一句說明（<see cref="Homebound.Core.DrinkNotes.WetBasket"/>）。</item>
    /// </list>
    /// </summary>
    public sealed class BarTowel : MonoBehaviour, IToolTarget
    {
        BarStation _station;

        public string InteractableName => "吧台毛巾（乾）";

        /// <summary>擦過幾次（測試用）。</summary>
        public int Wipes { get; private set; }

        public event Action<BarTowel, Portafilter> Wiped;

        /// <summary>VR 抹的時候，濾杯要靠近的那一點（毛巾的中心、上面一點）。</summary>
        public Vector3 WipePoint => transform.position + transform.up * 0.015f;

        public void SetupTowel(BarStation station)
        {
            _station = station;
        }

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (!(tool is Portafilter p)) return false;
            if (p.HasGrounds)
            {
                reason = p.Spent ? "粉碗裡還有粉餅：先在敲渣桶上敲掉" : "粉碗裡有粉：擦的是空的粉碗";
                return false;
            }
            reason = null;
            return true;
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            Wipe((Portafilter)tool);
        }

        public string UseVerb(IGrabbable tool) => tool is Portafilter p && p.BasketDirty ? "擦乾淨粉碗" : "擦一下粉碗";

        /// <summary>擦這支把手的粉碗。</summary>
        public void Wipe(Portafilter portafilter)
        {
            if (portafilter == null || portafilter.HasGrounds) return;
            portafilter.WipeBasket();
            Wipes++;
            if (_station != null) _station.Sound.Raise(BarCue.TowelWipe, portafilter.transform.position);
            Wiped?.Invoke(this, portafilter);
        }
    }
}
