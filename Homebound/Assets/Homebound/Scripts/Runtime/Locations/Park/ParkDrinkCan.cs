using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園自動販賣機賣出來的一罐飲料（M5 第五批，公園約會 E15 的小互動）。
    /// <list type="bullet">
    /// <item>可以撿起來的東西，照 <see cref="PickupItem"/> 的做法：拿在手上跟著手走，放開就掉下去。對準按 E 撿起、對準她按 E 遞出、F 放開。</item>
    /// <item>罐子沒有任何文字和商標，只用顏色分（和販賣機的按鈕同一個顏色：咖啡、綠茶、可可）。沒有酒（R8）。</item>
    /// <item>公園的地面沒有碰撞體：放開之後掉到地面（y = 0）就停在那裡，可以再撿起來，不會一直往下掉。</item>
    /// <item>她收下之後（<see cref="GiveTo"/>）是她的東西：放在她旁邊的長椅上、不受物理影響、準心對不到，不能再拿走。</item>
    /// <item>自己的材質在罐子刪掉時一起刪掉；販賣機刪掉時（換地點），賣出去的罐子也一起刪掉（<see cref="ParkVendingMachine"/>）。</item>
    /// </list>
    /// </summary>
    [RequireComponent(typeof(PickupItem))]
    public sealed class ParkDrinkCan : MonoBehaviour
    {
        /// <summary>罐子的高、直徑（公尺）：350 ml 的罐子大約高 12.2 公分、直徑 6.6 公分（推估）。</summary>
        public const float Height = 0.122f;
        public const float Diameter = 0.066f;

        Rigidbody _body;
        Collider _collider;
        Material _material;
        Transform _outlet;

        /// <summary>哪一種飲料：coffee、green_tea、cocoa（<see cref="ParkVendingMachine.DrinkIds"/>）。</summary>
        public string DrinkId { get; private set; }
        public PickupItem Item { get; private set; }
        /// <summary>她已經收下了（放在她旁邊的長椅上）。</summary>
        public bool GivenAway { get; private set; }
        /// <summary>還躺在販賣機的取物口裡（還沒有被拿起來過）：這時候販賣機不會再掉一罐出來。</summary>
        public bool InOutlet => _outlet != null && transform.parent == _outlet && Item != null && !Item.IsHeld;

        /// <summary>
        /// 做一罐飲料，放在 position（世界座標）。outlet 是販賣機的機構：罐子先掛在它底下（地點刪掉時一起刪掉），
        /// 被拿起來之後就離開它（<see cref="InOutlet"/> 變成 false）。在取物口裡不受物理影響（機器本身是一整塊碰撞體）。
        /// </summary>
        public static ParkDrinkCan Create(string drinkId, string displayName, Color color, Transform outlet, Vector3 position, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = displayName;
            go.transform.SetParent(outlet, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = new Vector3(Diameter, Height / 2f, Diameter);
            var material = new Material(CarMeshes.DefaultMaterial) { name = "飲料罐（" + displayName + "）" };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.6f);
            material.SetFloat("_Metallic", 0.3f);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var item = go.AddComponent<PickupItem>();
            item.SetDisplayName(displayName);
            var can = go.AddComponent<ParkDrinkCan>();
            can.DrinkId = drinkId;
            can.Item = item;
            can._body = body;
            can._collider = go.GetComponent<Collider>();
            can._material = material;
            can._outlet = outlet;
            return can;
        }

        /// <summary>這個東西是販賣機的飲料就回傳那一罐，不然是 null。</summary>
        public static ParkDrinkCan Of(IGrabbable item)
        {
            return item is Component component && component != null ? component.GetComponent<ParkDrinkCan>() : null;
        }

        /// <summary>玩家拿著販賣機飲料的那隻手（右手優先）；沒有拿著就是 null。</summary>
        public static HandSide? HandHolding(InteractionRouter router)
        {
            if (router == null) return null;
            if (Of(router.HeldIn(HandSide.Right)) != null) return HandSide.Right;
            if (Of(router.HeldIn(HandSide.Left)) != null) return HandSide.Left;
            return null;
        }

        /// <summary>玩家手上拿著的飲料 id（台詞的 held_drink()）：coffee、green_tea、cocoa；沒有就是空字串。</summary>
        public static string HeldBy(InteractionRouter router)
        {
            HandSide? hand = HandHolding(router);
            return hand.HasValue ? Of(router.HeldIn(hand.Value)).DrinkId : string.Empty;
        }

        /// <summary>
        /// 她收下了：從手上拿下來（PickupItem 的做法），放到 position（她旁邊的長椅上），掛在 parent 底下（地點刪掉時一起刪掉）。
        /// 之後是她的東西：不受物理影響、關掉碰撞體（準心對不到，不能再拿走）。
        /// </summary>
        public void GiveTo(Vector3 position, Quaternion rotation, Transform parent)
        {
            if (Item != null) Item.Detach();
            if (_body != null) _body.isKinematic = true;
            if (_collider != null) _collider.enabled = false;
            transform.SetParent(parent, true);
            transform.SetPositionAndRotation(position, rotation);
            GivenAway = true;
        }

        void Update()
        {
            // 公園的地面沒有碰撞體：放開之後掉到地面就站著停在那裡（可以再撿起來）
            if (_body == null || _body.isKinematic || GivenAway || (Item != null && Item.IsHeld)) return;
            Vector3 p = transform.position;
            if (p.y > Height / 2f) return;
            _body.isKinematic = true;
            transform.SetPositionAndRotation(new Vector3(p.x, Height / 2f, p.z), Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }

        void OnDestroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Destroy(_material);
            else DestroyImmediate(_material);
        }
    }
}
