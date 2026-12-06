using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Characters
{
    /// <summary>她身體的部位（R13：碰到哪裡）。</summary>
    public enum BodyRegion
    {
        Head,
        Torso,
        Arm,
        Leg,
        /// <summary>裙子（臀部到下襬，大小照實際的下襬算，見 <see cref="SkirtHemCap"/>）。</summary>
        Skirt,
    }

    /// <summary>身體的一段：兩端點 A、B 和半徑（A = B 時是一顆球）。</summary>
    public struct BodyCapsule
    {
        public Vector3 A;
        public Vector3 B;
        public float Radius;
        public BodyRegion Region;

        /// <summary>點到這一段中心線的距離。</summary>
        public float AxisDistance(Vector3 p)
        {
            Vector3 ab = B - A;
            float lengthSq = ab.sqrMagnitude;
            float t = lengthSq < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - A, ab) / lengthSq);
            return Vector3.Distance(p, A + ab * t);
        }

        /// <summary>點到這一段表面的距離（負的代表在裡面）。</summary>
        public float SurfaceDistance(Vector3 p) => AxisDistance(p) - Radius;
    }

    /// <summary>
    /// 她身體的大致形狀（R13 的個人空間、VR 的「頭在身體裡她就虛化」）：用人形骨頭算出幾段膠囊（頭、軀幹、手臂、腿），
    /// 每次 <see cref="Refresh"/> 照目前的姿勢更新。半徑是成年女性的大約尺寸。
    /// 有裙襬封口時，另外加一段「臀部到下襬」的裙子（比大腿寬；VR 的鏡頭在裙子裡時她也要虛化，2026-12-06）。
    /// 沒有人形骨頭時（佔位的膠囊）用一個人形大小的膠囊。
    /// </summary>
    public sealed class CharacterBodyVolume
    {
        public const float HeadRadius = 0.10f;
        /// <summary>頭的中心在頭骨（頸、頭的接點）上方多遠。</summary>
        public const float HeadCenterAboveBone = 0.08f;
        public const float TorsoRadius = 0.15f;
        public const float UpperArmRadius = 0.045f;
        public const float ForearmRadius = 0.04f;
        public const float HandRadius = 0.05f;
        public const float ThighRadius = 0.075f;
        public const float ShinRadius = 0.055f;

        readonly Transform _root;
        readonly Animator _animator;
        readonly List<BodyCapsule> _capsules = new List<BodyCapsule>();

        public CharacterBodyVolume(Transform root, Animator animator)
        {
            _root = root;
            _animator = animator != null && animator.isHuman ? animator : null;
        }

        public IReadOnlyList<BodyCapsule> Capsules => _capsules;

        /// <summary>照目前的骨頭位置重算。</summary>
        public void Refresh()
        {
            _capsules.Clear();
            if (_root == null) return;
            if (_animator == null)
            {
                Add(_root.position + Vector3.up * 0.25f, _root.position + Vector3.up * 1.4f, 0.22f, BodyRegion.Torso);
                return;
            }
            Transform head = Bone(HumanBodyBones.Head);
            if (head != null)
            {
                Vector3 c = head.position + head.up * HeadCenterAboveBone;
                Add(c, c, HeadRadius, BodyRegion.Head);
            }
            Transform hips = Bone(HumanBodyBones.Hips);
            Transform chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            if (hips != null && chest != null) Add(hips.position, chest.position, TorsoRadius, BodyRegion.Torso);
            SkirtHemCap skirt = _root.GetComponent<SkirtHemCap>();
            if (hips != null && skirt != null && skirt.HasShape) Add(hips.position, skirt.HemCentre, skirt.HemRadius, BodyRegion.Skirt);
            Limb(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, UpperArmRadius, BodyRegion.Arm);
            Limb(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, ForearmRadius, BodyRegion.Arm);
            Limb(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, UpperArmRadius, BodyRegion.Arm);
            Limb(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, ForearmRadius, BodyRegion.Arm);
            Ball(HumanBodyBones.LeftHand, HandRadius, BodyRegion.Arm);
            Ball(HumanBodyBones.RightHand, HandRadius, BodyRegion.Arm);
            Limb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, ThighRadius, BodyRegion.Leg);
            Limb(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, ShinRadius, BodyRegion.Leg);
            Limb(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, ThighRadius, BodyRegion.Leg);
            Limb(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, ShinRadius, BodyRegion.Leg);
        }

        /// <summary>點到身體表面最近的距離（負的代表在身體裡面），和最近的部位。沒有任何部位時回傳很大的數。</summary>
        public float SurfaceDistance(Vector3 p, out BodyRegion region)
        {
            float best = float.MaxValue;
            region = BodyRegion.Torso;
            foreach (BodyCapsule c in _capsules)
            {
                float d = c.SurfaceDistance(p);
                if (d < best)
                {
                    best = d;
                    region = c.Region;
                }
            }
            return best;
        }

        /// <summary>她身體最低的點（通常是腳踝）的高度。沒有任何部位時回傳很大的數。</summary>
        public float LowestY
        {
            get
            {
                float y = float.MaxValue;
                foreach (BodyCapsule c in _capsules) y = Mathf.Min(y, Mathf.Min(c.A.y, c.B.y));
                return y;
            }
        }

        /// <summary>點到她身體的水平距離（只看水平方向，到任何一段中心線最近的距離）。沒有任何部位時回傳很大的數。</summary>
        public float HorizontalDistance(Vector3 p)
        {
            float best = float.MaxValue;
            var q = new Vector2(p.x, p.z);
            foreach (BodyCapsule c in _capsules)
            {
                var a = new Vector2(c.A.x, c.A.z);
                Vector2 ab = new Vector2(c.B.x, c.B.z) - a;
                float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        /// <summary>點到某一類部位中心線最近的距離（沒有這類部位時回傳很大的數）。</summary>
        public float AxisDistance(Vector3 p, BodyRegion region)
        {
            float best = float.MaxValue;
            foreach (BodyCapsule c in _capsules)
                if (c.Region == region) best = Mathf.Min(best, c.AxisDistance(p));
            return best;
        }

        Transform Bone(HumanBodyBones b) => _animator.GetBoneTransform(b);

        void Limb(HumanBodyBones from, HumanBodyBones to, float radius, BodyRegion region)
        {
            Transform a = Bone(from), b = Bone(to);
            if (a != null && b != null) Add(a.position, b.position, radius, region);
        }

        void Ball(HumanBodyBones bone, float radius, BodyRegion region)
        {
            Transform t = Bone(bone);
            if (t != null) Add(t.position, t.position, radius, region);
        }

        void Add(Vector3 a, Vector3 b, float radius, BodyRegion region)
        {
            _capsules.Add(new BodyCapsule { A = a, B = b, Radius = radius, Region = region });
        }
    }
}
