// Sprite entierement blanc (a la transparence pres) : le « coup qui porte ». Teinter un sprite en
// clair ne le blanchit pas, puisque la teinte est multipliee ; il faut remplacer sa couleur.
Shader "CautionAnomaly/SpriteEclat"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Eclat ("Blancheur", Range(0, 1)) = 0.92
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Eclat;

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
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb = lerp(c.rgb, 1.0, _Eclat) * c.a;
                return c;
            }
            ENDCG
        }
    }
}
