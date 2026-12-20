// Le vent : le haut d'un arbre ou d'une touffe oscille, le pied reste plante.
// La hauteur est lue dans l'UV (et non dans le sommet) : des sprites regroupes en un seul lot
// arrivent deja en coordonnees du monde, leur hauteur locale serait perdue.
// Pose a l'execution par Assets/Scripts/AmbianceMoonlighter.cs.
Shader "CautionAnomaly/Vent"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Teinte", Color) = (1, 1, 1, 1)
        _Amplitude ("Amplitude (cases)", Float) = 0.07
        _Vitesse ("Vitesse", Float) = 1.3
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("Alpha externe", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Alpha externe actif", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"
               "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment SpriteFrag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float _Amplitude;
            float _Vitesse;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                IN.vertex = UnityFlipSprite(IN.vertex, _Flip);
                float3 monde = mul(unity_ObjectToWorld, IN.vertex).xyz;
                float hauteur = saturate(IN.texcoord.y);
                // Deux ondes de periodes differentes : une rafale, pas un metronome.
                float onde = sin(_Time.y * _Vitesse + monde.x * 0.55 + monde.y * 0.35)
                           + 0.45 * sin(_Time.y * _Vitesse * 2.3 + monde.x * 1.7);
                monde.x += onde * _Amplitude * hauteur * hauteur;

                OUT.vertex = mul(UNITY_MATRIX_VP, float4(monde, 1.0));
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                return OUT;
            }
            ENDCG
        }
    }
}
