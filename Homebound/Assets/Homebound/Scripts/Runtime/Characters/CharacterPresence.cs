using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Characters
{
    /// <summary>角色願意收下哪些東西、收下之後做什麼（由事件提供，見 <see cref="CharacterPresence.Receiver"/>）。</summary>
    public interface IItemReceiver
    {
        bool Accepts(IGrabbable item, out string reason);
        void OnReceived(IGrabbable item);
    }

    /// <summary>
    /// 角色在場景裡的存在：準心對得到她，但路由器只讓白名單裡的動作通過（R13）；
    /// 遞東西是白名單裡的動作，她收不收由進行中的事件決定（<see cref="Receiver"/>）；
    /// 同時定義玩家不能進入的範圍（見 Player.PlayerSpace）。範圍有兩種：
    /// - 走路範圍（<see cref="KeepOutZone"/>，背景乘客也有）：玩家走路時不能進入。站著時是以她為中心的圓；
    ///   坐著時是「臀部到膝蓋」這段線往外擴 <see cref="KeepOutZone.SeatedWalkRadius"/>（像一顆膠囊），
    ///   走道中間可以通過，但不能從正面或側面走進她的身體。
    /// - 個人空間（只有她有）：判斷玩家能不能坐在附近。中心是她的身體（坐著時是臀部），半徑是定義檔的值；
    ///   所以她旁邊的座位不能坐（2026-12-06 維持 M1a 的規則；要不要開放是內容規則的決定）。
    /// </summary>
    public class CharacterPresence : KeepOutZone, ICharacterTarget, IOfferRecipient
    {
        /// <summary>預設範圍半徑（公尺），從角色的中心線算起。</summary>
        public const float DefaultKeepOutRadius = 0.6f;

        static readonly List<CharacterPresence> ActiveList = new List<CharacterPresence>();

        [SerializeField] string characterId = CharacterIds.Heroine;
        [SerializeField] float keepOutRadius = DefaultKeepOutRadius;

        // 個人空間的中心（本地座標）
        Vector3 _personalLocalCenter;

        /// <summary>目前場景裡所有啟用中的角色（不含背景乘客；乘客只有走路範圍，見 <see cref="KeepOutZone.ActiveAll"/>）。</summary>
        public static IReadOnlyList<CharacterPresence> Active => ActiveList;

        public string CharacterId => characterId;

        /// <summary>畫面提示上的稱呼。名字還沒定（DESIGN.md §2.2），女主角暫時叫「她」。</summary>
        public string InteractableName => !string.IsNullOrEmpty(_displayName) ? _displayName
            : characterId == CharacterIds.Heroine ? "她" : characterId;

        string _displayName = string.Empty;

        /// <summary>
        /// 現在願意收下什麼東西：由進行中的事件設定（例如 E1 等你把員工證還她）。
        /// 沒有設定時，她不收任何東西；遞東西本身也不會改變任何數值（R12、R13）。
        /// </summary>
        public IItemReceiver Receiver { get; set; }

        /// <summary>
        /// 同意過的接觸（R5、R13）：由經過同意閘門的事件設定（例如牽手），這段時間手或頭靠近她不算侵入個人空間。
        /// 預設 false；M1b 沒有任何事件設定它（見 <see cref="PersonalSpaceMonitor"/>）。
        /// </summary>
        public bool ContactInvited { get; set; }

        public void SetDisplayName(string displayName)
        {
            _displayName = displayName ?? string.Empty;
        }

        public bool CanReceive(IGrabbable item, out string reason)
        {
            if (Receiver == null)
            {
                reason = $"{InteractableName}現在不需要這個";
                return false;
            }
            return Receiver.Accepts(item, out reason);
        }

        public void Receive(IGrabbable item)
        {
            IItemReceiver receiver = Receiver;
            receiver?.OnReceived(item);
        }

        /// <summary>站著時走路範圍的半徑（公尺）：定義檔的值（坐著時見 <see cref="KeepOutZone.SeatedWalkRadius"/>）。</summary>
        public override float StandingRadius => keepOutRadius;

        /// <summary>個人空間的半徑（公尺）：定義檔的值，站或坐都一樣。</summary>
        public float PersonalSpaceRadius => keepOutRadius;

        /// <summary>個人空間的中心（世界座標）。</summary>
        public Vector3 PersonalSpaceCenter => transform.TransformPoint(_personalLocalCenter);

        public void Configure(string id, float radius)
        {
            characterId = id;
            keepOutRadius = radius;
        }

        /// <summary>position 到個人空間中心的水平距離。</summary>
        public float DistanceToPersonalSpaceCenter(Vector3 position)
        {
            Vector3 d = position - PersonalSpaceCenter;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>坐下時呼叫：走路範圍改成臀部到膝蓋的膠囊，個人空間中心移到臀部。參數是本地座標。</summary>
        public override void SetSeatedShape(Vector3 localHips, Vector3 localKnees)
        {
            base.SetSeatedShape(localHips, localKnees);
            _personalLocalCenter = Flatten(localHips);
        }

        /// <summary>站起來時呼叫：回到以她為中心的圓。</summary>
        public override void SetStandingShape()
        {
            base.SetStandingShape();
            _personalLocalCenter = Vector3.zero;
        }

        /// <summary>VRM 模型預設沒有碰撞體；沒有的話補一個人形大小的膠囊，讓準心對得到她。</summary>
        public void EnsureAimCollider()
        {
            if (GetComponentInChildren<Collider>() != null) return;
            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.8f, 0f);
            capsule.height = 1.6f;
            capsule.radius = 0.25f;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (!ActiveList.Contains(this)) ActiveList.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ActiveList.Remove(this);
        }
    }
}
