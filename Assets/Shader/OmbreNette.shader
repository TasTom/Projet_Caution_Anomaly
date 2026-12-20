// Ombres plates facon Moonlighter : un bord net, une seule teinte, et jamais deux couches.
// Le tampon stencil empeche deux ombres qui se chevauchent de s'additionner : avec les ombres
// floues d'origine, la lisiere du village devenait une boue sombre.
// Pose a l'execution par Assets/Scripts/AmbianceMoonlighter.cs.
Shader "CautionAnomaly/OmbreNette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Couleur ("Couleur de l'ombre", Color) = (0.17, 0.11, 0.27, 0.30)
        _Seuil ("Seuil de decoupe", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Stencil { Ref 4 Comp NotEqual Pass Replace }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Couleur;
            float _Seuil;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed alpha : TEXCOORD1; };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.alpha = v.color.a;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Un fragment jete n'ecrit pas le stencil : seule la forme de l'ombre le marque.
                clip(tex2D(_MainTex, i.uv).a * i.alpha - _Seuil);
                return _Couleur;
            }
            ENDCG
        }
    }
}
