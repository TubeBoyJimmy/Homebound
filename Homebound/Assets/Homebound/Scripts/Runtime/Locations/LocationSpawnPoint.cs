using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 地點裡的出生點：玩家（或角色）進入地點時站的位置和面向。用 <see cref="LocationRoot.AddSpawn"/> 建立。
    /// 慣用的 id：
    /// <list type="bullet">
    /// <item><c>start</c>：預設的進入位置，每個地點都要有。</item>
    /// <item><c>from_*</c>：從某個地點過來時的位置，例如月台的 <c>from_train</c>、街道的 <c>from_station</c>。</item>
    /// <item><c>heroine_*</c>：女主角在這個地點的預設位置，例如 <c>heroine_wait</c>。</item>
    /// </list>
    /// </summary>
    public sealed class LocationSpawnPoint : MonoBehaviour
    {
        [SerializeField] string id = LocationRoot.DefaultSpawnId;

        public string Id => id;

        /// <summary>站的位置（地板上，y = 0）。</summary>
        public Vector3 Position => new Vector3(transform.position.x, 0f, transform.position.z);

        /// <summary>面向（只看水平方向）。</summary>
        public Quaternion Facing
        {
            get
            {
                Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                return flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat.normalized, Vector3.up) : Quaternion.identity;
            }
        }

        public void Configure(string spawnId)
        {
            id = spawnId;
        }
    }
}
