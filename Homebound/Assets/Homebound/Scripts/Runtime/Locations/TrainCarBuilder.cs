using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 真實尺度的車廂灰盒，全部在執行時用程式產生。
    /// 尺度對齊真實電車（DESIGN.md §2.10），VR 階段不必重調。
    /// M5 會改成可以 additive 載入的「地點場景」。
    /// </summary>
    public static class TrainCarBuilder
    {
        public const float CarWidth = 2.3f;
        public const float CarLength = 20f;
        public const float CarHeight = 2.1f;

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
            MakeBox(t, "BenchLeft", new Vector3(-0.85f, 0.45f, 0), new Vector3(0.5f, 0.08f, CarLength - 2f));
            MakeBox(t, "BenchRight", new Vector3(0.85f, 0.45f, 0), new Vector3(0.5f, 0.08f, CarLength - 2f));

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

            // 天花板橫桿與吊環
            MakeCylinder(t, "RailLeft", new Vector3(-0.5f, CarHeight - 0.1f, 0), new Vector3(0.04f, CarLength, 0.04f), true);
            MakeCylinder(t, "RailRight", new Vector3(0.5f, CarHeight - 0.1f, 0), new Vector3(0.04f, CarLength, 0.04f), true);
            for (float z = -8f; z <= 8f; z += 2f)
            {
                MakeCylinder(t, "Strap", new Vector3(-0.5f, CarHeight - 0.6f, z), new Vector3(0.02f, 1.0f, 0.02f), false);
                MakeCylinder(t, "Strap", new Vector3(0.5f, CarHeight - 0.6f, z), new Vector3(0.02f, 1.0f, 0.02f), false);
            }

            return root;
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
