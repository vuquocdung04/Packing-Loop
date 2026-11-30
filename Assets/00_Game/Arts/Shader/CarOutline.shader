// Viền đen quanh xe (inverted hull, độ dày ĐỀU theo màn hình):
// - Đỉnh nở theo hướng pháp tuyến chiếu lên màn hình, độ dày cố định = _Width × chiều cao màn hình (không phụ thuộc
//   góc mặt / độ phân giải) → viền đều mọi phía, kể cả mặt hông và đáy xe.
// - Dùng mesh có pháp tuyến đã làm mượt (code tạo) → không đứt ở cạnh gãy.
// - Stencil: chỉ vẽ ngoài vùng thân xe (CarToon ghi bit 8) → không nét đen lọt khe giữa các mảnh mesh.
Shader "PackingLoop/CarOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.06, 0.06, 0.1, 1)
        _Width ("Width (× chiều cao màn hình)", Float) = 0.0035
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Như QuickOutline (game gốc): bỏ qua độ sâu — vẽ mọi mặt của vỏ phồng, đè lên tất cả, chỉ trừ vùng thân xe
            // (stencil bit 8 do CarToon ghi). Nhìn xiên 65° viền vẫn liền, đều quanh dáng xe, không bị chính xe che lốm đốm.
            Cull Off
            ZWrite Off
            ZTest Always
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _Width;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 nrm : NORMAL; };
            struct V { float4 pos : SV_POSITION; };

            V vert(A i)
            {
                V o;
                float4 c = TransformObjectToHClip(i.pos.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.nrm);
                float2 dir = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                // NDC: chiều cao màn hình = 2 → nở _Width × 2 theo y; x bù tỉ lệ khung hình.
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
