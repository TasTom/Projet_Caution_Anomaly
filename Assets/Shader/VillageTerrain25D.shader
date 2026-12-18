Shader "CautionAnomaly/VillageTerrain25D"
{
    Properties
    {
        _SplatTex ("Splat Map (R=Terre, G=Dalles, B=SousBois, A=PrairieDoree)", 2D) = "black" {}
        _HerbeTex ("Prairie 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _TerreTex ("Terre 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _PaveTex  ("Dalles 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _WorldOrigin ("Origine Monde (X, Y, Larg, Haut)", Vector) = (33, 110, 84, 70)
    }

    SubShader
    {
        Tags { "Queue"="Background+10" "RenderType"="Opaque" }
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _SplatTex;
            sampler2D _HerbeTex;
            sampler2D _TerreTex;
            sampler2D _PaveTex;
            float4 _WorldOrigin;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXY : TEXCOORD1;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Bruit de valeur doux bi-linéaire pour variations organiques à grande échelle (zéro répétition)
            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                o.worldXY = wp.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Aligne l'échantillonnage sur le centre exact de chaque pixel 128 px / unité (zéro jitter Point)
                float2 wp = (floor(i.worldXY * 128.0) + 0.5) / 128.0;

                // Planches 512x512 = 4x4 unités monde à 128 PPU (4x moins de répétition !)
                float2 tileUV = wp * 0.25;
                fixed3 cHerbe = tex2D(_HerbeTex, tileUV).rgb;
                fixed3 cTerre = tex2D(_TerreTex, tileUV).rgb;
                fixed3 cDalles = tex2D(_PaveTex, tileUV).rgb;

                // Splat map organique couvrant le village
                float2 splatUV = (wp - _WorldOrigin.xy) / _WorldOrigin.zw;
                fixed4 splat = tex2D(_SplatTex, splatUV);
                // Splat décalé d'un petit pas vers le haut pour savoir où l'herbe surplombe le bord NORD du chemin (2.5D !)
                fixed4 splatN = tex2D(_SplatTex, splatUV + float2(0.0, 0.14 / _WorldOrigin.w));

                // Bordures organiques douces façon Moonlighter (zéro bruit/grain haute fréquence !)
                float grosseTouffe = vnoise(wp * 2.2);
                float brinDoux = vnoise(float2(wp.x * 5.5, wp.y * 3.8));
                float bordLisse = grosseTouffe * 0.65 + brinDoux * 0.35;

                // Taches solaires très douces dans la clairière (rendu peint lisse façon Moonlighter)
                float lumSoleil = (vnoise(wp * 0.18) - 0.5) * 0.08 + (vnoise(wp * 0.42 + 17.3) - 0.5) * 0.03;

                // 1. Base prairie veloutée chaleureuse façon Moonlighter
                fixed3 col = cHerbe * (fixed3(1.00, 1.02, 0.98) + lumSoleil);

                // Base sol doré lisse sous les massifs de blé 2.5D (canal A)
                float seuilBle = 0.40 + (bordLisse - 0.5) * 0.16;
                if (splat.a > seuilBle)
                {
                    fixed3 cBle = cHerbe * fixed3(1.36, 1.18, 0.58);
                    float bBle = smoothstep(seuilBle, seuilBle + 0.16, splat.a);
                    col = lerp(cBle * 0.86, cBle, bBle);
                }

                // Sous-bois moussu lisse & profond sous la forêt dense (zéro grain)
                float foret = smoothstep(0.14, 0.80, splat.b + (grosseTouffe - 0.5) * 0.14);
                fixed3 cSousBois = cHerbe * fixed3(0.62, 0.72, 0.56);
                col = lerp(col, cSousBois, foret * 0.84);

                // 2. Chemins sable-crème lisses (canal R) avec bordures festonnées propres façon Moonlighter
                float seuilTerre = 0.44 + (bordLisse - 0.5) * 0.18;
                if (splat.r > seuilTerre)
                {
                    float edgeAO = smoothstep(seuilTerre, seuilTerre + 0.14, splat.r);
                    float centreUse = smoothstep(0.76, 0.96, splat.r);
                    fixed3 terreBord = cTerre * fixed3(0.86, 0.82, 0.74);
                    fixed3 terreBase = cTerre * (fixed3(1.00, 0.99, 0.96) + lumSoleil * 0.35);
                    fixed3 terreUse  = cTerre * fixed3(1.06, 1.04, 0.99);
                    col = lerp(terreBord, terreBase, edgeAO);
                    col = lerp(col, terreUse, centreUse * 0.35);
                    // Ombre douce sous le rebord nord de la pelouse (relief 2.5D propre)
                    if (splatN.r < seuilTerre)
                        col *= 0.88;
                }
                else if (splat.r > seuilTerre - 0.055)
                {
                    // Léger liseré ombré sur le rebord de l'herbe
                    col *= 0.86;
                }

                // 3. Grandes dalles lisses de la place & parvis (canal G) — bords en dalles nettes
                float2 clDalle = floor(wp * 2.8);
                float nDalle = hash21(clDalle) * 0.75 + vnoise(wp * 3.5) * 0.25;
                float seuilPave = 0.46 + (nDalle - 0.5) * 0.34;
                if (splat.g > seuilPave)
                {
                    float edgeP = smoothstep(seuilPave, seuilPave + 0.08, splat.g);
                    fixed3 tintP = lerp(fixed3(0.98, 0.97, 0.94), fixed3(1.03, 1.01, 0.96), vnoise(wp * 0.45));
                    col = lerp(cDalles * 0.84, cDalles * tintP, edgeP);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
