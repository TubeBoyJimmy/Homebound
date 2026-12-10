using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 咖啡吧台的外觀（DESIGN.md §5 M5 第五批）：功能零件（插槽、撥桿、拉霸、顯示器、碰撞體）由 <see cref="BarBench"/> 照
    /// <see cref="BaristaLayout"/> 的安裝點建好，外觀由這個介面畫上去，所以外觀可以整套換掉、功能不用動。
    /// <para>
    /// 規則（每一個方法都一樣）：
    /// <list type="bullet">
    /// <item>每個方法拿到一個叫「外觀」的空物件，只能在它底下加東西，而且只能加看得到的東西（MeshFilter、MeshRenderer）。
    /// 不能加碰撞體、不能加腳本：碰撞體是功能的一部分，已經照安裝點建好了。</item>
    /// <item>材質用 <see cref="BarStation.Own"/> 登記（吧台刪掉時一起釋放），同一種材質整個吧台共用一個。網格盡量共用。</item>
    /// <item>不能有任何文字、商標、品牌的標誌。</item>
    /// <item>外形不能超出 BaristaLayout 給的外框，也不能蓋住放置點和握點（它們的位置是固定的）。</item>
    /// </list>
    /// 座標有兩種：「吧台座標」的方法，外觀的原點就是吧台座標的原點（直接用 BaristaLayout 的數字）；
    /// 「零件自己的座標」的方法，外觀的原點是那個零件的原點（每個方法的說明寫了原點在哪、朝哪）。
    /// 「支點」是功能零件用來表示「有多少」的空物件：功能零件只改它的 localScale.y（單位是公尺），
    /// 所以掛在支點底下的外觀要剛好佔 y = 0 到 1（往上長），水柱則是 y = 0 到 −1（往下長）。
    /// </para>
    /// </summary>
    public interface IBarVisuals : IEspressoVisuals, IPourOverVisuals, IMilkVisuals
    {
        /// <summary>七段顯示器的發光材質（整個吧台共用一個）。</summary>
        Material DisplayMaterial(BarStation station);
    }

    /// <summary>
    /// 義式這一半的外觀：Strada、Leva、E80S GbW、填壓和敲渣、出杯的杯墊，和義式用的工具。規則見 <see cref="IBarVisuals"/>。
    /// </summary>
    public interface IEspressoVisuals
    {
        /// <summary>Strada 的機身、滴水盤、兩個沖煮頭（不含撥桿）。外框見 BaristaLayout 的 Strada 區。</summary>
        void Strada(Transform visual, BarStation station);

        /// <summary>Leva 的機身、滴水盤、兩個沖煮頭和彈簧筒（不含拉霸）。</summary>
        void Leva(Transform visual, BarStation station);

        /// <summary>E80S GbW：機身、豆倉、出粉口、把手架（把手放上去時濾杯杯口在 <see cref="BaristaLayout.GrinderFork"/>）。</summary>
        void EspressoGrinder(Transform visual, BarStation station);

        /// <summary>填壓墊，和旁邊放填壓器的小墊子。</summary>
        void TampStation(Transform visual, BarStation station);

        /// <summary>敲渣桶和上面的橫桿（橫桿的位置是 <see cref="BaristaLayout.KnockBar"/>）。</summary>
        void KnockBox(Transform visual, BarStation station);

        /// <summary>出杯位置的杯墊。</summary>
        void ServingMat(Transform visual, BarStation station);

        /// <summary>Strada 的撥桿：原點在軸心（軸是 +Y）；角度 0 時握把在 <see cref="BaristaLayout.PaddleHandleAtZero"/>。</summary>
        void StradaPaddle(Transform visual, BarStation station);

        /// <summary>Leva 的拉霸：原點在軸心；角度 0 時握把在 <see cref="BaristaLayout.LeverHandleAtZero"/>（往上、稍微往後）。</summary>
        void LevaLever(Transform visual, BarStation station);

        /// <summary>
        /// 沖煮把手：原點在濾杯杯口的中心，濾杯往下（−Y）深 <see cref="BaristaLayout.BasketDepth"/>，握柄沿 −Z 伸出去。
        /// 回傳「粉」的支點（原點在濾杯底的中心）；groundsRenderer 是粉的 Renderer（功能零件會改它的顏色：新的粉、用過的粉餅）。
        /// </summary>
        Transform Portafilter(Transform visual, BarStation station, out Renderer groundsRenderer);

        /// <summary>填壓器：原點在壓粉那一面的中心，握柄往 +Y。</summary>
        void Tamper(Transform visual, BarStation station);

        /// <summary>濃縮杯：原點在杯底中心。回傳液面的支點。</summary>
        Transform EspressoCup(Transform visual, BarStation station);

        /// <summary>
        /// 沖煮頭出水時的水柱：外觀的原點在出水口，往下到滴水盤（長 <see cref="BaristaLayout.SpoutY"/> − <see cref="BaristaLayout.TrayY"/>）。
        /// 功能零件只會把這個外觀整個打開、關掉。
        /// </summary>
        void GroupStream(Transform visual, BarStation station);

        // ---- 第八批 bar1 ----

        /// <summary>卡布奇諾杯（連杯碟，鬱金香形）：原點在杯碟底的中心。回傳液面的支點（在杯子內側的底）。尺寸見 BaristaLayout 的 Cappuccino*。</summary>
        Transform CappuccinoCup(Transform visual, BarStation station);

        /// <summary>拿鐵杯（寬口的碗形）：原點在杯底中心。回傳液面的支點。尺寸見 BaristaLayout 的 Latte*。</summary>
        Transform LatteCup(Transform visual, BarStation station);

        /// <summary>
        /// 擦粉碗的乾毛巾（摺好的一條，固定在檯面上）：原點在毛巾底面的中心，大小 <see cref="BaristaLayout.TowelSize"/>。
        /// 精修版畫在敲渣桶的網格裡（咖啡廳的繪製數量有上限），這裡可以不畫。
        /// </summary>
        void Towel(Transform visual, BarStation station);

        /// <summary>
        /// 吧台上的擺設（吧台座標）：兩台溫杯區上的擺設杯（倒扣、疊著；不擋真的杯子的位置）、奶缸和它的橡膠墊（<see cref="BaristaLayout.PitcherHome"/>）、
        /// 擦蒸氣管的濕毛巾（<see cref="BaristaLayout.SteamTowelHome"/>）、Strada 那一邊的店長的筆記本（<see cref="BaristaLayout.GuideStandStrada"/>）。
        /// 精修版併在機器和敲渣桶的網格裡（每種材質一個 renderer，咖啡廳的繪製數量有上限），這裡可以不畫。
        /// </summary>
        void Extras(Transform visual, BarStation station);
    }

    /// <summary>
    /// 手沖這一半的外觀：EK43、手沖架和電子秤，和手沖用的工具。規則見 <see cref="IBarVisuals"/>。
    /// </summary>
    public interface IPourOverVisuals
    {
        /// <summary>EK43：機身、豆倉、出粉口（不含刻度盤和開關）。</summary>
        void Ek43(Transform visual, BarStation station);

        /// <summary>手沖區固定的東西：手沖架、架上的濾杯（杯口和粉床的位置見 BaristaLayout）、電子秤、放水壺的壺座。</summary>
        void PourOverStand(Transform visual, BarStation station);

        /// <summary>EK43 的刻度盤：原點在盤面中心，盤面朝 −Z（朝向操作的人），繞著 Z 軸轉。要看得出轉到哪裡（例如一個指標）。</summary>
        void Ek43Dial(Transform visual, BarStation station);

        /// <summary>EK43 的開關：原點在按鈕的中心，按鈕朝 +X（機身的右側）。</summary>
        void Ek43Switch(Transform visual, BarStation station);

        /// <summary>馬克杯（裝手沖）：原點在杯底中心。回傳液面的支點。</summary>
        Transform Mug(Transform visual, BarStation station);

        /// <summary>下壺：原點在壺底中心。回傳液面的支點。</summary>
        Transform Server(Transform visual, BarStation station);

        /// <summary>豆杯：原點在杯底中心。回傳豆子的支點。</summary>
        Transform BeanCup(Transform visual, BarStation station);

        /// <summary>接粉杯：原點在杯底中心。回傳粉的支點。</summary>
        Transform CatchCup(Transform visual, BarStation station);

        /// <summary>
        /// 細口壺：原點在壺底中心，壺嘴朝 +Z、出水口在 <see cref="BaristaLayout.KettleSpoutTip"/>，握把在 −Z 那一側。
        /// 回傳水柱的支點（往下長；功能零件會把它搬到出水口）。
        /// </summary>
        Transform Kettle(Transform visual, BarStation station);

        /// <summary>濾杯裡的粉床和水面：外觀的原點在粉床底的中心。回傳支點。</summary>
        Transform DripperBed(Transform visual, BarStation station);

        // ---- 第八批 bar1 ----

        /// <summary>
        /// 濾紙：四個支點各自打開、關掉（功能零件決定，同一時間只開一個或兩個）——flat 攤平的扇形（原點在扇形的中心、貼著底下的東西）、
        /// folded 折好的（攤平的扇形加上接縫折過的那一道）、cone 放進濾杯時的錐形（原點在濾杯杯口的中心，往下貼著內壁，上緣比杯口高
        /// <see cref="BaristaLayout.FilterAboveRim"/>）、used 錐形裡的濕粉。
        /// </summary>
        void FilterPaper(Transform visual, BarStation station, out Transform flat, out Transform folded, out Transform cone, out Transform used);

        /// <summary>
        /// 一疊濾紙的底座（上面疊著幾張攤平的濾紙，最上面那一張是功能零件的濾紙）、濾紙桶、手沖那一邊的店長的筆記本（吧台座標）。
        /// 精修版畫在手沖區的網格裡，這裡可以不畫。
        /// </summary>
        void FilterStand(Transform visual, BarStation station);

        /// <summary>EK43 的夾片（黑色長板、下緣往外翹、左邊的銀色旋鈕）：原點在夾片的轉軸 <see cref="BaristaLayout.Ek43ClampPivot"/>，繞 Z 轉。</summary>
        void Ek43Clamp(Transform visual, BarStation station);
    }

    /// <summary>
    /// 吧台第二輪 B 段的外觀：奶缸、兩台的蒸氣閥、熱水的水柱、牛奶冰箱的門、牛奶瓶、濕毛巾、量匙、攪拌匙、卡布杯的杯碟。規則見 <see cref="IBarVisuals"/>
    /// （只加 MeshFilter、MeshRenderer；材質共用；沒有文字、商標——牛奶瓶、可可罐上不要有字）。支點只改 localScale（液面、水柱）或整個開關。
    /// </summary>
    public interface IMilkVisuals
    {
        /// <summary>
        /// 奶缸：原點在壺底中心，壺嘴朝 +Z、握把在 −Z，溫度計夾在 +X 側的壺口、錶面朝 −Z（掛在蒸氣管下時朝著操作的人）。
        /// milk：液面的支點（原點在壺底內側，只畫 y = 1 的頂面）；needle：溫度計指針的支點（在錶面中心，繞自己的 −Z 轉）；
        /// puff：冒熱氣（整個開關）；stream：倒進杯子的牛奶柱（往下長，y 0 到 −1）。
        /// </summary>
        void Pitcher(Transform visual, BarStation station, out Transform milk, out Transform needle, out Transform puff, out Transform stream);

        /// <summary>Strada 頂上的翼形蒸氣撥片：原點在轉軸，撥片往 side（−1 左、+1 右）伸出去 <see cref="BaristaLayout.StradaSteamWingHandle"/>。</summary>
        void StradaSteamWing(Transform visual, BarStation station, float side);

        /// <summary>Leva 頂面的蒸氣撥桿：原點在轉軸（鍍鉻支架的根部），黑色橫向圓柱握把的中心在 <see cref="BaristaLayout.LevaSteamLeverHandle"/>。</summary>
        void LevaSteamLever(Transform visual, BarStation station, float side);

        /// <summary>蒸氣管口放蒸氣時的一團白煙：原點在管口（功能零件整個開關）。</summary>
        void SteamPlume(Transform visual, BarStation station);

        /// <summary>熱水出水管的水柱：原點在出水口，往下長（y 0 到 −1）。</summary>
        void HotWaterStream(Transform visual, BarStation station);

        /// <summary>
        /// 牛奶冰箱的門：原點在鉸鏈、門的高度中間；門往 −X 伸出去（寬 <see cref="BaristaLayout.FridgeDoorWidth"/>）、正面朝 +Z（工作走道）。
        /// 門板、橫向把手，內側的門架、下層的布丁和三明治（外觀）。
        /// </summary>
        void FridgeDoor(Transform visual, BarStation station);

        /// <summary>冰箱打開時看得到的裡面（吧台座標：門後面的那一格）。精修版畫在後櫃的網格裡，這裡可以不畫。</summary>
        void FridgeInside(Transform visual, BarStation station);

        /// <summary>牛奶瓶（沒有字）：原點在瓶底中心，瓶口朝 +Y。回傳倒進奶缸的牛奶柱（往下長）。</summary>
        Transform MilkBottle(Transform visual, BarStation station);

        /// <summary>擦蒸氣管的濕毛巾（摺好的一條）：原點在底面的中心，大小 <see cref="BaristaLayout.SteamTowelSize"/>。</summary>
        void SteamTowel(Transform visual, BarStation station);

        /// <summary>量匙：原點在碗的中心，握柄往 −Z。回傳匙裡的可可粉（整個開關）。</summary>
        Transform CocoaScoop(Transform visual, BarStation station);

        /// <summary>攪拌匙：原點在匙尖，握柄往 +Y。</summary>
        void StirSpoon(Transform visual, BarStation station);

        /// <summary>卡布奇諾杯的杯碟：原點在杯碟底的中心（功能零件掛在杯子底下，放到出杯的位置時才打開）。</summary>
        void Saucer(Transform visual, BarStation station);

        /// <summary>一疊杯碟（吧台座標：出杯的位置旁邊，<see cref="BaristaLayout.SaucerStack"/>）。精修版畫在出杯的杯墊的網格裡，這裡可以不畫。</summary>
        void SaucerStack(Transform visual, BarStation station);
    }

    /// <summary>
    /// 把兩半的外觀合成一套：義式用一個、手沖用一個（哪一半還沒有精修的版本，就放方塊版 <see cref="BoxBarVisuals"/>）。
    /// 牛奶這一部分（吧台第二輪 B 段）跟著義式那一半：它也有精修的版本就用它，沒有就是方塊版。
    /// </summary>
    public sealed class BarVisuals : IBarVisuals
    {
        readonly IEspressoVisuals _espresso;
        readonly IPourOverVisuals _pourOver;
        readonly IMilkVisuals _milk;
        readonly BoxBarVisuals _box = new BoxBarVisuals();

        public BarVisuals(IEspressoVisuals espresso, IPourOverVisuals pourOver)
        {
            _espresso = espresso ?? _box;
            _pourOver = pourOver ?? _box;
            _milk = _espresso as IMilkVisuals ?? _box;
        }

        public void Pitcher(Transform visual, BarStation station, out Transform milk, out Transform needle, out Transform puff, out Transform stream)
            => _milk.Pitcher(visual, station, out milk, out needle, out puff, out stream);
        public void StradaSteamWing(Transform visual, BarStation station, float side) => _milk.StradaSteamWing(visual, station, side);
        public void LevaSteamLever(Transform visual, BarStation station, float side) => _milk.LevaSteamLever(visual, station, side);
        public void SteamPlume(Transform visual, BarStation station) => _milk.SteamPlume(visual, station);
        public void HotWaterStream(Transform visual, BarStation station) => _milk.HotWaterStream(visual, station);
        public void FridgeDoor(Transform visual, BarStation station) => _milk.FridgeDoor(visual, station);
        public void FridgeInside(Transform visual, BarStation station) => _milk.FridgeInside(visual, station);
        public Transform MilkBottle(Transform visual, BarStation station) => _milk.MilkBottle(visual, station);
        public void SteamTowel(Transform visual, BarStation station) => _milk.SteamTowel(visual, station);
        public Transform CocoaScoop(Transform visual, BarStation station) => _milk.CocoaScoop(visual, station);
        public void StirSpoon(Transform visual, BarStation station) => _milk.StirSpoon(visual, station);
        public void Saucer(Transform visual, BarStation station) => _milk.Saucer(visual, station);
        public void SaucerStack(Transform visual, BarStation station) => _milk.SaucerStack(visual, station);

        public Material DisplayMaterial(BarStation station) => _box.DisplayMaterial(station);

        public void Strada(Transform visual, BarStation station) => _espresso.Strada(visual, station);
        public void Leva(Transform visual, BarStation station) => _espresso.Leva(visual, station);
        public void EspressoGrinder(Transform visual, BarStation station) => _espresso.EspressoGrinder(visual, station);
        public void TampStation(Transform visual, BarStation station) => _espresso.TampStation(visual, station);
        public void KnockBox(Transform visual, BarStation station) => _espresso.KnockBox(visual, station);
        public void ServingMat(Transform visual, BarStation station) => _espresso.ServingMat(visual, station);
        public void StradaPaddle(Transform visual, BarStation station) => _espresso.StradaPaddle(visual, station);
        public void LevaLever(Transform visual, BarStation station) => _espresso.LevaLever(visual, station);
        public Transform Portafilter(Transform visual, BarStation station, out Renderer groundsRenderer) => _espresso.Portafilter(visual, station, out groundsRenderer);
        public void Tamper(Transform visual, BarStation station) => _espresso.Tamper(visual, station);
        public Transform EspressoCup(Transform visual, BarStation station) => _espresso.EspressoCup(visual, station);
        public void GroupStream(Transform visual, BarStation station) => _espresso.GroupStream(visual, station);
        public Transform CappuccinoCup(Transform visual, BarStation station) => _espresso.CappuccinoCup(visual, station);
        public Transform LatteCup(Transform visual, BarStation station) => _espresso.LatteCup(visual, station);
        public void Towel(Transform visual, BarStation station) => _espresso.Towel(visual, station);
        public void Extras(Transform visual, BarStation station) => _espresso.Extras(visual, station);

        public void Ek43(Transform visual, BarStation station) => _pourOver.Ek43(visual, station);
        public void PourOverStand(Transform visual, BarStation station) => _pourOver.PourOverStand(visual, station);
        public void Ek43Dial(Transform visual, BarStation station) => _pourOver.Ek43Dial(visual, station);
        public void Ek43Switch(Transform visual, BarStation station) => _pourOver.Ek43Switch(visual, station);
        public Transform Mug(Transform visual, BarStation station) => _pourOver.Mug(visual, station);
        public Transform Server(Transform visual, BarStation station) => _pourOver.Server(visual, station);
        public Transform BeanCup(Transform visual, BarStation station) => _pourOver.BeanCup(visual, station);
        public Transform CatchCup(Transform visual, BarStation station) => _pourOver.CatchCup(visual, station);
        public Transform Kettle(Transform visual, BarStation station) => _pourOver.Kettle(visual, station);
        public Transform DripperBed(Transform visual, BarStation station) => _pourOver.DripperBed(visual, station);
        public void FilterPaper(Transform visual, BarStation station, out Transform flat, out Transform folded, out Transform cone, out Transform used)
            => _pourOver.FilterPaper(visual, station, out flat, out folded, out cone, out used);
        public void FilterStand(Transform visual, BarStation station) => _pourOver.FilterStand(visual, station);
        public void Ek43Clamp(Transform visual, BarStation station) => _pourOver.Ek43Clamp(visual, station);
    }
}
