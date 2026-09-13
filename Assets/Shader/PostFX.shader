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

                // saturation
                col.rgb = lerp(float3(lum, lum, lum), col.rgb, _Saturation);

                // contraste autour du gris moyen
                col.rgb = (col.rgb - 0.5) * _Contrast + 0.5;

                // teinte vers la palette du jeu
                col.rgb = lerp(col.rgb, col.rgb * _TintColor.rgb, _TintAmount);

                // --- Vignette ---
                // Distance normalisee au centre, avec correction du format d'ecran.
                float dist = length(centre * float2(1.0, 1.0));
                float vig = smoothstep(_VignetteIntensity, _VignetteIntensity - _VignetteSoftness, dist);
                col.rgb *= vig;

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
