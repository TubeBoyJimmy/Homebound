using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 沿著一面牆排東西用的座標（咖啡廳的卡座、窗、牆板都靠牆）：origin 在牆的室內面上，along 沿著牆，outward 離開牆往室內。
    /// along、outward 都和座標軸平行，所以方塊不用旋轉，大小直接換算成世界座標三個軸上的長度。
    /// </summary>
    public readonly struct CafeRun
    {
        public readonly Vector3 Origin;
        public readonly Vector3 Along;
        public readonly Vector3 Outward;

        public CafeRun(Vector3 origin, Vector3 along, Vector3 outward)
        {
            Origin = origin;
            Along = along;
            Outward = outward;
        }

        /// <summary>沿著牆 along 公尺、離牆 outward 公尺（負的是牆裡面）、高 y 公尺的點。</summary>
        public Vector3 Point(float along, float outward, float y) => Origin + Along * along + Outward * outward + Vector3.up * y;

        public Vector3 Center(float a0, float a1, float o0, float o1, float y0, float y1) => Point((a0 + a1) / 2f, (o0 + o1) / 2f, (y0 + y1) / 2f);

        /// <summary>方塊在世界座標三個軸上的大小。</summary>
        public Vector3 Size(float a0, float a1, float o0, float o1, float y0, float y1)
        {
            Vector3 s = Along * (a1 - a0) + Outward * (o1 - o0);
            return new Vector3(Mathf.Abs(s.x), Mathf.Abs(y1 - y0), Mathf.Abs(s.z));
        }

        /// <summary>世界座標的點沿著牆的位置。</summary>
        public float AlongOf(Vector3 p) => Vector3.Dot(p - Origin, Along);

        /// <summary>加一個方塊（範圍太小就不加）。</summary>
        public void Box(ApartmentParts parts, Material material, float a0, float a1, float o0, float o1, float y0, float y1)
        {
            if (Mathf.Abs(a1 - a0) < 1e-4f || Mathf.Abs(o1 - o0) < 1e-4f || Mathf.Abs(y1 - y0) < 1e-4f) return;
            parts.Box(material, Center(a0, a1, o0, o1, y0, y1), Size(a0, a1, o0, o1, y0, y1));
        }

        /// <summary>加一個不可見的實心方塊（碰撞體）。</summary>
        public GameObject Solid(Transform solids, string name, float a0, float a1, float o0, float o1, float y0, float y1)
        {
            return ApartmentParts.Solid(solids, name, Center(a0, a1, o0, o1, y0, y1), Size(a0, a1, o0, o1, y0, y1));
        }
    }
}
