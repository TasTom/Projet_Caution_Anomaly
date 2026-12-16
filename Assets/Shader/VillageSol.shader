Shader "CautionAnomaly/VillageSol"
{
    Properties
    {
        _Base ("Couleur principale", Color) = (0.38,0.47,0.26,1)
        _Shade ("Ombre", Color) = (0.31,0.40,0.22,1)
        _Kind ("Herbe 0 Terre 1 Pave 2", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Base, _Shade;
            float _Kind;
            struct appdata { float4 vertex:POSITION; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 world:TEXCOORD0; float4 color:COLOR; };
            float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7))) * 43758.5453); }
            v2f vert(appdata v)
            {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xy; o.color=v.color; return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 px=floor(i.world*32);
                float n=hash(floor(px/3));
                float shade=0.65 + 0.15*sin(i.world.x*0.7+i.world.y*0.9);
                float4 c=lerp(_Shade,_Base,shade);
                if (_Kind < 0.5)
                {
                    // Touffes rares en petits groupes, sans bruit photographique.
                    float2 cell=floor(px/11), local=px-cell*11;
                    float tuft=step(0.83,hash(cell)) * step(abs(local.x-5),1) * step(3,local.y)*step(local.y,6);
                    c.rgb += tuft*float3(0.035,0.045,0.012);
                    c.rgb += (n-0.5)*0.015;
                }
                else if (_Kind < 1.5)
                {
                    c.rgb+=(n-0.5)*0.025;
                    c.rgb-=step(0.987,hash(px))*0.055;
                }
                else
                {
                    float row=floor(px.y/9);
                    float2 q=float2(px.x+fmod(row,2)*7,px.y);
                    float joint=max(step(fmod(q.x,15),0.6),step(fmod(q.y,9),0.6));
                    c.rgb-=joint*0.065;
                    c.rgb+=(hash(floor(q/float2(15,9)))-0.5)*0.04;
                }
                return c*i.color;
            }
            ENDCG
        }
    }
}
