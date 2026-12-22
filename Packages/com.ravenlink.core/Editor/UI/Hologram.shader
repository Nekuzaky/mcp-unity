Shader "Hidden/RavenLink/Hologram"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.4)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Back

            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float height : TEXCOORD2;
            };

            Varyings Vertex(appdata_base input)
            {
                Varyings output;
                float4 world = mul(unity_ObjectToWorld, input.vertex);
                output.position = UnityObjectToClipPos(input.vertex);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.view = _WorldSpaceCameraPos - world.xyz;
                output.height = world.y;
                return output;
            }

            fixed4 Fragment(Varyings input) : SV_Target
            {
                float rim = 1 - abs(dot(normalize(input.normal), normalize(input.view)));
                float stripe = step(0.5, frac(input.height * 9));
                return fixed4(_Color.rgb * (1 - 0.25 * stripe), saturate(_Color.a * (0.75 + 0.9 * rim + 0.25 * stripe)));
            }
            ENDCG
        }
    }
}
