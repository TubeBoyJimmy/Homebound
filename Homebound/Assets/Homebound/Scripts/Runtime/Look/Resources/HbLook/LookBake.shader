// 《Homebound》她的造型（第八批 W4-C）：烘色用的著色器。只在載入、換色的時候用 Graphics.Blit 跑一次，遊戲每一幀不會用到它。
// 把一張貼圖的每個像素換色（OKLab 裡算，公式和 Scripts/Runtime/Look/LookTransform.cs 一樣），alpha 照舊。
// - 原本的貼圖是 sRGB：取樣出來是線性；寫到 sRGB 的 RenderTexture 時自動轉回去，存的格式和原本一樣。
// - _HbSrcFactor：先乘上材質的亮部色（_Color），烘進貼圖；_HbOutDivide：有表情綁著 _Color 時，烘完再除回去（平常是 1）。
// - 不改專案的 MToon 著色器（Shaders/MToon10Fade），也不在 Rendering/ 底下。
Shader "Hidden/Homebound/LookBake"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _HbRef;       // 原本主要的顏色（OKLab）；w：保護沒有顏色的細節的程度（0–1）
            float4 _HbTarget;    // 目標（OKLab）
            float4 _HbXform;     // cos、sin（色相轉的角度）、色偏的倍率、明暗的倍率
            float4 _HbRange;     // 明度下限、上限、緩收的比例、線性的上限
            float4 _HbMix;       // 程度（0–1）、明度最多到哪裡、明暗倍率只用在多少以內（OKLab L）、原本有沒有顏色（0–1）
            float4 _HbSrcFactor; // 先乘上的顏色（線性）
            float4 _HbOutDivide; // 烘完除回去的顏色（線性；平常是 1）

            float3 LinearToOklab(float3 c)
            {
                float l = 0.4122214708 * c.r + 0.5363325363 * c.g + 0.0514459929 * c.b;
                float m = 0.2119034982 * c.r + 0.6806995451 * c.g + 0.1073969566 * c.b;
                float s = 0.0883024619 * c.r + 0.2817188376 * c.g + 0.6299787005 * c.b;
                float l_ = pow(max(l, 0.0), 1.0 / 3.0);
                float m_ = pow(max(m, 0.0), 1.0 / 3.0);
                float s_ = pow(max(s, 0.0), 1.0 / 3.0);
                return float3(
                    0.2104542553 * l_ + 0.7936177850 * m_ - 0.0040720468 * s_,
                    1.9779984951 * l_ - 2.4285922050 * m_ + 0.4505937099 * s_,
                    0.0259040371 * l_ + 0.7827717662 * m_ - 0.8086757660 * s_);
            }

            float3 OklabToLinear(float3 lab)
            {
                float l_ = lab.x + 0.3963377774 * lab.y + 0.2158037573 * lab.z;
                float m_ = lab.x - 0.1055613458 * lab.y - 0.0638541728 * lab.z;
                float s_ = lab.x - 0.0894841775 * lab.y - 1.2914855480 * lab.z;
                float l = l_ * l_ * l_;
                float m = m_ * m_ * m_;
                float s = s_ * s_ * s_;
                return float3(
                    4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                    -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
            }

            bool InBox(float3 c, float maxv)
            {
                return all(c >= -1e-4) && all(c <= maxv + 1e-4);
            }

            // 收進線性 0–maxv：明度先限制，再保持明度和色相、往內收彩度（二分法 12 次）
            float3 GamutMap(float3 lab, float maxv)
            {
                float lmax = pow(max(maxv, 1e-6), 1.0 / 3.0);
                lab.x = clamp(lab.x, 0.0, lmax);
                if (InBox(OklabToLinear(lab), maxv)) return lab;
                float lo = 0.0;
                float hi = 1.0;
                [unroll]
                for (int i = 0; i < 12; i++)
                {
                    float mid = (lo + hi) * 0.5;
                    bool ok = InBox(OklabToLinear(float3(lab.x, lab.yz * mid)), maxv);
                    lo = ok ? mid : lo;
                    hi = ok ? hi : mid;
                }
                return float3(lab.x, lab.yz * lo);
            }

            float SoftSide(float x, float room, float knee)
            {
                if (room <= 1e-4) return 0.0;
                float k = knee * room;
                if (x <= k) return x;
                float rest = room - k;
                return k + rest * (1.0 - exp(-(x - k) / rest));
            }

            // 明度的偏差：一定範圍以內乘上明暗的倍率（陰影的筆觸），超過的部分照原樣（設計上本來就不同的顏色）
            float Scaled(float u)
            {
                float a = abs(u);
                float range = _HbMix.z;
                float s = a <= range ? a * _HbXform.w : range * _HbXform.w + (a - range);
                return u < 0.0 ? -s : s;
            }

            float3 HbLookApply(float3 c)
            {
                float u = Scaled(c.x - _HbRef.x);
                float l = _HbTarget.x + (u >= 0.0
                    ? SoftSide(u, _HbRange.y - _HbTarget.x, _HbRange.z)
                    : -SoftSide(-u, _HbTarget.x - _HbRange.x, _HbRange.z));
                float gIn = saturate(c.x / max(_HbRef.x, 1e-3));
                float gOut = saturate(l / max(_HbTarget.x, 1e-3));
                // 原本幾乎沒有顏色：直接給目標的顏色（照明度的比例），細微的色偏照原樣；
                // 比這個明度應該有的彩度少很多的像素（白色的滾邊、黑色的扣子）少給一點
                float expected = length(_HbRef.yz) * gIn;
                float keep = lerp(1.0, saturate(length(c.yz) / max(expected, 1e-4)), _HbRef.w);
                float2 neutralAb = keep * (_HbTarget.yz * gOut + (c.yz - _HbRef.yz * gIn));
                // 原本有顏色：沿著主要顏色的那一份換成目標，其餘的轉同樣的角度（沒有顏色的像素還是沒有顏色）
                float cd2 = max(dot(_HbRef.yz, _HbRef.yz), 1e-6);
                float along = dot(c.yz, _HbRef.yz) / cd2;
                float2 q = c.yz - along * _HbRef.yz;
                along = clamp(along, -1.0, 1.5);
                float2 rot = float2(_HbXform.x * q.x - _HbXform.y * q.y, _HbXform.y * q.x + _HbXform.x * q.y);
                float2 chromaticAb = _HbTarget.yz * along + rot * _HbXform.z;
                float3 o = float3(l, lerp(neutralAb, chromaticAb, _HbMix.w));
                o = lerp(c, o, _HbMix.x);
                o.x = min(o.x, _HbMix.y);
                return GamutMap(o, _HbRange.w);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float4 src = tex2Dlod(_MainTex, float4(i.uv, 0.0, 0.0));
                float3 c = max(src.rgb * _HbSrcFactor.rgb, 0.0);
                float3 rgb = OklabToLinear(HbLookApply(LinearToOklab(c)));
                rgb = clamp(rgb, 0.0, _HbRange.w);
                rgb = saturate(rgb / max(_HbOutDivide.rgb, 1e-4));
                return float4(rgb, src.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
