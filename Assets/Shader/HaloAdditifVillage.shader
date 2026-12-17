Shader "CautionAnomaly/HaloAdditifVillage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Teinte Lumineuse", Color) = (1, 0.86, 0.55, 1)
        _Intensity ("Intensite", Range(0, 2.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+5"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Intensity;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, IN.texcoord);
                // Halos lumineux doux purement additifs : ne foncent jamais le décor, illuminent chaudement !
                fixed3 rgb = c.rgb * IN.color.rgb * _Intensity;
                fixed a = c.a * IN.color.a;
                return fixed4(rgb, a);
            }
            ENDCG
        }
    }
}
