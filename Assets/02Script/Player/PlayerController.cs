using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PlayerState
{ 
    Idle,
    Run,
    Attack,
    Ultimate,
}


/// <summary>
/// 네트워크 플레이어 컨트롤러.
/// NetworkCharacterController(NCC) 를 통해 물리 이동을 처리하고,
/// 기본 공격·궁극기·Auto-Aim 을 담당한다.
///
/// ■ 프리팹 세팅 (P01 또는 플레이어 프리팹)
///   1. NetworkObject 추가
///   2. NetworkCharacterController 추가 (CharacterController 자동 추가됨)
///      - Center: (0, 1, 0)  Height: 2  Radius: 0.5  (캐릭터 크기에 맞게 조정)
///   3. PlayerController 추가
///   4. PlayerAnimator 추가
///   5. 자식 빈 오브젝트 "AimIndicator" 생성 → AimIndicator + LineRenderer 추가
///
/// ■ Animator Controller 세팅
///   - float 파라미터 "Speed" 추가 (0=Idle, 1=Run)
///   - Idle → Run 전환 조건: Speed > 0.1
///   - Run → Idle 전환 조건: Speed < 0.05
/// </summary>
[RequireComponent(typeof(NetworkCharacterController))]
public class PlayerController : NetworkBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────
    [Header("Movement")]
    [SerializeField] float _speed           = 5f;
    [SerializeField] float _rotationSpeed   = 720f;
    [SerializeField] float _arriveThreshold = 0.8f;  // 도착 판정 거리 (브레이킹 거리 고려)

    [Header("Combat")]
    [SerializeField] float _autoAimRange        = 10f;
    [SerializeField] float _ultimateChargeRate  = 8f;  // 초당 충전 %

    [Header("References")]
    [SerializeField] AimIndicator          _aimIndicator;
    [SerializeField] AttackRangeIndicator  _attackRangeIndicator;

    // ── 네트워크 상태 ─────────────────────────────────────────────────
    // 클릭-투-무브 상태 (재시뮬레이션 시 결정론적으로 복원되도록 [Networked])
    [Networked] Vector3 ClickTarget    { get; set; }
    [Networked] bool    UsingClickMove { get; set; }

    // 궁극기 충전량 (0~100). 게이지 UI 에서 읽는다.
    [Networked] public float UltimateCharge { get; private set; }

    // ── 로컬 레퍼런스 ─────────────────────────────────────────────────
    /// <summary>로컬 클라이언트가 조종하는 PlayerController 인스턴스.</summary>
    public static PlayerController LocalPlayer { get; private set; }

    NetworkCharacterController _ncc;
    PlayerAnimator             _anim;

    // ─────────────────────────────────────────────────────────────────
    public override void Spawned()
    {
        _ncc  = GetComponent<NetworkCharacterController>();
        _anim = GetComponent<PlayerAnimator>();

        // NCC 기본 최대 속도(2)를 지정 속도로 변경, 회전은 직접 제어
        _ncc.maxSpeed      = _speed;
        _ncc.rotationSpeed = 0f;
        _ncc.acceleration  = 80f;  // 가속 즉각 반응
        _ncc.braking       = 80f;  // 감속 즉각 반응 → XZ 관성 사실상 제거

        // CharacterController 캡슐을 캐릭터 크기에 맞게 코드로 보정
        // (프리팹에서 직접 설정했다면 이 블록은 무시해도 됨)
        var cc = GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.center     = new Vector3(0f, 1f, 0f); // 캡슐 중심을 허리 높이로
            cc.height     = 2f;
            cc.radius     = 0.5f;
            cc.stepOffset = 0.3f;
        }

        // Inspector 에서 연결되지 않았으면 자식 오브젝트에서 자동 탐색
        if (_aimIndicator == null)
            _aimIndicator = GetComponentInChildren<AimIndicator>(true);
        if (_attackRangeIndicator == null)
            _attackRangeIndicator = GetComponentInChildren<AttackRangeIndicator>(true);

        if (HasInputAuthority)
        {
            LocalPlayer = this;
            CameraController.Instance?.SetTarget(transform);
        }
    }

    // ── 고정 틱 시뮬레이션 ────────────────────────────────────────────
    public override void FixedUpdateNetwork()
    {
        // 입력이 없어도 Move(zero) 를 호출해야 NCC 내부 중력이 매 틱 적용됨
        Vector3 moveDir = Vector3.zero;

        if (GetInput(out NetworkInputData input))
        {
            moveDir = CalcMoveDirection(in input);
            ProcessCombat(in input);
        }

        // 이동/물리: 자기 캐릭터(HasInputAuthority)는 로컬 예측으로 즉시 실행
        //           Host(HasStateAuthority)는 권위 있는 물리 계산
        if (HasStateAuthority || HasInputAuthority)
        {
            if (moveDir.sqrMagnitude > 0.001f)
            {
                _ncc.Move(moveDir);
                RotateTo(moveDir);
            }
            else
            {
                _ncc.Move(Vector3.zero);
            }
        }

        // 궁극기 충전은 Host(StateAuthority)에서만 계산 (권위 필요)
        if (HasStateAuthority)
        {
            if (UltimateCharge < 100f)
                UltimateCharge = Mathf.Min(100f, UltimateCharge + _ultimateChargeRate * Runner.DeltaTime);
        }

        float normalizedSpeed = _ncc.Velocity.magnitude / Mathf.Max(_speed, 0.01f);
        _anim?.SetSpeed(normalizedSpeed, Runner.DeltaTime);
    }

    // ── 비주얼 프레임 (조준선 업데이트) ──────────────────────────────
    public override void Render()
    {
        if (HasInputAuthority)
            UpdateAimIndicator();

        float normalizedSpeed = _ncc.Velocity.magnitude / Mathf.Max(_speed, 0.01f);
        _anim?.SetSpeed(normalizedSpeed, Time.deltaTime);
    }

    // ── 이동 방향 계산 (Move 호출은 FixedUpdateNetwork 에서) ──────────
    Vector3 CalcMoveDirection(in NetworkInputData input)
    {
        // 새 목적지 클릭 → 즉시 정지 후 직선 이동
        if (input.UseClickMove)
        {
            ClickTarget    = input.MoveClickTarget;
            UsingClickMove = true;
            _ncc.Velocity  = Vector3.zero;
        }

        if (UsingClickMove)
        {
            var toTarget = ClickTarget - transform.position;
            toTarget.y   = 0f;

            if (toTarget.magnitude > _arriveThreshold)
                return toTarget.normalized;

            // 도착
            UsingClickMove = false;
            _ncc.Velocity  = Vector3.zero;
        }
        else if (input.MoveDirection.sqrMagnitude > 0.01f)
        {
            return new Vector3(input.MoveDirection.x, 0f, input.MoveDirection.y);
        }

        return Vector3.zero;
    }

    // ── 전투 처리 ─────────────────────────────────────────────────────
    void ProcessCombat(in NetworkInputData input)
    {
        // 실제 발사/스폰은 StateAuthority(소유자) 에서만 처리
        if (!HasStateAuthority) return;

        Vector3 aimDir = ResolveAimDirection(input.AimDirection, input.AutoAim);

        // 기본 공격
        if (input.Attack)
        {
            RotateTo(aimDir);
            FireAttack(aimDir);
        }

        // 궁극기 (충전 100 % 시에만)
        if (input.UseUltimate && UltimateCharge >= 100f)
        {
            RotateTo(aimDir);
            FireUltimate(aimDir);
            UltimateCharge = 0f;
        }
    }

    /// <summary>
    /// 조준 방향 해석.
    /// autoAim 이 true 이거나 입력 방향이 없으면 사거리 내 최인접 적 방향을 반환한다.
    /// </summary>
    Vector3 ResolveAimDirection(Vector2 aimDir2D, bool autoAim)
    {
        if (!autoAim && aimDir2D.sqrMagnitude > 0.001f)
            return new Vector3(aimDir2D.x, 0f, aimDir2D.y).normalized;

        return FindNearestEnemyDirection() ?? transform.forward;
    }

    Vector3? FindNearestEnemyDirection()
    {
        var cols = Physics.OverlapSphere(transform.position, _autoAimRange);
        float bestSqDist = float.MaxValue;
        Transform bestTarget = null;

        foreach (var col in cols)
        {
            if (col.transform == transform) continue;
            if (!col.TryGetComponent<PlayerController>(out _)) continue;

            float sqDist = (col.transform.position - transform.position).sqrMagnitude;
            if (sqDist < bestSqDist)
            {
                bestSqDist = sqDist;
                bestTarget = col.transform;
            }
        }

        if (bestTarget == null) return null;
        var dir = bestTarget.position - transform.position;
        dir.y = 0f;
        return dir.normalized;
    }

    // ── 조준선 (매 프레임 / 로컬 클라이언트 전용) ────────────────────
    void UpdateAimIndicator()
    {
        if (_aimIndicator == null) return;

        bool    show       = false;
        Vector3 dir        = Vector3.zero;
        bool    isUltimate = false;

        if (!InputHandler.IsMobile)
        {
            // Q 키 홀드 → 궁극기 조준선 표시
            if (Keyboard.current != null && Keyboard.current.qKey.isPressed &&
                Mouse.current    != null &&
                InputHandler.ScreenToGround(Mouse.current.position.ReadValue(), out var aimPt))
            {
                dir = aimPt - transform.position;
                dir.y = 0f;
                show       = dir.sqrMagnitude > 0.01f;
                isUltimate = true;
            }
            // 좌클릭 긴 홀드 → 공격 부채꼴 조준 표시
            else if (InputHandler.Instance != null && InputHandler.Instance.IsPcLongClickAiming &&
                     Mouse.current != null &&
                     InputHandler.ScreenToGround(Mouse.current.position.ReadValue(), out var attackAimPt))
            {
                dir = attackAimPt - transform.position;
                dir.y = 0f;
                show       = dir.sqrMagnitude > 0.01f;
                isUltimate = false;
            }
        }
        else if (InputHandler.Instance != null)
        {
            // 모바일: 조이스틱 드래그 중에만 조준선 표시
            var ud = InputHandler.Instance.UltimateJoystickDir;
            var ad = InputHandler.Instance.AttackJoystickDir;

            if (ud.magnitude > 0.1f)
            {
                dir  = new Vector3(ud.x, 0f, ud.y);
                show = true;
                isUltimate = true;
            }
            else if (ad.magnitude > 0.1f)
            {
                dir  = new Vector3(ad.x, 0f, ad.y);
                show = true;
            }
        }

        if (show && dir.sqrMagnitude > 0.001f)
        {
            _aimIndicator.Show(transform.position, dir.normalized,
                               isUltimate && UltimateCharge >= 100f);
            _attackRangeIndicator?.Show(dir.normalized);
        }
        else
        {
            _aimIndicator.Hide();
            _attackRangeIndicator?.Hide();
        }
    }

    // ── 공통 유틸 ─────────────────────────────────────────────────────
    void RotateTo(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.001f) return;
        direction.y = 0f;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(direction),
            _rotationSpeed * Runner.DeltaTime);
    }

    void FireAttack(Vector3 direction)
    {
        _anim?.TriggerAttack();
        // TODO: Runner.Spawn(attackPrefab, spawnPos, Quaternion.LookRotation(direction), ...)
        Debug.Log($" Attack → {direction:F2}");
    }

    void FireUltimate(Vector3 direction)
    {
        _anim?.TriggerUltimate();
        // TODO: Runner.Spawn(ultimatePrefab, spawnPos, Quaternion.LookRotation(direction), ...)
        Debug.Log($" Ultimate → {direction:F2}");
    }

    // ── 게임 시작 텔레포트 RPC ────────────────────────────────────────
    /// <summary>
    /// Host가 게임 시작 시 각 플레이어를 게임 스폰 포인트로 이동.
    /// StateAuthority(Host)에서 호출 → 모든 클라이언트에서 실행.
    /// </summary>
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_TeleportToGameSpawn(Vector3 position)
    {
        _ncc.Teleport(position);
        // 자신의 캐릭터일 때만 UI 닫기 이벤트 발행
        if (HasInputAuthority)
            GameManager.Instance?.TriggerGameStarted();
    }
}
