using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 플레이어 → 조준 방향으로 직선 조준선(Aim Indicator)을 LineRenderer 로 렌더링한다.
///
/// ■ 세팅
///   플레이어 프리팹 자식에 빈 오브젝트를 만들고
///   이 컴포넌트와 LineRenderer 를 함께 추가한다.
///   LineRenderer 의 Material 은 Particles/Standard Unlit 등 반투명 셰이더를 권장.
///
/// ■ 색상
///   - 기본 공격 조준 : _attackColor (노란색 계열)
///   - 궁극기 조준    : _ultimateColor (파란색 계열, 게이지 100 % 에만 사용)
///   - 게이지 미달 궁극기 조준 : _notReadyColor (회색 계열)
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class AimIndicator : MonoBehaviour
{
    [Header("Shape")]
    [SerializeField] float _length     = 6f;
    [SerializeField] float _startWidth = 0.12f;
    [SerializeField] float _endWidth   = 0.03f;

    [Header("Colors")]
    [SerializeField] Color _attackColor   = new Color(1.0f, 0.85f, 0.1f, 0.90f);
    [SerializeField] Color _ultimateColor = new Color(0.2f, 0.85f, 1.0f, 0.95f);
    [SerializeField] Color _notReadyColor = new Color(0.6f, 0.6f, 0.6f, 0.50f);

    LineRenderer _line;

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace     = true;
        _line.positionCount     = 2;
        _line.startWidth        = _startWidth;
        _line.endWidth          = _endWidth;
        _line.shadowCastingMode = ShadowCastingMode.Off;
        _line.receiveShadows    = false;
        _line.enabled           = false;
    }

    /// <summary>
    /// 조준선을 표시한다.
    /// </summary>
    /// <param name="origin">플레이어 월드 위치.</param>
    /// <param name="direction">정규화된 조준 방향 (XZ 평면).</param>
    /// <param name="isUltimateReady">궁극기 100 % 충전 시 true → 파란 색상 사용.</param>
    /// <param name="isUltimateAiming">궁극기 모드이지만 게이지 미달 시 true → 회색 색상 사용.</param>
    public void Show(Vector3 origin, Vector3 direction,
                     bool isUltimateReady, bool isUltimateAiming = false)
    {
        _line.enabled = true;

        Color baseColor;
        if (isUltimateReady)
            baseColor = _ultimateColor;
        else if (isUltimateAiming)
            baseColor = _notReadyColor;
        else
            baseColor = _attackColor;

        _line.startColor = baseColor;
        _line.endColor   = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);

        // 지면보다 살짝 위에서 시작해 Z-Fighting 방지
        var start = origin + Vector3.up * 0.06f;
        _line.SetPosition(0, start);
        _line.SetPosition(1, start + direction.normalized * _length);
    }

    /// <summary>조준선을 숨긴다.</summary>
    public void Hide() => _line.enabled = false;
}
