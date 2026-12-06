using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E1 掉落的員工證（DESIGN.md §2.7）：她的員工證掉在地上，你撿起來遞給她，她收下後開始對話（E1_DroppedBadge.yarn）。
    /// 兩個檢查：沒有接觸（只有遞東西，R13 的白名單動作）、沒有旁觀者玩法；她收下東西本身不改任何數值，數值只來自對話。
    /// M4 還沒有到站、下車和走路的動作，所以她不會離開；你不還也沒關係，事件會一直等著。
    /// </summary>
    public sealed class E1DroppedBadge : EventScript, IItemReceiver
    {
        public const string EventId = "E1_dropped_badge";
        public const string StartNode = "E1_Returned";
        public const string BadgeName = "員工證";

        CharacterActor _heroine;
        CharacterPresence _presence;
        PickupItem _badge;

        public PickupItem Badge => _badge;
        /// <summary>她已經收下員工證（對話開始了）。</summary>
        public bool Returned { get; private set; }

        protected override void OnBegin()
        {
            _heroine = CharacterActor.Find(Session.CharacterId);
            _presence = _heroine != null ? _heroine.GetComponent<CharacterPresence>() : null;
            if (_presence == null)
            {
                Debug.LogWarning("E1：找不到女主角，事件直接結束");
                Finish();
                return;
            }
            _badge = FindOrCreateBadge();
            if (!_badge.IsHeld) DropNear(_heroine.transform);
            _presence.Receiver = this;
            Runner.Dialogue.View.ShowHint("她的員工證好像掉在地上了。", 5f);
        }

        public bool Accepts(IGrabbable item, out string reason)
        {
            if (Returned)
            {
                reason = "她已經拿回員工證了";
                return false;
            }
            if (!ReferenceEquals(item, _badge))
            {
                reason = "這不是她的東西";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public void OnReceived(IGrabbable item)
        {
            Returned = true;
            _presence.Receiver = null;
            PutBadgeAway();
            RunDialogue();
        }

        async void RunDialogue()
        {
            await RunDialogueAsync(StartNode);
            if (this != null) Finish();
        }

        protected override void OnFinish()
        {
            if (_presence != null && ReferenceEquals(_presence.Receiver, this)) _presence.Receiver = null;
            if (Returned && _badge != null) _badge.gameObject.SetActive(false);
        }

        /// <summary>
        /// 她收下員工證，直接收進包包（不顯示在她手上）：她的手垂在身側，掛在手上的員工證會插進裙子，
        /// 又不能為了這一下加新的動畫片段（每個片段都要做 R16 的逐幀檢查，DESIGN.md §6 U12）。
        /// </summary>
        void PutBadgeAway()
        {
            _badge.gameObject.SetActive(false);
        }

        /// <summary>從她身前、靠走道那一側、膝蓋的高度掉到地上（落點限制在玩家走得到的範圍內）。</summary>
        void DropNear(Transform heroine)
        {
            Vector3 spot = heroine.position + heroine.forward * 0.55f + heroine.right * 0.15f;
            spot = LocationRoot.CurrentWalkable.Clamp(spot);
            _badge.Detach();
            _badge.transform.SetPositionAndRotation(new Vector3(spot.x, 0.5f, spot.z), Quaternion.Euler(0f, 25f, 0f));
        }

        static PickupItem FindOrCreateBadge()
        {
            foreach (PickupItem item in FindObjectsByType<PickupItem>())
                if (item.InteractableName == BadgeName) return item;

            // 車廂建造器本來就會在地上放一張；被拿走或刪掉時才另外做一張
            GameObject card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.name = BadgeName;
            card.transform.localScale = new Vector3(0.12f, 0.01f, 0.08f);
            var material = new Material(CarMeshes.DefaultMaterial);
            material.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.9f));
            card.GetComponent<MeshRenderer>().sharedMaterial = material;
            card.AddComponent<Rigidbody>();
            var badge = card.AddComponent<PickupItem>();
            badge.SetDisplayName(BadgeName);
            return badge;
        }
    }
}
