using UnityEngine;

/// <summary>
/// 네트워크 상태(속도)를 Animator 파라미터로 전달한다.
///
/// ■ Animator Controller 필수 파라미터
///   - "Speed"  (float) : 0 = Idle, 1 = 전속력 달리기
///
/// ■ 권장 State 구성 (Default.controller 수정)
///   - Idle03  → Run (Speed > 0.10, transition 0.15s)
///   - Run     → Idle03 (Speed < 0.05, transition 0.10s)
///   Run 상태는 Blend Tree 로 만들어 Run01FWD / Run01BWD / Run01Left / Run01Right 를
///   X(Horizontal) · Y(Vertical) 로 분기하면 8방향 애니메이션을 구현할 수 있다.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerAnimator : MonoBehaviour
{
    static readonly int _speedHash        = Animator.StringToHash("Speed");
    static readonly int _horizontalHash   = Animator.StringToHash("Horizontal");
    static readonly int _verticalHash     = Animator.StringToHash("Vertical");
    static readonly int _attackHash       = Animator.StringToHash("Attack");
    static readonly int _ultimateHash     = Animator.StringToHash("Ultimate");

    Animator _animator;

    void Awake() => _animator = GetComponent<Animator>();

    /// <summary>
    /// 이동 속도를 업데이트한다.
    /// </summary>
    /// <param name="normalizedSpeed">0(정지) ~ 1(최고속). NCC 속도 / 최고속도 값을 전달.</param>
    /// <param name="deltaTime">부드러운 보간을 위한 delta time (Runner.DeltaTime 권장).</param>
    public void SetSpeed(float normalizedSpeed, float deltaTime)
    {
        _animator.SetFloat(_speedHash, normalizedSpeed, 0.1f, deltaTime);
    }

    /// <summary>공격 애니메이션 트리거.</summary>
    public void TriggerAttack()   => _animator.SetTrigger(_attackHash);

    /// <summary>궁극기 애니메이션 트리거.</summary>
    public void TriggerUltimate() => _animator.SetTrigger(_ultimateHash);
    /// <param name="horizontal">-1(왼) ~ 1(오른). 캐릭터 로컬 기준.</param>
    /// <param name="vertical">-1(뒤) ~ 1(앞). 캐릭터 로컬 기준.</param>
    /// <param name="deltaTime">보간용 delta time.</param>
    public void SetDirection(float horizontal, float vertical, float deltaTime)
    {
        _animator.SetFloat(_horizontalHash, horizontal, 0.1f, deltaTime);
        _animator.SetFloat(_verticalHash,   vertical,   0.1f, deltaTime);
    }
}
