using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Booster (thanh dưới):
/// - ExtraSlot (+1): sức chứa road +1, giữ tới hết level, không giới hạn số lần.
/// - Shuffle: chỉ đổi chỗ XE THƯỜNG trong khu dưới (không ẩn / link / item) sao cho row0 đưa lên màu đang thiếu của cột road
///   cùng 1 màu thiếu ít xe nhất (đưa tối đa = số cột dưới dùng được). Không có cột như vậy → đưa màu nhiều nhất lên row0.
///   Không đổi được gì → toast, không trừ lượt.
/// - Pick: vào chế độ chọn (camera dời xuống, ẩn thanh booster, hiện banner). Tap trúng xe thường / ẩn ở hàng bất kỳ
///   → trừ lượt, xe nhảy lên trước row0 rồi ra road như thường. Tap trượt → huỷ. Road đầy → toast, không vào chế độ.
/// Shuffle / Pick bỏ qua animation dồn xe đang chạy (đặt ngay vào ô) cho nhanh.
/// </summary>
public partial class MapGameController
{
    [BoxGroup("Booster"), LabelText("Thanh booster"), SerializeField] private BoosterBar boosterBar;
    [BoxGroup("Booster"), LabelText("Banner chọn xe"), SerializeField] private GameObject pickBanner;
    [BoxGroup("Booster"), LabelText("Phủ tối chừa khu dưới"), SerializeField] private UIFocusHole focusHole;
    [BoxGroup("Booster"), LabelText("Hiệu ứng booster (UI)"), SerializeField] private BoosterFx boosterFx;
    [BoxGroup("Booster"), LabelText("FX sao (xe được chọn / lên row0)"), SerializeField] private GameObject boosterStarFx;   // Particle-StarBox
    [BoxGroup("Booster"), LabelText("FX khói khi xe đáp"), SerializeField] private GameObject boosterLandFx;                // FxSideArrive
    [BoxGroup("Booster"), LabelText("Shuffle: zoom (× cỡ camera)"), SerializeField] private float shuffleZoom = 0.7f;
    [BoxGroup("Booster"), LabelText("Shuffle: thời gian zoom"), SerializeField] private float shuffleZoomTime = 0.4f;
    [BoxGroup("Booster"), LabelText("Camera dời khi chọn xe (world)"), SerializeField] private Vector3 pickCameraOffset = new(0f, 0f, -3.6f);
    [BoxGroup("Booster"), LabelText("Camera dời: thời gian"), SerializeField] private float pickCameraTime = 0.35f;
    [BoxGroup("Booster"), LabelText("Pick: nhảy cao / thời gian"), SerializeField] private Vector2 pickJump = new(2.2f, 0.45f);
    [BoxGroup("Booster"), LabelText("Shuffle: nhảy cao / thời gian"), SerializeField] private Vector2 shuffleJump = new(1.6f, 0.4f);
    [BoxGroup("Booster"), LabelText("Toast road đầy"), SerializeField] private string toastRoadFull = "Road is full!";
    [BoxGroup("Booster"), LabelText("Toast không shuffle được"), SerializeField] private string toastNoShuffle = "No cars to shuffle!";
    [BoxGroup("Booster"), LabelText("Toast không có xe để chọn"), SerializeField] private string toastNoPick = "No cars to pick!";

    private bool _picking, _boosterBusy, _boosterAnim;   // busy: khoá tap lot; anim: đang chạy hiệu ứng booster (khoá booster khác)
    private Action _pickConsume;
    private Coroutine _camMove;
    private Vector3 _camHome;
    private bool _camHomeSet;

    private void InitBoosters()
    {
        if (boosterBar != null) boosterBar.UseRequested = TryUseBooster;
        if (pickBanner != null) pickBanner.SetActive(false);
        if (focusHole != null) focusHole.gameObject.SetActive(false);
    }

