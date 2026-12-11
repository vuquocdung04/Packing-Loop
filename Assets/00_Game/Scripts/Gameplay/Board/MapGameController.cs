using System;
using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gameplay chạy trên RoadMapBuilder + level JSON (LevelData):
/// - CHỈ tap khu dưới (lot): xe đầu lot chạy lên road. Cột trên road không tap được.
/// - Xe trên road rẽ vào cột có xe cuối cùng màu (ưu tiên cột mà vào là hoàn thành); cột đầy → xe đầu cột bị ĐẨY ra
///   road (chờ ở vạch sát làn, nhập làn khi trống), cả cột dồn lên → phản ứng dây chuyền.
/// - Xe trên làn chạy ngược chiều kim đồng hồ (phải ↑, trên ←, trái ↓, dưới →) trên vòng ngoài.
/// - Đường trong (nối 2 bên vòng ngoài): đường ngang chạy trái → phải, đường dọc trên → dưới. Xe vòng ngoài rẽ vào khi
///   đường đó có cột nhận được màu của nó; có barrier (map bật "Barrier + mũi tên nhập làn") thì bắt buộc rẽ.
/// - Xe chạy qua miệng VÀO của 1 cột: cột còn chỗ và xe cuối cùng màu (hoặc cột trống) → rẽ vào đỗ.
/// - Cột đủ chỗ cùng 1 màu → biến mất (FX), cột trống lại.
/// - Khu dưới (lot): tap → xe đầu chạy lên qua lối ra của road, nhập làn dưới.
/// Đổi level lúc chạy: phím 1..9.
/// </summary>
public partial class MapGameController : MonoBehaviour
{
    [BoxGroup("Level"), LabelText("Level JSON"), SerializeField] private List<TextAsset> levels = new();
    [BoxGroup("Level"), LabelText("Level bắt đầu"), SerializeField, Min(0)] private int startLevel;
    [BoxGroup("Level"), LabelText("Vị trí road khi chơi"), Tooltip("Road của level được dời tới đây (chỉ trong Play mode), các road khác tắt.")]
    [SerializeField] private Vector3 roadPosition = new(0f, 0f, 4.74f);
    [BoxGroup("Level"), LabelText("Tắt khi chơi"), Tooltip("Object cũ (BoardCars, LotCars, RoadLoop, RoadNetwork…) tắt trong Awake.")]
    [SerializeField] private List<GameObject> disableOnPlay = new();

    [BoxGroup("Biển sức chứa road"), LabelText("Chữ n/max"), SerializeField] private TMP_Text roadCountText;   // Sign-ConveyorCount/.../SlotAmountText
    [BoxGroup("Biển sức chứa road"), LabelText("Biển (nảy khi đầy mà tap)"), SerializeField] private Transform roadSign;
    [BoxGroup("Biển sức chứa road"), LabelText("Màu chữ thường"), SerializeField] private Color roadCountColor = Color.white;
    [BoxGroup("Biển sức chứa road"), LabelText("Màu chữ khi đầy"), SerializeField] private Color roadFullColor = new(0.93f, 0.2f, 0.24f);
    [BoxGroup("Biển sức chứa road"), LabelText("Viền road khi đầy"), Tooltip("Tô (nhân) lên viền ngoài road — trắng × màu này.")]
    [SerializeField] private Color curbFullColor = new(1f, 0.32f, 0.38f);
    [BoxGroup("Biển sức chứa road"), LabelText("Nhấp nháy khi đầy (lần/giây)"), SerializeField] private float fullBlinkRate = 2.2f;

    [BoxGroup("UI"), LabelText("Top bar (Level N)"), SerializeField] private GameTopBar topBar;
    [BoxGroup("Thắng"), LabelText("Coin thắng (mặc định)"), Tooltip("Dùng khi JSON level không ghi \"coin\"."), SerializeField, Min(0)]
    private int winCoin = 40;
    [BoxGroup("Thắng"), LabelText("Chờ trước khi hiện WinBox (s)"), Tooltip("Thời gian thật, sau khi cột cuối biến mất."), SerializeField, Min(0f)]
    private float winDelay = 0.6f;
    [BoxGroup("Level"), LabelText("Tốc độ khi khu dưới hết xe"), Tooltip("Time.timeScale khi lot không còn xe nào để tap (xe trên road chạy nốt cho nhanh)."), SerializeField, Min(1f)]
    private float lotEmptyTimeScale = 2f;
    [BoxGroup("Khu dưới"), SerializeField] private ColumnAreaBuilder lot;
    [BoxGroup("Khu dưới"), LabelText("Sức chứa 1 cột"), SerializeField, Min(1)] private int lotCapacity = 3;
    [BoxGroup("Khu dưới"), LabelText("Khe giữa 2 xe (unit)"), SerializeField] private float lotSpacingY = 0.85f;
    [BoxGroup("Khu dưới"), LabelText("Lề lối ra (unit)"), SerializeField] private float lotOpeningMargin = 0.15f;

    [BoxGroup("Xe"), SerializeField, Required] private Mesh carMesh;                 // yedek.001
    [BoxGroup("Xe"), LabelText("Material xe"), Tooltip("CarColor-X, CarColorWindow-X, CarColorHeadlight-X, CarColorTaillight-X, CarWheel, CarBumper.")]
    [SerializeField] private List<Material> carMaterials = new();
    [BoxGroup("Xe"), LabelText("Scale mesh"), SerializeField] private float carScale = 172.73f;
    [BoxGroup("Xe"), LabelText("Độ cao tâm xe (y)"), SerializeField] private float carY = 0.6f;

    [BoxGroup("Obstacle"), LabelText("Barrier chắn miệng cột"), SerializeField] private GameObject blockerPrefab; // ColumnRoadBlocker
    [BoxGroup("Obstacle"), LabelText("Thanh chắn trên: lệch thêm (world)"),
     Tooltip("Cộng thêm vào vị trí thanh chắn ở miệng TRÊN (sau khi đặt mép trong cột). Chỉnh tay cho hợp mắt: (0, 0.19, 0.40).")]
    [SerializeField] private Vector3 topBlockerOffset = new(0f, 0.19f, 0.40f);
    [BoxGroup("Obstacle"), LabelText("Thanh chắn dưới: lệch thêm (world)"), SerializeField] private Vector3 bottomBlockerOffset = Vector3.zero;
    [BoxGroup("Obstacle"), LabelText("Nón"), SerializeField] private GameObject conePrefab;                     // ObstacleCone
    [BoxGroup("Obstacle"), LabelText("Dấu X"), SerializeField] private GameObject crossPrefab;                  // ObstacleCross
    [BoxGroup("Xe ẩn"), LabelText("Sprite đầu xe (mũi xuống)"), SerializeField] private Sprite hiddenFront;     // hidden_car_front
    [BoxGroup("Xe ẩn"), LabelText("Sprite đuôi xe (mũi lên)"), SerializeField] private Sprite hiddenBack;       // hidden_car_back
    [BoxGroup("Xe ẩn"), LabelText("Material sprite"), SerializeField] private Material hiddenMaterial;          // Sprite-Unlit-Default
    [BoxGroup("Xe ẩn"), LabelText("Rộng sprite (× rộng xe)"), SerializeField] private float hiddenWidth = 1.05f;
    [BoxGroup("Xe ẩn"), LabelText("Lệch trên màn hình (world)"), SerializeField] private Vector2 hiddenOffset = Vector2.zero;
    [BoxGroup("Xe ẩn"), LabelText("FX lộ màu"), SerializeField] private GameObject hiddenRevealFx;               // FxHidden


    [Serializable] public struct ColorSprite { public string color; public Sprite sprite; }
    [BoxGroup("Container"), LabelText("Prefab"), SerializeField] private ColumnContainer containerPrefab;        // ColumnContainer
    [BoxGroup("Container"), LabelText("Sticker theo màu xe"), Tooltip("Màu = key xe (phần sau CarColor-). Tên sticker gốc lệch màu giống tên material xe.")]
    [SerializeField] private List<ColorSprite> containerStickers = new();
    [BoxGroup("Container"), LabelText("Rộng (× rộng ô)"), SerializeField] private float containerWidth = 0.92f;
    [BoxGroup("Container"), LabelText("Thời gian lấy đà / nhấc bay"), SerializeField] private Vector2 containerOpenTime = new(0.12f, 0.45f);
    [BoxGroup("Container"), LabelText("Xe hiện cách nhau (s)"), SerializeField] private float containerPopStagger = 0.06f;
    [BoxGroup("Container"), LabelText("FX mở"), SerializeField] private GameObject containerOpenFx;

    [BoxGroup("Link"), LabelText("Mesh vòm (car.007)"), SerializeField] private Mesh linkArchMesh;
    [BoxGroup("Link"), LabelText("Mesh thanh nối (car.005)"), SerializeField] private Mesh linkBarMesh;
    [BoxGroup("Link"), LabelText("Scale vòm (× scale xe)"), SerializeField] private float linkArchScale = 0.993f;
    [BoxGroup("Link"), LabelText("Vòm lệch dọc xe (+ = về mũi)"), SerializeField] private float linkArchOffset = 0f;
    [BoxGroup("Link"), LabelText("Thanh: rộng / dày"), SerializeField] private Vector2 linkBarSize = new(0.3f, 0.06f);
    [BoxGroup("Link"), LabelText("Thanh cao hơn đỉnh vòm"), SerializeField] private float linkBarLift = -0.03f;
    [BoxGroup("Link"), LabelText("Material khi xe ẩn"), SerializeField] private Material linkHiddenMaterial;
    [BoxGroup("Link"), LabelText("FX gỡ link"), SerializeField] private GameObject linkBreakFx;

    [BoxGroup("Hàng chờ khu dưới"), LabelText("Material viền xe"), SerializeField] private Material carOutlineMaterial; // CarOutline
    [BoxGroup("Hàng chờ khu dưới"), LabelText("Khói ống xả"), SerializeField] private GameObject exhaustFx;           // FxExhaust
    [BoxGroup("Hàng chờ khu dưới"), LabelText("Phụt lần đầu sau (s)"), SerializeField] private Vector2 exhaustFirst = new(1.5f, 3f);
    [BoxGroup("Hàng chờ khu dưới"), LabelText("Các lần sau cách (s)"), SerializeField] private Vector2 exhaustEvery = new(2.5f, 5.5f);
    [BoxGroup("Hàng chờ khu dưới"), LabelText("Ống xả: ngang (× rộng xe)"), SerializeField] private float exhaustSide = 0.28f;

    [BoxGroup("Drift vào cột"), LabelText("Khói: tỉ lệ thời gian phát"), Tooltip("1 = phát liên tục (đề xuất); < 1 = ngắt quãng ngẫu nhiên."), Range(0f, 1f), SerializeField]
    private float driftSmokeDuty = 1f;
    [BoxGroup("Drift vào cột"), LabelText("Vệt bánh"), SerializeField] private GameObject driftSkidFx;    // FxDriftSkid
    [BoxGroup("Drift vào cột"), LabelText("Khói"), SerializeField] private GameObject driftSmokeFx;      // FxDriftSmoke
    [BoxGroup("Drift vào cột"), LabelText("Bánh sau: ngang / lùi (× rộng / dài xe)"), SerializeField] private Vector2 driftWheel = new(0.36f, 0.32f);
    [BoxGroup("Drift vào cột"), LabelText("Ngừng khi lệch hướng cột < (độ)"), Tooltip("0 = không dùng."), SerializeField] private float driftStopAngle = 0f;
    [BoxGroup("Drift vào cột"), LabelText("Ngắt khi bánh sau qua miệng cột (unit)"), Tooltip("Miệng cột = chỗ mũi tên tam giác."), SerializeField]
    private float driftPastMouth = 1.4f;   // mũi tên "vào" nằm 0.48–0.76 trong miệng cột → qua mũi tên ~0.6

    [BoxGroup("Key - Lock"), LabelText("Prefab chìa"), SerializeField] private GameObject keyPrefab;     // KeyItem
    [BoxGroup("Key - Lock"), LabelText("Prefab ổ khoá"), SerializeField] private GameObject lockPrefab;  // LockItem
    [BoxGroup("Key - Lock"), LabelText("Xe chở chìa (màu)"), Tooltip("Key màu xe — 'Purple' = xe đen thật (tên rip lệch). Để trống = chỉ có chìa, không xe.")]
    [SerializeField] private string keyCarColor = "Purple";
    [BoxGroup("Key - Lock"), LabelText("Scale chìa"), SerializeField] private float keyScale = 0.55f;
    [BoxGroup("Key - Lock"), LabelText("Nghiêng chìa (độ)"), Tooltip("0 = dựng thẳng, vòng trên, răng dưới-phải (như game gốc).")]
    [SerializeField] private float keyRoll = 0f;
    [BoxGroup("Key - Lock"), LabelText("Scale ổ khoá"), SerializeField] private float lockScale = 0.85f;
    [BoxGroup("Key - Lock"), LabelText("Thời gian bay / độ vồng"), SerializeField] private Vector2 keyFly = new(0.55f, 2.5f);
    [BoxGroup("Key - Lock"), LabelText("FX mở khoá"), SerializeField] private GameObject keyLockFx;

    [BoxGroup("Chạy"), LabelText("Tốc độ tối đa (unit/s)"), SerializeField] private float speed = 12f;
    [BoxGroup("Chạy"), LabelText("Phanh (unit/s²)"), SerializeField] private float brake = 60f;
    [BoxGroup("Chạy"), LabelText("Tốc độ xoay (độ/s)"), SerializeField] private float turnSpeed = 720f;
    [BoxGroup("Chạy"), LabelText("Bán kính cua"), SerializeField] private float turnRadius = 1.2f;
    [BoxGroup("Chạy"), LabelText("Giảm tốc khi cua"), SerializeField] private bool cornerSlow = false;
    [BoxGroup("Chạy"), LabelText("Gia tốc ngang khi cua"), Tooltip("Tốc độ qua cua = √(giá trị này × bán kính). Nhỏ = cua chậm hơn."), SerializeField]
    private float cornerLatAccel = 38f;
    [BoxGroup("Chạy"), LabelText("Tăng tốc (unit/s²)"), Tooltip("Cao = bứt đi gần như ngay (xe từ lot lên / xe bị đẩy ra)."), SerializeField]
    private float accel = 150f;
    [BoxGroup("Chạy"), LabelText("Giảm tốc trước cua (unit/s²)"), SerializeField] private float cornerDecel = 55f;

