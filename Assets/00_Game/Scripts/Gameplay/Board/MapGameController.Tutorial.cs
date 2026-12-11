using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

/// <summary>
/// Level tutorial (JSON có "tutorial"): mỗi bước bàn tay trỏ ấn lặp lên xe đầu 1 cột lot + badge chữ (nằm giữa mép dưới road
/// và khu dưới).
/// - Bước "force": phủ tối chừa đúng xe đó, CHỈ tap được xe đó (tap chỗ khác bị nuốt), booster khoá.
/// - Bước thường: chỉ gợi ý (tay + badge), không phủ tối, người chơi tap thoải mái; có xe lot nào chạy là xong bước.
/// Xong bước → bỏ tay (và lỗ tối), chờ road yên (xe đã đỗ / cột clear xong) rồi sang bước kế. Hết bước → ẩn badge.
/// </summary>
public partial class MapGameController
{
    [BoxGroup("Tutorial"), LabelText("Hướng dẫn (UI)"), SerializeField] private TutorialGuide tutorialGuide;
    [BoxGroup("Tutorial"), LabelText("Chờ trước bước đầu (s)"), Tooltip("Thời gian thật — chờ màn chuyển scene mờ đi."), SerializeField, Min(0f)]
    private float tutorialStartDelay = 0.7f;
    [BoxGroup("Tutorial"), LabelText("Chờ giữa 2 bước (s)"), Tooltip("Sau khi road yên."), SerializeField, Min(0f)]
    private float tutorialStepDelay = 0.35f;

    private readonly List<LevelData.TutorialStep> _tutSteps = new();
    private int _tutStep = -1;
    private bool _tutActive;      // đang trong tutorial
    private bool _tutForced;      // đang ở bước bắt buộc: chỉ tap được xe được chỉ, booster khoá
    private Column _tutCol;       // != null: bước bắt buộc đang chờ tap cột lot này
    private int _lotLaunches;     // đếm xe lot đã chạy (bước gợi ý xong khi số này đổi)
    private float _roadBottomZ;   // mép dưới road (world z) — badge nằm giữa mép này và khu dưới

    public bool TutorialActive => _tutActive;

    private void ResetTutorial()
    {
        _tutSteps.Clear();
        _tutStep = -1;
        _tutActive = false;
        _tutForced = false;
        _tutCol = null;
        if (tutorialGuide != null) tutorialGuide.HideAll(true);
    }

    /// <summary>Gọi cuối LoadLevel.</summary>
    private void StartTutorial(LevelData data)
    {
        ResetTutorial();
        if (data.tutorial == null || data.tutorial.Count == 0 || tutorialGuide == null) return;
        if (GameConfigSO.Instance.SkipTutorial) return;   // Editor: bỏ qua hướng dẫn (window Packing Loop)
        _tutSteps.AddRange(data.tutorial);
        _tutActive = true;
        _tutForced = _tutSteps[0].force;                   // bước đầu bắt buộc → khoá tap ngay cả lúc chờ hiện
        _roadBottomZ = RoadBottomZ();
        tutorialGuide.SetBadgeAnchor(BadgeScreen);
        StartCoroutine(TutorialNext(tutorialStartDelay));
    }

