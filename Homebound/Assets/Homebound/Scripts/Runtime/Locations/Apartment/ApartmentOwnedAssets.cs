using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 一個地點在執行時自己建立的材質、貼圖、網格、後製設定檔：地點刪掉時一起釋放，換地點時才不會越積越多
    /// （這些東西不屬於任何場景，GameObject 刪掉後不會自動消失）。
    /// 只登記這個地點自己 new 出來的東西；共用的（<see cref="CarMeshes"/> 的基本網格、預設材質）絕對不要登記，
    /// 否則下一個地點拿到的是已經刪掉的物件。
    /// </summary>
    public sealed class ApartmentOwnedAssets : MonoBehaviour
    {
        readonly List<Object> _assets = new List<Object>();

        public int Count => _assets.Count;

        public T Add<T>(T asset) where T : Object
        {
            if (asset != null) _assets.Add(asset);
            return asset;
        }

        void OnDestroy()
        {
            foreach (Object asset in _assets)
            {
                if (asset == null) continue;
                if (Application.isPlaying) Destroy(asset);
                else DestroyImmediate(asset);
            }
            _assets.Clear();
        }
    }
}
