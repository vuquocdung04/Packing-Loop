using UnityEngine;

/// <summary>
/// Chỉnh "look" chung cho mọi xe (shader PackingLoop/CarToon) qua biến toàn cục — không sửa từng material.
/// Ramp texture màu của mỗi xe làm màu chính theo HƯỚNG đèn (nóc sáng, hông sẫm), không phụ thuộc cường độ đèn scene
/// (đèn để 0.2 cho mặt đất). Kéo thanh trượt là thấy ngay, kể cả ngoài Play mode.
/// </summary>
[ExecuteAlways]
public class CarLook : MonoBehaviour
{
    [Range(0f, 1f), Tooltip("0 = công thức cũ (bệt, neon), 1 = ramp làm màu chính.")]
    [SerializeField] private float rampLook = 1f;
    [Range(0.5f, 3f), Tooltip("Độ sáng tổng.")]
    [SerializeField] private float brightness = 1.4f;
    [Range(0f, 2f), Tooltip("Độ bão hoà màu.")]
    [SerializeField] private float saturation = 1.3f;
    [Range(0f, 1f), Tooltip("Ánh sáng lấp (ambient 6 hướng của material) — cao = bệt / bạc hơn.")]
    [SerializeField] private float ambient = 0.2f;

    private void OnEnable() => Apply();
    private void OnValidate() => Apply();

    private void Apply()
    {
        Shader.SetGlobalFloat("_PL_RampLook", rampLook);
        Shader.SetGlobalFloat("_PL_RampGain", brightness);
        Shader.SetGlobalFloat("_PL_RampSat", saturation);
        Shader.SetGlobalFloat("_PL_AmbientK", ambient);
    }
}
