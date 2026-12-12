Shader "Hidden/nur_ieren/Adjusteur"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }

    // URP 用（Blitter 経由で _BlitTexture を読む）
    // PackageRequirements により、URP パッケージの無いプロジェクトでは
    // この SubShader がコンパイル対象から外れる（include 解決エラー回避）
    SubShader
    {
        PackageRequirements
        {
            "com.unity.render-pipelines.universal": "17.0"
        }
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "AdjusteurURP"
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Method;        // 0:HSV 1:OKLCH
            float _Mode;          // 0:Combined 1:Hue 2:Saturation 3:Value
            float _Curve;         // 彩度カーブ 1-(1-c)^k (頭打ちしない)
            float _Floor;         // これ以下の低彩度は灰色へフェード
            float _Blur;          // 色だけのぼかし半径(px)
            float _ValueFlatten;
            float _FlatValue;
            float4 _AdjusteurTexelSize;
            CBUFFER_END

            static const float CHROMA_MAX = 0.32;   // OKLab彩度の正規化用
            static const float TWO_PI = 6.2831853;

            // ---------- 色空間ユーティリティ ----------
            float3 toLinear(float3 c)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return GammaToLinearSpace(c);
                #else
                return c;
                #endif
            }
            float3 toScreen(float3 lin)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return LinearToGammaSpace(lin);
                #else
                return lin;
                #endif
            }

            float3 rgb2hsv(float3 c)
            {
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                float e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }
            float3 hsv2rgb(float3 c)
            {
                float4 K = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
                float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
                return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
            }

            // OKLab (Björn Ottosson) : linear sRGB <-> OKLab
            float3 linearToOklab(float3 c)
            {
                float l = 0.4122214708 * c.r + 0.5363325363 * c.g + 0.0514459929 * c.b;
                float m = 0.2119034982 * c.r + 0.6806995451 * c.g + 0.1073969566 * c.b;
                float s = 0.0883024619 * c.r + 0.2817188376 * c.g + 0.6299787005 * c.b;
                l = pow(max(l, 1e-6), 1.0 / 3.0);
                m = pow(max(m, 1e-6), 1.0 / 3.0);
                s = pow(max(s, 1e-6), 1.0 / 3.0);
                return float3(
                    0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                    1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                    0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
            }
            float3 oklabToLinear(float3 c)
            {
                float l_ = c.x + 0.3963377774 * c.y + 0.2158037573 * c.z;
                float m_ = c.x - 0.1055613458 * c.y - 0.0638541728 * c.z;
                float s_ = c.x - 0.0894841775 * c.y - 1.2914855480 * c.z;
                float l = l_ * l_ * l_;
                float m = m_ * m_ * m_;
                float s = s_ * s_ * s_;
                return float3(
                     4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                    -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
            }

            // 明度Lを保ったまま、sRGBに収まる最大の彩度までスケールを戻す(ガマットマッピング)
            float3 gamutMap(float L, float2 ab)
            {
                float lo = 0.0, hi = 1.0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float mid = (lo + hi) * 0.5;
                    float3 r = oklabToLinear(float3(L, ab * mid));
                    bool ok = all(r >= -0.001) && all(r <= 1.001);
                    lo = ok ? mid : lo;
                    hi = ok ? hi : mid;
                }
                return saturate(oklabToLinear(float3(L, ab * lo)));
            }

            // 知覚的な明るさLの灰色(リニア値)
            float3 grayLin(float L)
            {
                L = saturate(L);
                return (_Method < 0.5) ? toLinear(float3(L, L, L)) : float3(L * L * L, L * L * L, L * L * L);
            }

            // ---------- サンプル: 明度 + 色ベクトル(角度=色相, 長さ=彩度) ----------
            struct Samp { float L; float2 cv; };

            Samp evalAt(float2 uv)
            {
                float3 lin = saturate(toLinear(SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb));
                Samp o;
                if (_Method < 0.5)
                {
                    float3 hsv = rgb2hsv(saturate(LinearToGammaSpace(lin)));
                    float a = hsv.x * TWO_PI;
                    o.L = hsv.z;
                    o.cv = hsv.y * float2(cos(a), sin(a));
                }
                else
                {
                    float3 lab = linearToOklab(lin);
                    o.L = lab.x;
                    o.cv = lab.yz / CHROMA_MAX;
                }
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float alpha = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).a;
                Samp c0 = evalAt(uv);
                float2 cv = c0.cv;

                // B. 色ベクトルだけを、明度の段差(輪郭)を避けながらぼかす
                if (_Blur > 0.01 && _Mode < 2.5)
                {
                    float2 px = _AdjusteurTexelSize.xy * _Blur * 0.5;
                    float2 acc = 0;
                    float wsum = 0;
                    [unroll] for (int y = -2; y <= 2; y++)
                    {
                        [unroll] for (int x = -2; x <= 2; x++)
                        {
                            Samp s = evalAt(uv + float2(x, y) * px);
                            float dl = s.L - c0.L;
                            float w = exp(-(x * x + y * y) * 0.35) * exp(-dl * dl * 35.0);
                            acc += s.cv * w;
                            wsum += w;
                        }
                    }
                    cv = acc / max(wsum, 1e-5);
                }

                float c = length(cv);
                float2 dir = (c > 1e-5) ? cv / c : float2(1, 0);

                // A. 頭打ちしない彩度カーブ + 低彩度ノイズフロア
                float floorV = max(_Floor, 1e-4);
                float cb = 1.0 - pow(1.0 - saturate(c), _Curve);
                cb *= smoothstep(0.0, floorV, c);

                float L = lerp(c0.L, _FlatValue, _ValueFlatten);
                float3 lin;

                if (_Mode < 0.5)            // Combined
                {
                    if (_Method < 0.5)
                    {
                        float h = frac(atan2(dir.y, dir.x) / TWO_PI + 1.0);
                        lin = toLinear(hsv2rgb(float3(h, cb, L)));
                    }
                    else lin = gamutMap(L, dir * cb * CHROMA_MAX);
                }
                else if (_Mode < 1.5)       // Hue only
                {
                    float mask = smoothstep(_Floor, _Floor + 0.08, c);
                    float3 col;
                    if (_Method < 0.5)
                    {
                        float h = frac(atan2(dir.y, dir.x) / TWO_PI + 1.0);
                        col = toLinear(hsv2rgb(float3(h, 1, 1)));
                    }
                    else col = gamutMap(_FlatValue, dir * 0.7 * CHROMA_MAX);
                    lin = lerp(grayLin(_FlatValue), col, mask);
                }
                else if (_Mode < 2.5) lin = grayLin(cb);     // Saturation
                else lin = grayLin(c0.L);                    // Value

                return half4(toScreen(lin), alpha);
            }
            ENDHLSL
        }
    }

    // Built-in Render Pipeline 用
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _Method;        // 0:HSV 1:OKLCH
            float _Mode;          // 0:Combined 1:Hue 2:Saturation 3:Value
            float _Curve;         // 彩度カーブ 1-(1-c)^k (頭打ちしない)
            float _Floor;         // これ以下の低彩度は灰色へフェード
            float _Blur;          // 色だけのぼかし半径(px)
            float _ValueFlatten;
            float _FlatValue;

            static const float CHROMA_MAX = 0.32;   // OKLab彩度の正規化用
            static const float TWO_PI = 6.2831853;

            // ---------- 色空間ユーティリティ ----------
            float3 toLinear(float3 c)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return GammaToLinearSpace(c);
                #else
                return c;
                #endif
            }
            float3 toScreen(float3 lin)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                return LinearToGammaSpace(lin);
                #else
                return lin;
                #endif
            }

            float3 rgb2hsv(float3 c)
            {
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                float e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }
            float3 hsv2rgb(float3 c)
            {
                float4 K = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
                float3 p = abs(frac(c.xxx + K.xyz) * 6.0 - K.www);
                return c.z * lerp(K.xxx, saturate(p - K.xxx), c.y);
            }

            // OKLab (Björn Ottosson) : linear sRGB <-> OKLab
            float3 linearToOklab(float3 c)
            {
                float l = 0.4122214708 * c.r + 0.5363325363 * c.g + 0.0514459929 * c.b;
                float m = 0.2119034982 * c.r + 0.6806995451 * c.g + 0.1073969566 * c.b;
                float s = 0.0883024619 * c.r + 0.2817188376 * c.g + 0.6299787005 * c.b;
                l = pow(max(l, 1e-6), 1.0 / 3.0);
                m = pow(max(m, 1e-6), 1.0 / 3.0);
                s = pow(max(s, 1e-6), 1.0 / 3.0);
                return float3(
                    0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                    1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                    0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
            }
            float3 oklabToLinear(float3 c)
            {
                float l_ = c.x + 0.3963377774 * c.y + 0.2158037573 * c.z;
                float m_ = c.x - 0.1055613458 * c.y - 0.0638541728 * c.z;
                float s_ = c.x - 0.0894841775 * c.y - 1.2914855480 * c.z;
                float l = l_ * l_ * l_;
                float m = m_ * m_ * m_;
                float s = s_ * s_ * s_;
                return float3(
                     4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                    -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
            }

            // 明度Lを保ったまま、sRGBに収まる最大の彩度までスケールを戻す(ガマットマッピング)
            float3 gamutMap(float L, float2 ab)
            {
                float lo = 0.0, hi = 1.0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float mid = (lo + hi) * 0.5;
                    float3 r = oklabToLinear(float3(L, ab * mid));
                    bool ok = all(r >= -0.001) && all(r <= 1.001);
                    lo = ok ? mid : lo;
                    hi = ok ? hi : mid;
                }
                return saturate(oklabToLinear(float3(L, ab * lo)));
            }

            // 知覚的な明るさLの灰色(リニア値)
            float3 grayLin(float L)
            {
                L = saturate(L);
                return (_Method < 0.5) ? toLinear(float3(L, L, L)) : float3(L * L * L, L * L * L, L * L * L);
            }

            // ---------- サンプル: 明度 + 色ベクトル(角度=色相, 長さ=彩度) ----------
            struct Samp { float L; float2 cv; };

            Samp evalAt(float2 uv)
            {
                float3 lin = saturate(toLinear(tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb));
                Samp o;
                if (_Method < 0.5)
                {
                    float3 hsv = rgb2hsv(saturate(LinearToGammaSpace(lin)));
                    float a = hsv.x * TWO_PI;
                    o.L = hsv.z;
                    o.cv = hsv.y * float2(cos(a), sin(a));
                }
                else
                {
                    float3 lab = linearToOklab(lin);
                    o.L = lab.x;
                    o.cv = lab.yz / CHROMA_MAX;
                }
                return o;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float alpha = tex2D(_MainTex, i.uv).a;
                Samp c0 = evalAt(i.uv);
                float2 cv = c0.cv;

                // B. 色ベクトルだけを、明度の段差(輪郭)を避けながらぼかす
                if (_Blur > 0.01 && _Mode < 2.5)
                {
                    float2 px = _MainTex_TexelSize.xy * _Blur * 0.5;
                    float2 acc = 0;
                    float wsum = 0;
                    [unroll] for (int y = -2; y <= 2; y++)
                    {
                        [unroll] for (int x = -2; x <= 2; x++)
                        {
                            Samp s = evalAt(i.uv + float2(x, y) * px);
                            float dl = s.L - c0.L;
                            float w = exp(-(x * x + y * y) * 0.35) * exp(-dl * dl * 35.0);
                            acc += s.cv * w;
                            wsum += w;
                        }
                    }
                    cv = acc / max(wsum, 1e-5);
                }

                float c = length(cv);
                float2 dir = (c > 1e-5) ? cv / c : float2(1, 0);

                // A. 頭打ちしない彩度カーブ + 低彩度ノイズフロア
                float floorV = max(_Floor, 1e-4);
                float cb = 1.0 - pow(1.0 - saturate(c), _Curve);
                cb *= smoothstep(0.0, floorV, c);

                float L = lerp(c0.L, _FlatValue, _ValueFlatten);
                float3 lin;

                if (_Mode < 0.5)            // Combined
                {
                    if (_Method < 0.5)
                    {
                        float h = frac(atan2(dir.y, dir.x) / TWO_PI + 1.0);
                        lin = toLinear(hsv2rgb(float3(h, cb, L)));
                    }
                    else lin = gamutMap(L, dir * cb * CHROMA_MAX);
                }
                else if (_Mode < 1.5)       // Hue only
                {
                    float mask = smoothstep(_Floor, _Floor + 0.08, c);
                    float3 col;
                    if (_Method < 0.5)
                    {
                        float h = frac(atan2(dir.y, dir.x) / TWO_PI + 1.0);
                        col = toLinear(hsv2rgb(float3(h, 1, 1)));
                    }
                    else col = gamutMap(_FlatValue, dir * 0.7 * CHROMA_MAX);
                    lin = lerp(grayLin(_FlatValue), col, mask);
                }
                else if (_Mode < 2.5) lin = grayLin(cb);     // Saturation
                else lin = grayLin(c0.L);                    // Value

                return fixed4(toScreen(lin), alpha);
            }
            ENDCG
        }
    }
}
