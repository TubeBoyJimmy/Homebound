using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 聲音第四輪（2026-12-10）：五個新去處的聲音（海邊、百貨的禮品樓層、遊樂園、電玩場所、山上的步道）。每個去處一個檔（<see cref="BeachRecipes"/>…），
    /// 這裡把它們接到產生器的清單（<see cref="SoundRecipes.All"/>）。長的循環（超過 20 秒）都不進版本控制（<see cref="SoundRecipe.Untracked"/>）。
    /// </summary>
    public static class VenueRecipes
    {
        public static IEnumerable<SoundRecipe> Recipes()
        {
            foreach (SoundRecipe r in BeachRecipes.Recipes()) yield return r;
            foreach (SoundRecipe r in AmusementRecipes.Recipes()) yield return r;
            foreach (SoundRecipe r in ArcadeRecipes.Recipes()) yield return r;
            foreach (SoundRecipe r in StoreRecipes.Recipes()) yield return r;
            foreach (SoundRecipe r in HillRecipes.Recipes()) yield return r;
        }
    }
}
