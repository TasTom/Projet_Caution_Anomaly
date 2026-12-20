// Remplace tous les shaders le temps d'un second passage : blanc la ou un personnage est visible,
// noir ailleurs. Tout le decor est redessine dans le meme ordre de tri, donc un arbre passe
// devant un personnage efface aussi son contour. _Marque vaut 1 sur les seuls personnages
// (MaterialPropertyBlock pose par Assets/Scripts/RenduPixelArt.cs). _HorsMasque vaut 1 sur les
// eclats, les barres de vie et les papillons : sans lui ils decoupaient le contour des personnages.
Shader "CautionAnomaly/MasquePersonnage"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Marque;
            float _HorsMasque;

            struct Entree { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Sortie { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            Sortie vert(Entree v)
            {
                Sortie o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(Sortie i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).a * i.color.a * (1.0 - _HorsMasque);
                return fixed4(_Marque, _Marque, _Marque, a);
            }
            ENDCG
        }
    }
}
