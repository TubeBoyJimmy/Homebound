namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的三道餐點（<see cref="RestaurantService.Serve"/> 用）：蛋包飯、漢堡排、拿坡里義大利麵。
    /// 外觀都是用形狀和顏色表現（<see cref="RestaurantDishMeshes"/>），沒有文字。
    /// </summary>
    public enum RestaurantDish
    {
        /// <summary>蛋包飯：橢圓盤上一個黃色的蛋包，上面一條鋸齒狀的番茄醬，旁邊一點生菜、番茄、巴西里。</summary>
        Omurice,
        /// <summary>漢堡排：圓盤上一塊淋了多蜜醬汁的漢堡排，後面是糖煮紅蘿蔔、綠花椰、薯條。</summary>
        HamburgSteak,
        /// <summary>拿坡里義大利麵：有一點深度的圓盤上一團橘紅色的麵，上面有青椒圈、香腸片、洋蔥、起司粉。</summary>
        Pasta,
    }
}
