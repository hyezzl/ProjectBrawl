using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC(LoL식)와 모바일(브롤스타즈식) 입력을 수집해 Fusion 시뮬레이션 틱에 공급한다.
///
/// ■ PC 조작
///   - 우클릭             : 해당 지점으로 이동 (클릭-투-무브)
///   - 좌클릭 (짧게)      : AutoAim으로 기본 공격 즉시 발사
///   - 좌클릭 (길게 홀드) : 부채꼴 조준 표시, 릴리즈 시 발사
///   - Q 홀드             : 궁극기 조준선 표시
///   - Q 릴리즈           : 궁극기 발사
///
/// ■ 모바일 조작
///   - 왼쪽 조이스틱        : 8방향 이동
///   - 오른쪽 공격 조이스틱 : 드래그 → 조준 후 릴리즈 발사 / 퀵탭 → Auto-Aim 발사
///   - 오른쪽 궁극기 조이스틱 : 게이지 100 % 시 활성화, 드래그 → 조준 후 릴리즈 발사
///
/// 씬에 빈 오브젝트를 만들고 이 컴포넌트를 붙인다.
/// NetworkRunner 가 생성된 뒤 RegisterWithRunner() 를 호출하거나,
/// 동일 씬에 Runner 가 먼저 존재하면 Start() 에서 자동 등록된다.
/// </summary>
[DefaultExecutionOrder(-100)]
public class InputHandler : MonoBehaviour, INetworkRunnerCallbacks
{
    // ── Singleton ─────────────────────────────────────────────────────
    public static InputHandler Instance { get; private set; }

    // ── Inspector ─────────────────────────────────────────────────────
    [Header("Mobile Joystick References")]
    [SerializeField] Joystick _moveJoystick;      // 이동 (FixedJoystick / FloatingJoystick)
    [SerializeField] Joystick _attackJoystick;    // 공격 방향
    [SerializeField] Joystick _ultimateJoystick;  // 궁극기 방향

    [Header("Platform Debug")]
    [Tooltip("에디터에서 모바일 입력을 강제 테스트할 때 체크")]
    [SerializeField] bool _forceMobileInEditor;

    [Header("PC Long Click")]
    [Tooltip("이 시간(초) 이상 좌클릭을 누르면 조준 모드로 전환")]
    [SerializeField] float _longClickThreshold = 0.25f;

    // ── 플랫폼 판별 ──────────────────────────────────────────────────
    public static bool IsMobile =>
        Application.isMobilePlatform ||
        (Instance != null && Instance._forceMobileInEditor);

    // ── 공격/궁극기 조이스틱 방향 (Render 루프용 실시간 참조) ──────
    public Vector2 AttackJoystickDir   => _attackJoystick   != null ? _attackJoystick.Direction   : Vector2.zero;
    public Vector2 UltimateJoystickDir => _ultimateJoystick != null ? _ultimateJoystick.Direction : Vector2.zero;

    /// <summary>PC 좌클릭 긴 홀드 중 (조준 부채꼴 표시 여부 판단용)</summary>
    public bool IsPcLongClickAiming => _pcIsLongClicking;

    // ── PC 입력 누적 (틱 사이에 발생한 이벤트 보존) ──────────────────
    bool    _clickMoveQueued;
    Vector3 _clickMoveTarget;
    bool    _attackQueued;
    bool    _ultimateQueued;
    bool    _pcAutoAimQueued; // 짧은 클릭 시 AutoAim 플래그