    [BoxGroup("Dồn xe"), LabelText("Thạch: biên độ"), SerializeField] private float jellyAmp = 0.08f;
    [BoxGroup("Dồn xe"), LabelText("Thạch: thời gian (s)"), SerializeField] private float jellyTime = 0.4f;
    [BoxGroup("Dồn xe"), LabelText("Thạch: số nhịp"), SerializeField] private float jellyWaves = 2.5f;
    [BoxGroup("Chen vào cột"), LabelText("Chạm cản khi tâm cách (× dài xe)"), SerializeField] private float contactLen = 1f;
    [BoxGroup("Chen vào cột"), LabelText("Đà tối thiểu khi đâm"), SerializeField] private float impactMinSpeed = 3f;
    [BoxGroup("Chen vào cột"), LabelText("Tốc độ khi cua vào cột"), SerializeField] private float enterTurnSpeed = 5f;
    [BoxGroup("Chen vào cột"), LabelText("Tốc độ dấn ga khi vào thẳng"), SerializeField] private float enterPushSpeed = 14f;
    [BoxGroup("Chen vào cột"), LabelText("Gia tốc dấn ga"), SerializeField] private float enterAccel = 90f;
    [BoxGroup("Chen vào cột"), LabelText("Khối cột bị đẩy: tốc tối đa"), SerializeField] private float pushSpeed = 14f;
    [BoxGroup("Chen vào cột"), LabelText("Khối cột bị đẩy: gia tốc"), SerializeField] private float pushAccel = 90f;
    [BoxGroup("Chen vào cột"), LabelText("Khối cột bị đẩy: phanh"), SerializeField] private float pushBrake = 70f;
    [BoxGroup("Nhập làn"), LabelText("Vạch chờ cách mép làn (× rộng xe)"), SerializeField] private float holdGap = 0.15f;
    [BoxGroup("Nhập làn"), LabelText("Xe phía sau phải cách (× quãng nhập)"), SerializeField] private float mergeLookBehind = 1f;

    [BoxGroup("Dồn xe"), LabelText("Tốc độ tối đa"), SerializeField] private float shiftSpeed = 9f;
    [BoxGroup("Dồn xe"), LabelText("Tăng tốc"), SerializeField] private float shiftAccel = 45f;
    [BoxGroup("Dồn xe"), LabelText("Phanh"), SerializeField] private float shiftBrake = 35f;
    [BoxGroup("Dồn xe"), LabelText("Xe sau khởi động trễ (s)"), SerializeField] private float shiftStagger = 0.05f;
    [BoxGroup("Dồn xe"), LabelText("Khe với xe vừa ra (× dài xe)"), SerializeField] private float shiftFollowGap = 0.08f;
    [BoxGroup("Dồn xe"), LabelText("Chúi/ngửa thân (độ)"), SerializeField] private float shiftTilt = 4f;

    [BoxGroup("Cột đủ màu"), LabelText("FX biến mất"), SerializeField] private GameObject clearFx;
    [BoxGroup("Cột đủ màu"), SerializeField] private float clearDelay = 0.05f;
    [BoxGroup("Cột đủ màu"), SerializeField] private float clearStagger = 0.04f;
    [BoxGroup("Cột đủ màu"), SerializeField] private float clearShrinkTime = 0.16f;
    [BoxGroup("Cột đủ màu"), SerializeField] private float clearPop = 1.2f;
    [BoxGroup("Cột đủ màu"), SerializeField] private float clearHop = 0.35f;

    // ================= DỮ LIỆU CHẠY =================

    private class Lane
    {
        public List<Vector3> P;
        public float[] S;
        public float Len;
        public bool Closed, Forced;
        public int JoinIdx;                                    // đường trong: chạy hết thì nối vào vòng ngoài tại đây
        public bool[] OnRing;                                  // đường trong: điểm nằm sát làn vòng ngoài
        public readonly Dictionary<int, List<int>> EntryAt = new(); // điểm làn → các cột rẽ vào
        public readonly List<int> EntryCols = new();
        public Func<RoadCar, int, bool> OnPoint;
    }

    private class Column
    {
        public readonly List<Transform> Cars = new();   // 0 = xe đầu (sát miệng ra)
        public readonly List<string> Colors = new();
        public readonly List<RoadCar> Incoming = new();
        public readonly List<RoadCar> Leaving = new();
        public readonly List<Vector3> Slots = new();    // 0 = sát miệng ra
        public readonly Dictionary<Transform, float> ShiftV = new();
        public readonly Dictionary<Transform, float> ShiftPitch = new();
        public Coroutine Shift;
        public bool Clearing, IsLot;
        public int PendingPush;                          // số xe đầu sẽ bị đẩy ra (xe chen vào đang tới, chưa đẩy)
        public float ShiftCap;                           // > 0: cột dồn không nhanh hơn xe đang đẩy (khớp chuyển động)
        public bool Pushed;                              // đang dồn vì bị xe đâm đẩy → cả khối dồn cùng lúc, dừng thì nảy
        public float BlockV;                             // tốc độ chung của khối cột đang bị đẩy
        public RoadCar Pusher;                           // xe đang đẩy: khối bám sát cản xe này (xe quyết định nhịp)
        public float Contact;                            // khoảng tâm–tâm khi chạm cản
        public string Container;                         // != null: container màu này đang phủ cột
        public ColumnContainer ContainerObj;
        public float ExitSign = -1f;                     // hướng z xe rời cột
        public ColumnSide Entry = ColumnSide.Top, Exit = ColumnSide.Bottom;
        public float X;
        public int Index = -1;                           // chỉ số cột trong RoadMapBuilder
        public Lane ExitLane;
        public int ExitNear, ExitJoin;

        public int Capacity => Slots.Count;
        public int Reserved => Cars.Count + Incoming.Count;
        public bool FullOneColor
        {
            get
            {
                if (Capacity == 0 || Reserved < Capacity) return false;
                string c0 = Colors.Count > 0 ? Colors[0] : Incoming[0].ColorKey;
                if (IsItem(c0)) return false; // cột toàn chìa / ổ khoá không tính là đủ màu
                foreach (string c in Colors) if (c != c0) return false;
                foreach (RoadCar rc in Incoming) if (rc.ColorKey != c0) return false;
                return true;
            }
        }
        public bool Locked => Clearing || Container != null || FullOneColor;
        public string TailColor => Incoming.Count > 0 ? Incoming[^1].ColorKey : Colors.Count > 0 ? Colors[^1] : null;
    }

    private RoadMapBuilder _road;
    private readonly List<Lane> _lanes = new();        // 0 = vòng ngoài
    private readonly Dictionary<int, Lane> _branchAt = new(); // điểm vòng ngoài → đường trong bắt đầu ở đó
    private readonly List<Column> _cols = new();
    private readonly List<Column> _lotCols = new();
    private Transform _carRoot;
    private float _carLen = 2f, _carWidth = 1.8f, _carHeight = 1.2f;
    private int _level = -1;
    private readonly Dictionary<string, Material> _mats = new();

    private class Link
    {
        public Transform A, B;
        public readonly List<GameObject> Parts = new();
    }
    private readonly Dictionary<Transform, Link> _links = new();
    private readonly Dictionary<string, List<(Transform car, string color, bool hidden)>> _pendingLinks = new();

    private Lane Ring => _lanes.Count > 0 ? _lanes[0] : null;

    // ================= KHỞI TẠO =================

    private void Awake()
    {
        foreach (GameObject g in disableOnPlay) if (g != null) g.SetActive(false);
        foreach (Material m in carMaterials) if (m != null) _mats[m.name] = m;
        InitBoosters();
    }

    private void Start()
    {
        // Vừa "Khởi động lại" (load lại scene) → vào đúng level đang chơi, không về startLevel.
        // GameConfig bật Testing (Editor, window Packing Loop) → vào level test (1-based).
        GameConfigSO cfg = GameConfigSO.Instance;
        int level = s_restartLevel >= 0 ? s_restartLevel : cfg.Testing ? cfg.LevelTest - 1 : startLevel;
        s_restartLevel = -1;
        LoadLevel(level);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic(AudioKeys.GAMEPLAY_MUSIC);
    }

    private static int s_restartLevel = -1;

    // Fast Play Mode (tắt domain reload) giữ static giữa 2 lần Play → reset để lần Play mới vào đúng level test.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_restartLevel = -1;

    /// <summary>Chơi lại level hiện tại: nhớ level rồi load lại scene qua màn chuyển (SceneTransitionManager).</summary>
    public static void RestartCurrentLevel()
    {
        var mg = FindAnyObjectByType<MapGameController>();
        if (mg != null && mg._level >= 0) s_restartLevel = mg._level;
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.ReloadScene()) return;
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    /// <summary>Sang level kế (vòng lại level đầu khi hết danh sách): load lại scene qua màn chuyển.</summary>
    public static void LoadNextLevel()
    {
        var mg = FindAnyObjectByType<MapGameController>();
        if (mg != null && mg._level >= 0 && mg.levels.Count > 0) s_restartLevel = (mg._level + 1) % mg.levels.Count;
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.ReloadScene()) return;
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    private void ClearLevel()
    {
        StopAllCoroutines();
        _won = false;
        _lost = false;
        SetSpeedUp(false);
        ShowGameUi(true, true);   // level mới: hiện lại UI gameplay (đã ẩn lúc chạy x2)
        ResetBoosters();
        ResetTutorial();
        if (_carRoot != null) Destroy(_carRoot.gameObject);
        RoadCar.Moving.Clear();
        _links.Clear();
        _keyBusy.Clear();
        _roadKeys.Clear();
        _keyCarBody.Clear();
        _wobbles.Clear();
        _jelly.Clear();
        _pushers.Clear();
        _idleTime.Clear();
        _nextPuff.Clear();
        _itemColor.Clear();
        _onRoad.Clear();
        _shownRoadCount = -1;
        if (_signPunch != null) { StopCoroutine(_signPunch); _signPunch = null; }
        if (roadSign != null && _signScale0 != Vector3.zero) roadSign.localScale = _signScale0;
        _lanes.Clear();
        _branchAt.Clear();
        _cols.Clear();
        _lotCols.Clear();
    }

    public void LoadLevel(int index)
    {
        if (levels.Count == 0) return;
        index = Mathf.Clamp(index, 0, levels.Count - 1);
        ClearLevel();
        _level = index;
        if (topBar != null) topBar.SetLevel(index + 1);

        LevelData data = JsonUtility.FromJson<LevelData>(levels[index].text);
        _roadCapacity = Mathf.Max(0, data.roadCapacity);
        _levelCoin = data.coin > 0 ? data.coin : winCoin;
        _road = null;
        foreach (RoadMapBuilder b in FindObjectsByType<RoadMapBuilder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b.Map != null && b.Map.name == data.road) _road = b;
        if (_road == null) { Debug.LogError($"[MapGame] Không thấy RoadMapBuilder có map '{data.road}' trong scene."); return; }
        foreach (RoadMapBuilder b in FindObjectsByType<RoadMapBuilder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            b.gameObject.SetActive(b == _road);
        _road.transform.position = roadPosition;
        _road.EnsureBuilt();
        CollectOuterCurbs();

        _carRoot = new GameObject("LevelCars").transform;
        _carRoot.SetParent(transform, false);
        MeasureCar();
        BuildLanes();
        BuildColumns(data);
        BuildLot(data);
        FinishObstacles(data);
        BuildEntriesAndExits();
        CheckKeys();
        UpdateRoadSign();
        StartTutorial(data);
    }

    // ================= SỨC CHỨA ROAD =================
    // Xe "trên road" = xe đã rời cột (lot hoặc bị đẩy khỏi cột road) và chưa rẽ vào cột nào.
    // Xe rẽ vào cột đầy sẽ đẩy 1 xe ra → tính sẵn xe sắp bị đẩy (PendingPush) để số trên biển không nhảy.

    private readonly HashSet<RoadCar> _onRoad = new();
    private int _roadCapacity, _shownRoadCount = -1;
    private Coroutine _signPunch;
    private Vector3 _signScale0;

    private int RoadCount
    {
        get
        {
            int n = _onRoad.Count;
            foreach (Column c in _cols) n += c.PendingPush;
            return n;
        }
    }

    private bool RoadFull(int adding) => _roadCapacity > 0 && RoadCount + adding > _roadCapacity;

    private bool _testRoadFull;
    private bool IsPlaying => Application.isPlaying;

    [BoxGroup("Biển sức chứa road"), Button("Test: road đầy (bật / tắt)", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    [GUIColor(1f, 0.6f, 0.6f), PropertyTooltip("Giả lập road đầy để xem chữ sign + viền road nhấp nháy đỏ. Chỉ dùng trong Play mode.")]
    private void TestRoadFull()
    {
        _testRoadFull = !_testRoadFull;
        Debug.Log($"[MapGame] Test road đầy: {(_testRoadFull ? "BẬT" : "TẮT")}");
    }

    private void UpdateRoadSign()
    {
        int n = RoadCount;
        bool full = (_roadCapacity > 0 && n >= _roadCapacity) || _testRoadFull;
        if (roadCountText != null && n != _shownRoadCount)
        {
            _shownRoadCount = n;
            roadCountText.text = _roadCapacity > 0 ? $"{n}/{_roadCapacity}" : n.ToString();
        }
        UpdateFullBlink(full);
    }

    // ================= ĐẦY ROAD: NHẤP NHÁY ĐỎ =================

    private readonly List<Renderer> _outerCurbs = new();
    private MaterialPropertyBlock _curbBlock;
    private bool _blinking;
    private float _blinkTime;
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    /// <summary>Mọi viền của road đang chơi (vòng ngoài + đảo bên trong, mặt trên + thành bên) — để tô đỏ khi đầy.</summary>
    private void CollectOuterCurbs()
    {
        SetCurbTint(Color.white);
        _outerCurbs.Clear();
        if (_road == null) return;
        foreach (MeshRenderer r in _road.GetComponentsInChildren<MeshRenderer>(true))
            if (r.name.StartsWith("Curb-")) _outerCurbs.Add(r);   // viền ngoài + viền đảo bên trong (+ thành bên)
        _blinking = false;
        if (roadCountText != null) roadCountText.color = roadCountColor;
    }

    /// <summary>Road đầy: chữ sign + viền ngoài road nhấp nháy trắng ↔ đỏ cùng nhịp. Hết đầy → trả màu thường.</summary>
    private void UpdateFullBlink(bool full)
    {
        if (!full)
        {
            if (!_blinking) return;
            _blinking = false;
            if (roadCountText != null) roadCountText.color = roadCountColor;
            SetCurbTint(Color.white);
            return;
        }
        if (!_blinking) { _blinking = true; _blinkTime = 0f; }
        _blinkTime += Time.deltaTime;
        // Bắt đầu ở đỏ đậm (k = 1), dao động mượt.
        float k = 0.5f + 0.5f * Mathf.Cos(_blinkTime * fullBlinkRate * Mathf.PI * 2f);
        if (roadCountText != null) roadCountText.color = Color.Lerp(roadCountColor, roadFullColor, k);
        SetCurbTint(Color.Lerp(Color.white, curbFullColor, k));
    }

    private void SetCurbTint(Color c)
    {
        _curbBlock ??= new MaterialPropertyBlock();
        foreach (Renderer r in _outerCurbs)
        {
            if (r == null) continue;
            r.GetPropertyBlock(_curbBlock);
            _curbBlock.SetColor(ColorId, c);
            r.SetPropertyBlock(_curbBlock);
        }
    }

    /// <summary>Road đầy mà vẫn tap → biển nảy nhẹ báo hiệu.</summary>
    private static void Sfx(string key)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(key);
    }

    private void PunchSign()
    {
        Sfx(AudioKeys.SFX_UNSELECTABLE);   // tap mà road đầy → âm "không đi được"
        if (roadSign == null) return;
        if (_signScale0 == Vector3.zero) _signScale0 = roadSign.localScale;
        if (_signPunch != null) StopCoroutine(_signPunch);
        _signPunch = StartCoroutine(PunchSignRoutine());
    }

    private IEnumerator PunchSignRoutine()
    {
        const float T = 0.35f;
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float u = t / T;
            roadSign.localScale = _signScale0 * (1f + 0.18f * Mathf.Sin(u * Mathf.PI * 3f) * (1f - u));
            yield return null;
        }
        roadSign.localScale = _signScale0;
        _signPunch = null;
    }

    private void MeasureCar()
    {
        Transform t = MakeCarObject("Measure", Vector3.zero, Vector3.back, _carRoot);
        Renderer r = t.GetComponentInChildren<Renderer>();
        _carLen = r.bounds.size.z;
        _carWidth = r.bounds.size.x;
        _carHeight = r.bounds.size.y;
        DestroyImmediate(t.gameObject);
    }

    /// <summary>Pivot ở tâm xe, forward = mũi xe; con "Mesh" là mesh xe (gốc xoay (270,180,0) = mũi xuống màn hình).</summary>
    private Transform MakeCarObject(string color, Vector3 pos, Vector3 nose, Transform parent)
    {
        var pivot = new GameObject($"Car-{color}").transform;
        pivot.SetParent(parent, false);
        pivot.SetPositionAndRotation(pos, Quaternion.LookRotation(nose, Vector3.up));
        var mesh = new GameObject("Mesh");
        mesh.transform.SetParent(pivot, false);
        mesh.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.back)) * Quaternion.Euler(270f, 180f, 0f);
        mesh.transform.localScale = Vector3.one * carScale;
        mesh.AddComponent<MeshFilter>().sharedMesh = carMesh;
        var mr = mesh.AddComponent<MeshRenderer>();
        mr.sharedMaterials = CarMats(color);
        mesh.transform.position -= mr.bounds.center - pos; // tâm xe trùng pivot

