using UnityEngine;

/// <summary>
/// 아이소메트릭 탑다운 팔로우 카메라.
///
/// ■ 세팅
///   Main Camera 오브젝트에 이 컴포넌트를 추가한다.
///   PlayerController.Spawned() 에서 SetTarget() 이 자동 호출된다.
///
/// ■ 추천 오프셋 (Inspector)
/// </summary>
public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Follow")]
    [SerializeField] Vector3 _offset      = new Vector3(0f, 14f, -10f);
    [SerializeField] float   _followSpeed = 8f;

    Transform _target;
    Vector3   _camVelocity;  // SmoothDamp 내부 속도 (자동 관리)

    void Awake()
    {
        Instance = this;

        // 오프셋 방향으로 카메라 rotation 고정 (캐릭터 회전에 영향받지 않음)
        if (_offset != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(-_offset.normalized);
    }

    public void SetTarget(Transform target) => _target = target;

    void LateUpdate()
    {
        if (_target == null) return;

        var desired = _target.position + _offset;
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref _camVelocity, 0.12f);
    }
}
