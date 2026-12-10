using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 一個地點的樹用的材質：葉叢（樹、灌木、樹籬的外側、落葉）和樹皮（樹幹、枝、灌木和樹籬的芯）兩個，整個地點共用。
    /// 著色器 Homebound/Tree：從範本材質（Resources 的 <see cref="TreeSpec.TemplateResource"/>，建置出來的遊戲一定帶著這個著色器）複製；
    /// 沒有範本時用 Shader.Find（Editor 裡一定找得到）。貼圖用程式畫，每個地點共用同一組（<see cref="TreeTextures.SharedLeafAtlas"/>）。
    /// 建出來的材質加進 generated，地點刪掉時一起刪掉（共用的貼圖不刪）。
    /// </summary>
    public sealed class TreeMaterials
    {
        /// <summary>預設的風向（xz）：從西南往東北吹（推估：秋天的晴天，海風、谷風之類的微風）。</summary>
        public static readonly Vector2 DefaultWindDirection = new Vector2(0.6f, 0.8f);

        public Material Leaves;
        public Material Bark;
        public Texture2D Atlas;
        public Texture2D BarkTexture;

        static Material s_template;
        static bool s_templateLoaded;

        /// <summary>範本材質（Resources；找不到時是 null）。</summary>
        public static Material Template
        {
            get
            {
                if (!s_templateLoaded || s_template == null)
                {
                    s_template = Resources.Load<Material>(TreeSpec.TemplateResource);
                    s_templateLoaded = true;
                }
                return s_template;
            }
        }

        /// <summary>
        /// 建兩個材質（貼圖用共用的那一組）。windStrength：這個地點的風（1 是公園的微風；海邊大一點）。
        /// </summary>
        public static TreeMaterials Create(List<Object> generated, float windStrength = 1f, Vector2? windDirection = null)
        {
            var m = new TreeMaterials();
            m.Atlas = TreeTextures.SharedLeafAtlas();
            m.BarkTexture = TreeTextures.SharedBark();
            Vector2 wind = windDirection ?? DefaultWindDirection;

            m.Leaves = New("TreeLeaves", generated);
            m.Leaves.SetTexture("_BaseMap", m.Atlas);
            m.Leaves.SetFloat("_Mode", 0f);
            m.Leaves.SetFloat("_Cull", (float)CullMode.Off);
            m.Leaves.SetFloat("_AlphaClip", 0.45f);
            m.Leaves.SetFloat("_Translucency", 0.75f);
            m.Leaves.SetFloat("_Wrap", 0.5f);
            m.Leaves.SetFloat("_TurnSharpness", 4f);
            m.Leaves.SetFloat("_AlphaToMask", 1f);
            m.Leaves.SetFloat("_WindStrength", windStrength);
            m.Leaves.SetVector("_WindDirection", new Vector4(wind.x, 0f, wind.y, 0f));
            m.Leaves.SetOverrideTag("RenderType", "TransparentCutout");
            m.Leaves.renderQueue = (int)RenderQueue.AlphaTest;

            m.Bark = New("TreeBark", generated);
            m.Bark.SetTexture("_BaseMap", m.BarkTexture);
            m.Bark.SetFloat("_Mode", 1f);
            m.Bark.SetFloat("_Cull", (float)CullMode.Back);
            m.Bark.SetFloat("_AlphaClip", 0f);
            m.Bark.SetFloat("_Translucency", 0f);
            m.Bark.SetFloat("_Wrap", 0.1f);
            m.Bark.SetFloat("_AlphaToMask", 0f);
            m.Bark.SetFloat("_WindStrength", windStrength);
            m.Bark.SetVector("_WindDirection", new Vector4(wind.x, 0f, wind.y, 0f));
            m.Bark.renderQueue = (int)RenderQueue.Geometry;
            return m;
        }

        static Material New(string name, List<Object> generated)
        {
            Material template = Template;
            Material m;
            if (template != null && template.shader != null && template.shader.name == TreeSpec.ShaderName)
            {
                m = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(TreeSpec.ShaderName);
                if (shader == null)
                {
                    Debug.LogError($"樹：找不到著色器 {TreeSpec.ShaderName}，改用預設材質（樹會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else
                {
                    m = new Material(shader);
                }
            }
            m.name = name;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AmbientBoost", 1f);
            generated?.Add(m);
            return m;
        }
    }
}
