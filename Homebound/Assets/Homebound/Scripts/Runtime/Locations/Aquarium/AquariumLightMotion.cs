using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館裡會動的光（都很慢、很柔，之後要在 VR 頭盔裡看：不閃、不忽明忽暗）：
    /// <list type="bullet">
    /// <item>水槽的光（<see cref="AquariumLocation.TankLightName"/>）的 cookie 是一張會動的水波光影（RenderTexture）：
    /// 每次算圖之前（<see cref="RenderPipelineManager.beginContextRendering"/>），游動的時間有變就用水的光的著色器（_Mode 3）重畫一次。
    /// 圖樣、時間和地上的水波光同一套（<c>CausticPattern</c>、<c>_HbAquaTime</c>），所以地板、長椅、牆、人身上的光紋一起慢慢流動，
    /// 被長椅、人擋住的地方（影子裡）沒有光紋。</item>
    /// <item>水母那一側的淡紫色燈：亮度慢慢起伏（<see cref="AquariumLighting.JellyBreathPeriod"/> 秒一次、± <see cref="AquariumLighting.JellyBreathAmplitude"/>）。</item>
    /// </list>
    /// 時間由 <see cref="AquariumSwimmer.Advance"/> 一起推進（同一個時間永遠是同一個畫面：測試、截圖都靠這個）。
    /// cookie 的 RenderTexture、畫它用的材質和網格都登記在地點的 OwnedAssets，地點刪掉時一起釋放。
    /// </summary>
    public sealed class AquariumLightMotion : MonoBehaviour
    {
        RenderTexture _cookie;
        Material _cookieMaterial;
        Mesh _quad;
        CommandBuffer _commands;
        readonly List<(Light light, float baseIntensity, float phase)> _breathing = new List<(Light, float, float)>();
        float _time;
        float _drawnTime = float.NaN;

        /// <summary>水槽的光的 cookie（會動的水波光影）。</summary>
        public RenderTexture Cookie => _cookie;
        /// <summary>cookie 重畫了幾次（測試用：游動的時間沒變時不重畫）。</summary>
        public int CookieDraws { get; private set; }
        /// <summary>現在的時間（秒，和游動的時間同一個）。</summary>
        public float MotionTime => _time;
        public int BreathingLightCount => _breathing.Count;

        public void SetCookie(RenderTexture cookie, Material cookieMaterial, Mesh fullScreenQuad)
        {
            _cookie = cookie;
            _cookieMaterial = cookieMaterial;
            _quad = fullScreenQuad;
        }

        /// <summary>一盞亮度慢慢起伏的燈（基準亮度是它現在的亮度）。</summary>
        public void AddBreathing(Light light, float phase)
        {
            _breathing.Add((light, light.intensity, phase));
        }

        /// <summary>某個時間（秒）各盞會動的燈的亮度倍數：1 ± 幅度，週期很長（不閃）。</summary>
        public static float BreathAt(float time, float phase)
        {
            return 1f + AquariumLighting.JellyBreathAmplitude * Mathf.Sin(time * (2f * Mathf.PI / AquariumLighting.JellyBreathPeriod) + phase);
        }

        /// <summary>把會動的光放到時間 time（秒）。cookie 在下一次算圖之前重畫。</summary>
        public void Advance(float time)
        {
            _time = time;
            for (int i = 0; i < _breathing.Count; i++)
            {
                (Light light, float baseIntensity, float phase) = _breathing[i];
                if (light != null) light.intensity = baseIntensity * BreathAt(time, phase);
            }
        }

        void OnEnable()
        {
            RenderPipelineManager.beginContextRendering += OnBeginContextRendering;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginContextRendering -= OnBeginContextRendering;
            _commands?.Release();
            _commands = null;
            if (_cookie != null) _cookie.Release();
        }

        void OnBeginContextRendering(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (_time.Equals(_drawnTime)) return;
            CommandBuffer cmd = Record();
            if (cmd == null) return;
            context.ExecuteCommandBuffer(cmd);
            Drawn();
        }

        /// <summary>馬上重畫 cookie（不等下一次算圖；測試用）。</summary>
        public void DrawCookieNow()
        {
            CommandBuffer cmd = Record();
            if (cmd == null) return;
            Graphics.ExecuteCommandBuffer(cmd);
            Drawn();
        }

        CommandBuffer Record()
        {
            if (_cookie == null || _cookieMaterial == null || _quad == null) return null;
            if (!_cookie.IsCreated()) _cookie.Create();
            if (_commands == null) _commands = new CommandBuffer { name = "水族館：水波光影的 cookie" };
            CommandBuffer cmd = _commands;
            cmd.Clear();
            cmd.SetRenderTarget(_cookie);
            cmd.ClearRenderTarget(false, true, Color.clear);
            // 網格的頂點就是裁切空間的座標（−1 到 1），所以世界、觀看、投影都用單位矩陣
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
            cmd.DrawMesh(_quad, Matrix4x4.identity, _cookieMaterial, 0, 0);
            return cmd;
        }

        void Drawn()
        {
            // 讓 URP 的 cookie 圖集知道內容換了（RenderTexture 用 updateCount 判斷要不要重新複製）
            _cookie.IncrementUpdateCount();
            _drawnTime = _time;
            CookieDraws++;
        }
    }
}
