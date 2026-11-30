using UnityEngine;

/// <summary>Phần hiển thị của màn chuyển scene (SceneTransitionManager điều khiển): ô vuông (SquareTransition) hoặc splash + thanh loading (SplashTransition).</summary>
public abstract class SceneTransitionView : MonoBehaviour
{
    /// <summary>Chuẩn bị hiện (bật, chặn bấm).</summary>
    public abstract void Prepare();

    /// <summary>Tắt hẳn.</summary>
    public abstract void Hide();

    /// <summary>Che kín ngay (không animation).</summary>
    public abstract void SetCovered();

    /// <summary>Animation che màn.</summary>
    public abstract Awaitable Cover(float duration);

    /// <summary>Animation mở màn.</summary>
    public abstract Awaitable Reveal(float duration);

    /// <summary>Tiến độ load 0..1 (thanh loading). Mặc định bỏ qua.</summary>
    public virtual void SetProgress(float value) { }
}
