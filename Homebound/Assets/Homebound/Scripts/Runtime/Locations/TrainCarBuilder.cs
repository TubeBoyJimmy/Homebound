using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 真實尺度的車廂灰盒，全部在執行時用程式產生。
    /// 尺度對齊真實電車（DESIGN.md §2.10），VR 階段不必重調。
    /// M1a 加入可互動物件：吊環、扶桿、座位、按鈕、可撿起的員工證。
    /// M5 會改成可以 additive 載入的「地點場景」。
    /// </summary>
    public static class TrainCarBuilder
    {
        public const float CarWidth = 2.3f;
        public const float CarLength = 20f;
        public const float CarHeight = 2.1f;

        const float BenchX = 0.85f;
        const float BenchTopY = 0.49f;
        static readonly float[] SeatZ = { -6f, -4f, -2f, 0f, 2f, 4f, 6f };

        public static GameObject Build(Vector3 origin)
        {
            var root = new GameObject("TrainCar");
            root.transform.position = origin;
            var t = root.transform;

            // 地板、天花板、兩側牆、兩端牆
            MakeBox(t, "Floor", new Vector3(0, -0.05f, 0), new Vector3(CarWidth, 0.1f, CarLength));
            MakeBox(t, "Ceiling", new Vector3(0, CarHeight + 0.05f, 0), new Vector3(CarWidth, 0.1f, CarLength));
            MakeBox(t, "WallLeft", new Vector3(-CarWidth / 2, CarHeight / 2, 0), new Vector3(0.1f, CarHeight + 0.2f, CarLength));
            MakeBox(t, "WallRight", new Vector3(CarWidth / 2, CarHeight / 2, 0), new Vector3(0.1f, CarHeight + 0.2f, CarLength));
            MakeBox(t, "WallEndA", new Vector3(0, CarHeight / 2, -CarLength / 2), new Vector3(CarWidth, CarHeight + 0.2f, 0.1f));
            MakeBox(t, "WallEndB", new Vector3(0, CarHeight / 2, CarLength / 2), new Vector3(CarWidth, CarHeight + 0.2f, 0.1f));

            // 兩側長椅（座面）
            MakeBox(t, "BenchLeft", new Vector3(-BenchX, 0.45f, 0), new Vector3(0.5f, 0.08f, CarLength - 2f));
            MakeBox(t, "BenchRight", new Vector3(BenchX, 0.45f, 0), new Vector3(0.5f, 0.08f, CarLength - 2f));

            // 天花板點光源
            for (float z = -8f; z <= 8f; z += 8f)
            {
                var lightGo = new GameObject("CeilingLight");
                lightGo.transform.SetParent(t, false);
                lightGo.transform.localPosition = new Vector3(0f, CarHeight - 0.15f, z);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 9f;
                light.intensity = 2.2f;
                light.color = new Color(1f, 0.95f, 0.85f);
            }

            // 天花板橫桿與吊環：吊環從橫桿往下垂 0.6 公尺（1.4–2.0 公尺高）
            MakeCylinder(t, "RailLeft", new Vector3(-0.5f, CarHeight - 0.1f, 0), new Vector3(0.04f, CarLength / 2f, 0.04f), true);
            MakeCylinder(t, "RailRight", new Vector3(0.5f, CarHeight - 0.1f, 0), new Vector3(0.04f, CarLength / 2f, 0.04f), true);
            for (float z = -8f; z <= 8f; z += 2f)
            {
                MakeCylinder(t, "吊環", new Vector3(-0.5f, CarHeight - 0.4f, z), new Vector3(0.02f, 0.3f, 0.02f), false)
                    .AddComponent<GrabHandle>();
                MakeCylinder(t, "吊環", new Vector3(0.5f, CarHeight - 0.4f, z), new Vector3(0.02f, 0.3f, 0.02f), false)
                    .AddComponent<GrabHandle>();
            }

            // 直立扶桿（地板到天花板）
            foreach (float z in new[] { -5f, 5f })
            {
                MakeCylinder(t, "扶桿", new Vector3(0f, CarHeight / 2f, z), new Vector3(0.035f, CarHeight / 2f, 0.035f), false)
                    .AddComponent<GrabHandle>();
            }

            // 座位：長椅上一格一格的坐墊，forward 朝向走道
            foreach (float z in SeatZ)
            {
                MakeSeat(t, new Vector3(-BenchX, BenchTopY + 0.02f, z), facingRight: true);
                MakeSeat(t, new Vector3(BenchX, BenchTopY + 0.02f, z), facingRight: false);
            }

            // 牆上的按鈕
            var button = MakeBox(t, "按鈕", new Vector3(-CarWidth / 2 + 0.07f, 1.2f, 1.0f), new Vector3(0.03f, 0.08f, 0.08f));
            Tint(button, new Color(0.85f, 0.2f, 0.2f));
            button.AddComponent<PressButton>().SetDisplayName("按鈕");

            // 地上的員工證（E1 事件的道具原型）
            var card = MakeBox(t, "員工證", new Vector3(-0.35f, 0.01f, 1.2f), new Vector3(0.12f, 0.01f, 0.08f));
            Tint(card, new Color(0.95f, 0.95f, 0.9f));
            card.AddComponent<PickupItem>().SetDisplayName("員工證");

            return root;
        }

        static void MakeSeat(Transform parent, Vector3 localPos, bool facingRight)
        {
            var seat = MakeBox(parent, "座位", localPos, new Vector3(0.44f, 0.04f, 0.44f));
            seat.transform.localRotation = Quaternion.Euler(0f, facingRight ? 90f : -90f, 0f);
            Tint(seat, new Color(0.55f, 0.6f, 0.75f));
            seat.AddComponent<SeatSpot>();
        }

        static void Tint(GameObject go, Color color)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null) r.material.color = color;
        }

        static GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go;
        }

        static GameObject MakeCylinder(Transform parent, string name, Vector3 localPos, Vector3 scale, bool alongZ)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (alongZ) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return go;
        }
    }
}
