Shader "CautionAnomaly/VillageTerrain25D"
{
    Properties
    {
        _SplatTex ("Splat Map (R=Terre, G=Dalles, B=SousBois, A=PrairieDoree)", 2D) = "black" {}
        _HerbeTex ("Prairie 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _TerreTex ("Terre 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _PaveTex  ("Dalles 512 (4x4 tuiles 128px)", 2D) = "white" {}
        _WorldOrigin ("Origine Monde (X, Y, Larg, Haut)", Vector) = (33, 110, 84, 70)
        _Automne ("Plaques d'herbe doree (0 = prairie unie)", Range(0, 1)) = 0
        _Deforme ("Limites organiques (0 = celles de la splat map)", Range(0, 1.5)) = 1
        _Fleurs ("Densite des bouquets de fleurs", Range(0, 1)) = 0
        _FleurA ("Fleurs 1", Color) = (0.98, 0.96, 0.88, 1)
        _FleurB ("Fleurs 2", Color) = (0.98, 0.78, 0.24, 1)
        _FleurC ("Fleurs 3", Color) = (0.92, 0.45, 0.52, 1)
        _TeinteHerbe ("Teinte Herbe", Color) = (1, 1, 1, 1)
        _TeinteTerre ("Teinte Terre", Color) = (1, 1, 1, 1)
        _TeinteDalles ("Teinte Dalles", Color) = (1, 1, 1, 1)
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
            float _Automne;
            float _Deforme;
            float _Fleurs;
            fixed4 _FleurA, _FleurB, _FleurC;
            fixed4 _TeinteHerbe, _TeinteTerre, _TeinteDalles;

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

            // Deux octaves de decalage : les bords du sol ne suivent plus les cercles et les
            // rectangles de la splat map (l'auteur ne veut pas de formes geometriques).
            float2 ondulation(float2 p, float frequence, float graine)
            {
                return float2(vnoise(p * frequence + graine), vnoise(p * frequence + graine + 31.7)) - 0.5;
            }

            // Bouquets de fleurs dessines au pixel du jeu (16 par case), donc nets apres reduction.
            void Fleurir(float2 gp, inout fixed3 col)
            {
                float2 cellule = floor(gp / 40.0);
                if (hash21(cellule + 5.3) >= _Fleurs) return;
                float2 centre = cellule * 40.0 + 9.0 + floor(float2(hash21(cellule + 1.7), hash21(cellule + 9.1)) * 22.0);
                float choix = hash21(cellule + 13.9);
                fixed3 petale = choix < 0.45 ? _FleurA.rgb : (choix < 0.75 ? _FleurB.rgb : _FleurC.rgb);
                for (int k = 0; k < 5; k++)
                {
                    float2 g = cellule + float2(k * 7.1, k * 3.3);
                    float2 d = gp - (centre + floor((float2(hash21(g), hash21(g + 4.4)) - 0.5) * 17.0));
                    float m = abs(d.x) + abs(d.y);
                    if (m < 0.5) col = fixed3(0.93, 0.66, 0.18);
                    else if (m < 1.5) col = petale;
                    else if (abs(d.x) < 0.5 && abs(d.y + 2.0) < 0.5) col *= 0.72;
                }
            }

            // Cailloux de 2 a 3 pixels avec leur ombre portee.
            void Cailloux(float2 gp, float densite, fixed3 pierre, inout fixed3 col)
            {
                float2 cellule = floor(gp / 14.0);
                if (hash21(cellule + 21.3) >= densite) return;
                float2 d = gp - (cellule * 14.0 + 3.0 + floor(float2(hash21(cellule + 2.9), hash21(cellule + 8.2)) * 7.0));
                float large = hash21(cellule + 40.0) < 0.5 ? 2.0 : 3.0;
                if (d.x >= 0.0 && d.x < large && d.y >= 0.0 && d.y < 2.0) col = d.y > 0.5 ? pierre : pierre * 0.86;
                else if (d.x >= 0.0 && d.x < large && d.y > -1.5 && d.y < -0.5) col *= 0.78;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Aligne l'échantillonnage sur le centre exact de chaque pixel 128 px / unité (zéro jitter Point)
                float2 wp = (floor(i.worldXY * 128.0) + 0.5) / 128.0;

                // Planches 512x512 = 4x4 unités monde à 128 PPU (4x moins de répétition !)
                float2 tileUV = wp * 0.25;
                fixed3 cHerbe = tex2D(_HerbeTex, tileUV).rgb * _TeinteHerbe.rgb;
                fixed3 cTerre = tex2D(_TerreTex, tileUV).rgb * _TeinteTerre.rgb;
                fixed3 cDalles = tex2D(_PaveTex, tileUV).rgb * _TeinteDalles.rgb;

                // Splat map : lue a des endroits legerement deplaces pour des limites organiques.
                float2 gp = floor(i.worldXY * 16.0);
                float2 splatUV = (wp - _WorldOrigin.xy) / _WorldOrigin.zw;
                float2 lent = ondulation(wp, 0.33, 3.1), vif = ondulation(wp, 1.15, 7.7);
                float2 uvChemin = splatUV + (lent * 1.1 + vif * 0.35) * _Deforme / _WorldOrigin.zw;
                float2 uvDalles = splatUV + (lent * 1.7 + vif * 0.7) * _Deforme / _WorldOrigin.zw;
                fixed4 splat = tex2D(_SplatTex, splatUV);
                splat.r = tex2D(_SplatTex, uvChemin).r;
                splat.g = tex2D(_SplatTex, uvDalles).g;
                // Le sous-bois est lu en cinq points ecartes : ses bords en marches et en anneaux s'effacent.
                float2 uvBois = splatUV + (lent * 4.0 + vif * 1.2) * _Deforme / _WorldOrigin.zw;
                float2 pas = 1.3 * _Deforme / _WorldOrigin.zw;
                splat.b = (tex2D(_SplatTex, uvBois).b + tex2D(_SplatTex, uvBois + float2(pas.x, 0)).b
                         + tex2D(_SplatTex, uvBois - float2(pas.x, 0)).b + tex2D(_SplatTex, uvBois + float2(0, pas.y)).b
                         + tex2D(_SplatTex, uvBois - float2(0, pas.y)).b) * 0.2;
                // Splat décalé d'un petit pas vers le haut pour savoir où l'herbe surplombe le bord NORD du chemin (2.5D !)
                fixed4 splatN = tex2D(_SplatTex, uvChemin + float2(0.0, 0.14 / _WorldOrigin.w));

                // Bordures organiques douces façon Moonlighter (zéro bruit/grain haute fréquence !)
                float grosseTouffe = vnoise(wp * 2.2);
                float brinDoux = vnoise(float2(wp.x * 5.5, wp.y * 3.8));
                float bordLisse = grosseTouffe * 0.65 + brinDoux * 0.35;

                // Taches solaires très douces dans la clairière (rendu peint lisse façon Moonlighter)
                float lumSoleil = (vnoise(wp * 0.18) - 0.5) * 0.08 + (vnoise(wp * 0.42 + 17.3) - 0.5) * 0.03;

                // 1. Base prairie veloutée chaleureuse façon Moonlighter
                fixed3 col = cHerbe * (fixed3(1.00, 1.02, 0.98) + lumSoleil);

                // Grandes plaques d'herbe aux bords francs, facon Moonlighter : une herbe plus claire,
                // puis de l'or en son coeur. Une prairie d'une seule teinte se lit comme un fond vide.
                float plaque = vnoise(wp * 0.20 + 41.7) * 0.72 + vnoise(wp * 0.63 + 7.1) * 0.28
                             + (vnoise(wp * 2.6) - 0.5) * 0.07;
                col = lerp(col, cHerbe * fixed3(1.14, 1.07, 0.84), step(0.50, plaque) * _Automne);
                col = lerp(col, cHerbe * fixed3(1.34, 1.10, 0.62), step(0.62, plaque) * _Automne);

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

                if (_Fleurs > 0.0 && foret < 0.5 && splat.r < 0.2 && splat.g < 0.2 && splat.a < 0.2)
                    Fleurir(gp, col);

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
                    // Cailloux surtout le long des bords, quelques-uns au milieu.
                    Cailloux(gp, splat.r < 0.80 ? 0.42 : 0.07, terreBord * 1.12, col);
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
                else if (splat.g > seuilPave - 0.06)
                {
                    // Ombre au pied du dallage : la place se detache de l'herbe.
                    col *= 0.80;
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
