Shader "Exiled/Depth Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        [HideInInspector] _MaskTex("Light mask", 2D) = "white" {}
        [HideInInspector] _NormalMap("Normal", 2D) = "bump" {}
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        _Saturation("Saturation", Range(0,1.5)) = 1
        [Toggle] _SolidInterior("Seal nearly opaque interior", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"
            struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; };
            struct Varyings { COMMON_2D_LIT_OUTPUTS half4 tint : COLOR; };
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Saturation;
                half _SolidInterior;
            CBUFFER_END
            Varyings Vert(Attributes v)
            {
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                Varyings o = CommonLitVertex(v);
                o.tint = v.color * unity_SpriteColor * _Color;
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                half4 lit = CommonLitFragment(v, v.tint);
                half gray = dot(lit.rgb, half3(.2126h,.7152h,.0722h));
                lit.rgb = max(0, lerp(gray.xxx, lit.rgb, _Saturation));
                // Hill.png has 250..254 alpha even in the rock. Keep the antialiased silhouette.
                if (_SolidInterior > .5h && lit.a >= .90h * v.tint.a)
                    lit.a = v.tint.a;
                return lit;
            }
            ENDHLSL
        }
    }
}
