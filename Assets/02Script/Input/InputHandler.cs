using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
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
/// </summary>
/// 
[DefaultExecutionOrder(-100)]
public class InputHandler : MonoBehaviour, INetworkRunnerCallbacks
{
    //  Singleton 
    public static InputHandler Instance { get; private set; }

    [Header("Mobile Joystick References")]
    [SerializeField] Joystick _moveJoystick;      // 이동 
    [SerializeField] Joystick _attackJoystick;    // 공격 방향
    [SerializeField] Joystick _ultimateJoystick;  // 궁극기 방향

    [Header("Force Mobile")]
    [Tooltip("에디터에서 모바일 입력을 강제 테스트할 때 체크")]
    [SerializeField] bool _forceMobileInEditor;

    // 클릭 차징 최대시간
    [Header("Click Threshold")]
    [SerializeField] float _longClickThreshold = 0.25f;

    // 플랫폼 판별 전역함수
    public static bool IsMobile =>
        Application.isMobilePlatform ||
        (Instance != null && Instance._forceMobileInEditor);

    //  공격/궁극기 조이스틱 방향
    public Vector2 AttackJoystickDir   => _attackJoystick   != null ? _attackJoystick.Direction   : Vector2.zero;
    public Vector2 UltimateJoystickDir => _ultimateJoystick != null ? _ultimateJoystick.Direction : Vector2.zero;

    /// PC 좌클릭 긴 홀드 중인지? (조준 부채꼴 표시 여부 판단용)
    public bool IsPcLongClickAiming => _pcIsLongClicking;

    // PC 입력 누적큐
    bool    _clickMoveQueued;
    Vector3 _clickMoveTarget;
    bool    _attackQueued;
    bool    _ultimateQueued;
    bool    _pcAutoAimQueued; // 짧은 클릭 시 AutoAim 플래그

    // PC 좌클릭 홀드 상태
    float _pcAttackPressTime = -1f; // 누른 시각
    bool  _pcIsLongClicking  = false; // 긴 클릭 조준 모드 진입 여부

    // 게임이 시작되고 이 오브젝트가 메모리에 로드되는 순간 자기 자신을 전역변수인 Instance에 등록
    void Awake()
    {
        Instance = this;
    }

    // 네트워크 관리자(NetworkRunner)를 찾아 등록(Register)함수 실행
    void Start()
    {
        var runner = FindFirstObjectByType<NetworkRunner>();
        if (runner != null) RegisterWithRunner(runner);
    }

    // 이 스크립트(InputHandler)가 보내는 네트워크 입력 신호를 Fusion 네트워크 망에 연결
    // NetworkRunner 가 생성된 직후 외부(GameManager 등)에서 호출해 등록.
    public void RegisterWithRunner(NetworkRunner runner) => runner.AddCallbacks(this);


    // 매 프레임 PC 입력 스냅샷
    // 플레이어 입력을 수집하여 큐로 관리
    void Update()
    {
        // 모바일 기기이거나, PC에 마우스가 연결되어 있지 않으면 즉시종료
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
            _pcIsLongClicking  = false;     // 대기중! 
        }

        // 좌클릭 홀드
        // 임계 시간 초과 시 긴 클릭 모드 진입
        if (Mouse.current.leftButton.isPressed && _pcAttackPressTime >= 0f)
        {
            if (!_pcIsLongClicking && Time.time - _pcAttackPressTime >= _longClickThreshold)
                _pcIsLongClicking = true;
        }

        // 좌클릭 릴리즈 → 발사 예약
        // 짧으면 AutoAim, 길면 조준 방향
        if (Mouse.current.leftButton.wasReleasedThisFrame && _pcAttackPressTime >= 0f)
        {
            _attackQueued = true;
            _pcAutoAimQueued = !_pcIsLongClicking; // 짧은 클릭이면 AutoAim
            _pcAttackPressTime = -1f;   // 초기화
            _pcIsLongClicking = false;
        }

        // Q 릴리즈 → 궁극기 발사
        if (Keyboard.current != null && Keyboard.current.qKey.wasReleasedThisFrame)
            _ultimateQueued = true;
    }

    // Fusion 입력 공급 콜백
    // 틱당 1회 호출
    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        // 네트워크로 정성할 빈 구조체 생성
        var data = new NetworkInputData();  // 원본

        // 플랫폼에 따라 다른 데이터채우기
        if (!IsMobile)
            FillPCInput(ref data);
        else
            FillMobileInput(ref data);

        // 패킹 완료된 입력 데이터를 Fusion 엔진 통신 망에 전달
        input.Set(data);
    }

    // 데이터 패키지에 데이터를 채워넣는 함수
    // ??? 복사본이 아닌 data메모리 주소 그자체를 참조하여 값을 채움???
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

    // 공격/궁극기 조이스틱의 이전 프레임 크기
    // 손 뗌 감지용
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

            // 이전 프레임엔 누르고 있었는데 이번 프레임에 손을 뗀 순간  발사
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

    
    
    // 모니터 화면상의 2D좌표(마우스 위치)를 Ray를 이용해 게임 내 3D바닥의 실제 위치 좌표로 변환
    // 지형과의 교점을 찾으면 true / 실패하면 false 반환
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

    //  INetworkRunnerCallbacks 스텁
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
