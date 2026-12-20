// Compose l'image « pixel art » a partir du monde deja reduit a 16 pixels par case :
// chaque couleur est ramenee a la palette fixe, et un trait sombre cerne les personnages
// reperes par le masque. Voir Assets/Scripts/RenduPixelArt.cs.
Shader "CautionAnomaly/RenduPixelArt"
{
    Properties { _MainTex ("Image", 2D) = "white" {} }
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
            sampler2D _Masque;
            sampler2D _Palette;   // table 32 x 32 x 32 depliee en 1024 x 32
            float4 _Contour;
            float _AvecPalette;
            float _Chaleur;
            float4 _TeinteClairs;
            float4 _TeinteOmbres;
            float _Vignette;

            float Personnage(float2 uv)
            {
                return tex2Dlod(_Masque, float4(uv, 0, 0)).r;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                // Le trait se pose AUTOUR du personnage, jamais dessus.
                if (Personnage(i.uv) < 0.25)
                {
                    float2 t = abs(_MainTex_TexelSize.xy);
                    float voisin = 0;
                    for (int x = -1; x <= 1; x++)
                        for (int y = -1; y <= 1; y++)
                            voisin = max(voisin, Personnage(i.uv + float2(x, y) * t));
                    if (voisin >= 0.5) return _Contour;
                }

                float3 c = saturate(tex2Dlod(_MainTex, float4(i.uv, 0, 0)).rgb);
            #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);   // la table est indexee comme on voit les couleurs
            #endif
                if (_AvecPalette > 0.5)
                {
                    float3 n = floor(c * 31.0 + 0.5);
                    float2 uv = float2((n.b * 32.0 + n.r + 0.5) / 1024.0, (n.g + 0.5) / 32.0);
                    c = tex2Dlod(_Palette, float4(uv, 0, 0)).rgb;
                }
                else
                {
                    // Etalonnage a deux teintes : les clairs d'un cote, les sombres de l'autre.
                    float lum = dot(c, float3(0.299, 0.587, 0.114));
                    float3 teinte = lerp(_TeinteOmbres.rgb, _TeinteClairs.rgb, smoothstep(0.2, 0.75, lum));
                    c = saturate(c * lerp(float3(1, 1, 1), teinte, _Chaleur));
                    // Un peu de contraste et de couleur : la teinte seule voilait l'image.
                    lum = dot(c, float3(0.299, 0.587, 0.114));
                    c = lerp(lum.xxx, c, 1.0 + 0.12 * _Chaleur);
                    c = saturate((c - 0.5) * (1.0 + 0.10 * _Chaleur) + 0.5);
                    float2 centre = i.uv - 0.5;
                    float bord = smoothstep(0.35, 0.72, length(centre));
                    c *= lerp(float3(1, 1, 1), float3(0.62, 0.55, 0.70), bord * _Vignette);
                #ifndef UNITY_COLORSPACE_GAMMA
                    // La table rend une couleur deja lineaire ; ici il faut le faire a la main,
                    // sinon la correction gamma s'applique deux fois et l'image est delavee.
                    c = GammaToLinearSpace(c);
                #endif
                }
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