    // ── PC 좌클릭 홀드 상태 추적 ─────────────────────────────────────
    float _pcAttackPressTime = -1f; // 누른 시각 (-1 = 누르지 않은 상태)
    bool  _pcIsLongClicking  = false; // 긴 클릭 조준 모드 진입 여부

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        var runner = FindFirstObjectByType<NetworkRunner>();
        if (runner != null) RegisterWithRunner(runner);
    }

    /// <summary>NetworkRunner 가 생성된 직후 외부(GameManager 등)에서 호출해 등록.</summary>
    public void RegisterWithRunner(NetworkRunner runner) => runner.AddCallbacks(this);

    // ── 매 프레임 PC 입력 스냅샷 ─────────────────────────────────────
    void Update()
    {
        if (IsMobile || Mouse.current == null) return;

        // 우클릭 → 이동 목적지 갱신
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            if (ScreenToGround(Mouse.current.position.ReadValue(), out var pt))
            {
                _clickMoveTarget = pt;
                _clickMoveQueued = true;
            }
        }

        // 좌클릭 누름 시작 → 시간 기록
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            _pcAttackPressTime = Time.time;
            _pcIsLongClicking  = false;
        }

        // 좌클릭 홀드 중 → 임계 시간 초과 시 긴 클릭 모드 진입
        if (Mouse.current.leftButton.isPressed && _pcAttackPressTime >= 0f)
        {
            if (!_pcIsLongClicking && Time.time - _pcAttackPressTime >= _longClickThreshold)
                _pcIsLongClicking = true;
        }

        // 좌클릭 릴리즈 → 발사 예약 (짧으면 AutoAim, 길면 조준 방향)
        if (Mouse.current.leftButton.wasReleasedThisFrame && _pcAttackPressTime >= 0f)
        {
            _attackQueued      = true;
            _pcAutoAimQueued   = !_pcIsLongClicking; // 짧은 클릭이면 AutoAim
            _pcAttackPressTime = -1f;
            _pcIsLongClicking  = false;
        }

        // Q 릴리즈 → 궁극기 발사
        if (Keyboard.current != null && Keyboard.current.qKey.wasReleasedThisFrame)
            _ultimateQueued = true;
    }

    // ── Fusion 입력 공급 콜백 (틱당 1회 호출) ─────────────────────────
    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        var data = new NetworkInputData();

        if (!IsMobile)
            FillPCInput(ref data);
        else
            FillMobileInput(ref data);

        input.Set(data);
    }

    void FillPCInput(ref NetworkInputData data)
    {
        // 이동
        if (_clickMoveQueued)
        {
            data.MoveClickTarget = _clickMoveTarget;
            data.UseClickMove    = true;
            _clickMoveQueued     = false;
        }

        // 조준 방향: 마우스 → 지면 → 플레이어 기준 방향
        if (Mouse.current != null &&
            ScreenToGround(Mouse.current.position.ReadValue(), out var aimPt) &&
            PlayerController.LocalPlayer != null)
        {
            var dir = aimPt - PlayerController.LocalPlayer.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                data.AimDirection = new Vector2(dir.x, dir.z).normalized;
        }

        // 공격 / 궁극기
        data.Attack      = _attackQueued;  _attackQueued  = false;
        data.UseUltimate = _ultimateQueued; _ultimateQueued = false;

        // AutoAim: 짧은 클릭 시 true
        if (_pcAutoAimQueued)
        {
            data.AutoAim     = true;
            _pcAutoAimQueued = false;
        }

        // Q 홀드 중 = 궁극기 조준 / 좌클릭 긴 홀드 중 = 공격 조준
        data.IsAiming = (_pcIsLongClicking) ||
                        (Keyboard.current != null && Keyboard.current.qKey.isPressed);
    }

    // 공격/궁극기 조이스틱의 이전 프레임 크기 (손 뗌 감지용)
    float _prevAttackMag;
    float _prevUltimateMag;

    void FillMobileInput(ref NetworkInputData data)
    {
        // 왼쪽 이동 조이스틱
        if (_moveJoystick != null)
            data.MoveDirection = _moveJoystick.Direction;

        // 오른쪽 공격 조이스틱
        if (_attackJoystick != null)
        {
            var dir = _attackJoystick.Direction;
            float mag = dir.magnitude;

            if (mag > 0.1f)
            {
                data.AimDirection = dir;
                data.IsAiming     = true;
            }

            // 이전 프레임엔 누르고 있었는데 이번 프레임에 손을 뗀 순간 → 발사
            bool released = _prevAttackMag > 0.1f && mag <= 0.1f;
            if (released)
            {
                data.Attack  = true;
                data.AutoAim = _prevAttackMag < 0.3f; // 조금만 당겼으면 Auto-Aim
            }

            _prevAttackMag = mag;
        }

        // 오른쪽 궁극기 조이스틱
        if (_ultimateJoystick != null)
        {
            var dir = _ultimateJoystick.Direction;
            float mag = dir.magnitude;

            if (mag > 0.1f)
            {
                data.AimDirection = dir;
                data.IsAiming     = true;
            }

            bool released = _prevUltimateMag > 0.1f && mag <= 0.1f;
            if (released)
                data.UseUltimate = true;

            _prevUltimateMag = mag;
        }
    }

    // ── 유틸리티 ─────────────────────────────────────────────────────
    /// <summary>
    /// 스크린 좌표 → 카메라 레이 → y=0 지면 평면 교점.
    /// 바닥 콜라이더 없이도 동작한다.
    /// </summary>
    public static bool ScreenToGround(Vector2 screenPos, out Vector3 worldPos)
    {
        var cam = Camera.main;
        if (cam == null) { worldPos = default; return false; }

        var ray = cam.ScreenPointToRay(screenPos);
        if (Mathf.Abs(ray.direction.y) > 1e-4f)
        {
            float t = -ray.origin.y / ray.direction.y;
            if (t > 0f)
            {
                worldPos = ray.origin + ray.direction * t;
                return true;
            }
        }
        worldPos = default;
        return false;
    }

    // ── INetworkRunnerCallbacks 스텁 ─────────────────────────────────
    public void OnObjectExitAOI(NetworkRunner r, NetworkObject o, PlayerRef p)                              { }
    public void OnObjectEnterAOI(NetworkRunner r, NetworkObject o, PlayerRef p)                             { }
    public void OnPlayerJoined(NetworkRunner r, PlayerRef p)                                                { }
    public void OnPlayerLeft(NetworkRunner r, PlayerRef p)                                                  { }
    public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput i)                                { }
    public void OnShutdown(NetworkRunner r, ShutdownReason s)                                               { }
    public void OnConnectedToServer(NetworkRunner r)                                                        { }
    public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason)                       { }
    public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest req, byte[] tok) { }
    public void OnConnectFailed(NetworkRunner r, NetAddress addr, NetConnectFailedReason reason)            { }
    public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list)                               { }
    public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data)            { }
    public void OnHostMigration(NetworkRunner r, HostMigrationToken token)                                  { }
    public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey k, ReadOnlySpan<byte> d)  { }
    public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey k, float progress)        { }
    public void OnSceneLoadDone(NetworkRunner r)                                                             { }
    public void OnSceneLoadStart(NetworkRunner r)                                                            { }
}
