using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Interaction;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 活動點的標記（第八批第三波）：地點裡每個活動點（<see cref="ActivitySpot"/>）在約會時（或一個人逛百貨時）放一個，
    /// 地上一圈淡淡發亮的圓圈，對準它按 E（經過意圖路由器的「按壓」，和出入口一樣；VR 用手指或指標按）就一起做那件事
    /// （百貨的櫃位：看看賣什麼）。準心對到時提示活動的名稱和花費。
    /// <list type="bullet">
    /// <item>由通勤流程在進入地點時放在活動點底下（兩個人的位置的中間），跟著地點一起刪掉。這個元件只是入口：要做什麼由通勤流程決定。</item>
    /// <item>圓圈是一個共用的網格、一個共用的材質（同一個地點的標記共用；<see cref="ActivityMarkerSet"/> 在地點刪掉時釋放），不閃、不動。</item>
    /// <item>碰撞體是一根看不見的柱子（準心從遠處也對得到），不是 Trigger（準心的射線不打 Trigger）。</item>
    /// </list>
    /// </summary>
    public sealed class ActivityMarker : MonoBehaviour, IPressable
    {
        public const string ObjectPrefix = "活動標記_";

        string _label = string.Empty;
        Renderer _ring;

        /// <summary>這個標記屬於哪個活動點。</summary>
        public ActivitySpot Spot { get; private set; }
        public string ActivityId => Spot != null ? Spot.ActivityId : string.Empty;
        /// <summary>百貨的櫃位（gift_corner、book_corner、sweets_counter）：可以看看賣什麼。</summary>
        public bool IsShopCounter { get; set; }
        public string InteractableName => _label;
        /// <summary>按了（通勤流程處理）。</summary>
        public event Action<ActivityMarker> Pressed;
        public int PressCount { get; private set; }

        public void SetLabel(string label)
        {
            _label = label ?? string.Empty;
        }

        /// <summary>圓圈看不看得到（做過的事、今天不能再做的事變暗一點：只是顏色，碰撞體照樣在，按了會說原因）。</summary>
        public void SetDim(bool dim, Material bright, Material dimmed)
        {
            if (_ring != null) _ring.sharedMaterial = dim ? dimmed : bright;
        }

        public void OnPressed()
        {
            PressCount++;
            Pressed?.Invoke(this);
        }

        /// <summary>標記的位置：兩個人站的位置的中間（地板上）。</summary>
        public static Vector3 CenterOf(ActivitySpot spot)
        {
            Vector3 a = spot.PlayerStand.position, b = spot.HeroineStand.position;
            return new Vector3((a.x + b.x) / 2f, 0f, (a.z + b.z) / 2f);
        }

        /// <summary>在活動點底下放一個標記。</summary>
        public static ActivityMarker Create(ActivitySpot spot, ActivityMarkerSet set, string label)
        {
            var go = new GameObject(ObjectPrefix + spot.ActivityId);
            go.transform.SetParent(set.transform, true);
            go.transform.position = CenterOf(spot);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, FlowSpec.MarkerColliderHeight / 2f, 0f);
            box.size = new Vector3(FlowSpec.MarkerColliderWidth, FlowSpec.MarkerColliderHeight, FlowSpec.MarkerColliderWidth);
            var marker = go.AddComponent<ActivityMarker>();
            marker.Spot = spot;
            marker._label = label ?? string.Empty;

            var ring = new GameObject("圓圈");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, FlowSpec.MarkerRingLift, 0f);
            ring.AddComponent<MeshFilter>().sharedMesh = set.RingMesh;
            var renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = set.Bright;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            marker._ring = renderer;
            return marker;
        }
    }

    /// <summary>
    /// 一個地點裡全部的活動標記（掛在地點底下，跟著地點刪掉）：共用的圓圈網格和兩個材質（亮的、暗的），刪掉時一起釋放，
    /// 換幾次地點都不會越來越多。
    /// </summary>
    public sealed class ActivityMarkerSet : MonoBehaviour
    {
        public const string ObjectName = "活動標記";

        readonly List<ActivityMarker> _markers = new List<ActivityMarker>();

        public Mesh RingMesh { get; private set; }
        public Material Bright { get; private set; }
        public Material Dimmed { get; private set; }
        public IReadOnlyList<ActivityMarker> Markers => _markers;

        public static ActivityMarkerSet Create(Transform locationRoot)
        {
            var go = new GameObject(ObjectName);
            go.transform.SetParent(locationRoot, false);
            var set = go.AddComponent<ActivityMarkerSet>();
            set.RingMesh = BuildRing(FlowSpec.MarkerRingInner, FlowSpec.MarkerRingOuter, 40);
            set.Bright = NewMaterial("活動標記（亮）", FlowSpec.MarkerColor);
            set.Dimmed = NewMaterial("活動標記（暗）", FlowSpec.MarkerDimColor);
            return set;
        }

        public ActivityMarker Add(ActivitySpot spot, string label)
        {
            ActivityMarker marker = ActivityMarker.Create(spot, this, label);
            _markers.Add(marker);
            return marker;
        }

        static Material NewMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else material.color = color;
            return material;
        }

        /// <summary>地上的圓圈（XZ 平面、法線朝上）：內半徑、外半徑、幾段。</summary>
        static Mesh BuildRing(float inner, float outer, int segments)
        {
            var vertices = new Vector3[segments * 2];
            var normals = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = dir * inner;
                vertices[i * 2 + 1] = dir * outer;
                normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
                int next = (i + 1) % segments;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = next * 2;
                triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2 + 1;
                triangles[t + 4] = next * 2;
                triangles[t + 5] = next * 2 + 1;
            }
            var mesh = new Mesh { name = "活動標記的圓圈", vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (RingMesh != null) Destroy(RingMesh);
            if (Bright != null) Destroy(Bright);
            if (Dimmed != null) Destroy(Dimmed);
        }
    }
}
