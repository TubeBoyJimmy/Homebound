using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 遊戲裡所有同意請求的清單（例如「打招呼」「牽手」），用 id 查詢。
    /// 對話腳本只寫 id（例如 <c>&lt;&lt;ask "greet"&gt;&gt;</c>），內容和門檻放在這裡。
    /// 建立時就檢查每一個請求（含 R6：至少一個她會說「現在不要」的心情），有問題就丟出例外，不會帶著錯的資料開始遊戲。
    /// </summary>
    public sealed class ConsentCatalog
    {
        readonly Dictionary<string, ConsentRequestDefinition> _byId = new Dictionary<string, ConsentRequestDefinition>();

        public ConsentCatalog(IEnumerable<ConsentRequestDefinition> requests)
        {
            var list = new List<ConsentRequestDefinition>(requests ?? Array.Empty<ConsentRequestDefinition>());
            List<string> problems = Validate(list);
            if (problems.Count > 0) throw new ArgumentException("同意請求資料有誤：" + string.Join("；", problems));
            foreach (ConsentRequestDefinition request in list) _byId.Add(request.id, request);
        }

        public IReadOnlyCollection<ConsentRequestDefinition> All => _byId.Values;

        public bool TryGet(string id, out ConsentRequestDefinition request)
        {
            request = null;
            return id != null && _byId.TryGetValue(id, out request);
        }

        public ConsentRequestDefinition Get(string id)
        {
            if (TryGet(id, out ConsentRequestDefinition request)) return request;
            throw new KeyNotFoundException($"找不到同意請求「{id}」；請在同意請求清單裡加上它");
        }

        /// <summary>檢查整份清單：每個請求本身合格，id 不重複。</summary>
        public static List<string> Validate(IEnumerable<ConsentRequestDefinition> requests)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            foreach (ConsentRequestDefinition request in requests)
            {
                if (request == null)
                {
                    problems.Add("有空的同意請求");
                    continue;
                }
                problems.AddRange(request.Validate());
                if (!string.IsNullOrEmpty(request.id) && !ids.Add(request.id)) problems.Add($"同意請求 id 重複：{request.id}");
            }
            return problems;
        }
    }
}
