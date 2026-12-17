Shader "CautionAnomaly/VillageTerrain25D"
{
    Properties
    {
        _SplatTex ("Splat Map (R=Terre, G=Pave, B=SousBois, A=PrairieDoree)", 2D) = "black" {}
        _HerbeTex ("Prairie 256 (2x2 tuiles 128px)", 2D) = "white" {}
        _TerreTex ("Terre 256 (2x2 tuiles 128px)", 2D) = "white" {}
        _PaveTex  ("Pave 256 (2x2 tuiles 128px)", 2D) = "white" {}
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

                // UV tuiles : chaque planche fait 256x256 = 2x2 unités à 128 PPU
                float2 tileUV = wp * 0.5;
                fixed3 cHerbe = tex2D(_HerbeTex, tileUV).rgb;
                fixed3 cTerre = tex2D(_TerreTex, tileUV).rgb;
                fixed3 cPave  = tex2D(_PaveTex,  tileUV).rgb;

                // Splat map organique couvrant le village
                float2 splatUV = (wp - _WorldOrigin.xy) / _WorldOrigin.zw;
                fixed4 splat = tex2D(_SplatTex, splatUV);

                // Bruit en clusters pixel-art 4px (32 clusters/unité) pour découpe brins d'herbe nets
                float2 cl4 = floor(wp * 32.0);
                float2 cl2 = floor(wp * 64.0);
                float nBord = hash21(cl4) * 0.68 + hash21(cl2) * 0.32;
                // Accentue des touffes verticales (brins d'herbe nets qui surplombent les chemins, façon Moonlighter & HoH2)
                float brin = hash21(float2(floor(wp.x * 24.0), floor(wp.y * 12.0)));
                // Variation lumineuse douce à grande échelle pour casser toute répétition de la prairie
                float dapple = (sin(wp.x * 0.27 + wp.y * 0.19) * 0.5 + cos(wp.x * 0.16 - wp.y * 0.31) * 0.5) * 0.05;

                // 1. Base prairie lumineuse chaleureuse façon Moonlighter + blé doré (A) + sous-bois moussu profond (B)
                fixed3 col = cHerbe * (fixed3(1.03, 1.07, 0.92) + dapple);

                // Herbe dorée / blé chaud (style Moonlighter img 2 & 6)
                float seuilBle = 0.42 + (nBord - 0.5) * 0.26 + (brin - 0.5) * 0.10;
                if (splat.a > seuilBle)
                {
                    fixed3 cBle = cHerbe * fixed3(1.48, 1.30, 0.58);
                    float bordBle = smoothstep(seuilBle, seuilBle + 0.10, splat.a);
                    col = lerp(cBle * 0.80, cBle, bordBle);
                }

                // Sous-bois moussu plus profond et contrasté sous la forêt dense (style Heroes of Hammerwatch II)
                float foret = smoothstep(0.14, 0.82, splat.b + (nBord - 0.5) * 0.18);
                col = lerp(col, cHerbe * fixed3(0.56, 0.68, 0.52), foret * 0.78);

                // 2. Chemins de terre courbes organiques (canal R) — bordure brins d'herbe en escalier pixel art, ZÉRO bloc carré !
                float seuilTerre = 0.46 + (nBord - 0.5) * 0.24 + (brin - 0.5) * 0.14;
                if (splat.r > seuilTerre)
                {
                    // Assombrissement naturel le long du talus terre/herbe + cœur sablonneux lumineux
                    float edgeAO = smoothstep(seuilTerre, seuilTerre + 0.14, splat.r);
                    fixed3 terreRiche = cTerre * fixed3(1.04, 0.94, 0.80);
                    col = lerp(terreRiche * 0.72, terreRiche, edgeAO);
                }
                else if (splat.r > seuilTerre - 0.06)
                {
                    // Liseré d'herbe ombrée au surplomb du chemin (relief 2.5D)
                    col *= 0.80;
                }

                // 3. Dalles de pierre chaudes de la place (canal G) — cassées organiquement en pierres éparses sur les bords
                float2 clPierre = floor(wp * 6.0); // dalles irrégulières sur le pourtour de la place
                float nPierre = hash21(clPierre) * 0.75 + hash21(cl4) * 0.25;
                float seuilPave = 0.48 + (nPierre - 0.5) * 0.38;
                if (splat.g > seuilPave)
                {
                    float edgeP = smoothstep(seuilPave, seuilPave + 0.08, splat.g);
                    col = lerp(cPave * 0.78, cPave * fixed3(1.04, 1.00, 0.92), edgeP);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
