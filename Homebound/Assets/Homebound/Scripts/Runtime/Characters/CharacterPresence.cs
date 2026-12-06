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
    /// - 走路範圍：玩家走路時不能進入。站著時是以她為中心的圓；
    ///   坐著時是「臀部到膝蓋」這段線往外擴 <see cref="SeatedWalkRadius"/>（像一顆膠囊），
    ///   走道中間可以通過，但不能從正面或側面走進她的身體。
    /// - 個人空間：判斷玩家能不能坐在附近。中心是她的身體（坐著時是臀部），半徑是定義檔的值；
    ///   所以她旁邊的座位不能坐（2026-12-06 維持 M1a 的規則；要不要開放是內容規則的決定）。
    /// </summary>
    public class CharacterPresence : MonoBehaviour, ICharacterTarget, IOfferRecipient
    {
        /// <summary>預設範圍半徑（公尺），從角色的中心線算起。</summary>
        public const float DefaultKeepOutRadius = 0.6f;

        /// <summary>坐著時走路範圍的半徑（公尺）：玩家身體約 0.25 公尺，再留 0.1 公尺。</summary>
        public const float SeatedWalkRadius = 0.35f;

        static readonly List<CharacterPresence> ActiveList = new List<CharacterPresence>();

        [SerializeField] string characterId = CharacterIds.Heroine;
        [SerializeField] float keepOutRadius = DefaultKeepOutRadius;

        // 走路範圍的中心線（本地座標，只看水平方向）；兩端相同時就是一個點
        Vector3 _walkLocalA;
        Vector3 _walkLocalB;
        bool _seated;
        // 個人空間的中心（本地座標）
        Vector3 _personalLocalCenter;

        /// <summary>目前場景裡所有啟用中的角色。</summary>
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

        /// <summary>走路範圍的半徑（公尺）：站著是定義檔的值，坐著是 <see cref="SeatedWalkRadius"/>。</summary>
        public float KeepOutRadius => _seated ? SeatedWalkRadius : keepOutRadius;

        /// <summary>個人空間的半徑（公尺）：定義檔的值，站或坐都一樣。</summary>
        public float PersonalSpaceRadius => keepOutRadius;

        /// <summary>個人空間的中心（世界座標）。</summary>
        public Vector3 PersonalSpaceCenter => transform.TransformPoint(_personalLocalCenter);

        public void Configure(string id, float radius)
        {
            characterId = id;
            keepOutRadius = radius;
        }

        /// <summary>position 到走路範圍中心線的水平距離；小於 <see cref="KeepOutRadius"/> 就在範圍內。</summary>
        public float HorizontalDistanceTo(Vector3 position)
        {
            Vector3 d = position - NearestKeepOutPoint(position);
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>走路範圍中心線上離 position 最近的點（y = 0）。玩家沿著範圍邊緣滑動時用來算方向。</summary>
        public Vector3 NearestKeepOutPoint(Vector3 position)
        {
            Vector3 a = transform.TransformPoint(_walkLocalA);
            Vector3 b = transform.TransformPoint(_walkLocalB);
            a.y = 0f;
            b.y = 0f;
            position.y = 0f;
            Vector3 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(position - a, ab) / lengthSq);
            return a + ab * t;
        }

        /// <summary>position 到個人空間中心的水平距離。</summary>
        public float DistanceToPersonalSpaceCenter(Vector3 position)
        {
            Vector3 d = position - PersonalSpaceCenter;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>坐下時呼叫：走路範圍改成臀部到膝蓋的膠囊，個人空間中心移到臀部。參數是本地座標。</summary>
        public void SetSeatedShape(Vector3 localHips, Vector3 localKnees)
        {
            _walkLocalA = Flatten(localHips);
            _walkLocalB = Flatten(localKnees);
            _personalLocalCenter = Flatten(localHips);
            _seated = true;
        }

        /// <summary>站起來時呼叫：回到以她為中心的圓。</summary>
        public void SetStandingShape()
        {
            _walkLocalA = Vector3.zero;
            _walkLocalB = Vector3.zero;
            _personalLocalCenter = Vector3.zero;
            _seated = false;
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

        static Vector3 Flatten(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        void OnEnable()
        {
            if (!ActiveList.Contains(this)) ActiveList.Add(this);
        }

        void OnDisable()
        {
            ActiveList.Remove(this);
        }
    }
}
