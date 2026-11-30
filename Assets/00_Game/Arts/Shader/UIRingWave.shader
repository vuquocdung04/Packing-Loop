// Vòng sóng xung kích cho UI (bản URP của UIShockWave bên DrinkPacking — URP không có GrabPass nên bỏ phần méo hình,
// giữ vòng sáng). Vẽ trên 1 Image vuông: bán kính 0 = tâm, 1 = mép Image.
//   _SizeFrom → _SizeTo: 1 → 0 = sóng HÚT vào; 0 → 1 = sóng TOẢ ra. _Progress chạy 0 → 1 + (_RingCount-1)·_RingDelay.
Shader "PackingLoop/UIRingWave"
{
    Properties
    {
        _Progress ("Progress", Range(0, 2)) = 0
        _SizeFrom ("Size From", Range(0, 1.5)) = 0
        _SizeTo ("Size To", Range(0, 1.5)) = 1
        _Thickness ("Thickness", Range(0.005, 1)) = 0.12
        _RingCount ("Ring Count", Range(1, 3)) = 1
        _RingDelay ("Ring Delay", Range(0, 1)) = 0.2
        _Ease ("Ease", Range(0.2, 3)) = 0.55
        [HDR] _RingColor ("Ring Color", Color) = (1, 0.95, 0.75, 1)
        _Glow ("Glow", Range(0, 3)) = 0.8

        [HideInInspector] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define RING_COUNT 3
            #define FADE_IN 0.04
            #define FADE_OUT 0.3

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                float4 radius : TEXCOORD1;
                float4 energy : TEXCOORD2;
            };

            half _Progress, _SizeFrom, _SizeTo, _Thickness, _RingCount, _RingDelay, _Ease, _Glow;
            fixed4 _RingColor;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                o.radius = 0;
                o.energy = 0;
                [unroll]
                for (int i = 0; i < RING_COUNT; i++)
                {
                    float t = _Progress - i * _RingDelay;
                    float alive = step(0.0, t) * step(t, 1.0) * step(i, _RingCount - 0.5);
                    float spread = _Ease >= 1.0 ? pow(saturate(t), _Ease) : 1.0 - pow(saturate(1.0 - t), 1.0 / _Ease);
                    o.radius[i] = lerp(_SizeFrom, _SizeTo, spread);
                    o.energy[i] = smoothstep(0.0, FADE_IN, t) * smoothstep(0.0, FADE_OUT, 1.0 - t) * alive;
                }
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // rq: 0 tâm → 1 mép Image (theo trục). Bán kính vòng 1 = 70% nửa Image để quầng sáng còn chỗ,
                // rồi mờ dần theo HÌNH TRÒN trước mép → không bao giờ lộ cạnh vuông của Image.
                float rq = length(i.uv - 0.5) * 2.0;
                float r = rq / 0.7;
                float edge = 1.0 - smoothstep(0.82, 0.98, rq);
                float th = max(_Thickness, 1e-4);
                float ring = 0, halo = 0;
                [unroll]
                for (int k = 0; k < RING_COUNT; k++)
                {
                    float d = abs(r - i.radius[k]);
                    float w = saturate(1.0 - d / th);
                    float h = saturate(1.0 - d / (th * 3.0));
                    ring += w * w * i.energy[k];
                    halo += h * h * i.energy[k];
                }
                fixed4 c = _RingColor * i.color;
                c.a *= saturate(ring * 0.9 + halo * 0.15 * _Glow) * edge;
                return c;
            }
            ENDCG
        }
    }
    FallBack "UI/Default"
}