        // Viền đen (bật khi xe đứng hàng 0 khu dưới — xe sắp được tap).
        if (carOutlineMaterial != null)
        {
            var o = new GameObject(OutlineName);
            o.transform.SetParent(mesh.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = OutlineMesh();
            var or = o.AddComponent<MeshRenderer>();
            var om = new Material[carMesh.subMeshCount];
            for (int i = 0; i < om.Length; i++) om[i] = carOutlineMaterial;
            or.sharedMaterials = om;
            or.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            o.SetActive(false);
        }
        return pivot;
    }

    private const string OutlineName = "Outline";
    private Mesh _outlineMesh;

    /// <summary>
    /// Bản sao mesh xe với pháp tuyến làm mượt (trung bình các đỉnh trùng vị trí) — viền nở theo pháp tuyến không bị
    /// đứt ở cạnh gãy / chỗ nối các mảnh. Tạo 1 lần, dùng chung.
    /// </summary>
    private Mesh OutlineMesh()
    {
        if (_outlineMesh != null) return _outlineMesh;
        Vector3[] v = carMesh.vertices, n = carMesh.normals;
        var sum = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1e5f), Mathf.RoundToInt(p.y * 1e5f), Mathf.RoundToInt(p.z * 1e5f));
        for (int i = 0; i < v.Length; i++)
        {
            Vector3Int k = Key(v[i]);
            sum[k] = (sum.TryGetValue(k, out Vector3 s) ? s : Vector3.zero) + (i < n.Length ? n[i] : Vector3.zero);
        }
        var sn = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) sn[i] = sum[Key(v[i])].normalized;
        _outlineMesh = new Mesh { name = carMesh.name + "_Outline", indexFormat = carMesh.indexFormat };
        _outlineMesh.vertices = v;
        _outlineMesh.normals = sn;
        _outlineMesh.subMeshCount = carMesh.subMeshCount;
        for (int s = 0; s < carMesh.subMeshCount; s++) _outlineMesh.SetTriangles(carMesh.GetTriangles(s), s);
        _outlineMesh.RecalculateBounds();
        return _outlineMesh;
    }

    private static void SetOutline(Transform car, bool on)
    {
        if (car == null) return;
        Transform o = car.Find("Mesh/" + OutlineName);
        if (o != null && o.gameObject.activeSelf != on) o.gameObject.SetActive(on);
    }

    private Material[] CarMats(string color) => new[]
    {
        Mat("CarColor-" + color), Mat("CarColorWindow-" + color), Mat("CarColorHeadlight-" + color),
        Mat("CarColorTaillight-" + color), Mat("CarWheel"), Mat("CarBumper"),
    };

    private Material Mat(string n) => _mats.TryGetValue(n, out Material m) ? m : null;

    private const string KeyColor = "Key", LockColor = "Lock";
    private static bool IsItem(string color) => color == KeyColor || color == LockColor;

    /// <summary>"?Red" trong JSON = xe đỏ đang ẩn. "Key" = xe chở chìa (cột road), "Lock" = ổ khoá (lot).</summary>
    private Transform SpawnCar(string raw, Vector3 pos, Vector3 nose, out string color)
    {
        // "Blue+Key:Red" = xe xanh chở chìa đỏ (giao chìa xong thành xe xanh thường). "Key:Red" = xe mặc định (keyCarColor).
        int plus = raw.IndexOf("+" + KeyColor, StringComparison.Ordinal);
        if (plus > 0) { color = KeyColor; return SpawnKey(pos, nose, ItemColor(raw), raw.Substring(0, plus).Trim()); }
        if (raw.StartsWith(KeyColor))
        {
            Debug.LogWarning($"[MapGame] '{raw}': cú pháp cũ → xe đen thừa (không thuộc màu nào), giao chìa xong biến mất. Nên dùng 'Màu+{raw}' (vd 'Blue+{raw}').");
            color = KeyColor;
            return SpawnKey(pos, nose, ItemColor(raw), null);
        }
        if (raw.StartsWith(LockColor)) { color = LockColor; return SpawnLock(pos, ItemColor(raw)); }
        bool hidden = raw.StartsWith("?");
        color = hidden ? raw.Substring(1) : raw;
        Transform t = MakeCarObject(color, pos, nose, _carRoot);
        var rc = t.gameObject.AddComponent<RoadCar>();
        rc.Setup(color, speed, turnSpeed, brake, _carLen, _carWidth);
        rc.SetDriving(cornerSlow, cornerLatAccel, accel, cornerDecel);
        if (hidden) Hide(t, nose);
        return t;
    }

    private const string HiddenName = "Hidden";

    /// <summary>
    /// Xe ẩn như game gốc: tắt mesh xe, phủ sprite xe tím có dấu "?" (vẽ sẵn theo góc camera) quay thẳng về camera.
    /// Mũi xe hướng lên màn hình → thấy đuôi xe (hidden_car_back), hướng xuống → đầu xe (hidden_car_front).
    /// </summary>
    private void Hide(Transform car, Vector3 nose)
    {
        Sprite sprite = nose.z > 0f ? hiddenBack : hiddenFront;
        if (sprite == null) return;
        foreach (MeshRenderer mr in car.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
        Camera cam = Camera.main;
        Quaternion rot = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
        var go = new GameObject(HiddenName);
        go.transform.SetParent(car, false);
        go.transform.rotation = rot;
        // Camera orthographic → đẩy về phía camera không đổi vị trí trên màn hình, chỉ để không bị mặt đường cắt.
        go.transform.position = car.position + rot * new Vector3(hiddenOffset.x, hiddenOffset.y, -1.5f);
        go.transform.localScale = Vector3.one * (_carWidth * hiddenWidth / sprite.bounds.size.x);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (hiddenMaterial != null) sr.sharedMaterial = hiddenMaterial;
        sr.sortingOrder = 15;
    }

    /// <summary>Xe ẩn rời cột → lộ màu thật.</summary>
    private void Reveal(Transform car)
    {
        Transform h = car.Find(HiddenName);
        if (h == null) return;
        DestroyImmediate(h.gameObject);
        foreach (MeshRenderer mr in car.GetComponentsInChildren<MeshRenderer>()) mr.enabled = true;
        if (hiddenRevealFx != null) Destroy(Instantiate(hiddenRevealFx, car.position + Vector3.up * 0.5f, Quaternion.identity), 3f);
    }

    private void BuildLanes()
    {
        foreach (RoadMapBuilder.LaneInfo info in _road.GetLanesWorld())
        {
            var lane = new Lane { P = info.Points, Closed = info.Closed, Forced = info.Forced };
            for (int i = 0; i < lane.P.Count; i++) lane.P[i] = new Vector3(lane.P[i].x, carY, lane.P[i].z);
            if (lane.Closed && SignedArea(lane.P) < 0f) lane.P.Reverse(); // ngược chiều kim đồng hồ trên màn hình
            lane.S = new float[lane.P.Count];
            for (int i = 0; i < lane.P.Count; i++)
            {
                lane.S[i] = lane.Len;
                if (i + 1 < lane.P.Count || lane.Closed) lane.Len += Vector3.Distance(lane.P[i], lane.P[(i + 1) % lane.P.Count]);
            }
            Lane l = lane;
            lane.OnPoint = (rc, i) => OnLanePoint(l, rc, i);
            _lanes.Add(lane);
        }

        // Đường trong: điểm rẽ trên vòng ngoài (gần điểm đầu) + điểm nhập lại (sau điểm cuối).
        for (int k = 1; k < _lanes.Count; k++)
        {
            Lane l = _lanes[k];
            l.OnRing = new bool[l.P.Count];
            for (int i = 0; i < l.P.Count; i++) l.OnRing[i] = (Ring.P[Nearest(Ring, l.P[i])] - l.P[i]).sqrMagnitude < Sq(_carWidth * 0.3f);
            int b = Nearest(Ring, l.P[0]);
            _branchAt[b] = l;
            l.JoinIdx = (Nearest(Ring, l.P[^1]) + 1) % Ring.P.Count;
        }
    }

    private static float SignedArea(List<Vector3> p)
    {
        float a = 0f;
        for (int i = 0; i < p.Count; i++) { Vector3 u = p[i], v = p[(i + 1) % p.Count]; a += u.x * v.z - v.x * u.z; }
        return a * 0.5f;
    }

    private static int Nearest(Lane l, Vector3 p)
    {
        int best = 0;
        float d = float.MaxValue;
        for (int i = 0; i < l.P.Count; i++)
        {
            float e = (l.P[i] - p).sqrMagnitude;
            if (e < d) { d = e; best = i; }
        }
        return best;
    }

    private void BuildColumns(LevelData data)
    {
        for (int i = 0; i < _road.ColumnCount; i++)
        {
            var col = new Column { Entry = _road.ColumnEntry(i), Exit = _road.ColumnExit(i), Index = i };
            bool exitTop = col.Exit == ColumnSide.Top;
            col.ExitSign = exitTop ? 1f : -1f;
            int n = _road.SlotsInColumn(i);
            for (int s = 0; s < n; s++)
            {
                Vector3 p = _road.GetSlotCenterWorld(i, exitTop ? n - 1 - s : s);
                col.Slots.Add(new Vector3(p.x, carY, p.z));
            }
            col.X = col.Slots.Count > 0 ? col.Slots[0].x : 0f;
            _cols.Add(col);
            SetColumnArrows(col, true); // level trước có thể đã ẩn
        }

        _pendingLinks.Clear();
        foreach (LevelData.ColumnData cd in data.columns)
        {
            int ci = _road.FindColumn(cd.x, cd.y);
            if (ci < 0) { Debug.LogWarning($"[MapGame] Ô ({cd.x},{cd.y}) không thuộc cột nào của {data.road}."); continue; }
            Column col = _cols[ci];
            if (cd.blocked)
            {
                BlockColumn(col);
                continue;
            }
            foreach (string raw in cd.cars)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                if (col.Cars.Count >= col.Capacity) { Debug.LogWarning($"[MapGame] Cột ({cd.x},{cd.y}) quá {col.Capacity} xe."); break; }
                AddCar(col, raw, Vector3.forward * col.ExitSign);
            }
        }
    }

    /// <summary>Spec xe JSON: [?]Màu[#linkId]. Thêm vào cuối cột, ghi nhận link chờ ghép.</summary>
    private void AddCar(Column col, string raw, Vector3 nose)
    {
        string spec = raw, linkId = null;
        int h = spec.IndexOf('#');
        if (h >= 0) { linkId = spec.Substring(h + 1); spec = spec.Substring(0, h); }
        Transform t = SpawnCar(spec, col.Slots[col.Cars.Count], nose, out string real);
        col.Cars.Add(t);
        col.Colors.Add(real);
        if (string.IsNullOrEmpty(linkId)) return;
        if (!_pendingLinks.TryGetValue(linkId, out var list)) _pendingLinks[linkId] = list = new();
        list.Add((t, real, spec.StartsWith("?")));
    }

    private bool InLot(Transform car)
    {
        foreach (Column c in _lotCols) if (c.Cars.Contains(car)) return true;
        return false;
    }

    /// <summary>Sau khi có đủ xe road + lot: ghép link, rồi mới đóng container (container ẩn xe bên trong, kể cả phần link).</summary>
    private void FinishObstacles(LevelData data)
    {
        foreach (var kv in _pendingLinks)
        {
            if (kv.Value.Count != 2) { Debug.LogWarning($"[MapGame] Link '#{kv.Key}' cần đúng 2 xe (đang có {kv.Value.Count})."); continue; }
            // Link chỉ có ở khu dưới (lot) — cột road không tap được nên link trên road bỏ.
            if (!InLot(kv.Value[0].car) || !InLot(kv.Value[1].car)) { Debug.LogWarning($"[MapGame] Link '#{kv.Key}' chỉ dùng cho xe ở lot — bỏ qua."); continue; }
            CreateLink(kv.Value[0], kv.Value[1]);
        }
        _pendingLinks.Clear();

        foreach (LevelData.ColumnData cd in data.columns)
        {
            if (cd.blocked || string.IsNullOrEmpty(cd.container)) continue;
            int ci = _road.FindColumn(cd.x, cd.y);
            if (ci >= 0) CloseContainer(_cols[ci], cd.container);
        }
    }

    // ================= LINK =================

    /// <summary>
    /// 2 xe nối nhau (như Connected Car gốc): mỗi xe có vòm (car.007) chụp qua nóc màu xe đó, thanh dẹt (car.005) nối 2 đỉnh vòm,
    /// mỗi nửa thanh màu xe bên đó. Chỉ ra được khi cả 2 cùng là xe đầu cột — tap 1 bên, cả 2 cùng ra, link gỡ.
    /// </summary>
    private void CreateLink((Transform car, string color, bool hidden) a, (Transform car, string color, bool hidden) b)
    {
        if (linkArchMesh == null || linkBarMesh == null) return;
        var link = new Link { A = a.car, B = b.car };
        // Vòm + nửa thanh trên mỗi xe mang màu CHÍNH xe đó (vàng–tím: xe vàng đeo đồ vàng, xe tím đeo đồ tím).
        Vector3 topA = AddArch(link, a.car, a.color, a.hidden);
        Vector3 topB = AddArch(link, b.car, b.color, b.hidden);
        float y = Mathf.Max(topA.y, topB.y) + linkBarLift;
        topA.y = topB.y = y;
        Vector3 mid = (topA + topB) * 0.5f;
        AddBarHalf(link, a.car, topA, mid, a.hidden ? linkHiddenMaterial : Mat("CarColor-" + a.color));
        AddBarHalf(link, b.car, topB, mid, b.hidden ? linkHiddenMaterial : Mat("CarColor-" + b.color));
        _links[a.car] = link;
        _links[b.car] = link;
    }

    /// <summary>Vòm qua nóc xe, chân chạm mặt đường. Trả về đỉnh vòm (world).</summary>
    private Vector3 AddArch(Link link, Transform car, string color, bool hidden)
    {
        float ground = car.position.y - _carHeight * 0.5f; // pivot = tâm bounds xe
        var go = new GameObject("LinkArch");
        go.transform.SetParent(car, false);
        go.transform.localRotation = Quaternion.Euler(270f, 0f, 0f); // bề rộng vòm ngang thân xe, cao theo trục y
        go.transform.localScale = Vector3.one * (carScale * linkArchScale);
        go.transform.localPosition = new Vector3(0f, 0f, linkArchOffset);
        go.AddComponent<MeshFilter>().sharedMesh = linkArchMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = hidden ? linkHiddenMaterial : Mat("CarColor-" + color);
        go.transform.position += Vector3.up * (ground - mr.bounds.min.y);
        link.Parts.Add(go);
        Bounds bb = mr.bounds;
        return new Vector3(bb.center.x, bb.max.y, bb.center.z);
    }

    private void AddBarHalf(Link link, Transform car, Vector3 from, Vector3 to, Material mat)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1e-3f) return;
        var go = new GameObject("LinkBar");
        go.transform.SetParent(car, true);
        go.transform.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(Vector3.up, d / len)); // y = dọc thanh, z = lên (thanh nằm dẹt)
        Vector3 ms = linkBarMesh.bounds.size;
        go.transform.localScale = Vector3.one;
        Vector3 want = new Vector3(linkBarSize.x / ms.x, len / ms.y, linkBarSize.y / ms.z);
        Vector3 ps = car.lossyScale;
        go.transform.localScale = new Vector3(want.x / ps.x, want.y / ps.y, want.z / ps.z);
        go.AddComponent<MeshFilter>().sharedMesh = linkBarMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        link.Parts.Add(go);
    }

    private void Unlink(Link link)
    {
        _links.Remove(link.A);
        _links.Remove(link.B);
        Vector3 mid = (link.A.position + link.B.position) * 0.5f + Vector3.up * 1.2f;
        foreach (GameObject g in link.Parts) if (g != null) Destroy(g);
        link.Parts.Clear();
        if (linkBreakFx != null) Destroy(Instantiate(linkBreakFx, mid, linkBreakFx.transform.rotation), 3f);
    }

    // ================= KEY / LOCK =================
    // Key: chiếm 1 ô cột road như xe (dồn như xe) nhưng KHÔNG tap được khi đứng đầu cột.
    // Lock: chiếm 1 ô cột lot, chặn tap cột lot đó.
    // Key ở đầu cột road + Lock ở hàng 0 cột lot (cả 2 đứng yên) → chìa bay thẳng vào ổ, cả 2 biến mất, 2 cột dồn lên.

    private const string KeyVisualName = "KeyVisual";
    private const string ItemMaterialName = "Lock_Key"; // phần vàng của chìa / ổ khoá gốc → tô màu
    private readonly HashSet<Transform> _keyBusy = new();
    private readonly List<RoadCar> _roadKeys = new();   // xe chở chìa đang chạy trên road
    private readonly Dictionary<Transform, string> _keyCarBody = new();   // xe chở chìa có màu thật ("Blue+Key:Red") → "Blue"
    private readonly Dictionary<Transform, string> _itemColor = new();

    /// <summary>"Key:Yellow" / "Lock:Red" → màu (key xe); không ghi màu = Yellow.</summary>
    private static string ItemColor(string raw)
    {
        int i = raw.IndexOf(':');
        return i >= 0 && i + 1 < raw.Length ? raw.Substring(i + 1).Trim() : "Yellow";
    }

    /// <summary>Đổi material phần vàng (Lock_Key) sang material thân xe màu đó.</summary>
    private void TintItem(GameObject go, string color)
    {
        Material m = Mat("CarColor-" + color);
        if (m == null) return;
        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] ms = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < ms.Length; i++)
                if (ms[i] != null && ms[i].name.StartsWith(ItemMaterialName)) { ms[i] = m; changed = true; }
            if (changed) r.sharedMaterials = ms;
        }
    }

    /// <param name="carColor">Màu thật của xe chở (null = xe mặc định keyCarColor, giao chìa xong thì biến mất như cũ).</param>
    private Transform SpawnKey(Vector3 pos, Vector3 nose, string color, string carColor)
    {
        Transform t;
        string body = !string.IsNullOrEmpty(carColor) ? carColor : keyCarColor;
        if (!string.IsNullOrEmpty(body))
        {
            t = MakeCarObject(body, pos, nose, _carRoot);
            t.name = "Car-Key";
        }
        else
        {
            t = new GameObject("Key").transform;
            t.SetParent(_carRoot, false);
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(nose, Vector3.up));
        }
        if (keyPrefab != null)
        {
            Camera cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
            GameObject k = Instantiate(keyPrefab, t);
            k.name = KeyVisualName;
            // Mặt chìa quay về camera, dựng thẳng như game gốc; nổi trên nóc xe, đẩy về phía camera cho khỏi lẹm thân xe.
            k.transform.rotation = camRot * Quaternion.Euler(0f, 0f, keyRoll) * Quaternion.Euler(0f, 90f, 0f);
            k.transform.localScale = Vector3.one * keyScale;
            Renderer kr = k.GetComponentInChildren<MeshRenderer>();
            Vector3 want = pos + Vector3.up * (_carHeight * 0.5f + 0.15f) - camRot * new Vector3(0f, 0f, 1f);
            if (kr != null) k.transform.position += want - kr.bounds.center;
            TintItem(k, color);
        }
        t.name = "Key-" + color;
        _itemColor[t] = color;
        if (!string.IsNullOrEmpty(carColor)) _keyCarBody[t] = carColor;
        // Xe chở chìa chạy được trên road (khi bị đẩy ra khỏi cột) nhưng CÒN CHÌA thì không đỗ vào cột (chạy vòng tới khi giao).
        var krc = t.gameObject.AddComponent<RoadCar>();
        krc.Setup(KeyColor, speed, turnSpeed, brake, _carLen, _carWidth);
        krc.SetDriving(cornerSlow, cornerLatAccel, accel, cornerDecel);
        return t;
    }

    private Transform SpawnLock(Vector3 pos, string color)
    {
        var t = new GameObject("Lock-" + color).transform;
        t.SetParent(_carRoot, false);
        t.SetPositionAndRotation(pos, Quaternion.identity);
        _itemColor[t] = color;
        if (lockPrefab == null) return t;
        GameObject l = Instantiate(lockPrefab, t);
        l.transform.localScale = Vector3.one * lockScale;
        TintItem(l, color);
        // Ổ khoá nằm ngửa trên mặt đường, tâm hình vào tâm ô.
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshRenderer r in l.GetComponentsInChildren<MeshRenderer>())
        {
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        float ground = pos.y - _carHeight * 0.5f;
        if (!first) l.transform.position += new Vector3(pos.x - b.center.x, ground + 0.02f - b.min.y, pos.z - b.center.z);
        return t;
    }

    private static bool Settled(Column c) =>
        c.Shift == null && c.Cars.Count > 0 && c.Slots.Count > 0 && (c.Cars[0].position - c.Slots[0]).sqrMagnitude < 0.01f;

    /// <summary>
    /// Chìa chỉ có tác dụng khi xe chở chìa đã bị đẩy ra road và đang chạy vòng: gặp ổ khoá CÙNG MÀU đứng yên ở hàng 0 lot
    /// thì chìa bay vào. Chưa có ổ → chìa cứ trên nóc xe chạy vòng.
    /// </summary>
    private void CheckKeys()
    {
        for (int i = _roadKeys.Count - 1; i >= 0; i--)
        {
            RoadCar kc = _roadKeys[i];
            if (kc == null) { _roadKeys.RemoveAt(i); continue; }
            if (kc.Mode != RoadCar.State.Looping || _keyBusy.Contains(kc.transform)) continue;
            _itemColor.TryGetValue(kc.transform, out string keyColor);
            Column lc = null;
            foreach (Column c in _lotCols)
            {
                if (!Settled(c) || c.Colors[0] != LockColor || _keyBusy.Contains(c.Cars[0])) continue;
                _itemColor.TryGetValue(c.Cars[0], out string lockColor);
                if (lockColor == keyColor) { lc = c; break; }
            }
            if (lc == null) continue;
            _roadKeys.RemoveAt(i);
            _keyBusy.Add(kc.transform);
            _keyBusy.Add(lc.Cars[0]);
            StartCoroutine(KeyToLock(kc, lc));
        }
    }

    private IEnumerator KeyToLock(RoadCar kc, Column lc)
    {
        Transform keyCar = kc.transform, lockT = lc.Cars[0];
        Transform key = keyCar.Find(KeyVisualName);

        // Xe có màu thật ("Blue+Key:Red"): chìa nhảy khỏi nóc, xe CỨ CHẠY TIẾP — giao xong thành xe thường.
        // Xe mặc định ("Key:Red", xe đen không có cột nào nhận): dừng lại và biến mất như cũ.
        bool keepCar = _keyCarBody.TryGetValue(keyCar, out string body);
        if (key != null) key.SetParent(_carRoot, true);
        if (!keepCar)
        {
            kc.Park();
            _onRoad.Remove(kc);
            if (!string.IsNullOrEmpty(keyCarColor)) StartCoroutine(PopAndVanish(keyCar));
        }

        // Chìa bay vồng vào ổ khoá, xoay thẳng lại, nhỏ dần chút.
        if (key != null)
        {
            Camera cam = Camera.main;
            Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.Euler(65f, 0f, 0f);
            Vector3 p0 = key.position, s0 = key.localScale;
            Quaternion r0 = key.rotation, r1 = camRot * Quaternion.Euler(0f, 90f, 0f);
            Vector3 p1 = lockT.position + Vector3.up * 0.3f - camRot * new Vector3(0f, 0f, 1.2f);
            float T = Mathf.Max(0.05f, keyFly.x);
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float u = t / T, e = u * u * (3f - 2f * u);
                key.position = Vector3.Lerp(p0, p1, e) + Vector3.up * (keyFly.y * Mathf.Sin(u * Mathf.PI));
                key.rotation = Quaternion.Slerp(r0, r1, e);
                key.localScale = s0 * Mathf.Lerp(1f, 0.8f, e);
                yield return null;
            }
            key.position = p1;
        }

        // Mở khoá: quai bật lên, rồi cả chìa + ổ phình nhẹ và thu về 0.
        Sfx(AudioKeys.SFX_KEY_UNLOCK);   // chìa cắm vào ổ, quai bật
        Transform shackle = FindDeep(lockT, "Lock_Circular_Part_M");
        if (shackle != null)
        {
            Vector3 sp = shackle.position;
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                shackle.position = sp + Vector3.forward * (0.35f * lockScale * t / 0.12f); // quai nằm phía trên màn hình (+z)
                yield return null;
            }
        }
        if (keyLockFx != null) Destroy(Instantiate(keyLockFx, lockT.position + Vector3.up * 0.5f, keyLockFx.transform.rotation), 3f);
        Vector3 ls0 = lockT.localScale, ks0 = key != null ? key.localScale : Vector3.one;
        const float pop = 0.22f;
        for (float t = 0f; t < pop; t += Time.deltaTime)
        {
            float u = t / pop, k = u < 0.35f ? Mathf.Lerp(1f, 1.15f, u / 0.35f) : Mathf.Lerp(1.15f, 0f, (u - 0.35f) / 0.65f);
            lockT.localScale = ls0 * k;
            if (key != null) key.localScale = ks0 * k;
            yield return null;
        }

        int li = lc.Cars.IndexOf(lockT);
        if (li >= 0) { lc.Cars.RemoveAt(li); lc.Colors.RemoveAt(li); }
        _keyBusy.Remove(keyCar);
        _keyBusy.Remove(lockT);
        _itemColor.Remove(keyCar);
        _itemColor.Remove(lockT);
        _keyCarBody.Remove(keyCar);
        if (key != null) Destroy(key.gameObject);
        Destroy(lockT.gameObject);
        if (keepCar)
        {
            // Thành xe thường màu thật: lần tới chạy qua cột hợp màu sẽ rẽ vào đỗ.
            if (kc != null) { kc.SetColorKey(body); kc.name = "Car-" + body; }
        }
        else if (keyCar != null) Destroy(keyCar.gameObject, clearShrinkTime + 0.1f);
        StartShift(lc);
        CheckKeys();
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    // ================= CONTAINER =================

    /// <summary>
    /// Container phủ kín cột (2 miệng), sticker màu trên nóc. Xe bên trong ẩn hẳn; cột không tap / không nhận xe.
    /// Có cột cùng màu sticker được clear → container mở, lộ xe, cột hoạt động bình thường.
    /// </summary>
    private void CloseContainer(Column col, string color)
    {
        if (containerPrefab == null || col.Slots.Count == 0) return;
        col.Container = color;
        foreach (Transform car in col.Cars) car.gameObject.SetActive(false);

        Vector3 top = _road.GetColumnMouthWorld(col.Index, true), bottom = _road.GetColumnMouthWorld(col.Index, false);
        Vector3 c = (top + bottom) * 0.5f;
        // Đầu container (cửa) quay về miệng ra của cột.
        Quaternion rot = Quaternion.LookRotation(Vector3.forward * col.ExitSign, Vector3.up);
        ColumnContainer box = Instantiate(containerPrefab, new Vector3(c.x, carY, c.z), rot, _carRoot);
        Sprite sticker = null;
        foreach (ColorSprite cs in containerStickers) if (cs.color == color) { sticker = cs.sprite; break; }
        box.Fit(Mathf.Abs(top.z - bottom.z), _road.SlotSizeWorld.x * containerWidth, sticker);
        col.ContainerObj = box;
    }

    private IEnumerator ClearAfterPop(Column col, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!col.Clearing && col.Incoming.Count == 0 && col.FullOneColor) yield return ClearColumn(col);
        else CheckKeys();
    }

    /// <summary>Xe hiện ra kiểu bật: scale 0 → 1.15 → 1 (chờ delay trước).</summary>
    private IEnumerator PopIn(Transform car, float delay)
    {
        Vector3 s0 = car.localScale;
        car.localScale = Vector3.zero;
        car.gameObject.SetActive(true);
        if (delay > 0f) yield return new WaitForSeconds(delay);
        const float up = 0.16f, settle = 0.12f;
        for (float t = 0f; t < up; t += Time.deltaTime)
        {
            if (car == null) yield break;
            float u = t / up;
            car.localScale = s0 * Mathf.Lerp(0f, 1.15f, 1f - (1f - u) * (1f - u));
            yield return null;
        }
        for (float t = 0f; t < settle; t += Time.deltaTime)
        {
            if (car == null) yield break;
            car.localScale = s0 * Mathf.Lerp(1.15f, 1f, t / settle);
            yield return null;
        }
        if (car != null) car.localScale = s0;
    }

    private void OpenContainers(string color)
    {
        if (string.IsNullOrEmpty(color)) return;
        foreach (Column col in _cols)
        {
            if (col.Container != color) continue;
            col.Container = null;
            Column cc = col;
            ColumnContainer box = col.ContainerObj;
            col.ContainerObj = null;
            if (box == null) { Reveal(); continue; }
            Sfx(AudioKeys.SFX_BOX_BREAK);
            if (containerOpenFx != null) Destroy(Instantiate(containerOpenFx, box.transform.position + Vector3.up * 0.6f, containerOpenFx.transform.rotation), 3f);
            box.Open(containerOpenTime.x, containerOpenTime.y, Reveal);

            void Reveal()
            {
                // Xe bật lên lần lượt từ miệng ra (nhỏ → quá đà → cỡ thật) ngay dưới container đang nhấc.
                for (int i = 0; i < cc.Cars.Count; i++)
                    if (cc.Cars[i] != null) StartCoroutine(PopIn(cc.Cars[i], i * containerPopStagger));
                if (!cc.Clearing && cc.Incoming.Count == 0 && cc.FullOneColor)
                    StartCoroutine(ClearAfterPop(cc, cc.Cars.Count * containerPopStagger + 0.3f));   // đợi xe bật xong mới clear
                else CheckKeys();
            }
        }
    }

    /// <summary>
    /// Cột bị chặn: không vào / không ra (bỏ miệng → không có điểm rẽ, tap không có tác dụng).
    /// Hình: barrier sọc vàng đen chắn 2 miệng, ô xen kẽ dấu X / nón (sprite gốc, quay về camera như game gốc).
    /// </summary>
    private void BlockColumn(Column col)
    {
        col.Entry = ColumnSide.None;
        col.Exit = ColumnSide.None;
        if (col.Slots.Count == 0) return;
        var root = new GameObject("BlockedColumn").transform;
        root.SetParent(_carRoot, false);
        // Thanh chắn: nằm trong cột, mép ngoài trùng mép đảo ở miệng (như game gốc).
        Place(blockerPrefab, _road.GetColumnMouthWorld(col.Index, true), 1, topBlockerOffset);
        Place(blockerPrefab, _road.GetColumnMouthWorld(col.Index, false), -1, bottomBlockerOffset);
        // Nón / X: giữa từng ô.
        for (int i = 0; i < col.Slots.Count; i++)
            Place(i % 2 == 0 ? crossPrefab : conePrefab, col.Slots[i], 0, Vector3.zero);
        SetColumnArrows(col, false);

        // align: 0 = tâm hình vào at; +1 = mép trên hình chạm at (nằm dưới at); −1 = mép dưới hình chạm at.
        void Place(GameObject prefab, Vector3 at, int align, Vector3 extra)
        {
            if (prefab == null) return;
            GameObject go = Instantiate(prefab, root);
            float y0 = _road.transform.position.y;
            go.transform.position = new Vector3(go.transform.position.x, y0 + 0.05f, go.transform.position.z);
            // Sprite nghiêng về camera → vị trí nhìn trên màn hình = điểm chiếu dọc hướng nhìn xuống mặt đường.
            Camera cam = Camera.main;
            Vector3 f = cam != null && cam.transform.forward.y < -0.01f ? cam.transform.forward : Vector3.down;
            float minZ = float.MaxValue, maxZ = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (SpriteRenderer r in go.GetComponentsInChildren<SpriteRenderer>())
            {
                Bounds b = r.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var p = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 g = p + f * ((p.y - y0) / -f.y);
                    minZ = Mathf.Min(minZ, g.z); maxZ = Mathf.Max(maxZ, g.z);
                    minX = Mathf.Min(minX, g.x); maxX = Mathf.Max(maxX, g.x);
                }
            }
            if (minZ > maxZ) return;
            float refZ = align > 0 ? maxZ : align < 0 ? minZ : (minZ + maxZ) * 0.5f;
            go.transform.position += new Vector3(at.x - (minX + maxX) * 0.5f, 0f, at.z - refZ) + extra;
        }
    }

    /// <summary>Bật/tắt tam giác (mũi tên vào/ra) của cột — sprite "Arrow-{x}-{yTrên}-In/Out" do RoadMapBuilder dựng.</summary>
    private void SetColumnArrows(Column col, bool on)
    {
        if (col.Index < 0) return;
        int n = _road.SlotsInColumn(col.Index);
        Vector2Int top = _road.ColumnCell(col.Index, n - 1);
        string prefix = $"Arrow-{top.x}-{top.y}-";
        foreach (SpriteRenderer sr in _road.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.name.StartsWith(prefix)) sr.gameObject.SetActive(on);
    }

    private void BuildLot(LevelData data)
    {
        if (lot == null) return;
        float zTop = lot.transform.position.z;
        for (int c = 0; c < lot.ColumnCount; c++)
        {
            var col = new Column { IsLot = true, ExitSign = 1f, Exit = ColumnSide.Top, Entry = ColumnSide.None };
            float x = lot.GetColumnCenterWorld(c).x;
            col.X = x;
            for (int i = 0; i < lotCapacity; i++)
                col.Slots.Add(new Vector3(x, carY, zTop - i * (_carLen + lotSpacingY) - _carLen * 0.5f));
            if (data.lot != null && c < data.lot.Count)
                foreach (string raw in data.lot[c].cars)
                {
                    if (string.IsNullOrEmpty(raw) || col.Cars.Count >= col.Capacity) continue;
                    AddCar(col, raw, Vector3.forward);
                }
            _lotCols.Add(col);
        }
    }

    /// <summary>
    /// Miệng VÀO: điểm làn gần miệng nhất (phía ngoài cột) → lùi R ngược chiều chạy = điểm bắt đầu cua.
    /// Miệng RA: điểm làn gần miệng nhất → tiến R theo chiều chạy = điểm nhập làn.
    /// </summary>
    private void BuildEntriesAndExits()
    {
        for (int c = 0; c < _cols.Count; c++)
        {
            Column col = _cols[c];
            if (col.Slots.Count == 0) continue;

            if (col.Entry != ColumnSide.None)
            {
                float outward = col.Entry == ColumnSide.Top ? 1f : -1f;
                if (FindMouthLane(col, outward, out Lane l, out int j))
                {
                    // Đoạn nhận xe: từ điểm cua (lùi R trước miệng) tới sát miệng (còn ≥ 0.4R) — xe vừa nhập làn
                    // giữa đoạn này vẫn rẽ vào được ngay, không phải chạy hết vòng.
                    var idxs = new List<int>();
                    int i = j;
                    float acc = 0f;
                    while (acc < turnRadius)
                    {
                        int prev = l.Closed ? (i - 1 + l.P.Count) % l.P.Count : i - 1;
                        if (prev < 0) break;
                        acc += Vector3.Distance(l.P[prev], l.P[i]);
                        i = prev;
                        if (acc >= turnRadius * 0.4f) idxs.Add(i);
                    }
                    if (idxs.Count == 0) idxs.Add(i);
                    foreach (int k in idxs)
                    {
                        if (!l.EntryAt.TryGetValue(k, out List<int> list)) l.EntryAt[k] = list = new List<int>();
                        list.Add(c);
                    }
                    l.EntryCols.Add(c);
                }
            }

            if (col.Exit != ColumnSide.None)
            {
                float outward = col.ExitSign;
                if (FindMouthLane(col, outward, out Lane l, out int j))
                {
                    int k = j;
                    for (float acc = 0f; acc < turnRadius;)
                    {
                        int next = l.Closed ? (k + 1) % l.P.Count : k + 1;
                        if (next >= l.P.Count) break;
                        acc += Vector3.Distance(l.P[k], l.P[next]);
                        k = next;
                    }
                    col.ExitLane = l;
                    col.ExitNear = j;
                    col.ExitJoin = k;
                }
            }
        }
    }

    /// <summary>Điểm làn gần miệng cột nhất, nằm phía ngoài cột theo hướng outward (±z).</summary>
    private bool FindMouthLane(Column col, float outward, out Lane lane, out int idx)
    {
        float zMouth = outward > 0f ? Max(col.Slots) + _carLen * 0.5f : Min(col.Slots) - _carLen * 0.5f;
        var mouth = new Vector3(col.X, carY, zMouth);
        lane = null;
        idx = -1;
        float best = float.MaxValue;
        foreach (Lane l in _lanes)
            for (int i = 0; i < l.P.Count; i++)
            {
                Vector3 p = l.P[i];
                if ((p.z - zMouth) * outward <= 0f) continue;
                if (!l.Closed && l.OnRing[i]) continue; // đoạn đầu/cuối đường trong trùng vòng ngoài → thuộc vòng ngoài
                // Ưu tiên điểm thẳng trước miệng (lệch ngang phạt nặng) — cột sát góc không bị bắt nhầm làn bên.
                float dx = p.x - mouth.x, dz = p.z - mouth.z;
                float d = dx * dx * 16f + dz * dz;
                if (d < best) { best = d; lane = l; idx = i; }
            }
        return lane != null;
    }

    private static float Max(List<Vector3> s) { float m = float.MinValue; foreach (Vector3 p in s) m = Mathf.Max(m, p.z); return m; }
    private static float Min(List<Vector3> s) { float m = float.MaxValue; foreach (Vector3 p in s) m = Mathf.Min(m, p.z); return m; }

    // ================= INPUT =================

    // ================= HÀNG CHỜ KHU DƯỚI =================

    private readonly Dictionary<Transform, float> _idleTime = new(), _nextPuff = new();

    /// <summary>
    /// Hàng 0 khu dưới: xe có viền đen (sắp tap được). Đứng chờ lâu thì thỉnh thoảng phụt khói ống xả (thời điểm ngẫu nhiên).
    /// </summary>
    private void UpdateLotHeads()
    {
        float dt = Time.deltaTime;
        foreach (Column col in _lotCols)
            for (int i = 0; i < col.Cars.Count; i++)
            {
                Transform car = col.Cars[i];
                if (car == null) continue;
                bool isCar = !IsItem(col.Colors[i]) && car.Find(HiddenName) == null;
                bool head = i == 0 && isCar;
                SetOutline(car, head);
                if (!head || col.Shift != null)
                {
                    _idleTime.Remove(car);
                    _nextPuff.Remove(car);
                    continue;
                }
                _idleTime.TryGetValue(car, out float idle);
                idle += dt;
                _idleTime[car] = idle;
                if (!_nextPuff.TryGetValue(car, out float next))
                    _nextPuff[car] = next = UnityEngine.Random.Range(exhaustFirst.x, exhaustFirst.y);
                if (idle >= next)
                {
                    Puff(car);
                    _nextPuff[car] = idle + UnityEngine.Random.Range(exhaustEvery.x, exhaustEvery.y);
                }
            }
    }

    private void Puff(Transform car)
    {
        if (exhaustFx == null) return;
        float back = -_carLen * 0.5f, y = -_carHeight * 0.5f + 0.22f;
        foreach (float side in new[] { -1f, 1f })
        {
            // Hai ống phụt lệch nhau chút cho tự nhiên.
            if (UnityEngine.Random.value < 0.25f) continue;
            GameObject g = Instantiate(exhaustFx, car);
            g.transform.localPosition = new Vector3(side * _carWidth * exhaustSide, y, back);
            g.transform.localRotation = Quaternion.identity;
            g.transform.SetParent(_carRoot, true);   // khói không đi theo xe nếu xe vừa được tap
            foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>()) ps.Play(true);
            Destroy(g, 2f);
        }
    }

    // ================= TĂNG TỐC KHI LOT HẾT XE =================

    private bool _speedUp;

    /// <summary>Lot không còn xe nào (ổ khoá không tính) → game chạy nhanh lotEmptyTimeScale lần.</summary>
    private void UpdateSpeedUp()
    {
        if (_road == null || _lotCols.Count == 0) return;
        bool empty = true;
        foreach (Column col in _lotCols)
        {
            for (int i = 0; i < col.Cars.Count && empty; i++)
                if (col.Cars[i] != null && !IsItem(col.Colors[i])) empty = false;
            if (!empty) break;
        }
        if (empty != _speedUp) SetSpeedUp(empty);
    }

    /// <summary>Chỉ đổi timeScale lúc chuyển trạng thái (không ghi đè mỗi frame — chừa chỗ cho pause sau này).</summary>
    private void SetSpeedUp(bool on)
    {
        if (_speedUp == on && (on || Mathf.Approximately(Time.timeScale, 1f))) return;
        _speedUp = on;
        Time.timeScale = on ? lotEmptyTimeScale : 1f;
        if (on) ShowGameUi(false);   // vào chế độ x2: ẩn BoosterBar + top bar gameplay (Level, coin)
    }

    /// <summary>Ẩn / hiện UI gameplay: BoosterBar + top bar (chữ Level, thanh coin). Thanh coin nổi trên popup không đụng.</summary>
    private void ShowGameUi(bool shown, bool instant = false)
    {
        if (boosterBar != null) boosterBar.SetShown(shown);
        if (topBar != null) topBar.SetShown(shown, instant);
    }

    private void OnDisable()
    {
        if (_speedUp) { _speedUp = false; Time.timeScale = 1f; }
        UnregisterGameTool();
    }

    // ================= THẮNG =================

    private bool _won;
    private int _levelCoin;

    [BoxGroup("Thắng"), Button("Test: thắng ngay", ButtonSizes.Medium), EnableIf(nameof(IsPlaying))]
    [GUIColor(0.6f, 1f, 0.6f), PropertyTooltip("Hiện WinBox luôn (không cần clear hết xe). Chỉ dùng trong Play mode.")]
    private void TestWin() => Win();

    /// <summary>Hết xe (road + lot, chìa/ổ khoá không tính), không xe nào đang chạy/vào cột/đang nổ → thắng.</summary>
    private void UpdateWin()
    {
        if (Ended || _road == null || !LevelCleared()) return;
        _won = true;
        StartCoroutine(WinRoutine());
    }

    private bool LevelCleared()
    {
        if (_onRoad.Count > 0 || _picking || _boosterBusy) return false;
        return ColumnsEmpty(_cols) && ColumnsEmpty(_lotCols);
    }

    private static bool ColumnsEmpty(List<Column> cols)
    {
        foreach (Column col in cols)
        {
            if (col.Clearing || col.Incoming.Count > 0) return false;
            for (int i = 0; i < col.Cars.Count; i++)
                if (col.Cars[i] != null && (i >= col.Colors.Count || !IsItem(col.Colors[i]))) return false;
        }
        return true;
    }

    private IEnumerator WinRoutine()
    {
        SetSpeedUp(false);
        EndTutorial();
        if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();   // thắng: tắt nhạc nền (level sau Start() bật lại)
        yield return new WaitForSecondsRealtime(winDelay);

        int played = _level + 1;
        UseProfile.Level = Mathf.Max(UseProfile.Level, played + 1);
        PopupManager.Show<WinBox>(box => box.Setup(_levelCoin, played, LoadNextLevel)).Forget();
    }

    private void Update()
    {
        UpdateLotHeads();
        UpdateRoadSign();
        UpdateSpeedUp();
        UpdateWin();
        if (Ended) return;   // đã thắng / thua: khoá tap + phím đổi level trong lúc hiện WinBox / LoseBox
        Keyboard kb = Keyboard.current;
        if (kb != null)
            for (int i = 0; i < Mathf.Min(9, levels.Count); i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) { LoadLevel(i); return; }

        Pointer p = Pointer.current;
        if (p == null || !p.press.wasPressedThisFrame || _road == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector2 screen = p.position.ReadValue();
        Ray ray = cam.ScreenPointToRay(screen);

        // Đang chọn xe bằng booster Pick: tap trúng xe chọn được → dùng; trượt (kể cả bấm UI) → huỷ.
        if (_picking) { HandlePickTap(ray); return; }
        // Level tutorial: chỉ tap được xe đang được chỉ (kể cả khi lớp tối đang chặn UI).
        if (TutorialHandleTap(ray)) return;
        if (_boosterBusy || IsPointerOverUI(screen)) return;

        if (!new Plane(Vector3.up, new Vector3(0f, _road.transform.position.y, 0f)).Raycast(ray, out float enter)) return;
        Vector3 hit = ray.GetPoint(enter);

        // Chỉ tap được khu dưới (lot). Cột trên road không tap — xe road chỉ ra khi bị xe khác chen vào đẩy ra.
        if (lot != null)
        {
            // Tap trúng 1 xe: row0 → chạy (không đi được thì lắc); hàng sau → lắc + âm "không chọn được".
            if (TryFindLotCar(ray, out Column tc, out int ti))
            {
                if (ti == 0) { if (!Launch(tc)) Wobble(tc.Cars.Count > 0 ? tc.Cars[0] : null); }
                else { Sfx(AudioKeys.SFX_UNSELECTABLE); Wobble(tc.Cars[ti]); }
                return;
            }
            // Tap vào cột nhưng không trúng xe nào (khoảng trống) → vẫn cho xe đầu chạy cho dễ bấm.
            int c = ColumnAt(_lotCols, hit, (lot.ColumnSize.x + lot.ColumnSpacingX) * 0.5f);
            if (c >= 0)
            {
                Column col = _lotCols[c];
                if (!Launch(col) && col.Cars.Count > 0) Wobble(col.Cars[0]);
            }
        }
    }

    private int ColumnAt(List<Column> cols, Vector3 w, float halfW)
    {
        for (int c = 0; c < cols.Count; c++)
        {
            Column col = cols[c];
            if (col.Slots.Count == 0) continue;
            float z0 = Min(col.Slots) - _carLen * 0.75f, z1 = Max(col.Slots) + _carLen * 0.75f;
            if (Mathf.Abs(w.x - col.X) <= halfW && w.z >= z0 && w.z <= z1) return c;
        }
        return -1;
    }

    // ================= RA KHỎI CỘT =================

    private bool CanLaunch(Column col)
    {
        if (col.Cars.Count == 0 || IsItem(col.Colors[0])) return false; // chìa / ổ khoá đứng đầu: không tap được
        if (col.IsLot) return Ring != null && _road.GetExitOpeningWorld(out _, out _);
        return !col.Locked && col.ExitLane != null;
    }

    /// <summary>
    /// Tap cột (road hoặc lot). Xe đầu có link → xe kia cũng phải là xe đầu cột của nó (road hay lot đều được) và cột đó
    /// ra được, rồi cả 2 cùng ra (link gỡ ngay khi ra). Không đủ điều kiện → không làm gì.
    /// </summary>
    /// <returns>true nếu xe đầu cột (và xe link) đã ra; false nếu không đi được (đã phát âm "không chọn được").</returns>
    private bool Launch(Column col)
    {
        // Tap xe không đi được (ổ khoá đứng đầu, xe link mà xe kia chưa ra được…) → âm "không chọn được". Cột trống thì im.
        if (!CanLaunch(col)) { if (col.Cars.Count > 0) Sfx(AudioKeys.SFX_UNSELECTABLE); return false; }
        Transform head = col.Cars[0];
        if (_links.TryGetValue(head, out Link link))
        {
            Transform other = link.A == head ? link.B : link.A;
            Column oc = HeadColumn(other);
            if (oc == null || oc == col || !CanLaunch(oc)) { Sfx(AudioKeys.SFX_UNSELECTABLE); return false; }
            if (RoadFull(2)) { PunchSign(); return false; }
            Unlink(link);
            LaunchAny(col);
            LaunchAny(oc);
        }
        else
        {
            if (col.IsLot && RoadFull(1)) { PunchSign(); return false; }
            LaunchAny(col);
        }
        return true;
    }

    // ================= LẮC (WOBBLE) KHI TAP KHÔNG ĐI ĐƯỢC =================

    [BoxGroup("Khu dưới"), LabelText("Lắc khi không đi được: góc / thời gian / số nhịp"), SerializeField]
    private Vector3 tapWobble = new(12f, 0.38f, 3f);
    private readonly Dictionary<Transform, Coroutine> _wobbles = new();

    /// <summary>Xe lắc trái-phải quanh trục đứng, tắt dần (báo "xe này chưa đi được").</summary>
    private void Wobble(Transform car)
    {
        if (car == null) return;
        if (_wobbles.TryGetValue(car, out Coroutine running) && running != null) StopCoroutine(running);
        _wobbles[car] = StartCoroutine(WobbleRoutine(car));
    }

    private IEnumerator WobbleRoutine(Transform car)
    {
        Quaternion baseRot = car.rotation;
        float T = Mathf.Max(0.05f, tapWobble.y);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            if (car == null) yield break;
            float u = t / T;
            float angle = tapWobble.x * Mathf.Sin(u * tapWobble.z * Mathf.PI * 2f) * (1f - u);
            car.rotation = baseRot * Quaternion.AngleAxis(angle, Vector3.up);
            yield return null;
        }
        if (car != null) car.rotation = baseRot;
        _wobbles.Remove(car);
    }

    /// <summary>Xe sắp chạy đi → dừng lắc (không giành góc xoay với lúc chạy).</summary>
    private void StopWobble(Transform car)
    {
        if (car == null || !_wobbles.TryGetValue(car, out Coroutine running)) return;
        if (running != null) StopCoroutine(running);
        _wobbles.Remove(car);
    }

    private Column HeadColumn(Transform car)
    {
        foreach (Column c in _cols) if (c.Cars.Count > 0 && c.Cars[0] == car) return c;
        foreach (Column c in _lotCols) if (c.Cars.Count > 0 && c.Cars[0] == car) return c;
        return null;
    }

    private void LaunchAny(Column col)
    {
        if (col.IsLot) LaunchFromLot(col);
        else LaunchOne(col);
    }

    private void LaunchOne(Column col)
    {
        Transform pivot = col.Cars[0];
        col.Cars.RemoveAt(0);
        col.Colors.RemoveAt(0);
        Reveal(pivot);

        var car = pivot.GetComponent<RoadCar>();
        Lane l = col.ExitLane;
        if (IsExitOnly(l))
        {
            // Đường trong chỉ để ra → rẽ về đầu GẦN hơn (trái hoặc phải), chờ ở vạch sát vòng ngoài rồi nhập theo chiều chạy.
            bool toStart = LaneDist(l, 0, col.ExitNear) < LaneDist(l, col.ExitNear, l.P.Count - 1);
            List<Vector3> back = BuildBackExitPath(col, pivot.position, toStart, out int bHold, out float bLen, out int ringJoin);
            Lane ring = Ring;
            car.Follow(back, RoadCar.State.Exiting, rc => StartOnLane(rc, ring, ringJoin), bHold, rc => CanMerge(rc, ring, ringJoin, bLen));
        }
        else
        {
            List<Vector3> path = BuildExitPath(col, pivot.position, out int holdIdx, out float mergeLen);
            int join = col.ExitJoin;
            car.Follow(path, RoadCar.State.Exiting, rc => StartOnLane(rc, l, join), holdIdx, rc => CanMerge(rc, l, join, mergeLen));
        }
        col.Leaving.Add(car);
        _onRoad.Add(car);
        StartShift(col);
    }

    /// <summary>Đường trong không có cột nào lấy xe từ nó và không bị barrier ép → chỉ xe ra cột chạy → cho đi 2 chiều.</summary>
    private static bool IsExitOnly(Lane l) => !l.Closed && !l.Forced && l.EntryCols.Count == 0;

    /// <summary>
    /// Ra cột rồi rẽ về phía ĐẦU đường trong (ngược chiều vẽ), chạy tới sát vòng ngoài, chờ ở vạch rồi cua nhập vòng ngoài
    /// theo chiều chạy (vd cột bên trái: rẽ trái → nhập làn trái đang chạy xuống).
    /// </summary>
    private List<Vector3> BuildBackExitPath(Column col, Vector3 start, bool toStart, out int holdIdx, out float mergeLen, out int ringJoin)
    {
        float d = col.ExitSign, R = turnRadius;
        Lane l = col.ExitLane;
        Lane ring = Ring;
        float laneZ = l.P[col.ExitNear].z;
        float xr = (toStart ? l.P[0] : l.P[^1]).x;          // đầu đường trong = trên làn vòng ngoài
        float dirX = Mathf.Sign(xr - col.X);
        var path = new List<Vector3> { start };
        var a = new Vector3(col.X, carY, laneZ - d * R);
        if ((a.z - start.z) * d > 0f) path.Add(a);
        AddQuadBezier(path, a, new Vector3(col.X, carY, laneZ), new Vector3(col.X + dirX * R, carY, laneZ), 10);
        var c = new Vector3(xr - dirX * R, carY, laneZ);
        if ((c.x - path[^1].x) * dirX > 0f) path.Add(c);
        else c = path[^1];
        holdIdx = path.Count - 1;

        int n = ring.P.Count, j = Nearest(ring, new Vector3(xr, carY, laneZ));
        for (float acc = 0f; acc < R; j = (j + 1) % n) acc += Vector3.Distance(ring.P[j], ring.P[(j + 1) % n]);
        AddQuadBezier(path, c, new Vector3(xr, carY, laneZ), ring.P[j], 10);
        ringJoin = j;
        mergeLen = 0f;
        for (int i = holdIdx + 1; i < path.Count; i++) mergeLen += Vector3.Distance(path[i - 1], path[i]);
        return path;
    }

    /// <summary>Thẳng ra miệng tới vạch chờ (mũi xe sát mép làn) → cua vào làn theo chiều chạy.</summary>
    private List<Vector3> BuildExitPath(Column col, Vector3 start, out int holdIdx, out float mergeLen)
    {
        float d = col.ExitSign, R = turnRadius;
        Lane l = col.ExitLane;
        float laneZ = l.P[col.ExitNear].z;
        var path = new List<Vector3> { start };
        float holdZ = laneZ - d * (_carWidth * (0.5f + holdGap) + _carLen * 0.5f);
        if ((holdZ - start.z) * d < 0f) holdZ = start.z;
        holdIdx = path.Count;
        path.Add(new Vector3(col.X, carY, holdZ));
        var a = new Vector3(col.X, carY, laneZ - d * R);
        if ((a.z - holdZ) * d > 0f) path.Add(a);
        AddQuadBezier(path, a, new Vector3(col.X, carY, laneZ), l.P[col.ExitJoin], 10);
        mergeLen = 0f;
        for (int i = holdIdx + 1; i < path.Count; i++) mergeLen += Vector3.Distance(path[i - 1], path[i]);
        return path;
    }

    private void StartOnLane(RoadCar car, Lane l, int idx)
    {
        int next = l.Closed ? (idx + 1) % l.P.Count : Mathf.Min(idx + 1, l.P.Count - 1);
        car.Loop(l.P, next, l.OnPoint);
        if (car.ColorKey == KeyColor && !_roadKeys.Contains(car))
        {
            _roadKeys.Add(car);   // chìa giờ mới có tác dụng: tìm ổ khoá cùng màu ở hàng 0 lot
            CheckKeys();
        }
    }

    private void LaunchFromLot(Column col)
    {
        if (col.Cars.Count == 0 || Ring == null) return;
        if (!_road.GetExitOpeningWorld(out Vector3 openC, out float openHalf)) return;
        _lotLaunches++;   // tutorial: bước gợi ý xong khi có xe lot chạy
        Sfx(AudioKeys.SFX_CAR_PICK);
        Transform pivot = col.Cars[0];
        StopWobble(pivot);
        pivot.rotation = Quaternion.LookRotation(Vector3.forward * col.ExitSign, Vector3.up);
        col.Cars.RemoveAt(0);
        col.Colors.RemoveAt(0);
        Reveal(pivot);
        SetOutline(pivot, false);   // rời hàng chờ → bỏ viền
        _idleTime.Remove(pivot);
        _nextPuff.Remove(pivot);

        var car = pivot.GetComponent<RoadCar>();
        List<Vector3> path = BuildLotExitPath(col, pivot.position, openC, openHalf, out int join, out int holdIdx, out float mergeLen);
        Lane ring = Ring;
        car.Follow(path, RoadCar.State.Exiting, rc => StartOnLane(rc, ring, join), holdIdx, rc => CanMerge(rc, ring, join, mergeLen));
        col.Leaving.Add(car);
        _onRoad.Add(car);
        StartShift(col);
    }

    /// <summary>Lên thẳng → lượn S vào trong lối ra → vạch chờ dưới làn dưới → cua phải vào làn.</summary>
    private List<Vector3> BuildLotExitPath(Column col, Vector3 start, Vector3 openC, float openHalf,
        out int joinIdx, out int holdIdx, out float mergeLen)
    {
        float y = carY, R = turnRadius;
        Lane ring = Ring;
        int n = ring.P.Count;
        var path = new List<Vector3> { start };
        float lim = Mathf.Max(0f, openHalf - _carWidth * 0.5f - lotOpeningMargin);
        float xt = Mathf.Clamp(start.x, openC.x - lim, openC.x + lim);
        if (!Mathf.Approximately(xt, start.x))
        {
            float bestD = float.MaxValue;
            foreach (Column lc in _lotCols)
            {
                if (Mathf.Abs(lc.X - openC.x) > lim) continue;
                float dd = Mathf.Abs(lc.X - start.x);
                if (dd < bestD) { bestD = dd; xt = lc.X; }
            }
        }

        int k0 = Nearest(ring, new Vector3(xt, y, openC.z));
        float zBottom = ring.P[k0].z;
        float holdZ = zBottom - _carWidth * (0.5f + holdGap) - _carLen * 0.5f;
        float zOut = Mathf.Min(lot.transform.position.z + _carLen * 0.5f + 0.1f, holdZ);
        if (zOut > start.z) path.Add(new Vector3(start.x, y, zOut));
        else zOut = start.z;
        if (Mathf.Abs(xt - start.x) > 0.01f && holdZ > zOut)
        {
            float zm = (zOut + holdZ) * 0.5f;
            AddCubicBezier(path, new Vector3(start.x, y, zOut), new Vector3(start.x, y, zm), new Vector3(xt, y, zm), new Vector3(xt, y, holdZ), 12);
        }
        else path.Add(new Vector3(xt, y, Mathf.Max(holdZ, zOut)));
        holdIdx = path.Count - 1;

        int j = k0;
        for (float acc = 0f; acc < R; j = (j + 1) % n) acc += Vector3.Distance(ring.P[j], ring.P[(j + 1) % n]);
        var a = new Vector3(xt, y, zBottom - R);
        if (a.z > path[^1].z) path.Add(a);
        AddQuadBezier(path, a, new Vector3(xt, y, zBottom), ring.P[j], 10);
        joinIdx = j;
        mergeLen = 0f;
        for (int i = holdIdx + 1; i < path.Count; i++) mergeLen += Vector3.Distance(path[i - 1], path[i]);
        return path;
    }

    /// <summary>Quãng theo chiều chạy từ a tới b trên làn (∞ nếu làn hở và b ở phía sau a).</summary>
    private static float LaneDist(Lane l, int a, int b)
    {
        float d = l.S[b] - l.S[a];
        if (d >= 0f) return d;
        return l.Closed ? d + l.Len : float.PositiveInfinity;
    }

    private bool CanMerge(RoadCar me, Lane l, int joinIdx, float mergeLen)
    {
        Vector3 joinPos = l.P[joinIdx];
        float need = mergeLen * mergeLookBehind;
        foreach (RoadCar o in RoadCar.Moving)
        {
            if (o == me) continue;
            if (o.Mode == RoadCar.State.Looping && o.CurrentLane == l.P)
            {
                float behind = LaneDist(l, o.LaneIndex, joinIdx);
                float ahead = LaneDist(l, joinIdx, o.LaneIndex);
                if (ahead < o.SafeDist) return false;
                if (behind < need + o.SafeDist) return false;
            }
            else if (o.Mode == RoadCar.State.Looping)
            {
                // Xe ở làn khác (vd đường trong sắp nhập vào vòng ngoài): gần điểm nhập thì chờ.
                if ((o.transform.position - joinPos).sqrMagnitude < Sq(need + 2f * o.SafeDist)) return false;
            }
            else if ((o.transform.position - joinPos).sqrMagnitude < Sq(o.SafeDist)) return false;
        }
        return true;
    }

    private static float Sq(float v) => v * v;

    // ================= TRÊN LÀN =================

    /// <summary>
    /// Cột nhận thêm xe được không (chưa xét màu): còn chỗ, hoặc đầy nhưng đẩy được xe đầu ra road.
    /// Cột sắp clear (đủ 1 màu), đang clear, đang bị container phủ: không nhận.
    /// </summary>
    private static bool CanAccept(Column c) =>
        c.Entry != ColumnSide.None && !c.Clearing && c.Container == null && !c.FullOneColor &&
        (c.Reserved - c.PendingPush < c.Capacity || (c.Cars.Count - c.PendingPush > 0 && c.ExitLane != null));

    /// <summary>Xe màu này chen vào cột (đẩy xe đầu ra nếu đầy) thì cột thành đủ 1 màu?</summary>
    private static bool Completes(Column c, string color)
    {
        var seq = new List<string>(c.Colors);
        foreach (RoadCar rc in c.Incoming) seq.Add(rc.ColorKey);
        seq.RemoveRange(0, Mathf.Min(c.PendingPush, seq.Count)); // xe đầu sắp bị đẩy bởi xe đang tới
        if (seq.Count >= c.Capacity) seq.RemoveAt(0); // xe đầu bị đẩy ra
        seq.Add(color);
        if (seq.Count != c.Capacity) return false;
        foreach (string s in seq) if (s != color) return false;
        return true;
    }

    /// <summary>
    /// Luật vào cột: xe cuối cột (xe nó sẽ đứng sau) cùng màu. Ưu tiên cột mà xe này vào là HOÀN THÀNH: còn cột như vậy
    /// thì bỏ qua các cột cùng màu khác. Cột trống chỉ là dự phòng. Chìa / ổ khoá không bao giờ đỗ.
    /// </summary>
    private bool CanPark(Column col, string color)
    {
        if (IsItem(color) || !CanAccept(col)) return false;
        string tail = col.TailColor;
        // Cột trống = dự phòng: chỉ vào khi không còn cột nào đang chờ đúng màu này.
        if (tail == null) return !HasMatchingColumn(color);
        if (tail != color) return false;
        return Completes(col, color) || !HasCompletingColumn(color);
    }

    /// <summary>
    /// Còn cột nào đang chờ màu này không (để quyết định có được lấy cột trống dự phòng). Cột đang bị container che mà
    /// xe cuối cùng màu cũng tính — xe phải chạy vòng chờ container mở, không được chui vào cột trống (nếu không, mở
    /// container ra sẽ thiếu xe để đủ cột → kẹt level).
    /// </summary>
    private bool HasMatchingColumn(string color)
    {
        foreach (Column c in _cols)
        {
            if (c.TailColor != color) continue;
            if (CanAccept(c)) return true;
            if (c.Container != null && c.Entry != ColumnSide.None) return true;
        }
        return false;
    }

    private bool HasCompletingColumn(string color)
    {
        foreach (Column c in _cols)
            if (CanAccept(c) && c.TailColor == color && Completes(c, color)) return true;
        return false;
    }

    private bool OnLanePoint(Lane lane, RoadCar car, int idx)
    {
        // 1) Rẽ vào cột.
        if (lane.EntryAt.TryGetValue(idx, out List<int> cols))
            foreach (int c in cols)
                if (CanPark(_cols[c], car.ColorKey)) { Enter(lane, idx, c, car); return true; }

        // 2) Vòng ngoài → đường trong.
        if (lane == Ring && _branchAt.TryGetValue(idx, out Lane inner))
        {
            bool useful = false;
            foreach (int c in inner.EntryCols) if (CanPark(_cols[c], car.ColorKey)) { useful = true; break; }
            if (inner.Forced || useful) { car.Loop(inner.P, Mathf.Min(1, inner.P.Count - 1), inner.OnPoint); return true; }
        }

        // 3) Hết đường trong → nhập lại vòng ngoài.
        if (!lane.Closed && idx >= lane.P.Count - 1)
        {
            car.Loop(Ring.P, lane.JoinIdx, Ring.OnPoint);
            return true;
        }
        return false;
    }

    private void Enter(Lane lane, int idx, int c, RoadCar car)
    {
        Column col = _cols[c];
        // Cột đầy: xe mới bám đuôi xe cuối cột; tới sát (còn pushLead) thì mới đẩy xe đầu ra road, cả cột dồn lên
        // và xe mới trôi theo vào ô cuối — liền mạch, không lẹm xe.
        bool needPush = col.Reserved - col.PendingPush >= col.Capacity && col.Cars.Count - col.PendingPush > 0;
        if (needPush) col.PendingPush++;
        int slot = Mathf.Min(col.Reserved - col.PendingPush, col.Capacity - 1);
        col.Incoming.Add(car);
        _onRoad.Remove(car);   // rẽ vào cột → hết tính trên road (xe sắp bị đẩy ra đã tính qua PendingPush)

        float inward = col.Entry == ColumnSide.Top ? -1f : 1f, R = turnRadius;
        float laneZ = FindMouthLane(col, -inward, out Lane l, out int j) ? l.P[j].z : lane.P[idx].z;
        Vector3 p0 = lane.P[idx];
        var path = new List<Vector3> { p0 };
        AddQuadBezier(path, p0, new Vector3(col.X, carY, laneZ), new Vector3(col.X, carY, laneZ + inward * R), 10);
        Vector3 target = col.Slots[Mathf.Min(slot, col.Slots.Count - 1)];
        path.Add(new Vector3(col.X, carY, target.z));
        bool pushPending = needPush;
        // Tâm–tâm khi 2 xe chạm cản; không vượt khoảng ô (ô ~1.96 < dài xe ~2.0) — nếu không xe không bao giờ tới được ô mình.
        float spacing = col.Slots.Count > 1 ? Mathf.Abs(col.Slots[1].z - col.Slots[0].z) : _carLen;
        float contact = Mathf.Min(_carLen * contactLen, spacing * 0.97f);
        car.Follow(path, RoadCar.State.Entering, rc => Park(col, rc), -1, null, rc =>
        {
            // Xe phía trước trong cột: xe chen vào trước mình, hoặc xe cuối cột.
            int me = col.Incoming.IndexOf(rc);
            Transform front = me > 0 ? col.Incoming[me - 1].transform : col.Cars.Count > 0 ? col.Cars[^1] : null;
            if (front == null) return float.PositiveInfinity;
            Vector3 d = front.position - rc.transform.position; d.y = 0f;
            bool aligned = Mathf.Abs(rc.transform.position.x - col.X) < _carWidth * 0.4f;
            float gap = (aligned ? d.z * inward : d.magnitude) - contact;
            if (pushPending)
            {
                // Chưa chạm: cột đứng yên, xe cứ lao tới (không phanh). Chạm cản xe cuối = VA CHẠM → đẩy.
                if (gap > 0f || col.Cars.Count == 0) return float.PositiveInfinity;
                pushPending = false;
                col.PendingPush = Mathf.Max(0, col.PendingPush - 1);
                col.Contact = contact;
                Impact(col, rc);
            }
            // Đang đẩy: khối cột bám theo xe này → xe tự do dấn ga, không bị khối giới hạn (tránh khoá chéo).
            if (col.Pushed && col.Pusher == rc) return float.PositiveInfinity;
            return aligned ? gap : float.PositiveInfinity;   // đỗ thường: giữ sát cản xe trước, không lẹm
        },
        // Cua vào cột thì chậm; vào thẳng trục cột rồi thì dấn ga (đẩy nhanh).
        rc => Mathf.Abs(rc.transform.position.x - col.X) < _carWidth * 0.4f ? enterPushSpeed : enterTurnSpeed,
        enterAccel);
        Vector3 entryMouth = _road.GetColumnMouthWorld(col.Index, col.Entry == ColumnSide.Top);
        StartCoroutine(DriftFx(car, Vector3.forward * inward, entryMouth));
    }

    /// <summary>
    /// Cua vào cột: vệt bánh ở 2 bánh sau + khói ở đuôi (particle gốc DriftLineTrail / DriftSmokeWhiteTrail, mô phỏng world).
    /// Xe gần thẳng hướng vào cột thì ngừng phát; vệt đã vẽ tự mờ theo lifetime particle.
    /// </summary>
    private IEnumerator DriftFx(RoadCar car, Vector3 inward, Vector3 mouth)
    {
        if (driftSkidFx == null && driftSmokeFx == null) yield break;
        Transform t = car.transform;
        float y = -_carHeight * 0.5f + 0.03f, back = -_carLen * driftWheel.y;
        var fx = new List<ParticleSystem>();
        var smoke = new List<ParticleSystem>();
        ParticleSystem Add(GameObject prefab, Vector3 local)
        {
            if (prefab == null) return null;
            GameObject g = Instantiate(prefab, t);
            g.transform.localPosition = local;
            foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>()) { ps.Clear(true); ps.Play(true); }
            if (!g.TryGetComponent(out ParticleSystem root)) return null;
            fx.Add(root);
            return root;
        }
        // Mỗi bánh sau: 1 vệt + 1 luồng khói (như game gốc).
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 wheel = new Vector3(side * _carWidth * driftWheel.x, y, back);
            Add(driftSkidFx, wheel);
            ParticleSystem s = Add(driftSmokeFx, wheel + new Vector3(0f, 0.08f, -0.1f));
            if (s != null) smoke.Add(s);
        }
        // Khói ngắt quãng không đều: mỗi luồng bật/tắt theo nhịp ngẫu nhiên riêng.
        var nextToggle = new float[smoke.Count];

        // Phát suốt đoạn vào cột (cua + dấn ga đẩy) tới khi xe đỗ — vệt / khói kéo dài từ làn vào tận trong cột.
        // driftStopAngle > 0 thì ngừng sớm khi xe đã thẳng hướng cột (kiểu cũ).
        for (float time = 0f; time < 4f; time += Time.deltaTime)
        {
            if (car == null || car.Mode != RoadCar.State.Entering) break;
            if (driftStopAngle > 0f && time > 0.08f && Vector3.Angle(t.forward, inward) < driftStopAngle) break;
            // Bánh sau qua miệng cột (mũi tên tam giác) một chút thì ngắt vệt.
            float rearPast = (t.position.z - mouth.z) * inward.z - _carLen * driftWheel.y;
            if (rearPast > driftPastMouth) break;
            for (int k = 0; k < smoke.Count; k++)
            {
                if (smoke[k] == null || time < nextToggle[k]) continue;
                var em = smoke[k].emission;
                bool on = UnityEngine.Random.value < driftSmokeDuty;
                em.enabled = on;
                nextToggle[k] = time + (on ? UnityEngine.Random.Range(0.06f, 0.2f) : UnityEngine.Random.Range(0.04f, 0.16f));
            }
            yield return null;
        }
        foreach (ParticleSystem ps in fx)
        {
            if (ps == null) continue;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            ps.transform.SetParent(_carRoot, true);   // vệt ở lại trên đường, không đi theo xe
            Destroy(ps.gameObject, ps.main.startLifetime.constantMax + 1f);
        }
    }

    private void Park(Column col, RoadCar car)
    {
        Sfx(AudioKeys.SFX_CAR_PARK);
        col.Incoming.Remove(car);
        col.Cars.Add(car.transform);
        col.Colors.Add(car.ColorKey);
        car.Park();
        car.transform.rotation = Quaternion.LookRotation(Vector3.forward * col.ExitSign, Vector3.up);
        _pushers.Remove(car.transform);
        // Xe cuối vừa đỗ làm cột đủ 1 màu → clear NGAY (không chờ vòng dồn xe / xe đầu bị đẩy nhập làn xong).
        if (!col.IsLot && !col.Clearing && col.Incoming.Count == 0 && col.FullOneColor)
        {
            if (col.Shift != null) { StopCoroutine(col.Shift); col.Shift = null; }
            col.ShiftV.Clear();
            col.ShiftPitch.Clear();
            col.ShiftCap = 0f;
            col.Pushed = false;
            col.BlockV = 0f;
            col.Pusher = null;
            StartCoroutine(ClearColumn(col));
            return;
        }
        // Chỉ xe VỪA VÀO cột nảy khi dừng hẳn ở ô; xe có sẵn trong cột (bị đẩy/dồn) không nảy.
        Jelly(car.transform);
        StartShift(col);
    }

    // ================= DỒN XE (như ColumnTapController) =================

    private void StartShift(Column col)
    {
        if (col.Shift != null) StopCoroutine(col.Shift);
        col.Shift = StartCoroutine(ShiftTo(col));
    }

    private IEnumerator ShiftTo(Column col)
    {
        float sign = col.ExitSign;
        float S(Vector3 p) => p.z * sign;
        Quaternion baseRot = Quaternion.LookRotation(Vector3.forward * sign, Vector3.up);
        float followDist = _carLen * (1f + shiftFollowGap);
        float exitedAt = col.Slots.Count > 0 ? S(col.Slots[0]) + _carLen * 1.05f : 0f;
        float elapsed = 0f;
        while (true)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            col.Leaving.RemoveAll(rc => rc == null || rc.Mode != RoadCar.State.Exiting || S(rc.transform.position) > exitedAt);
            float frontLimit = float.PositiveInfinity;
            foreach (RoadCar rc in col.Leaving) frontLimit = Mathf.Min(frontLimit, S(rc.transform.position) - followDist);

            bool busy = col.Leaving.Count > 0;
            int n = Mathf.Min(col.Cars.Count, col.Slots.Count);

            if (col.Pushed)
            {
                // Bị xe đâm đẩy: cả cột là 1 KHỐI — mọi xe cùng 1 vận tốc, cùng lúc (không xe nào chờ xe nào);
                // tăng tốc nhanh theo đà cú đâm, phanh dừng đúng ô, rồi cả khối nảy nhẹ.
                float remain = 0f;
                for (int i = 0; i < n; i++) remain = Mathf.Max(remain, S(col.Slots[i]) - S(col.Cars[i].position));
                bool slaved = n > 0 && col.Pusher != null && col.Pusher.Mode == RoadCar.State.Entering;
                float stepB;
                if (slaved)
                {
                    // Khối bám sát cản xe đang đẩy: xe đi bao nhiêu, cả hàng bị đẩy đi bấy nhiêu.
                    float want = S(col.Pusher.transform.position) + col.Contact - S(col.Cars[n - 1].position);
                    stepB = Mathf.Clamp(want, 0f, Mathf.Max(0f, remain));
                    col.BlockV = dt > 0f ? stepB / dt : 0f;
                }
                else
                {
                    // Xe đẩy đã đỗ (hoặc không còn): khối trôi nốt phần còn lại theo đà rồi phanh.
                    float vb = Mathf.Min(col.BlockV + pushAccel * dt, pushSpeed, Mathf.Sqrt(2f * pushBrake * Mathf.Max(0f, remain)));
                    stepB = Mathf.Min(vb * dt, Mathf.Max(0f, remain));
                    col.BlockV = vb;
                }
                float vbNow = col.BlockV;
                for (int i = 0; i < n; i++)
                {
                    Transform car = col.Cars[i];
                    float d = Mathf.Max(0f, S(col.Slots[i]) - S(car.position));
                    car.position += Vector3.forward * (sign * Mathf.Min(stepB, d));
                    car.rotation = baseRot;
                }
                col.BlockV = vbNow;
                if (remain - stepB <= 1e-4f && !slaved)
                {
                    for (int i = 0; i < n; i++) col.Cars[i].position = col.Slots[i];
                    col.Pushed = false;
                    col.BlockV = 0f;
                    col.Pusher = null;
                    col.ShiftV.Clear();
                    col.ShiftPitch.Clear();
                }
                yield return null;
                continue;
            }

            for (int i = 0; i < n; i++)
            {
                Transform car = col.Cars[i];
                Vector3 p = car.position;
                float s = S(p), target = S(col.Slots[i]);
                float limit = i == 0 ? frontLimit : S(col.Cars[i - 1].position) - (S(col.Slots[i - 1]) - target);
                float goal = Mathf.Min(target, limit);
                float dist = goal - s;

                col.ShiftV.TryGetValue(car, out float v);
                float v0 = v;
                bool started = v > 0f || elapsed >= i * shiftStagger;
                if (dist <= 1e-4f || !started) v = 0f;
                else v = Mathf.Min(v + shiftAccel * dt, col.ShiftCap > 0f ? Mathf.Min(shiftSpeed, col.ShiftCap) : shiftSpeed,
                    Mathf.Sqrt(2f * shiftBrake * dist));
                float step = Mathf.Min(v * dt, Mathf.Max(0f, dist));
                if (step > 0f) car.position = p + Vector3.forward * (sign * step);
                if (dist - step <= 1e-4f && goal >= target)
                {
                    car.position = col.Slots[i];
                    v = 0f;
                }
                col.ShiftV[car] = v;

                float a = dt > 0f ? (v - v0) / dt : 0f;
                float norm = a >= 0f ? a / Mathf.Max(0.01f, shiftAccel) : a / Mathf.Max(0.01f, shiftBrake);
                float pitchGoal = -Mathf.Clamp(norm, -1f, 1f) * shiftTilt;
                col.ShiftPitch.TryGetValue(car, out float pitch);
                pitch = Mathf.Lerp(pitch, pitchGoal, 1f - Mathf.Exp(-18f * dt));
                if (Mathf.Abs(pitch) < 0.02f && Mathf.Abs(pitchGoal) < 0.02f) pitch = 0f;
                col.ShiftPitch[car] = pitch;
                car.rotation = baseRot * Quaternion.AngleAxis(pitch, Vector3.right);
                if (v > 0f || pitch != 0f || (car.position - col.Slots[i]).sqrMagnitude > 1e-6f) busy = true;
            }
            if (!busy) break;
            yield return null;
        }
        col.ShiftV.Clear();
        col.ShiftPitch.Clear();
        col.Shift = null;
        col.ShiftCap = 0f;
        col.Pushed = false;
        CheckKeys();
        if (!col.IsLot && !col.Clearing && col.Incoming.Count == 0 && col.FullOneColor) StartCoroutine(ClearColumn(col));
    }

    // ================= CỘT ĐỦ 1 MÀU =================

    private IEnumerator ClearColumn(Column col)
    {
        col.Clearing = true;
        string clearedColor = col.Colors.Count > 0 ? col.Colors[0] : null;
        Sfx(AudioKeys.SFX_LANE_MATCH);
        yield return new WaitForSeconds(clearDelay);
        // Lan từ xe vừa đỗ (cuối cột) về xe đầu — như cú chạm của xe cuối làm cả cột "nổ".
        var cars = new List<Transform>(col.Cars);
        cars.Reverse();
        foreach (Transform t in cars)
        {
            StartCoroutine(PopAndVanish(t));
            yield return new WaitForSeconds(clearStagger);
        }
        yield return new WaitForSeconds(clearShrinkTime);
        foreach (Transform t in cars) if (t != null) Destroy(t.gameObject);
        col.Cars.Clear();
        col.Colors.Clear();
        col.Clearing = false;
        OpenContainers(clearedColor);
    }

    // ================= VA CHẠM KHI CHEN VÀO =================

    /// <summary>
    /// Xe chen vào chạm cản xe cuối cột: đà của nó truyền cho cả cột (dồn lên cùng tốc độ, không nhanh hơn xe đang đẩy),
    /// xe đầu bật ra road với cùng đà, và sóng "thạch" chạy từ xe đâm → xe cuối → … → xe đầu.
    /// </summary>
    private void Impact(Column col, RoadCar hitter)
    {
        float v = Mathf.Max(impactMinSpeed, hitter.Speed);
        Transform head = col.Cars[0];
        col.BlockV = v;                                    // cả cột nhận đà ngay lúc chạm, dồn như 1 khối
        col.Pusher = hitter;                               // khối bám sát cản xe đâm: xe tăng tốc → cả hàng bị đẩy theo
        LaunchOne(col);                                    // xe đầu ra road, cột bắt đầu dồn
        if (head != null && head.TryGetComponent(out RoadCar hr)) hr.Kick(Mathf.Max(v, pushSpeed));

        // Nảy (thạch) KHÔNG ở lúc chạm mà ở lúc mỗi xe bị đẩy dừng hẳn tại ô (ShiftTo) / xe đẩy đỗ xong (Park).
        col.Pushed = true;
        _pushers.Add(hitter.transform);
    }

    private readonly HashSet<Transform> _pushers = new();   // xe đã đâm đẩy cột, nảy khi đỗ xong

    // ================= THẠCH =================

    private readonly Dictionary<Transform, Coroutine> _jelly = new();

    /// <summary>Nảy nhẹ như thạch: nén dọc thân (z) + phình ngang/cao, dao động tắt dần.</summary>
    private void Jelly(Transform car)
    {
        if (car == null || jellyAmp <= 0f || jellyTime <= 0f) return;
        StopJelly(car);
        _jelly[car] = StartCoroutine(JellyRoutine(car));
    }

    private void StopJelly(Transform car)
    {
        if (car == null || !_jelly.TryGetValue(car, out Coroutine co)) return;
        if (co != null) StopCoroutine(co);
        _jelly.Remove(car);
        car.localScale = Vector3.one;
    }

    private IEnumerator JellyRoutine(Transform car)
    {
        for (float t = 0f; t < jellyTime; t += Time.deltaTime)
        {
            if (car == null) yield break;
            float u = t / jellyTime;
            float s = jellyAmp * Mathf.Sin(u * Mathf.PI * 2f * jellyWaves) * (1f - u) * (1f - u);
            car.localScale = new Vector3(1f + s * 0.6f, 1f + s * 0.6f, 1f - s);
            yield return null;
        }
        if (car != null) car.localScale = Vector3.one;
        _jelly.Remove(car);
    }

    private IEnumerator PopAndVanish(Transform car)
    {
        StopJelly(car);
        Vector3 s0 = car.localScale, p0 = car.position;
        float tPop = clearShrinkTime * 0.35f;
        bool fxDone = false;
        for (float t = 0f; t < clearShrinkTime; t += Time.deltaTime)
        {
            float k, hop;
            if (t < tPop)
            {
                float u = t / tPop, e = 1f - (1f - u) * (1f - u);
                k = Mathf.Lerp(1f, clearPop, e);
                hop = clearHop * e;
            }
            else
            {
                if (!fxDone) { fxDone = true; SpawnClearFx(car); }
                float u = (t - tPop) / (clearShrinkTime - tPop);
                k = Mathf.Lerp(clearPop, 0f, u * u);
                hop = clearHop * (1f - u * 0.5f);
            }
            car.localScale = s0 * k;
            car.position = p0 + Vector3.up * hop;
            yield return null;
        }
        if (!fxDone) SpawnClearFx(car);
        car.localScale = Vector3.zero;
    }

    private void SpawnClearFx(Transform car)
    {
        if (clearFx == null) return;
        GameObject fx = Instantiate(clearFx, car.position + Vector3.up * 0.5f, Quaternion.identity);
        Destroy(fx, 2f);
        Color tint = Color.white;
        Renderer r = car.GetComponentInChildren<Renderer>();
        if (r != null && r.sharedMaterials.Length > 0 && r.sharedMaterials[0] != null && r.sharedMaterials[0].HasProperty("_BaseColor"))
            tint = Color.Lerp(r.sharedMaterials[0].GetColor("_BaseColor"), Color.white, 0.2f);
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = new Color(tint.r, tint.g, tint.b, main.startColor.color.a);
            ps.Clear(true);
            ps.Play(true);
        }
    }

    private static void AddCubicBezier(List<Vector3> path, Vector3 p0, Vector3 c0, Vector3 c1, Vector3 p1, int steps)
    {
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1f - t;
            path.Add(u * u * u * p0 + 3f * u * u * t * c0 + 3f * u * t * t * c1 + t * t * t * p1);
        }
    }

    private static void AddQuadBezier(List<Vector3> path, Vector3 p0, Vector3 c, Vector3 p1, int steps)
    {
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1f - t;
            path.Add(u * u * p0 + 2f * u * t * c + t * t * p1);
        }
    }
}