    /// <summary>Giữa mép dưới road và mép trên khu dưới (pixel).</summary>
    private Vector2 BadgeScreen()
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.32f);
        float lotTop = lot != null ? lot.transform.position.z : _roadBottomZ - 4f;
        Vector3 a = cam.WorldToScreenPoint(new Vector3(roadPosition.x, 0f, _roadBottomZ));
        Vector3 b = cam.WorldToScreenPoint(new Vector3(roadPosition.x, 0f, lotTop));
        return new Vector2(Screen.width * 0.5f, (a.y + b.y) * 0.5f);
    }

    private float RoadBottomZ()
    {
        float z = float.MaxValue;
        if (_road != null)
            foreach (Renderer r in _road.GetComponentsInChildren<Renderer>())
                z = Mathf.Min(z, r.bounds.min.z);
        return z == float.MaxValue ? roadPosition.z - 9f : z;
    }

    private IEnumerator TutorialNext(float delay)
    {
        _tutCol = null;
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        // Bỏ qua bước không hợp lệ (cột không có xe tap được — vd người chơi đã tự cho xe đó chạy).
        while (++_tutStep < _tutSteps.Count)
        {
            int c = _tutSteps[_tutStep].lot;
            if (c >= 0 && c < _lotCols.Count && CanLaunch(_lotCols[c])) break;
        }
        if (_tutStep >= _tutSteps.Count) { EndTutorial(); yield break; }

        LevelData.TutorialStep step = _tutSteps[_tutStep];
        Column col = _lotCols[step.lot];
        Transform car = col.Cars[0];
        _tutForced = step.force;
        if (step.force)
        {
            _tutCol = col;
            tutorialGuide.Show(() => CarScreenRect(car), () => CarScreen(car), step.text);
            yield break;   // TutorialHandleTap chạy tiếp khi tap đúng
        }

        // Bước gợi ý: tay + badge, không chặn tap; có xe lot nào chạy (kể cả xe khác) là xong bước.
        tutorialGuide.Show(null, () => CarScreen(car), step.text);
        int n0 = _lotLaunches;
        while (_lotLaunches == n0) yield return null;
        tutorialGuide.HideAll(false);   // bấm rồi: tắt cả tay, lỗ tối và badge
        yield return TutorialAfterLaunch();
    }

    private void EndTutorial()
    {
        _tutActive = false;
        _tutForced = false;
        _tutCol = null;
        if (tutorialGuide != null) tutorialGuide.HideAll(false);
    }

    /// <summary>Bước bắt buộc: tap do đây xử lý (true = đã nuốt tap). Chỉ tap trúng cột lot của bước mới chạy.</summary>
    private bool TutorialHandleTap(Ray ray)
    {
        if (!_tutActive || !_tutForced) return false;
        if (_tutCol == null || lot == null) return true;   // bước bắt buộc chưa hiện xong
        if (!new Plane(Vector3.up, new Vector3(0f, carY, 0f)).Raycast(ray, out float enter)) return true;
        int c = ColumnAt(_lotCols, ray.GetPoint(enter), (lot.ColumnSize.x + lot.ColumnSpacingX) * 0.5f);
        if (c < 0 || _lotCols[c] != _tutCol) return true;
        if (!Launch(_tutCol)) return true;

        _tutCol = null;
        _tutForced = false;   // tap xong là thả, người chơi bấm thoải mái
        tutorialGuide.HideAll(false);   // bấm rồi: tắt cả tay, lỗ tối và badge
        StartCoroutine(TutorialAfterLaunch());
        return true;
    }

    private IEnumerator TutorialAfterLaunch()
    {
        yield return null;
        // Chờ road yên (có giới hạn để không kẹt tutorial nếu người chơi tap liên tục).
        for (float t = 0f; t < 15f && !RoadCalm(); t += Time.deltaTime) yield return null;
        yield return TutorialNext(tutorialStepDelay);
    }

    /// <summary>Không xe nào trên road, không cột nào đang có xe vào / dồn / clear.</summary>
    private bool RoadCalm()
    {
        if (_onRoad.Count > 0) return false;
        foreach (Column col in _cols)
            if (col.Clearing || col.Incoming.Count > 0 || col.Shift != null || col.PendingPush > 0) return false;
        foreach (Column col in _lotCols)
            if (col.Shift != null) return false;
        return true;
    }

    /// <summary>Khung xe trên màn hình (pixel) — từ bounds các MeshRenderer của xe.</summary>
    private Rect CarScreenRect(Transform car)
    {
        Camera cam = Camera.main;
        if (cam == null || car == null) return new Rect(Screen.width * 0.5f, Screen.height * 0.2f, 1f, 1f);
        bool any = false;
        Bounds b = default;
        foreach (MeshRenderer r in car.GetComponentsInChildren<MeshRenderer>())
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) b = new Bounds(car.position, new Vector3(_carWidth, _carHeight, _carLen));
        Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = new(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
            Vector3 sp = cam.WorldToScreenPoint(p);
            min = Vector2.Min(min, sp);
            max = Vector2.Max(max, sp);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