    /// <summary>Khung khu dưới (toàn bộ các cột lot) trên màn hình — pixel, theo camera hiện tại.</summary>
    private Rect LotScreenRect()
    {
        Camera cam = Camera.main;
        if (cam == null || lot == null || lot.ColumnCount == 0) return new Rect(0f, 0f, Screen.width, Screen.height * 0.3f);
        Vector2 size = lot.ColumnSize;
        float x0 = lot.GetColumnCenterWorld(0).x - size.x * 0.5f;
        float x1 = lot.GetColumnCenterWorld(lot.ColumnCount - 1).x + size.x * 0.5f;
        float z1 = lot.transform.position.z, z0 = z1 - size.y;
        Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
        foreach (float x in new[] { x0, x1 })
        foreach (float z in new[] { z0, z1 })
        foreach (float y in new[] { 0f, _carHeight })
        {
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(x, y, z));
            min = Vector2.Min(min, sp);
            max = Vector2.Max(max, sp);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    /// <summary>Gọi khi dọn level: thoát chế độ chọn, trả camera, đọc lại lượt booster từ kho đã lưu.</summary>
    private void ResetBoosters()
    {
        _boosterBusy = false;
        _boosterAnim = false;
        _picking = false;
        _pickConsume = null;
        HideBanner(true);
        RestorePickView(true);
        if (boosterFx != null) boosterFx.ResetAll();
        if (_zoomed && Camera.main != null) { Camera.main.transform.position = _zoomPos0; Camera.main.orthographicSize = _zoomSize0; _zoomed = false; }
        if (_camHomeSet && Camera.main != null) { Camera.main.transform.DOKill(); Camera.main.transform.position = _camHome; }
        _camMove = null;
        if (boosterBar != null) boosterBar.LoadAmounts();
    }

    private bool TryUseBooster(BoosterType type, Action consume)
    {
        if (_boosterBusy || _boosterAnim || _picking || _tutForced || _road == null) return false;
        switch (type)
        {
            case BoosterType.ExtraSlot:
                if (_roadCapacity <= 0) return false; // road không giới hạn → không cần
                consume();
                Sfx(AudioKeys.SFX_BOOSTER_EXTRA);   // âm dùng booster (lấy từ DrinkPacking)
                StartCoroutine(ExtraSlotRoutine());
                return true;

            case BoosterType.Shuffle:
                List<(Column a, int ia, Column b, int ib)> plan = PlanShuffle();
                if (plan.Count == 0) { Toast(toastNoShuffle); return false; }
                consume();
                Sfx(AudioKeys.SFX_BOOSTER_SHUFFLE);
                StartCoroutine(ShuffleRoutine(plan));
                return true;

            case BoosterType.Pick:
                if (RoadFull(1)) { Toast(toastRoadFull); PunchSign(); return false; }
                if (!AnyPickable()) { Toast(toastNoPick); return false; }
                EnterPick(consume);
                return true;
        }
        return false;
    }

    // ================= HIỆU ỨNG =================

    /// <summary>+1: icon hiện giữa màn hình rồi nhảy xuống biển; chạm biển mới cộng sức chứa.</summary>
    private IEnumerator ExtraSlotRoutine()
    {
        _boosterAnim = true;
        Action impact = () =>
        {
            PlaySignHit();
            _roadCapacity++;
            _shownRoadCount = -1;
            UpdateRoadSign();
            PunchSign();
        };
        if (boosterFx != null) yield return boosterFx.ExtraSlot(SignScreen, impact);
        else impact();
        _boosterAnim = false;
    }

    /// <summary>Shuffle: icon giữa màn hình xoay hút rồi bùng → zoom vào khu dưới → xe nhảy đổi chỗ → zoom ra.</summary>
    private IEnumerator ShuffleRoutine(List<(Column a, int ia, Column b, int ib)> plan)
    {
        _boosterAnim = true;
        _boosterBusy = true;
        StartCoroutine(SettleLot());
        if (boosterFx != null)
        {
            yield return boosterFx.Shuffle(null);
            yield return new WaitForSeconds(0.25f);   // chờ rung camera xong rồi mới zoom
        }
        yield return ZoomLot(true);
        yield return DoShuffle(plan);
        _boosterBusy = true;
        yield return new WaitForSeconds(0.25f);
        yield return ZoomLot(false);
        _boosterBusy = false;
        _boosterAnim = false;
    }

    private bool _zoomed;
    private Vector3 _zoomPos0;
    private float _zoomSize0;

    /// <summary>Camera (orthographic) zoom vào giữa các hàng xe khu dưới / trả về như cũ.</summary>
    private IEnumerator ZoomLot(bool zoomIn)
    {
        Camera cam = Camera.main;
        if (cam == null || lot == null || lot.ColumnCount == 0) yield break;
        Transform ct = cam.transform;
        ct.DOKill(true);
        Vector3 fromPos = ct.position, toPos;
        float fromSize = cam.orthographicSize, toSize;
        if (zoomIn)
        {
            _zoomPos0 = fromPos;
            _zoomSize0 = fromSize;
            _zoomed = true;
            float x = (lot.GetColumnCenterWorld(0).x + lot.GetColumnCenterWorld(lot.ColumnCount - 1).x) * 0.5f;
            float z = lot.transform.position.z - lotCapacity * (_carLen + lotSpacingY) * 0.5f;
            var target = new Vector3(x, carY, z);
            Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!new Plane(Vector3.up, target).Raycast(r, out float d)) yield break;
            toPos = fromPos + (target - r.GetPoint(d));
            toSize = fromSize * shuffleZoom;
        }
        else
        {
            if (!_zoomed) yield break;
            toPos = _zoomPos0;
            toSize = _zoomSize0;
        }
        float T = Mathf.Max(0.01f, shuffleZoomTime);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / T);
            ct.position = Vector3.Lerp(fromPos, toPos, u);
            cam.orthographicSize = Mathf.Lerp(fromSize, toSize, u);
            yield return null;
        }
        ct.position = toPos;
        cam.orthographicSize = toSize;
        if (!zoomIn) _zoomed = false;
    }

    /// <summary>Hiệu ứng "đập vào biển" có sẵn của game gốc (Sign-ConveyorCount/Particles-Parent/Particle-HitToSign).</summary>
    private void PlaySignHit()
    {
        if (roadSign == null) return;
        foreach (Transform t in roadSign.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Particle-HitToSign")) continue;
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.SetActive(true);
            var ps = t.GetComponent<ParticleSystem>();
            if (ps != null) { ps.Clear(true); ps.Play(true); }
            break;   // 1 bộ là đủ
        }
    }

    /// <summary>FX thế giới (sao / khói) tại 1 điểm, tự huỷ.</summary>
    private void SpawnWorldFx(GameObject prefab, Vector3 pos, float scale = 1f)
    {
        if (prefab == null) return;
        GameObject g = Instantiate(prefab, pos, prefab.transform.rotation);
        g.transform.localScale = prefab.transform.localScale * scale;
        foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(true);
        Destroy(g, 3f);
    }

    private Vector2 SignScreen()
    {
        Camera cam = Camera.main;
        Transform t = roadCountText != null ? roadCountText.transform : roadSign;
        return cam != null && t != null ? (Vector2)cam.WorldToScreenPoint(t.position) : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
    }

    /// <summary>Điểm màn hình trên nóc xe (đầu ngón tay đặt vào đây).</summary>
    private Vector2 CarScreen(Transform car)
    {
        Camera cam = Camera.main;
        if (cam == null || car == null) return Vector2.zero;
        return cam.WorldToScreenPoint(car.position + Vector3.up * (_carHeight * 0.5f));
    }

    private static void Toast(string msg)
    {
        if (ToastManager.Instance != null) ToastManager.Instance.ShowToast(msg);
        else Debug.Log("[Booster] " + msg);
    }

    private static readonly List<RaycastResult> UiHits = new();

    private static bool IsPointerOverUI(Vector2 screen)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        UiHits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = screen }, UiHits);
        return UiHits.Count > 0;
    }

    // ================= ĐIỀU KIỆN XE =================

    private bool IsLinked(Transform car) => car != null && _links.ContainsKey(car);
    private static bool IsHiddenCar(Transform car) => car != null && car.Find(HiddenName) != null;

    /// <summary>Xe thường: không item, không ẩn, không link — Shuffle chỉ đụng tới loại này.</summary>
    private bool IsPlainCar(Column col, int i) =>
        i < col.Cars.Count && col.Cars[i] != null && !IsItem(col.Colors[i]) && !IsHiddenCar(col.Cars[i]) && !IsLinked(col.Cars[i]);

    /// <summary>Pick chọn được: xe thường + xe ẩn (không item, không link).</summary>
    private bool IsPickable(Column col, int i) =>
        i < col.Cars.Count && col.Cars[i] != null && !IsItem(col.Colors[i]) && !IsLinked(col.Cars[i]);

    private bool AnyPickable()
    {
        foreach (Column col in _lotCols)
            for (int i = 0; i < col.Cars.Count; i++)
                if (IsPickable(col, i)) return true;
        return false;
    }

    // ================= BỎ QUA DỒN XE =================

    /// <summary>
    /// Chờ xe đang ra khỏi lot qua hết miệng cột (rất nhanh, tối đa 0.6s), rồi đặt ngay mọi xe lot vào ô — bỏ animation dồn.
    /// </summary>
    private IEnumerator SettleLot()
    {
        for (float t = 0f; t < 0.6f && AnyLeavingInMouth(); t += Time.deltaTime) yield return null;
        foreach (Column col in _lotCols)
        {
            if (col.Shift != null) { StopCoroutine(col.Shift); col.Shift = null; }
            col.Leaving.Clear();
            col.ShiftV.Clear();
            col.ShiftPitch.Clear();
            Quaternion rot = Quaternion.LookRotation(Vector3.forward * col.ExitSign, Vector3.up);
            for (int i = 0; i < col.Cars.Count && i < col.Slots.Count; i++)
            {
                if (col.Cars[i] == null) continue;
                col.Cars[i].SetPositionAndRotation(col.Slots[i], rot);
            }
        }
    }

    private bool AnyLeavingInMouth()
    {
        foreach (Column col in _lotCols)
        {
            if (col.Slots.Count == 0) continue;
            float exitedAt = col.Slots[0].z + _carLen * 1.05f;
            foreach (RoadCar rc in col.Leaving)
                if (rc != null && rc.Mode == RoadCar.State.Exiting && rc.transform.position.z < exitedAt) return true;
        }
        return false;
    }

    // ================= SHUFFLE =================

    private List<(Column a, int ia, Column b, int ib)> PlanShuffle()
    {
        var none = new List<(Column, int, Column, int)>();
        // Cột dưới dùng được: row0 là xe thường.
        var heads = new List<Column>();
        foreach (Column col in _lotCols)
            if (col.Cars.Count > 0 && IsPlainCar(col, 0)) heads.Add(col);
        if (heads.Count == 0) return none;

        // Cột road cùng 1 màu, còn thiếu → thiếu ít xe nhất trước.
        var targets = new List<(string color, int need)>();
        foreach (Column col in _cols)
        {
            if (col.Locked || col.Capacity == 0 || col.Reserved == 0) continue;
            string c0 = col.Colors.Count > 0 ? col.Colors[0] : col.Incoming[0].ColorKey;
            if (IsItem(c0)) continue;
            bool one = true;
            foreach (string c in col.Colors) if (c != c0) { one = false; break; }
            foreach (RoadCar rc in col.Incoming) if (rc.ColorKey != c0) { one = false; break; }
            int need = col.Capacity - col.Reserved;
            if (one && need > 0) targets.Add((c0, need));
        }
        targets.Sort((x, y) => x.need.CompareTo(y.need));
        foreach (var t in targets)
        {
            var plan = BuildSwaps(t.color, Mathf.Min(t.need, heads.Count), heads);
            if (plan.Count > 0) return plan;
        }

        // Không có cột road phù hợp (road trống / toàn lẫn màu): đưa màu nhiều nhất ở dưới lên row0.
        var count = new Dictionary<string, int>();
        foreach (Column col in _lotCols)
            for (int i = 0; i < col.Cars.Count; i++)
                if (IsPlainCar(col, i)) count[col.Colors[i]] = (count.TryGetValue(col.Colors[i], out int n) ? n : 0) + 1;
        var colors = new List<string>(count.Keys);
        colors.Sort((x, y) => count[y].CompareTo(count[x]));
        foreach (string c in colors)
        {
            var plan = BuildSwaps(c, Mathf.Min(count[c], heads.Count), heads);
            if (plan.Count > 0) return plan;
        }
        return none;
    }

    /// <summary>Đổi chỗ để có ≥ k cột dưới mang màu <paramref name="color"/> ở row0. Ưu tiên đổi trong cùng cột.</summary>
    private List<(Column a, int ia, Column b, int ib)> BuildSwaps(string color, int k, List<Column> heads)
    {
        var swaps = new List<(Column, int, Column, int)>();
        int have = 0;
        var dests = new List<Column>();
        foreach (Column h in heads)
            if (h.Colors[0] == color) have++;
            else dests.Add(h);
        int want = k - have;
        if (want <= 0) return swaps;

        var sources = new List<(Column col, int i)>();
        foreach (Column col in _lotCols)
            for (int i = 1; i < col.Cars.Count; i++)
                if (col.Colors[i] == color && IsPlainCar(col, i)) sources.Add((col, i));
        if (sources.Count == 0) return swaps;

        // Lượt 1: nguồn nằm ngay trong cột đích (đổi dọc, quãng ngắn).
        for (int d = dests.Count - 1; d >= 0 && swaps.Count < want; d--)
        {
            int s = sources.FindIndex(x => x.col == dests[d]);
            if (s < 0) continue;
            swaps.Add((dests[d], 0, sources[s].col, sources[s].i));
            sources.RemoveAt(s);
            dests.RemoveAt(d);
        }
        // Lượt 2: lấy từ cột khác.
        while (swaps.Count < want && dests.Count > 0 && sources.Count > 0)
        {
            swaps.Add((dests[0], 0, sources[0].col, sources[0].i));
            dests.RemoveAt(0);
            sources.RemoveAt(0);
        }
        return swaps;
    }

    private IEnumerator DoShuffle(List<(Column a, int ia, Column b, int ib)> plan)
    {
        _boosterBusy = true;
        yield return SettleLot();

        var moves = new List<(Transform t, Vector3 from, Vector3 to, float h)>();
        foreach (var (a, ia, b, ib) in plan)
        {
            // Kế hoạch lập trước khi chờ — có thể đã đổi (xe vừa ra); kiểm lại.
            if (ia >= a.Cars.Count || ib >= b.Cars.Count || !IsPlainCar(a, ia) || !IsPlainCar(b, ib)) continue;
            Transform ta = a.Cars[ia], tb = b.Cars[ib];
            (a.Cars[ia], b.Cars[ib]) = (tb, ta);
            (a.Colors[ia], b.Colors[ib]) = (b.Colors[ib], a.Colors[ia]);
            moves.Add((tb, tb.position, a.Slots[ia], shuffleJump.x));          // xe được đưa lên row0: vồng cao
            moves.Add((ta, ta.position, b.Slots[ib], shuffleJump.x * 0.6f));   // xe row0 cũ xuống: vồng thấp hơn (không đâm nhau)
        }

        if (moves.Count > 0) Sfx(AudioKeys.SFX_CAR_PICK);   // xe bật lên đổi chỗ
        float T = Mathf.Max(0.05f, shuffleJump.y);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / T), arc = 4f * (t / T) * (1f - t / T);
            foreach (var m in moves)
                if (m.t != null) m.t.position = Vector3.Lerp(m.from, m.to, u) + Vector3.up * (m.h * arc);
            yield return null;
        }
        foreach (var m in moves)
        {
            if (m.t == null) continue;
            m.t.position = m.to;
            SpawnWorldFx(boosterLandFx, new Vector3(m.to.x, 0.05f, m.to.z));
            Sfx(AudioKeys.SFX_CAR_PARK);   // đáp xuống ô mới (chống spam: nhiều xe đáp cùng lúc chỉ kêu 1 lần)
        }
        // Xe vừa được đưa lên row0: nổ sao báo "đây là nước đi".
        foreach (var (a, ia, _, _) in plan)
            if (ia == 0 && a.Cars.Count > 0 && a.Cars[0] != null) SpawnWorldFx(boosterStarFx, a.Cars[0].position + Vector3.up * 0.5f);
        _boosterBusy = false;
    }

    // ================= PICK =================

    private void EnterPick(Action consume)
    {
        _picking = true;
        _pickConsume = consume;
        StartCoroutine(PickSettle());
        if (boosterBar != null) boosterBar.SetShown(false);
        if (pickBanner != null)
        {
            pickBanner.SetActive(true);
            pickBanner.transform.DOKill();
            pickBanner.transform.localScale = Vector3.one * 0.6f;
            pickBanner.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack);
        }
        if (focusHole != null) focusHole.Focus(LotScreenRect);
        MoveCamera(true);
    }

    private IEnumerator PickSettle()
    {
        _boosterBusy = true;
        yield return SettleLot();
        _boosterBusy = false;
    }

    private void ExitPick(bool instant = false)
    {
        _picking = false;
        _pickConsume = null;
        HideBanner(instant);
        RestorePickView(instant);
    }

    private void HideBanner(bool instant = false)
    {
        if (pickBanner == null || !pickBanner.activeSelf) return;
        pickBanner.transform.DOKill();
        if (instant) pickBanner.SetActive(false);
        else pickBanner.transform.DOScale(0.6f, 0.15f).SetEase(Ease.InBack).OnComplete(() => pickBanner.SetActive(false));
    }

    /// <summary>Trả lại màn hình thường: hiện thanh booster, bỏ phủ tối, camera về chỗ cũ.</summary>
    private void RestorePickView(bool instant = false)
    {
        if (boosterBar != null) boosterBar.SetShown(true);
        if (focusHole != null) focusHole.Release(instant);
        if (!instant && _camHomeSet) MoveCamera(false);
    }

    private void HandlePickTap(Ray ray)
    {
        if (_boosterBusy) return;
        Action consume = _pickConsume;
        bool found = TryFindLotCar(ray, out Column col, out int idx) && IsPickable(col, idx);
        if (!found) { ExitPick(); return; }                                   // trượt → huỷ, không trừ lượt
        if (RoadFull(1)) { ExitPick(); Toast(toastRoadFull); PunchSign(); return; }
        consume?.Invoke();
        _picking = false;
        _pickConsume = null;
        // Chọn xong: bỏ màn tối + banner NGAY; thanh booster & camera đợi bàn tay xong mới trả về.
        HideBanner();
        if (focusHole != null) focusHole.Release();
        StartCoroutine(PickRoutine(col, col.Cars[idx]));
    }

    /// <summary>
    /// Bàn tay bay vào ấn lên xe → row0: xe chạy ra luôn; hàng sau: xe nhảy lên trước row0 (tay bám theo), đáp có bloom
    /// → tay rút đi → trả màn hình thường (camera, phủ tối, thanh booster).
    /// </summary>
    private IEnumerator PickRoutine(Column col, Transform car)
    {
        _boosterBusy = true;
        _boosterAnim = true;
        if (boosterFx != null) yield return boosterFx.HandPress(() => CarScreen(car));
        if (car != null) SpawnWorldFx(boosterStarFx, car.position + Vector3.up * 0.5f);

        int i = car != null ? col.Cars.IndexOf(car) : -1;
        if (i == 0)
        {
            LaunchFromLot(col);
            yield return new WaitForSeconds(0.12f);
        }
        else if (i > 0)
        {
            yield return PickJump(col, i, () => { if (boosterFx != null) boosterFx.HandTo(CarScreen(car)); });
            if (car != null) SpawnWorldFx(boosterLandFx, new Vector3(car.position.x, 0.05f, car.position.z));
        }

        if (boosterFx != null) yield return boosterFx.HandRelease();
        _boosterBusy = false;
        _boosterAnim = false;
        RestorePickView();
    }

    /// <summary>Xe lot dưới con trỏ (raycast mặt phẳng ngang tâm xe).</summary>
    private bool TryFindLotCar(Ray ray, out Column col, out int idx)
    {
        col = null;
        idx = -1;
        if (lot == null || !new Plane(Vector3.up, new Vector3(0f, carY, 0f)).Raycast(ray, out float enter)) return false;
        Vector3 hit = ray.GetPoint(enter);
        int c = ColumnAt(_lotCols, hit, (lot.ColumnSize.x + lot.ColumnSpacingX) * 0.5f);
        if (c < 0) return false;
        col = _lotCols[c];
        float best = (_carLen + lotSpacingY) * 0.5f;
        for (int i = 0; i < col.Cars.Count; i++)
        {
            if (col.Cars[i] == null) continue;
            float d = Mathf.Abs(col.Cars[i].position.z - hit.z);
            if (d <= best) { best = d; idx = i; }
        }
        return idx >= 0;
    }

    /// <summary>Xe ở hàng sau nhảy vồng lên vị trí ngay trước row0, rồi chạy ra road như xe tap thường.</summary>
    private IEnumerator PickJump(Column col, int idx, Action onFrame = null)
    {
        Transform pivot = col.Cars[idx];
        StopWobble(pivot);
        Sfx(AudioKeys.SFX_CAR_PICK);
        col.Cars.RemoveAt(idx);
        col.Colors.RemoveAt(idx);
        SetOutline(pivot, false);
        _idleTime.Remove(pivot);
        _nextPuff.Remove(pivot);
        var car = pivot.GetComponent<RoadCar>();
        _onRoad.Add(car);
        StartShift(col);   // xe phía sau dồn lấp chỗ trống

        if (Ring == null || !_road.GetExitOpeningWorld(out Vector3 openC, out float openHalf)) yield break;
        Lane ring = Ring;
        int k0 = Nearest(ring, new Vector3(col.X, carY, openC.z));
        float holdZ = ring.P[k0].z - _carWidth * (0.5f + holdGap) - _carLen * 0.5f;
        Vector3 from = pivot.position;
        Vector3 to = new Vector3(col.X, carY, Mathf.Min(col.Slots[0].z + _carLen + lotSpacingY, holdZ));

        _boosterBusy = true;   // khoá tap lot trong lúc xe bay (tránh xe row0 lao ra đúng chỗ đáp)
        float T = Mathf.Max(0.05f, pickJump.y);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / T), arc = 4f * (t / T) * (1f - t / T);
            if (pivot != null) pivot.position = Vector3.Lerp(from, to, u) + Vector3.up * (pickJump.x * arc);
            onFrame?.Invoke();
            yield return null;
        }
        _boosterBusy = false;
        if (pivot == null) yield break;
        pivot.position = to;
        onFrame?.Invoke();
        Reveal(pivot);

        List<Vector3> path = BuildLotExitPath(col, to, openC, openHalf, out int join, out int holdIdx, out float mergeLen);
        car.Follow(path, RoadCar.State.Exiting, rc => StartOnLane(rc, ring, join), holdIdx, rc => CanMerge(rc, ring, join, mergeLen));
    }

    private void MoveCamera(bool down)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        // Camera đang đứng yên ở vị trí gốc → ghi nhớ; đang trôi về dở thì giữ vị trí gốc cũ.
        if (!_camHomeSet || (down && _camMove == null)) { _camHome = cam.transform.position; _camHomeSet = true; }
        if (_camMove != null) StopCoroutine(_camMove);
        _camMove = StartCoroutine(CameraTo(cam.transform, down ? _camHome + pickCameraOffset : _camHome));
    }

    private IEnumerator CameraTo(Transform cam, Vector3 target)
    {
        Vector3 from = cam.position;
        float T = Mathf.Max(0.01f, pickCameraTime);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            cam.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / T));
            yield return null;
        }
        cam.position = target;
        _camMove = null;
    }
}
