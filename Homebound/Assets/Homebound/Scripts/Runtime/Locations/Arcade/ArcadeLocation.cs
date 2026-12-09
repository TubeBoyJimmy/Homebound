using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所（地點 arcade，Public，有背景人物）：車站附近一家電子遊樂場的一樓，室內、永遠是晚上。尺寸與配置見 <see cref="ArcadeSpec"/>。
    /// <list type="bullet">
    /// <item>外殼（<see cref="ArcadeShell"/>）：深色地毯、深色的牆和塗黑的天花板、南面的自動門和玻璃窗、後場的隔牆、兩根柱子、霓虹燈條、抽象的海報。</item>
    /// <item>入口附近是兩排、共十台夾娃娃機（<see cref="ArcadeCranes"/>；活動點 crane_game 在東排第 3 台，爪子、軌道、獎品、搖桿、按鈕是自己的物件，見 <see cref="ArcadeCraneMachine"/>），兩排的入口端各一台兌幣機。</item>
    /// <item>往裡是三台雙人的音樂遊戲（<see cref="ArcadeRhythm"/>；活動點 rhythm_game 在最東邊那台），兩端放包包的籃子。</item>
    /// <item>東北角是兩台拍貼機（<see cref="ArcadePhotoBooths"/>；活動點 photo_booth 在東邊那台的裡面，鏡頭的位置就是拍照的鏡頭）。</item>
    /// <item>櫃檯（沒有店員）、兩個獎品展示櫃、六張休息的方凳、飲料自動販賣機、空氣曲棍球台（<see cref="ArcadeFurniture"/>）；窗外是站前的夜景（<see cref="ArcadeStreetView"/>）。</item>
    /// <item>燈光（<see cref="ArcadeLighting"/>）：即時燈 12 盞、會投影子的 2 盞，其餘靠發光材質和泛光；會動的光和螢幕很慢、不閃（<see cref="ArcadeMotion"/>）。</item>
    /// </list>
    /// 內容規則：沒有任何文字、數字、標誌、品牌、真實的遊戲或角色；沒有賭博類的機台；沒有酒；沒有任何和兒童有關的東西；沒有人像、監視器、鏡子。
    /// <para>
    /// 環境光、霧、天空這些全域設定（RenderSettings）在建的時候記下原本的值，地點刪掉時如果還是這裡設的值就還原（下一個地點本來也會自己設定）。
    /// 建出來的材質、貼圖、網格登記在 OwnedAssets，地點刪掉時一起釋放。
    /// </para>
    /// </summary>
    public sealed class ArcadeLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string ExteriorGroupName = "Exterior";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string LightingGroupName = "Lighting";

        const int Seed = 20261210;

        readonly List<Light> _lights = new List<Light>();
        RenderState _before;
        RenderState _applied;
        bool _captured;

        /// <summary>這個地點建立的即時燈。</summary>
        public IReadOnlyList<Light> RealtimeLights => _lights;
        /// <summary>活動點那一台夾娃娃機（之後可以玩的結構）。</summary>
        public ArcadeCraneMachine Crane { get; private set; }
        /// <summary>活動點那一台音樂遊戲（<see cref="ArcadeSpec.RhythmMachineName"/>，底下有兩組按鈕和螢幕）。</summary>
        public Transform RhythmMachine { get; private set; }
        /// <summary>活動點那一台拍貼機（<see cref="ArcadeSpec.PhotoBoothName"/>，底下有鏡頭的位置、背景板、小螢幕）。</summary>
        public Transform PhotoBooth { get; private set; }
        public ArcadeMotion Motion { get; private set; }

        public override void Build(LocationRoot root)
        {
            _before = RenderState.Capture();
            _captured = true;

            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            ArcadeMaterials m = ArcadeMaterials.Create(owned, random);
            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform exterior = ApartmentParts.Group(root.transform, ExteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, SeatsGroupName);

            var parts = new ArcadeParts(owned);
            // 發光的、透明的東西不投影子
            foreach (Material noShadow in new[]
            {
                m.NeonPink, m.NeonCyan, m.NeonViolet, m.NeonAmber, m.LedWhite, m.Downlight, m.Poster, m.SignArt, m.CraneBackdrop, m.ButtonGlow,
                m.RhythmScreen, m.BoothLightPanel, m.BoothBackdrop, m.BoothScreen, m.ExchangerScreen, m.VendingGlow, m.HockeyGlow,
                m.Glass, m.WindowFilm, m.CraneGlass, m.Acrylic, m.ShowcaseGlass,
            })
                parts.NoShadows(noShadow);

            ArcadeShell.Build(parts, m, solids);
            Crane = ArcadeCranes.Build(parts, m, interior, solids, random);
            RhythmMachine = ArcadeRhythm.Build(parts, m, interior, solids);
            PhotoBooth = ArcadePhotoBooths.Build(parts, m, interior, solids);
            ArcadeFurniture.Build(parts, m, seats, solids, random);
            parts.Flush(interior, "Merged");

            ArcadeStreetView.Build(exterior, owned, m, random);

            Transform lighting = ApartmentParts.Group(root.transform, LightingGroupName);
            ReflectionProbe probe = ArcadeLighting.Build(lighting, owned, out Light rhythmLight, out List<Light> lights);
            _lights.Clear();
            _lights.AddRange(lights);
            Motion = root.gameObject.AddComponent<ArcadeMotion>();
            Motion.Setup(m, rhythmLight);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineStartSpawnId, S.HeroineStartSpot, S.HeroineStartYaw);
            foreach (S.ActivityLayout a in S.Activities)
                ActivitySpot.Create(root.transform, a.Id, a.Name, a.Player, a.PlayerYaw, a.Heroine, a.HeroineYaw, a.LookTarget, a.PhotoCamera);
            foreach ((Vector3 position, float yaw, string _) in S.StandingSpots)
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);

            _applied = RenderState.Capture();
            probe.RenderProbe();
        }

        void OnDestroy()
        {
            // 離開時還原全域的環境光、霧、天空——只在它們還是這裡設的值時（別的地點已經設了自己的，就不要蓋掉）
            if (_captured && RenderState.Capture().Equals(_applied)) _before.Apply();
        }

        /// <summary>地點會改到的全域設定（RenderSettings）。</summary>
        public readonly struct RenderState : System.IEquatable<RenderState>
        {
            public readonly AmbientMode Mode;
            public readonly Color Sky, Equator, Ground, FogColor;
            public readonly float AmbientIntensity, FogStart, FogEnd, FogDensity;
            public readonly bool Fog;
            public readonly FogMode FogMode;
            public readonly Material Skybox;

            RenderState(AmbientMode mode, Color sky, Color equator, Color ground, float intensity, bool fog, FogMode fogMode, Color fogColor,
                float fogStart, float fogEnd, float fogDensity, Material skybox)
            {
                Mode = mode;
                Sky = sky;
                Equator = equator;
                Ground = ground;
                AmbientIntensity = intensity;
                Fog = fog;
                FogMode = fogMode;
                FogColor = fogColor;
                FogStart = fogStart;
                FogEnd = fogEnd;
                FogDensity = fogDensity;
                Skybox = skybox;
            }

            public static RenderState Capture()
            {
                return new RenderState(RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                    RenderSettings.ambientIntensity, RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor,
                    RenderSettings.fogStartDistance, RenderSettings.fogEndDistance, RenderSettings.fogDensity, RenderSettings.skybox);
            }

            public void Apply()
            {
                RenderSettings.skybox = Skybox;
                RenderSettings.ambientMode = Mode;
                RenderSettings.ambientSkyColor = Sky;
                RenderSettings.ambientEquatorColor = Equator;
                RenderSettings.ambientGroundColor = Ground;
                RenderSettings.ambientIntensity = AmbientIntensity;
                RenderSettings.fog = Fog;
                RenderSettings.fogMode = FogMode;
                RenderSettings.fogColor = FogColor;
                RenderSettings.fogStartDistance = FogStart;
                RenderSettings.fogEndDistance = FogEnd;
                RenderSettings.fogDensity = FogDensity;
            }

            public bool Equals(RenderState other)
            {
                return Mode == other.Mode && Sky == other.Sky && Equator == other.Equator && Ground == other.Ground && Mathf.Approximately(AmbientIntensity, other.AmbientIntensity)
                    && Fog == other.Fog && FogMode == other.FogMode && FogColor == other.FogColor && Mathf.Approximately(FogStart, other.FogStart)
                    && Mathf.Approximately(FogEnd, other.FogEnd) && Mathf.Approximately(FogDensity, other.FogDensity) && Skybox == other.Skybox;
            }

            public override bool Equals(object obj) => obj is RenderState other && Equals(other);
            public override int GetHashCode() => Sky.GetHashCode() ^ FogColor.GetHashCode();
        }
    }
}
