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

    [Header("Look")]
    [Tooltip("LookAt 보정값. (0,0,2) 이면 캐릭터 앞쪽을 약간 더 보여준다.")]
    [SerializeField] Vector3 _lookOffset  = new Vector3(0f, 0f, 2f);

    Transform _target;

    // ─────────────────────────────────────────────────────────────────
    void Awake() => Instance = this;

    /// <summary>추적할 트랜스폼을 설정한다. PlayerController.Spawned() 에서 자동 호출.</summary>
    public void SetTarget(Transform target) => _target = target;

    void LateUpdate()
    {
        if (_target == null) return;

        // 부드러운 이동 보간
        var desired = _target.position + _offset;
        transform.position = Vector3.Lerp(transform.position, desired, _followSpeed * Time.deltaTime);

        // 캐릭터 방향 주시
        transform.LookAt(_target.position + _lookOffset);
    }
}
