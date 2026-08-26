using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 브롤스타즈 스타일 가상 조이스틱.
///
/// ■ 계층 구조 예시
///   JoystickRoot (이 컴포넌트 + Image)
///   └─ Background (RectTransform + Image)  ← _background 에 연결
///      └─ Handle   (RectTransform + Image)  ← _handle 에 연결
///
/// ■ 이동 조이스틱
///   _dynamicBackground = true → 터치 위치에 배경이 따라 등장 (브롤스타즈 방식)
///
/// ■ 공격 / 궁극기 조이스틱
///   _dynamicBackground = false → 고정 위치에서 드래그
///   ConsumeRelease() + WasTap 으로 탭 vs 드래그를 구분해 Auto-Aim 여부를 판별
/// </summary>
public class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    // ── Inspector ─────────────────────────────────────────────────────
    [Header("UI Elements")]
    [SerializeField] RectTransform _background;
    [SerializeField] RectTransform _handle;

    [Header("Settings")]
    [Tooltip("조이스틱이 탭으로 인식할 최소 드래그 픽셀 (이 미만 = WasTap)")]
    [SerializeField] float _tapThreshold     = 10f;
    [Tooltip("핸들이 배경 중심으로부터 움직일 수 있는 최대 픽셀 반경")]
    [SerializeField] float _maxRadius        = 60f;
    [Tooltip("0 으로 처리하는 최소 입력 픽셀 (Dead-Zone)")]
    [SerializeField] float _deadZone         = 5f;
    [Tooltip("터치 위치에 배경을 동적으로 재배치 (이동 조이스틱 용)")]
    [SerializeField] bool  _dynamicBackground;

    // ── 공개 상태 ─────────────────────────────────────────────────────
    /// <summary>정규화된 조이스틱 방향 [-1, 1]. Dead-Zone 내부이거나 손을 뗐을 때는 Zero.</summary>
    public Vector2 Direction { get; private set; }

    /// <summary>손가락이 현재 올라가 있는지 여부. 궁극기 버튼 활성 상태 판별에 사용.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>
    /// 마지막 상호작용이 드래그 없는 퀵탭이었는지 여부.
    /// ConsumeRelease() 가 true 를 반환할 때 함께 읽는다.
    /// </summary>
    public bool WasTap { get; private set; }

    // ── Private ───────────────────────────────────────────────────────
    int     _touchId         = -1;
    Vector2 _origin;
    float   _maxDragPixels;   // 이번 인터랙션에서 최대로 드래그된 거리
    bool    _releasePending;  // ConsumeRelease() 에서 읽고 초기화할 플래그
    Vector2 _bgDefaultAnchor; // 동적 배경 복귀 위치

    // ─────────────────────────────────────────────────────────────────
    void Awake()
    {
        if (_background != null)
            _bgDefaultAnchor = _background.anchoredPosition;
    }

    // ── EventSystem 핸들러 ────────────────────────────────────────────
    public void OnPointerDown(PointerEventData e)
    {
        _touchId        = e.pointerId;
        IsEnabled       = true;
        _releasePending = false;
        WasTap          = false;
        _maxDragPixels  = 0f;

        // 동적 배경: 터치한 위치로 배경 이동
        if (_dynamicBackground && _background != null)
        {
            var parentRT = _background.parent as RectTransform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parentRT, e.position, e.pressEventCamera, out var local))
                _background.anchoredPosition = local;
        }

        _origin = _background != null
            ? (Vector2)_background.position
            : (Vector2)e.position;

        ApplyHandle(e.position);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != _touchId) return;
        ApplyHandle(e.position);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != _touchId) return;

        _touchId        = -1;
        IsEnabled       = false;
        Direction       = Vector2.zero;
        WasTap          = _maxDragPixels < _tapThreshold;
        _releasePending = true;

        // 핸들·배경 원위치
        if (_handle != null)
            _handle.anchoredPosition = Vector2.zero;

        if (_dynamicBackground && _background != null)
            _background.anchoredPosition = _bgDefaultAnchor;
    }

    void ApplyHandle(Vector2 screenPos)
    {
        var delta   = screenPos - _origin;
        var clamped = Vector2.ClampMagnitude(delta, _maxRadius);

        if (_handle != null)
            _handle.position = _origin + clamped;

        _maxDragPixels = Mathf.Max(_maxDragPixels, delta.magnitude);
        Direction      = delta.magnitude > _deadZone ? clamped / _maxRadius : Vector2.zero;
    }

    // ── 소비 패턴 (InputHandler.OnInput 에서 호출) ────────────────────
    /// <summary>
    /// 손가락을 뗀 직후 true 를 반환하고 플래그를 초기화한다.
    /// 한 틱에서만 true 를 반환하므로 빠른 탭도 놓치지 않는다.
    /// </summary>
    public bool ConsumeRelease()
    {
        if (!_releasePending) return false;
        _releasePending = false;
        return true;
    }
}
