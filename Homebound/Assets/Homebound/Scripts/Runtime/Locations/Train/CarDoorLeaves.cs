using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂裡會開的那一側（<see cref="TrainExteriorSpec.PlatformSide"/>）的門板：4 道門往 −Z 滑的那一片合併成一個網格、往 +Z 滑的合併成另一個，
    /// 開關門就是移動這兩個物件（<see cref="CarDoors"/>）。每片門板的樣子和原本固定的門板一樣（下板、上板、兩側的框、門窗、相接處的橡膠條），
    /// 只是放在牆的厚度裡：門打開時滑進牆裡（像門袋），不會穿過座位端的擋板。材質用車廂原本的（不鏽鋼、橡膠、玻璃三個子網格）。
    /// </summary>
    public static class CarDoorLeaves
    {
        /// <summary>門板的厚度（和原本的門板一樣）。</summary>
        public const float Thickness = 0.03f;
        /// <summary>門板中心的 |x|：在牆的厚度正中間（車內的牆 1.40–1.46 公尺）。</summary>
        public const float LeafX = TrainCarSpec.HalfWidth + TrainCarSpec.WallThickness / 2f;
        const float WindowBottom = 0.95f;
        const float WindowTop = 1.75f;
        const float OuterStile = 0.07f;
        const float InnerStile = 0.05f;

        /// <summary>在 parent（側面的群組）底下建兩組門板，回傳 (往 −Z 滑的、往 +Z 滑的)。</summary>
        public static (Transform minus, Transform plus) Build(Transform parent, int side, Material steel, Material rubber, Material glass)
        {
            return (BuildGroup(parent, side, -1, steel, rubber, glass), BuildGroup(parent, side, 1, steel, rubber, glass));
        }

        static Transform BuildGroup(Transform parent, int s, int half, Material steel, Material rubber, Material glass)
        {
            var mesh = new TrainMesh(3);
            Vector2 uv = Vector2.zero;
            float x = s * LeafX;
            float height = TrainCarSpec.DoorHeight;
            float halfWidth = TrainCarSpec.DoorWidth / 2f;
            float leafWidth = halfWidth - 0.01f;
            foreach (float door in TrainCarSpec.DoorCenters)
            {
                float leafCenter = door + half * halfWidth / 2f;
                mesh.UseSubmesh(0);
                mesh.BoxCentered(new Vector3(x, WindowBottom / 2f, leafCenter), new Vector3(Thickness, WindowBottom, leafWidth), uv);
                mesh.BoxCentered(new Vector3(x, (WindowTop + height) / 2f, leafCenter), new Vector3(Thickness, height - WindowTop, leafWidth), uv);
                float outerZ = leafCenter + half * (leafWidth / 2f - OuterStile / 2f);
                float innerZ = leafCenter - half * (leafWidth / 2f - InnerStile / 2f);
                mesh.BoxCentered(new Vector3(x, (WindowBottom + WindowTop) / 2f, outerZ), new Vector3(Thickness, WindowTop - WindowBottom, OuterStile), uv);
                mesh.BoxCentered(new Vector3(x, (WindowBottom + WindowTop) / 2f, innerZ), new Vector3(Thickness, WindowTop - WindowBottom, InnerStile), uv);
                mesh.UseSubmesh(1);
                // 兩片門板相接處的橡膠條（每片一半，關好時合起來和原本的一條一樣）
                mesh.BoxCentered(new Vector3(x - s * 0.005f, height / 2f, door + half * 0.005f), new Vector3(Thickness, height, 0.01f), uv);
                mesh.UseSubmesh(2);
                float glassWidth = leafWidth - OuterStile - InnerStile;
                float glassZ = leafCenter + half * ((InnerStile - OuterStile) / 2f);
                mesh.BoxCentered(new Vector3(x, (WindowBottom + WindowTop) / 2f, glassZ), new Vector3(0.01f, WindowTop - WindowBottom, glassWidth), uv);
            }
            var go = new GameObject(half < 0 ? "DoorLeavesMinusZ" : "DoorLeavesPlusZ");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(half < 0 ? "CarDoorLeavesMinusZ" : "CarDoorLeavesPlusZ");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { steel, rubber, glass };
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }
    }
}
