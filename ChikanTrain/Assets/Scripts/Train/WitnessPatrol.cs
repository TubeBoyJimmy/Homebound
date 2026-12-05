using UnityEngine;

namespace ChikanTrain.Train
{
    /// 簡化目擊者 AI（DESIGN.md Phase 2）：沿車廂巡視，注視方向＝巡視方向。
    public class WitnessPatrol : MonoBehaviour
    {
        public float speed = 0.8f;
        public float viewDistance = 6f;
        public float viewDot = 0.5f;

        float _dir = 1f;
        const float ZMin = -8f, ZMax = 8f;

        void Update()
        {
            Vector3 p = transform.position;
            p.z += _dir * speed * Time.deltaTime;
            if (p.z > ZMax) { p.z = ZMax; _dir = -1f; }
            else if (p.z < ZMin) { p.z = ZMin; _dir = 1f; }
            transform.position = p;
            transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, _dir));
        }

        public bool IsWatching(Vector3 playerPos)
        {
            Vector3 to = playerPos - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > viewDistance || dist < 0.01f) return false;
            return Vector3.Dot(transform.forward, to.normalized) > viewDot;
        }
    }
}