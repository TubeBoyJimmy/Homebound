using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 從場景裡的角色量出合照要的身體（<see cref="DuoBody"/>）：頭頂照模型實際畫出來的最高點（含頭髮；頭放大縮小、整個人放大縮小都會跟著變）、
    /// 眼睛照眼睛的骨頭、肩寬照兩個肩關節的距離再加手臂和衣服的厚度、胸口和腰照骨頭。任何人形骨架都能用（她、男主角、之後換的臉和身形）。
    /// 膠囊（沒有模型）時用一般的身材（她 1.54、你 1.78）。
    /// </summary>
    public static class DuoBodies
    {
        /// <summary>她站著的身高（主專案量的，約 1.54 公尺）：她是膠囊的副本用這個。</summary>
        public const float HerPlaceholderHeight = 1.54f;
        /// <summary>男主角沒有模型（膠囊）時的身高（預設的身高 1.78）。</summary>
        public const float HisPlaceholderHeight = 1.78f;
        /// <summary>肩關節外面再加多少（手臂、衣服的厚度；照軀幹的比例縮放）。</summary>
        const float ShoulderFlesh = 0.065f;
        /// <summary>參考的軀幹長（髖關節到頭骨，身高約 1.6 公尺的人），和 <see cref="PhotoPoser"/> 同一個數字。</summary>
        const float ReferenceTorso = 0.55f;

        public static DuoBody Measure(CharacterActor actor, bool male)
        {
            DuoBody fallback = DuoBody.Typical(male ? HisPlaceholderHeight : HerPlaceholderHeight, 1f, male);
            if (actor == null || actor.IsPlaceholder) return fallback;
            Animator animator = actor.Body != null ? actor.Body.Animator : actor.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return fallback;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform la = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform ra = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (head == null || hips == null || la == null || ra == null) return fallback;
            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform le = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            Transform re = animator.GetBoneTransform(HumanBodyBones.RightEye);

            float floor = actor.transform.position.y;
            float s = Mathf.Clamp(Vector3.Distance(head.position, hips.position) / ReferenceTorso, 0.6f, 1.8f);
            float top = RenderedTop(actor, out bool hasRenderers);
            float eye = le != null && re != null ? (le.position.y + re.position.y) * 0.5f : head.position.y + 0.07f * s;
            if (!hasRenderers || top < eye + 0.02f) top = eye + 0.13f * s;
            float r = (top - eye) * 0.95f;

            var b = new DuoBody
            {
                Height = top - floor,
                EyeHeight = eye - floor,
                HeadRadius = r,
                HeadCenterHeight = top - r - floor,
                ShoulderHalfWidth = Vector3.Distance(la.position, ra.position) * 0.5f + ShoulderFlesh * s,
                ChestHeight = (chest != null ? chest.position.y : hips.position.y + 0.3f * s) - floor,
                WaistHeight = hips.position.y + 0.02f * s - floor,
            };
            b.ArmReach = DuoSpec.ArmReachPerHeight * b.Height;
            b.ShoulderHeight = (la.position.y + ra.position.y) * 0.5f - floor;
            b.ShoulderJoint = Vector3.Distance(la.position, ra.position) * 0.5f;
            Transform lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            b.ArmLength = lowerArm != null && hand != null
                ? Vector3.Distance(ra.position, lowerArm.position) + Vector3.Distance(lowerArm.position, hand.position)
                : 0.305f * b.Height;
            return b;
        }

        /// <summary>
        /// 模型現在的最高點（世界座標的 y）：每一個網格照現在的骨頭烘一次、取最高的頂點（含頭髮；頭、整個人縮放了也照實際的量）。
        /// 只在合照開始時量一次（畫面黑著）。沒有網格時 hasRenderers 是 false。
        /// </summary>
        public static float RenderedTop(CharacterActor actor, out bool hasRenderers)
        {
            hasRenderers = false;
            float top = float.MinValue;
            var baked = new Mesh();
            var vertices = new System.Collections.Generic.List<Vector3>();
            try
            {
                foreach (SkinnedMeshRenderer r in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (r == null || !r.enabled || r.sharedMesh == null) continue;
                    hasRenderers = true;
                    r.BakeMesh(baked, true);
                    baked.GetVertices(vertices);
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in vertices) top = Mathf.Max(top, toWorld.MultiplyPoint3x4(v).y);
                }
            }
            finally
            {
                Object.Destroy(baked);
            }
            return top;
        }
    }
}
