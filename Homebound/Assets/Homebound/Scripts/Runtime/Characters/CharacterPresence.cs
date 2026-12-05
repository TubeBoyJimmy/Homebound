using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 角色在場景裡的存在：準心對得到她，但路由器只讓白名單裡的動作通過（R13）；
    /// 同時定義玩家不能進入的範圍（見 Player.PlayerSpace）。
    /// </summary>
    public class CharacterPresence : MonoBehaviour, ICharacterTarget
    {
        /// <summary>預設範圍半徑（公尺），從角色的中心線算起。</summary>
        public const float DefaultKeepOutRadius = 0.6f;

        static readonly List<CharacterPresence> ActiveList = new List<CharacterPresence>();

        [SerializeField] string characterId = CharacterIds.Heroine;
        [SerializeField] float keepOutRadius = DefaultKeepOutRadius;

        /// <summary>目前場景裡所有啟用中的角色。</summary>
        public static IReadOnlyList<CharacterPresence> Active => ActiveList;

        public string CharacterId => characterId;
        public string InteractableName => characterId;
        public float KeepOutRadius => keepOutRadius;

        public void Configure(string id, float radius)
        {
            characterId = id;
            keepOutRadius = radius;
        }

        public float HorizontalDistanceTo(Vector3 position)
        {
            Vector3 d = position - transform.position;
            d.y = 0f;
            return d.magnitude;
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
