using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所的燈光與環境：整體偏暗，光主要來自機台（夾娃娃機裡的白光、螢幕的彩色光、霓虹燈條的發光材質＋泛光），
    /// 但每個活動點都有一盞照到兩個人臉上的燈（機台的光）：
    /// <list type="bullet">
    /// <item>會投影子的只有兩盞：夾娃娃機走道上方、後面（音樂遊戲前）的天花板投射燈（<see cref="MaxShadowLights"/>）。</item>
    /// <item>活動點的臉光（都不投影子）：夾娃娃機玻璃櫃裡往外照的白光、音樂遊戲螢幕往外照的光（顏色跟著螢幕慢慢變，見 <see cref="ArcadeMotion"/>）、
    /// 拍貼機的主燈（鏡頭上方的燈板）和下面的反光板（補下巴的影子）——拍貼機是整個地方臉最亮的位置。</item>
    /// <item>其他：兩排夾娃娃機前的補光、拍貼機走道的粉紅光、櫃檯、入口、休息區。總數 12 盞（<see cref="ArcadeSpec.MaxRealtimeLights"/>）。</item>
    /// <item>環境光（三色、偏冷的暗紫）、夜霧（只影響窗外的街景）、後製（輕微的泛光和暗角，不做色調映射）、一個反射探針（建好之後拍一次）。</item>
    /// </list>
    /// 燈的位置、強度、顏色都是對照截圖調的（2026-12-10）。
    /// </summary>
    public static class ArcadeLighting
    {
        public const string AisleKeyName = "ArcadeAisleKeyLight";
        public const string BackKeyName = "ArcadeBackKeyLight";
        public const string CraneFaceName = "ArcadeCraneFaceLight";
        public const string CraneFillWestName = "ArcadeCraneFillWest";
        public const string CraneFillEastName = "ArcadeCraneFillEast";
        public const string RhythmScreenLightName = "ArcadeRhythmScreenLight";
        public const string PhotoKeyName = "ArcadePhotoKeyLight";
        public const string PhotoFillName = "ArcadePhotoFillLight";
        public const string AlleyLightName = "ArcadeAlleyLight";
        public const string CounterLightName = "ArcadeCounterLight";
        public const string EntranceLightName = "ArcadeEntranceLight";
        public const string RestLightName = "ArcadeRestLight";
        public const string ProbeName = "ArcadeProbe";

        /// <summary>兩盞會投影子的天花板投射燈的位置（燈具在 <see cref="ArcadeShell"/> 裡）。</summary>
        public static readonly Vector3 AisleKeyPosition = new Vector3(0f, 2.98f, 6.10f);
        public static readonly Vector3 BackKeyPosition = new Vector3(-0.90f, 2.98f, 11.60f);

        // ---- 顏色和強度（集中在這裡，調燈只改這一段） ----

        /// <summary>環境光：暗、偏冷的紫（室內沒有烘焙的間接光，靠它補一點牆面互相反射的光）。</summary>
        public static readonly Color AmbientSky = new Color(0.150f, 0.135f, 0.200f);
        public static readonly Color AmbientEquator = new Color(0.120f, 0.108f, 0.150f);
        public static readonly Color AmbientGround = new Color(0.065f, 0.058f, 0.080f);
        public static readonly Color Haze = new Color(0.022f, 0.022f, 0.032f);
        public static readonly Color CoolWhite = new Color(0.90f, 0.94f, 1.00f);
        public static readonly Color WarmWhite = new Color(1.00f, 0.90f, 0.80f);
        public static readonly Color MachineWhite = new Color(0.95f, 0.97f, 1.00f);
        /// <summary>音樂遊戲螢幕的光在這兩個顏色之間慢慢變（都不太飽和，臉不會變成一片藍或一片紫）。</summary>
        public static readonly Color ScreenLightA = new Color(0.72f, 0.82f, 1.00f);
        public static readonly Color ScreenLightB = new Color(1.00f, 0.78f, 0.94f);
        public static readonly Color PhotoKeyColor = new Color(1.00f, 0.97f, 0.95f);
        public static readonly Color AlleyColor = new Color(1.00f, 0.72f, 0.88f);

        public const float AisleKeyIntensity = 3.2f;
        public const float BackKeyIntensity = 3.0f;
        public const float CraneFaceIntensity = 0.78f;
        public const float CraneFillIntensity = 1.4f;
        public const float RhythmScreenIntensity = 1.6f;
        public const float PhotoKeyIntensity = 1.7f;
        public const float PhotoFillIntensity = 0.6f;
        public const float AlleyIntensity = 1.0f;
        public const float CounterIntensity = 1.8f;
        public const float EntranceIntensity = 1.8f;
        public const float RestIntensity = 0.8f;

        /// <summary>建燈、環境光、霧、後製、反射探針。回傳反射探針（等整個地點建完再拍）；rhythmLight 是音樂遊戲螢幕的光（顏色會慢慢變）。</summary>
        public static ReflectionProbe Build(Transform lighting, ApartmentOwnedAssets owned, out Light rhythmLight, out List<Light> lights)
        {
            lights = new List<Light>();
            lights.Add(Spot(lighting, AisleKeyName, AisleKeyPosition, Vector3.down, CoolWhite, AisleKeyIntensity, 7f, 150f, LightShadows.Soft));
            lights.Add(Spot(lighting, BackKeyName, BackKeyPosition, Vector3.down, WarmWhite, BackKeyIntensity, 7f, 150f, LightShadows.Soft));

            // 夾娃娃機：玻璃櫃的頂上往外照兩個人的臉
            S.CraneSlot crane = S.ActivityCrane;
            S.ActivityLayout craneSpot = S.CraneActivity;
            Vector3 craneLight = crane.ToWorld(new Vector3(0.05f, 1.70f, 0.12f));
            Vector3 craneFaces = (craneSpot.Player + craneSpot.Heroine) / 2f + Vector3.up * 1.45f;
            lights.Add(Spot(lighting, CraneFaceName, craneLight, craneFaces - craneLight, MachineWhite, CraneFaceIntensity, 3.2f, 110f, LightShadows.None));
            lights.Add(Point(lighting, CraneFillWestName, new Vector3(-1.20f, 1.55f, 4.60f), CoolWhite, CraneFillIntensity, 3.2f));
            lights.Add(Point(lighting, CraneFillEastName, new Vector3(1.20f, 1.55f, 7.90f), CoolWhite, CraneFillIntensity, 3.2f));

            // 音樂遊戲：螢幕往外照
            S.ActivityLayout rhythm = S.RhythmActivity;
            Vector3 screen = rhythm.LookTarget + Vector3.back * 0.12f;
            Vector3 rhythmFaces = (rhythm.Player + rhythm.Heroine) / 2f + Vector3.up * 1.45f;
            rhythmLight = Spot(lighting, RhythmScreenLightName, screen, rhythmFaces - screen, ScreenLightA, RhythmScreenIntensity, 3.6f, 120f, LightShadows.None);
            lights.Add(rhythmLight);

            // 拍貼機：鏡頭上方的燈板（主燈）、腰的高度的反光板（從下面補光）
            S.BoothSlot booth = S.ActivityBooth;
            S.ActivityLayout photo = S.PhotoActivity;
            Vector3 photoFaces = (photo.Player + photo.Heroine) / 2f + Vector3.up * 1.45f;
            Vector3 key = booth.ToWorld(new Vector3(0f, 2.06f, S.PhotoShootDepth - 0.08f));
            Vector3 fill = booth.ToWorld(new Vector3(0f, 0.70f, S.PhotoShootDepth - 0.08f));
            lights.Add(Spot(lighting, PhotoKeyName, key, photoFaces - key, PhotoKeyColor, PhotoKeyIntensity, 3.0f, 125f, LightShadows.None));
            lights.Add(Spot(lighting, PhotoFillName, fill, photoFaces - fill, PhotoKeyColor, PhotoFillIntensity, 2.6f, 110f, LightShadows.None));
            lights.Add(Point(lighting, AlleyLightName, new Vector3((S.AlleyXMin + S.AlleyXMax) / 2f, 2.35f, 15.60f), AlleyColor, AlleyIntensity, 3.2f));

            lights.Add(Spot(lighting, CounterLightName, new Vector3(-5.50f, 2.98f, 5.90f), Vector3.down, WarmWhite, CounterIntensity, 4.5f, 120f, LightShadows.None));
            lights.Add(Spot(lighting, EntranceLightName, new Vector3(0f, 2.98f, 1.60f), Vector3.down, WarmWhite, EntranceIntensity, 5f, 130f, LightShadows.None));
            lights.Add(Point(lighting, RestLightName, new Vector3(5.60f, 2.60f, 11.20f), WarmWhite, RestIntensity, 4.2f));

            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(true, Haze, 25f, 180f);
            ApartmentLighting.PostProcess(lighting, owned, "ArcadePost", 0.55f, 0.12f);
            return ApartmentLighting.Probe(lighting, ProbeName, new Vector3(0f, S.CeilingHeight / 2f, S.Depth / 2f), new Vector3(S.Width, S.CeilingHeight, S.Depth), CarLighting.NightSky);
        }

        static Light Spot(Transform parent, string name, Vector3 position, Vector3 direction, Color color, float intensity, float range, float angle, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(direction.normalized, up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.45f;
            light.shadows = shadows;
            light.shadowStrength = 0.75f;
            light.shadowNearPlane = 0.1f;
            return light;
        }

        static Light Point(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            return ApartmentLighting.Point(parent, name, position, color, intensity, range, LightShadows.None);
        }
    }
}
