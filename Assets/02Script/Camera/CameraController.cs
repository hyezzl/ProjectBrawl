using UnityEngine;

/// <summary>
/// 아이소메트릭 탑다운 팔로우 카메라.
///
/// ■ 세팅
///   Main Camera 오브젝트에 이 컴포넌트를 추가한다.
///   PlayerController.Spawned() 에서 SetTarget() 이 자동 호출된다.
///
/// ■ 추천 오프셋 (Inspector)
///   _offset = (0, 14, -10) → 45° 아이소메트릭
///   _offset = (0, 20, -1)  → 탑다운 (거의 수직)
/// </summary>
public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Follow")]
    [Tooltip("플레이어로부터의 카메라 오프셋 (월드 공간).")]
    [SerializeField] Vector3 _offset      = new Vector3(0f, 14f, -10f);
    [Tooltip("카메라 이동 보간 속도. 높을수록 캐릭터에 딱 붙어 따라온다.")]
    [SerializeField] float   _followSpeed = 8f;

    Transform _target;
    Vector3   _camVelocity;  // SmoothDamp 내부 속도 (자동 관리)

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        Instance = this;

        // 오프셋 방향으로 카메라 rotation 고정 (캐릭터 회전에 영향받지 않음)
        if (_offset != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(-_offset.normalized);
    }

    /// <summary>추적할 트랜스폼을 설정한다. PlayerController.Spawned() 에서 자동 호출.</summary>
    public void SetTarget(Transform target) => _target = target;

    void LateUpdate()
    {
        if (_target == null) return;

        // SmoothDamp: 목표 위치까지 자연스럽게 감속하며 추적
        var desired = _target.position + _offset;
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref _camVelocity, 0.12f);
        // rotation은 Awake에서 고정 → LookAt 제거로 캐릭터 회전에 완전히 무관
    }
}
