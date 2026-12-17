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

                // Clusters pixel art nets : touffes de brins d'herbe denses façon Moonlighter & HoH2
                float2 cl4 = floor(wp * 32.0);
                float2 cl2 = floor(wp * 64.0);
                float nBord = hash21(cl4) * 0.65 + hash21(cl2) * 0.35;
                // Touffes verticales marquées (brins d'herbe qui mordent sur le chemin en dents irrégulières)
                float brin = hash21(float2(floor(wp.x * 20.0), floor(wp.y * 8.0)));
                float grosseTouffe = vnoise(floor(wp * 16.0) * 0.22);

                // Taches douces de lumière solaire dans la clairière (casse toute uniformité)
                float lumSoleil = (vnoise(wp * 0.22) - 0.5) * 0.14 + (vnoise(wp * 0.55 + 17.3) - 0.5) * 0.07;

                // 1. Base prairie lumineuse chaleureuse façon Moonlighter
                fixed3 col = cHerbe * (fixed3(1.03, 1.07, 0.90) + lumSoleil);

                // Base sol chaude sous les massifs de blé doré 2.5D (canal A)
                float seuilBle = 0.38 + (nBord - 0.5) * 0.22 + (grosseTouffe - 0.5) * 0.16;
                if (splat.a > seuilBle)
                {
                    fixed3 cBle = cHerbe * fixed3(1.42, 1.24, 0.54);
                    float bBle = smoothstep(seuilBle, seuilBle + 0.14, splat.a);
                    col = lerp(cBle * 0.78, cBle, bBle);
                }

                // Sous-bois moussu riche & humide sous la forêt dense (style Heroes of Hammerwatch II)
                float foret = smoothstep(0.12, 0.78, splat.b + (grosseTouffe - 0.5) * 0.22);
                float humus = vnoise(floor(wp * 32.0) * 0.12);
                fixed3 cSousBois = lerp(cHerbe * fixed3(0.50, 0.62, 0.44), cTerre * fixed3(0.46, 0.44, 0.34), humus * 0.38);
                col = lerp(col, cSousBois, foret * 0.86);

                // 2. Chemins de terre courbes organiques (canal R) avec bordures en grosses touffes d'herbe + usure centrale
                float seuilTerre = 0.44 + (grosseTouffe - 0.5) * 0.22 + (brin - 0.5) * 0.14 + (nBord - 0.5) * 0.10;
                if (splat.r > seuilTerre)
                {
                    // Terre plus riche/foncée sur les bords du chemin, plus claire/tassée au centre du passage !
                    float edgeAO = smoothstep(seuilTerre, seuilTerre + 0.15, splat.r);
                    float centreUse = smoothstep(0.76, 0.96, splat.r);
                    fixed3 terreBord = cTerre * fixed3(0.74, 0.65, 0.54);
                    fixed3 terreBase = cTerre * (fixed3(1.02, 0.92, 0.78) + lumSoleil * 0.6);
                    fixed3 terreUse  = cTerre * fixed3(1.14, 1.05, 0.88);
                    col = lerp(terreBord, terreBase, edgeAO);
                    col = lerp(col, terreUse, centreUse * 0.42);
                    // Ombre portée par le surplomb d'herbe au bord NORD du chemin (relief 2.5D immédiat !)
                    if (splatN.r < seuilTerre)
                        col *= 0.82;
                }
                else if (splat.r > seuilTerre - 0.065)
                {
                    // Touffe d'herbe ombrée juste au surplomb du talus
                    col *= 0.78;
                }

                // 3. Grandes dalles de pierre usées de la place & parvis (canal G) — bords cassés en pierres éparses
                float2 clDalle = floor(wp * 3.5); // grosses dalles de ~36px sur la lisière de la place
                float nDalle = hash21(clDalle) * 0.72 + hash21(floor(wp * 8.0)) * 0.28;
                float seuilPave = 0.46 + (nDalle - 0.5) * 0.42;
                if (splat.g > seuilPave)
                {
                    float edgeP = smoothstep(seuilPave, seuilPave + 0.08, splat.g);
                    // Légère variation pierre chaude / pierre froide d'une zone à l'autre
                    fixed3 tintP = lerp(fixed3(0.98, 0.95, 0.90), fixed3(1.06, 1.02, 0.92), vnoise(wp * 0.6));
                    col = lerp(cDalles * 0.74, cDalles * tintP, edgeP);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
