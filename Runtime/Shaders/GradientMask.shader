Shader "RiseOn/Scene/Gradient Mask" {
    Properties {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _MaskTex ("Linear gradient mask", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Coverage ("Coverage", Range(0,1)) = 0
        _Mode ("Wipe / Iris / Texture", Float) = 0
        _Direction ("Direction", Vector) = (1,0,0,0)
        _Invert ("Invert", Float) = 0
        _Aspect ("Viewport aspect", Float) = 1
        _FeatherPixels ("Feather pixels", Float) = 2
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha clip", Float) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex, _MaskTex;
            fixed4 _Color, _TextureSampleAdd;
            float4 _ClipRect, _Direction;
            float _Coverage, _Mode, _Invert, _Aspect, _FeatherPixels;
            v2f vert(appdata v) {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = v.vertex; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color * _Color; return o;
            }
            fixed4 frag(v2f i) : SV_Target {
                float alpha;
                if (_Coverage <= 0) alpha = 0;
                else if (_Coverage >= 1) alpha = 1;
                else {
                    float gradient;
                    if (_Mode < .5) gradient = .5 + dot(i.uv - .5, _Direction.xy) / max(abs(_Direction.x) + abs(_Direction.y), .0001);
                    else if (_Mode < 1.5) gradient = length((i.uv - .5) * float2(_Aspect, 1)) / (.5 * length(float2(_Aspect, 1)));
                    else gradient = tex2D(_MaskTex, i.uv).r;
                    gradient = lerp(gradient, 1 - gradient, _Invert);
                    float feather = max(fwidth(gradient) * _FeatherPixels, .00001);
                    float threshold = lerp(-feather, 1 + feather, _Coverage);
                    alpha = 1 - smoothstep(threshold - feather, threshold + feather, gradient);
                }
                fixed4 color = (tex2D(_MainTex, i.uv) + _TextureSampleAdd) * i.color;
                color.a *= alpha;
                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(color.a - .001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
