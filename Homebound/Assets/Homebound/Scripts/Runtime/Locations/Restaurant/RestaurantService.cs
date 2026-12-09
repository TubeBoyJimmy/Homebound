using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的上菜服務（掛在地點的根物件上，給之後的流程用：E17「選餐點、上菜」）。
    /// <list type="bullet">
    /// <item><see cref="Serve"/>：在約會桌上的某個放餐點的位置（<see cref="RestaurantSpec.HeroineDishSpotName"/>、
    /// <see cref="RestaurantSpec.PlayerDishSpotName"/>）擺一份餐點（盤子＋食物）；同一個位置再上一次就換掉原來的那一份。</item>
    /// <item><see cref="ClearTable"/>：全部收走。</item>
    /// </list>
    /// 三道餐點的網格在地點建好時就做好（<see cref="RestaurantDishMeshes"/>），登記在地點的 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放；
    /// 每次上菜只是多一個物件、共用同一份網格和材質（sharedMesh、sharedMaterial），上菜、收走重複做不會多出任何網格、材質、貼圖。
    /// 擺出來的餐點沒有碰撞體（不擋準心），放在根物件底下的 <see cref="ServedGroupName"/> 群組；放餐點的位置本身一直是空的 Transform。
    /// </summary>
    public sealed class RestaurantService : MonoBehaviour
    {
        /// <summary>擺出來的餐點放在這個群組底下。</summary>
        public const string ServedGroupName = "ServedDishes";
        /// <summary>每份餐點底下的兩個物件的名字。</summary>
        public const string PlateObjectName = "盤子";
        public const string FoodObjectName = "食物";

        readonly Dictionary<string, Transform> _spots = new Dictionary<string, Transform>();
        readonly Dictionary<string, GameObject> _served = new Dictionary<string, GameObject>();
        readonly Dictionary<RestaurantDish, (Mesh plate, Mesh food)> _meshes = new Dictionary<RestaurantDish, (Mesh, Mesh)>();
        Transform _group;
        Material _plateMaterial;
        Material _foodMaterial;

        /// <summary>放餐點的位置（名字 → Transform）。</summary>
        public IReadOnlyDictionary<string, Transform> DishSpots => _spots;
        /// <summary>現在桌上有幾份餐點。</summary>
        public int ServedCount
        {
            get
            {
                int count = 0;
                foreach (GameObject go in _served.Values)
                    if (go != null) count++;
                return count;
            }
        }

        /// <summary>
        /// 地點建好時呼叫：記下放餐點的位置、建三道餐點的網格（登記給 owned，地點刪掉時一起釋放）。
        /// plateMaterial、foodMaterial 是地點自己的材質（盤子的白瓷、食物的調色盤）。
        /// </summary>
        public void Setup(IEnumerable<Transform> dishSpots, Transform servedGroup, ApartmentOwnedAssets owned, Material plateMaterial, Material foodMaterial)
        {
            _spots.Clear();
            foreach (Transform spot in dishSpots)
                if (spot != null) _spots[spot.name] = spot;
            _group = servedGroup;
            _plateMaterial = plateMaterial;
            _foodMaterial = foodMaterial;
            _meshes.Clear();
            foreach (RestaurantDish dish in System.Enum.GetValues(typeof(RestaurantDish)))
            {
                (Mesh plate, Mesh food) = RestaurantDishMeshes.Build(dish);
                owned.Add(plate);
                owned.Add(food);
                _meshes[dish] = (plate, food);
            }
        }

        /// <summary>這道菜的中文名字（除錯、台詞用）。</summary>
        public static string DisplayName(RestaurantDish dish)
        {
            switch (dish)
            {
                case RestaurantDish.Omurice: return "蛋包飯";
                case RestaurantDish.HamburgSteak: return "漢堡排";
                default: return "拿坡里義大利麵";
            }
        }

        /// <summary>放餐點的位置；名字不對時回傳 null。</summary>
        public Transform FindDishSpot(string spotName)
        {
            return spotName != null && _spots.TryGetValue(spotName, out Transform spot) ? spot : null;
        }

        /// <summary>這個位置現在擺的餐點（沒有就是 null）。</summary>
        public GameObject ServedAt(string spotName)
        {
            return spotName != null && _served.TryGetValue(spotName, out GameObject go) && go != null ? go : null;
        }

        /// <summary>
        /// 在 spotName 那個位置擺一份 dish：盤子＋食物兩個 Renderer，位置、朝向和放餐點的位置一樣（+Z 朝向坐在那裡的人）。
        /// 那個位置已經有餐點時先收走（同一個位置只會有一份）。位置的名字不對時不擺、回傳 null。
        /// </summary>
        public GameObject Serve(string spotName, RestaurantDish dish)
        {
            Transform spot = FindDishSpot(spotName);
            if (spot == null)
            {
                Debug.LogWarning($"餐廳沒有放餐點的位置「{spotName}」（只有 {string.Join("、", _spots.Keys)}）", this);
                return null;
            }
            if (!_meshes.TryGetValue(dish, out (Mesh plate, Mesh food) meshes) || meshes.plate == null || meshes.food == null)
            {
                Debug.LogWarning($"餐廳的餐點網格還沒建好（{dish}）", this);
                return null;
            }
            Remove(spotName);

            var root = new GameObject($"{DisplayName(dish)}（{spotName}）");
            root.transform.SetParent(_group != null ? _group : transform, false);
            root.transform.SetPositionAndRotation(spot.position, spot.rotation);
            Part(root.transform, PlateObjectName, meshes.plate, _plateMaterial);
            Part(root.transform, FoodObjectName, meshes.food, _foodMaterial);
            _served[spotName] = root;
            return root;
        }

        /// <summary>收走桌上所有的餐點。</summary>
        public void ClearTable()
        {
            var names = new List<string>(_served.Keys);
            foreach (string name in names) Remove(name);
            _served.Clear();
        }

        void Remove(string spotName)
        {
            if (!_served.TryGetValue(spotName, out GameObject go)) return;
            _served.Remove(spotName);
            // 馬上刪掉（不是等到這一幀結束）：同一幀裡連續上菜，桌上也只會有一份。只刪物件，共用的網格和材質留著
            if (go != null) DestroyImmediate(go);
        }

        static void Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
