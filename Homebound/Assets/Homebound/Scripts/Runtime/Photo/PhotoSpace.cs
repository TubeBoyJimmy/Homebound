using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 執行時的「鏡頭四周的世界」（<see cref="IPhotoSpace"/>）：她的骨頭（中軸、胸口、身體的形狀）、地點裡的碰撞體（牆、地板、家具本體都有，
    /// 見各地點的 Solids 群組）、背景人物的走路範圍。她自己的碰撞體（準心用的膠囊）不算障礙。
    /// </summary>
    public sealed class PhotoSpace : IPhotoSpace
    {
        readonly CharacterActor _her;
        readonly Animator _animator;
        readonly KeepOutZone _herZone;
        readonly CharacterBodyVolume _volume;
        readonly RaycastHit[] _hits = new RaycastHit[24];
        readonly Collider[] _overlaps = new Collider[24];
        int _volumeFrame = -1;

        readonly float _fallbackFloorY;

        public PhotoSpace(CharacterActor her, float floorY)
        {
            _her = her;
            _fallbackFloorY = floorY;
            _animator = her != null && her.Body != null ? her.Body.Animator : (her != null ? her.GetComponentInChildren<Animator>() : null);
            if (_animator != null && !_animator.isHuman) _animator = null;
            _herZone = her != null ? her.GetComponent<KeepOutZone>() : null;
            _volume = her != null ? new CharacterBodyVolume(her.transform, _animator) : null;
        }

        /// <summary>
        /// 「離地」的地是<b>她腳下的地</b>，每一幀重新量（R16 的鏡頭高度是相對於她量的）：站著是她的根節點，坐著是座位底下的地板。
        /// 以前用的是進拍照模式那一刻你腳下的高度：她站得比你高（階梯、平台、斜坡）或地板會動（摩天輪的車廂往上升）的時候，
        /// 鏡頭的下限會留在原地，變成從比她低的地方往上拍（2026-12-10 合併時查到的）。沒有她的時候才用開始時你腳下的高度。
        /// </summary>
        public float FloorY
        {
            get
            {
                if (_her == null) return _fallbackFloorY;
                CharacterBody body = _her.Body;
                if (body != null && body.IsSeated && body.Seat != null) return body.Seat.SitPosition.y;
                return _her.transform.position.y;
            }
        }

        Transform Bone(HumanBodyBones bone) => _animator != null ? _animator.GetBoneTransform(bone) : null;

        public Vector3 Axis
        {
            get
            {
                if (_her == null) return Vector3.zero;
                Transform hips = Bone(HumanBodyBones.Hips);
                Vector3 p = hips != null ? hips.position : _her.transform.position;
                return new Vector3(p.x, FloorY, p.z);
            }
        }

        public Vector3 Pivot
        {
            get
            {
                if (_her == null) return Vector3.up * PhotoSpec.StandingAimHeight;
                Transform chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
                if (chest != null) return chest.position;
                bool seated = _her.Body != null && _her.Body.IsSeated;
                return _her.transform.position + Vector3.up * (seated ? PhotoSpec.SeatedAimHeight : PhotoSpec.StandingAimHeight);
            }
        }

        bool IsHers(Collider c) => _her != null && c != null && c.transform.IsChildOf(_her.transform);

        public bool Blocked(Vector3 from, Vector3 to, out float fraction)
        {
            fraction = 1f;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-4f) return false;
            Vector3 direction = delta / length;
            int count = Physics.SphereCastNonAlloc(from, PhotoSpec.CameraRadius, direction, _hits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null || IsHers(hit.collider)) continue;
                // 起點就在碰撞體裡面（例如她坐著時胸口靠著椅背）：不算擋住
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
                if (hit.distance < nearest) nearest = hit.distance;
            }
            if (nearest < float.MaxValue)
            {
                fraction = Mathf.Clamp01(nearest / length);
                return true;
            }
            // 鏡頭本身在某個東西裡面（掃的時候沒有碰到，例如起點和終點在同一個大碰撞體裡）：往她那邊退一點再試
            int overlaps = Physics.OverlapSphereNonAlloc(to, PhotoSpec.CameraRadius, _overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++)
            {
                if (_overlaps[i] == null || IsHers(_overlaps[i])) continue;
                fraction = 0.9f;
                return true;
            }
            return false;
        }

        public bool InsideOthers(Vector3 position)
        {
            foreach (KeepOutZone zone in KeepOutZone.ActiveAll)
            {
                if (zone == null || zone == _herZone) continue;
                if (_her != null && zone.transform.IsChildOf(_her.transform)) continue;
                if (zone.HorizontalDistanceTo(position) < zone.KeepOutRadius + PhotoSpec.OthersClearance) return true;
            }
            return false;
        }

        public float BodySurfaceDistance(Vector3 position)
        {
            if (_volume == null) return float.MaxValue;
            if (_volumeFrame != Time.frameCount)
            {
                _volume.Refresh();
                _volumeFrame = Time.frameCount;
            }
            return _volume.SurfaceDistance(position, out _);
        }
    }
}
