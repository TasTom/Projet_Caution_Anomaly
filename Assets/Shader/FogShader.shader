Shader "Unlit/FogShader"
{
    Properties
    {
        //_MainTex ("Texture", 2D) = "black" {}
        _FogColor ("Fog Color", Color) = (1,1,1,1)
        _FogDensity ("Fog Density", Range(0, 1)) = 0.5
        _UnitPositions ("Unit Positions", Vector) = (0, 0, 0, 0)
        _UnitRadii ("Unit Radii", Float) = 5

    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // make fog work
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _FogColor;

            float4 _UnitPositions;
            float _FogDensity;

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                //float2 uv : TEXCOORD0;
                
            };

            struct v2f
            {
                //float2 uv : TEXCOORD0;
                //UNITY_FOG_COORDS(1)
                //float4 vertex : SV_POSITION;
                //v2f o;
                float4 pos : SV_POSITION;
                float2 depth : TEXCOORD0;
                float3 worldPos : TEXCOORD0;
            };
            //sampler2D _MainTex;
            //float4 _MainTex_ST;

            v2f vert (appdata v)
            {
                v2f o;
                //o.vertex = UnityObjectToClipPos(v.vertex);
                //o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                //UNITY_TRANSFER_FOG(o,o.vertex);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                //o.depth = o.pos.zw;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Calculer la distance à l'unité la plus proche
                float minDist = 1e6;
                for (int j = 0; j < 4; j++) {
                    float3 unitPos = _UnitPositions[j];
                    minDist = min(minDist, distance(i.worldPos, unitPos) - _UnitRadii);
                }
                // sample the texture
                //fixed4 col = tex2D(_MainTex, i.uv);
                // apply fog
                //UNITY_APPLY_FOG(i.fogCoord, col);
                //float z = i.depth.x / i.depth.y;
                float fog = saturate(_FogDensity * minDist);
                return lerp(fixed4(1,1,1,1), _FogColor, fog);
                //return col;
            }
            ENDCG
        }
    }
}
