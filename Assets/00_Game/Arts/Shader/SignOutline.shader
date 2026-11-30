// Viền đen quanh vật 3D thường (sign...) — inverted hull, độ dày ĐỀU theo màn hình như CarOutline.
// Vật dùng material thường (URP/Lit, không ghi stencil) nên shader tự lo mask:
//   Pass 1 (Mask): vẽ lại mesh gốc (không nở), không ghi màu, ZTest LEqual → đánh dấu stencil bit 16 đúng chỗ vật đang hiện.
//   Pass 2 (Outline): vỏ nở theo pháp tuyến chiếu lên màn hình, Cull Off (cả mặt trước — mesh hở như cột chân sign
//   vẫn có viền), ZTest LEqual (bị vật khác đứng trước che), chỉ vẽ ngoài vùng đã đánh dấu.
// Material phải có queue SAU vật (mặc định Geometry+1) để Mask so được depth của vật. Mesh nên có pháp tuyến làm mượt.
Shader "PackingLoop/SignOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _Width ("Width (× chiều cao màn hình)", Float) = 0.004
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            float _Width;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 nrm : NORMAL; };
        struct V { float4 pos : SV_POSITION; };
        ENDHLSL

        Pass
        {
            Name "Mask"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Stencil { Ref 16 WriteMask 16 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); return o; }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual
            Stencil { Ref 16 ReadMask 16 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            V vert(A i)
            {
                V o;
                float4 c = TransformObjectToHClip(i.pos.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.nrm);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                float2 ndcOff = dir * _Width * 2.0;
                ndcOff.x *= _ScreenParams.y / _ScreenParams.x;
                c.xy += ndcOff * c.w;
                o.pos = c;
                return o;
            }

            half4 frag(V i) : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}
