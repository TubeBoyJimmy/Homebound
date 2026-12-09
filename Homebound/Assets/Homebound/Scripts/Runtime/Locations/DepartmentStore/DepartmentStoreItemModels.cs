using UnityEngine;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 通用的商品模型（交辦：之後內容的清單會對應到這些模型）：放在藏起來（不啟用）的群組 <see cref="S.ItemModelsGroupName"/> 底下，
    /// 每個是獨立的物件 <c>item_model_&lt;種類&gt;</c>（種類見 <see cref="S.ItemModelKinds"/>），底下是依材質分開的網格（一到三個 Renderer）。
    /// 模型的原點在商品底部的中心（放到 item_slot_* 上就站好了），正面朝 +Z（item_slot 的 forward 是朝客人那一側，對齊就好）。
    /// 尺寸是真實的大小（推估，見 <see cref="DepartmentStoreGoods"/> 每個函式的說明）。沒有碰撞體、沒有互動元件：之後接玩法的流程複製這些模型時再加。
    /// 網格、材質跟著地點：地點刪掉時一起釋放（流程複製出來的模型要放在地點底下）。
    /// </summary>
    public static class DepartmentStoreItemModels
    {
        public static Transform Build(Transform root, DepartmentStoreMaterials m, ApartmentOwnedAssets owned, System.Random random)
        {
            Transform group = ApartmentParts.Group(root, S.ItemModelsGroupName);
            group.gameObject.SetActive(false);
            for (int i = 0; i < S.ItemModelKinds.Length; i++)
            {
                string kind = S.ItemModelKinds[i];
                var parts = new ApartmentParts(owned);
                var lathe = new CafeLathe(owned);
                foreach (Material noShadow in m.NoShadowMaterials)
                {
                    parts.NoShadows(noShadow);
                    lathe.NoShadows(noShadow);
                }
                Add(kind, parts, lathe, m, random);
                var go = new GameObject(S.ItemModelPrefix + kind);
                go.transform.SetParent(group, false);
                // 藏起來的群組裡一字排開（之後打開群組檢查時不會疊在一起）
                go.transform.localPosition = new Vector3(i * 0.4f, 0f, 0f);
                parts.Flush(go.transform, "Mesh");
                lathe.Flush(go.transform, "Turned");
            }
            return group;
        }

        static void Add(string kind, ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, System.Random random)
        {
            Vector3 o = Vector3.zero;
            switch (kind)
            {
                case "mug": G.Mug(parts, lathe, m, o, 180f, G.Sage); break;
                case "tea_tin": G.Tin(parts, m, o, G.Navy, G.Gold, G.Cream); break;
                case "scarf": G.Scarf(parts, m, o, 0f, G.Burgundy, G.Charcoal); break;
                case "handkerchief":
                    G.Box(parts, m.Palette, o + Vector3.up * 0.002f, new Vector3(0.13f, 0.004f, 0.13f), G.White, Quaternion.identity);
                    G.Handkerchief(parts, m, o + Vector3.up * 0.004f, 0f, G.DustyPink, G.Gold);
                    G.Handkerchief(parts, m, o + Vector3.up * 0.010f, 6f, G.Sky, G.White);
                    break;
                case "small_plant": G.SmallPlant(parts, lathe, m, o, G.White, random); break;
                case "candle": G.Candle(parts, lathe, m, o, G.Cream); break;
                case "notebook": G.Notebook(parts, m, o, 180f, G.Forest); break;
                case "pen_box": G.PenBox(parts, m, o, 0f, G.Navy); break;
                case "book_thin": G.BookFlat(parts, m, o, 180f, 0.105f, 0.148f, 0.012f, 5); break;
                case "book_thick": G.BookFlat(parts, m, o, 180f, 0.128f, 0.188f, 0.032f, 10); break;
                case "chocolate_box": G.ChocolateBox(parts, m, o, 0f, G.Chocolate, G.Gold); break;
                case "cookie_tin": G.CookieTin(parts, lathe, m, o, G.Sky, G.White, G.Gold); break;
                case "glass_ornament": G.GlassOrnament(parts, lathe, m, o, G.WoodLight); break;
                case "umbrella": G.Umbrella(parts, lathe, m, new Vector3(-0.42f, 0.028f, 0f), Vector3.right, G.Navy); break;
                default: throw new System.ArgumentException("沒有這種商品模型：" + kind);
            }
        }

        /// <summary>這個模型（含底下的網格）的範圍（藏起來時也算得出來：直接用網格的範圍）。</summary>
        public static Bounds LocalBounds(Transform model)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                Bounds b = f.sharedMesh.bounds;
                Vector3 offset = model.InverseTransformPoint(f.transform.position);
                b.center += offset;
                if (first)
                {
                    bounds = b;
                    first = false;
                }
                else bounds.Encapsulate(b);
            }
            return bounds;
        }
    }
}
