using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 雨天（第八批 W4-A daily；每兩週一兩天）：看得出來、聽得出來。掛在地點底下，換地點時跟著刪掉。
    /// <list type="bullet">
    /// <item><b>月台</b>（住家站）：雨在屋頂外面——兩條軌道上方、雨棚兩端之外；月台盡頭沒有屋頂的那一小段地面是濕的（一層很淡、很亮的面）。</item>
    /// <item><b>街上</b>：跟著玩家的一個盒子裡在下雨；路面濕的（同一種很淡的亮面，路燈照到會反光）。</item>
    /// <item><b>電車上</b>：車窗外兩側在下雨，車在跑的時候雨絲往後斜（從窗戶看得到）。</item>
    /// <item><b>雨聲</b>：有雨聲的檔時（Resources/DailySounds/rain_loop）用一個循環的音源，音量照聲音服務的「環境聲」群組和總音量、換地點時跟著淡出；
    /// 測試時（聲音服務靜音）不出聲。沒有檔時安靜（不算錯）。</item>
    /// </list>
    /// 效能：每一區的粒子有上限（<see cref="DailySpec.RainMaxParticles"/>）、不透明度低、不投影、不用即時反射；濕的地面是幾個面，不是新的著色器。
    /// </summary>
    public sealed class DailyRain : MonoBehaviour
    {
        public enum Where { Platform, Street, Train }

        public const string ObjectName = "日常・雨";
        public const string RainClipResource = "DailySounds/rain_loop";

        static Material _rainMaterial;
        static Material _wetMaterial;
        static AudioClip _rainClip;
        static bool _rainClipLoaded;

        readonly List<ParticleSystem> _systems = new List<ParticleSystem>();
        AudioSource _audio;
        Transform _follow;
        float _volume;

        public Where Place { get; private set; }
        public IReadOnlyList<ParticleSystem> Systems => _systems;
        /// <summary>濕的地面（面）有幾塊。</summary>
        public int WetPatches { get; private set; }
        public bool HasSound => _audio != null;

        /// <summary>在這個地點下雨。follow：街上的雨跟著誰（玩家的鏡頭）。</summary>
        public static DailyRain Create(LocationRoot location, Where where, Transform follow = null)
        {
            if (location == null) return null;
            var go = new GameObject(ObjectName);
            go.transform.SetParent(location.transform, false);
            var rain = go.AddComponent<DailyRain>();
            rain.Place = where;
            rain._follow = follow;
            switch (where)
            {
                case Where.Platform: rain.BuildPlatform(); break;
                case Where.Street: rain.BuildStreet(); break;
                default: rain.BuildTrain(); break;
            }
            rain.BuildSound(where);
            return rain;
        }

        // ---- 月台：軌道上方、雨棚兩端之外 ----

        void BuildPlatform()
        {
            float trackX = StationPlatformSpec.TrackCenterX;
            float halfLength = StationPlatformSpec.OpenHalfLength + 12f;
            // 兩條軌道上方（雨棚只蓋到月台邊緣，軌道那邊整片都在下雨）
            foreach (int side in new[] { -1, 1 })
                AddSystem("軌道上方", new Vector3(side * trackX, 7f, 0f), new Vector3(3.6f, 0.2f, halfLength * 2f), 7.5f, Vector3.zero);
            // 雨棚兩端之外的月台上方
            float canopy = StationPlatformSpec.CanopyHalfLength;
            foreach (int end in new[] { -1, 1 })
            {
                float z = end * (canopy + 6f);
                AddSystem("月台盡頭", new Vector3(0f, 7f, z), new Vector3(StationPlatformSpec.PlatformWidth, 0.2f, 12f), 7.5f, Vector3.zero);
                // 沒有屋頂的那一小段地面是濕的
                float from = canopy + 0.2f, to = StationPlatformSpec.ClosedFenceZ;
                AddWet(new Vector3(0f, 0.012f, end * (from + to) / 2f), new Vector2(StationPlatformSpec.PlatformWidth - 0.1f, to - from));
            }
        }

        // ---- 街上：跟著玩家、路面濕的 ----

        void BuildStreet()
        {
            Vector3 box = DailySpec.StreetRainBox;
            AddSystem("街上", new Vector3(0f, DailySpec.StreetRainHeight, 0f), box, DailySpec.StreetRainHeight + 0.5f, Vector3.zero);
            // 路面（車道）和兩側：整條路一層很淡的亮面
            float half = HomeStreetSpec.RoadHalfWidth + 0.2f;
            AddWet(new Vector3(0f, 0.012f, -2f), new Vector2(half * 2f, 96f));
        }

        // ---- 電車：車窗外兩側 ----

        void BuildTrain()
        {
            float x = TrainCarSpec.HalfWidth + DailySpec.TrainRainOutside + DailySpec.TrainRainDepth / 2f;
            foreach (int side in new[] { -1, 1 })
                AddSystem("車窗外", new Vector3(side * x, 3.2f, 0f), new Vector3(DailySpec.TrainRainDepth, 0.2f, TrainCarSpec.InteriorLength + 4f), 3.6f, Vector3.zero);
        }

        /// <summary>電車在跑的時候雨絲往後斜（speed：窗外的景色的速度，0 是停著）。</summary>
        public void SetTrainMotion(float speed)
        {
            if (Place != Where.Train) return;
            float slant = Mathf.Clamp01(speed / 12f) * DailySpec.TrainRainSlant;
            foreach (ParticleSystem ps in _systems)
            {
                var velocity = ps.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.Local;
                velocity.x = new ParticleSystem.MinMaxCurve(0f);
                velocity.y = new ParticleSystem.MinMaxCurve(0f);
                velocity.z = new ParticleSystem.MinMaxCurve(-slant);
            }
        }

        void AddSystem(string name, Vector3 localTop, Vector3 area, float fallHeight, Vector3 drift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localTop;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = fallHeight / DailySpec.RainFallSpeed;
            main.startSpeed = 0f;
            main.startSize3D = false;
            main.startSize = 0.012f;
            main.startColor = new Color(0.78f, 0.84f, 0.92f, DailySpec.RainAlpha);
            main.maxParticles = DailySpec.RainMaxParticles;
            main.simulationSpace = _follow != null ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0f;
            main.prewarm = true;
            var emission = ps.emission;
            float rate = Mathf.Min(area.x * area.z * DailySpec.RainRatePerSquareMeter, DailySpec.RainMaxParticles / Mathf.Max(0.2f, fallHeight / DailySpec.RainFallSpeed));
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(drift.x);
            velocity.y = new ParticleSystem.MinMaxCurve(-DailySpec.RainFallSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(drift.z);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = DailySpec.RainStreakLength / DailySpec.RainFallSpeed;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = RainMaterial;
            ps.Play(true);
            _systems.Add(ps);
        }

        void AddWet(Vector3 localCenter, Vector2 size)
        {
            var go = new GameObject("濕的地面");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = new Vector3(size.x, 1f, size.y);
            go.AddComponent<MeshFilter>().sharedMesh = FlatQuad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = WetMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            WetPatches++;
        }

        void BuildSound(Where where)
        {
            AudioClip clip = RainClip;
            if (clip == null) return;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.clip = clip;
            _audio.loop = true;
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            // 電車裡隔著窗：小聲、悶一點；月台有屋頂：中等；街上最大
            _volume = where == Where.Train ? 0.12f : where == Where.Platform ? 0.3f : 0.38f;
            if (where == Where.Train)
            {
                var lowPass = gameObject.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 1800f;
            }
            _audio.volume = 0f;
            _audio.Play();
        }

        void LateUpdate()
        {
            if (_follow != null)
            {
                Vector3 p = _follow.position;
                transform.position = new Vector3(p.x, 0f, p.z);
            }
            if (_audio != null)
            {
                AudioService service = AudioService.Current;
                float gain = service == null || service.Muted ? 0f : service.GroupVolume(SoundGroup.Ambience) * service.SceneFade * service.PauseLevel;
                _audio.volume = _volume * gain;
            }
        }

        // ---- 共用的材質、網格 ----

        static Material RainMaterial
        {
            get
            {
                if (_rainMaterial != null) return _rainMaterial;
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _rainMaterial = new Material(shader) { name = "日常・雨絲" };
                MakeTransparent(_rainMaterial);
                _rainMaterial.SetColor("_BaseColor", new Color(0.82f, 0.88f, 0.95f, 0.55f));
                return _rainMaterial;
            }
        }

        static Material WetMaterial
        {
            get
            {
                if (_wetMaterial != null) return _wetMaterial;
                _wetMaterial = new Material(CarMeshes.DefaultMaterial) { name = "日常・濕的地面" };
                MakeTransparent(_wetMaterial);
                _wetMaterial.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.08f, DailySpec.WetAlpha));
                _wetMaterial.SetFloat("_Smoothness", DailySpec.WetSmoothness);
                _wetMaterial.SetFloat("_Metallic", 0f);
                return _wetMaterial;
            }
        }

        /// <summary>URP 的材質改成半透明（雨絲、濕的地面）。</summary>
        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static AudioClip RainClip
        {
            get
            {
                if (!_rainClipLoaded)
                {
                    _rainClipLoaded = true;
                    _rainClip = Resources.Load<AudioClip>(RainClipResource);
                }
                return _rainClip;
            }
        }

        static Mesh _flat;

        /// <summary>1 × 1 公尺、朝上的面（中心在原點）。</summary>
        static Mesh FlatQuad
        {
            get
            {
                if (_flat != null) return _flat;
                _flat = new Mesh { name = "日常・濕的地面" };
                _flat.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
                _flat.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                _flat.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                _flat.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _flat.RecalculateBounds();
                return _flat;
            }
        }
    }
}
