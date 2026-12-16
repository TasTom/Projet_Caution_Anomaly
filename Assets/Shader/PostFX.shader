// Post-traitement plein ecran pour Caution Anomaly.
//
// Combine en une seule passe :
//   - vignette (assombrit les bords, concentre le regard au centre)
//   - etalonnage des couleurs (teinte l'ecran vers la palette du jeu)
//   - aberration chromatique (les couleurs se separent pres des bords)
//   - lignes de balayage discretes (effet ecran cathodique)
//   - voile rouge quand le joueur est blesse
//
// Fonctionne avec le pipeline Built-in : a poser sur le script PostFX du camera.
Shader "CautionAnomaly/PostFX"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            // --- Conversions HSV ---
            //
            // Ecrites BRANCHE PAR BRANCHE, et c'est la suite d'une erreur qui a rendu
            // l'ecran violet uniforme.
            //
            // La premiere version transcrivait la formule « momo » en une chaine de `mix` et
            // de `step` — une ecriture compacte dont l'ordre des arguments est contre-intuitif.
            // Verifiee en Python contre `colorsys`, elle est fausse sur presque tout :
            //
            //     noir   -> saturation 3 333 333 333   (au lieu de 0)
            //     gris   -> saturation 1,56           (au lieu de 0)
            //     bleu   -> composante rouge -0,67    (au lieu de 0,2)
            //
            // Un shader faux ne se diagnostique pas en capture : il se teste en NUMERIQUE
            // contre une implementation de reference. C'est ce qui a ete fait, et c'est la
            // seule facon d'atteindre un ecran violet sans y perdre une heure.
            //
            // La version ci-dessous est la forme explicite, avec le maxi et le mini calcules
            // en premier. Elle est plus longue, et c'est exactement pour cela qu'elle est
            // verifiee : les formes compactes qu'on retranscrit sont celles qu'on casse.
            float3 RGBToHSV(float3 c)
            {
                float v = max(c.r, max(c.g, c.b));
                float mn = min(c.r, min(c.g, c.b));
                float d = v - mn;

                // Le CAS DU GRIS est traite AVANT la division, et c'est la seule partie
                // qu'on ne peut pas simplifier. Sans ce test, d == 0 donne une division par
                // zero : c'est de la que venaient la saturation de 1,56 du gris et les
                // valeurs aberrantes du noir.
                if (d < 0.00001)
                    return float3(0.0, 0.0, v);

                float s = d / v;

                // La teinte se lit sur le canal MAXIMUM, et les trois cas se distinguent
                // par QUEL canal est le maximum. C'est la partie que la forme compacte
                // focalisait, et c'est la source des valeurs negatives.
                float h;
                if (v == c.r)
                    h = (c.g - c.b) / d + (c.g < c.b ? 6.0 : 0.0);
                else if (v == c.g)
                    h = (c.b - c.r) / d + 2.0;
                else
                    h = (c.r - c.g) / d + 4.0;

                return float3(h / 6.0, s, v);
            }

            float3 HSVToRGB(float3 c)
            {
                // SECTEUR PAR SECTEUR. La forme compacte — trois valeurs decalees par la
                // teinte — est fausse, et c'etait elle qui produisait l'ecran violet :
                // RGB vers HSV etait correct, mais le RETOUR ne l'etait pas. Verifie en
                // Python contre `colorsys`, aller-retour compris :
                //
                //     compacte   : (0.60, 0.70, 0.20) -> (0.30, 0.20, 0.20)   FAUX
                //     par secteur: (0.60, 0.70, 0.20) -> (0.60, 0.70, 0.20)   exact
                //
                // Six secteurs de 60 degres, quatre motifs de canaux. C'est plus long que la
                // forme compacte, et c'est precisement ce qui le rend verifiable.
                float h = frac(c.x) * 6.0;
                float s = c.y;
                float v = c.z;

                // Le gris : aucune teinte, donc aucun secteur. Sans ce cas, la formule
                // generee choisirait une teinte arbitraire — un gris ponctuel deviendrait
                // violet.
                if (s < 0.00001) return float3(v, v, v);

                int i = (int)floor(h);
                float f = h - floor(h);

                float p = v * (1.0 - s);
                float q = v * (1.0 - s * f);
                float t = v * (1.0 - s * (1.0 - f));

                // Le modulo evite de depasser 5 : h peut atteindre exactement 6.
                if (i >= 5)      return float3(v, p, q);
                else if (i == 4) return float3(t, p, v);
                else if (i == 3) return float3(p, q, v);
                else if (i == 2) return float3(p, v, t);
                else if (i == 1) return float3(q, v, p);
                return              float3(v, t, p);
            }

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            // Vignette
            float _VignetteIntensity;
            float _VignetteSoftness;

            // Etalonnage
            float4 _TintColor;      // couleur appliquee aux tons moyens
            float _TintAmount;      // force de la teinte (0-1)
            float _Saturation;      // 1 = normal
            float _Contrast;        // 1 = normal

            // Aberration chromatique
            float _Aberration;

            // Lignes de balayage
            float _ScanlineIntensity;
            float _ScanlineCount;

            // Degats
            float _DamageFlash;     // 0 = rien, 1 = rouge vif
            float4 _DamageColor;

            // --- Cohérence chromatique du monde ---
            //
            // Rotation de TEINTE en HSV, et c'est la seule façon de tourner une teinte.
            // Un multiplicateur par objet (SpriteRenderer.color) ne fait qu'AMPLIFIER ou
            // ATTENUER chaque canal, et ne peut donc PAS tourner : mesuré, il a fait passer
            // l'herbe de 60° à 4° — c'est-à-dire au ROUGE, dans le mauvais sens, avec une
            // saturation partie à 100 %. Le même multiplicateur ne peut pas amener un
            // jaune-vert, un vert et un gris au même violet : il faudrait un bleu x3,75 pour
            // le premier et un tout autre multiplicateur pour le troisième.
            //
            // Ici le raisonnement se fait par PIXEL : chaque teinte de départ trouve son
            // chemin propre vers la teinte d'arrivée. C'est ce que le multiply ne pouvait
            // pas faire.
            float _HueShift;        // en DEGRES, 0 = aucun décalage
            float _HueSaturation;   // force de l'application : 0 = intact, 1 = complet
            float _Desaturate;      // rapproche de la teinte cible si > 0

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 centre = uv - 0.5;

                // --- Aberration chromatique ---
                // Les canaux se separent d'autant plus qu'on s'eloigne du centre.
                float2 offset = centre * _Aberration * 0.01;
                fixed4 col;
                col.r = tex2D(_MainTex, uv + offset).r;
                col.g = tex2D(_MainTex, uv).g;
                col.b = tex2D(_MainTex, uv - offset).b;
                col.a = 1;

                // --- Etalonnage des couleurs ---
                float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));

                // --- Cohérence chromatique : rotation de teinte ---
                //
                // On travaille en HSV parce que c'est le seul espace où « tourner la teinte »
                // est une simple ADDITION d'angle. Tourner en RGB, ce qu'un multiplicateur
                // fait, revient à promener le canal vert vers le rouge — c'est exactement
                // l'erreur qui a été faite sur ce projet.
                if (_HueShift != 0.0 || _HueSaturation > 0.0 || _Desaturate > 0.0)
                {
                    float3 hsv = RGBToHSV(col.rgb);

                    // La rotation s'applique PAR PIXEL, donc chaque teinte de depart
                    // (herbe, pierre, bois, peau) trouve son chemin vers la meme arrivee.
                    hsv.x = frac(hsv.x + (_HueShift / 360.0) * _HueSaturation);
                    hsv.y = lerp(hsv.y, _HueSaturation, _Desaturate);

                    col.rgb = HSVToRGB(hsv);
                }

                // saturation
                col.rgb = lerp(float3(lum, lum, lum), col.rgb, _Saturation);

                // contraste autour du gris moyen
                col.rgb = (col.rgb - 0.5) * _Contrast + 0.5;

                // teinte vers la palette du jeu
                col.rgb = lerp(col.rgb, col.rgb * _TintColor.rgb, _TintAmount);

                // --- Vignette ---
                // Distance normalisee au centre.
                //
                // smoothstep(ex0, ex1, x) exige ex0 < ex1 : l'appeler avec les bornes
                // INVERSEES est un comportement indefini, et c'est ce que faisait la
                // version precedente — smoothstep(0,85, 0,85 - 0,65, dist). Selon le GPU,
                // le resultat peut sortir de [0,1] ; or la vignette MULTIPLIE la couleur,
                // et une multiplication par une valeur negative n'assombrit pas : elle
                // inverse les canaux. C'est ce qui transformait le fond bleu nuit de la
                // camera en magenta et l'herbe verte du pack en jaune.
                //
                // La forme correcte se lit a l'envers : 0 au centre (aucune vignette),
                // 1 au bord (vignette pleine), et la transition part de
                // « intensity - softness » pour arriver a « intensity ».
                float dist = length(centre * float2(1.0, 1.0));
                float vig = 1.0 - smoothstep(_VignetteIntensity - _VignetteSoftness,
                                             _VignetteIntensity, dist);
                col.rgb *= saturate(vig);

                // --- Lignes de balayage ---
                if (_ScanlineIntensity > 0.0001)
                {
                    float ligne = sin(uv.y * _ScanlineCount * 3.14159265);
                    col.rgb *= 1.0 - _ScanlineIntensity * (ligne * 0.5 + 0.5);
                }

                // --- Voile de degats ---
                // Plus fort sur les bords, comme un etau qui se resserre.
                if (_DamageFlash > 0.0001)
                {
                    float bord = smoothstep(0.15, 0.72, length(centre));
                    float force = _DamageFlash * (0.35 + 0.65 * bord);
                    col.rgb = lerp(col.rgb, _DamageColor.rgb, saturate(force) * _DamageColor.a);
                }

                return col;
            }
            ENDCG
        }
    }

    Fallback Off
}
