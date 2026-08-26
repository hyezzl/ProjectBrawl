using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 궁극기 충전 게이지 UI.
///
/// ■ Canvas 계층 예시 (모바일 HUD)
///   MobileHUD (Canvas)
///   └─ UltimateButton
///      ├─ Background (Image)
///      ├─ FillImage  (Image, Image Type = Filled, Fill Method = Radial360) ← _fillImage
///      ├─ ReadyFlash (Image, 완전 흰색)                                     ← _readyFlash (선택)
///      └─ UltimateJoystickGroup (CanvasGroup)                               ← _ultimateGroup
///
/// ■ 동작
///   - PlayerController.LocalPlayer 를 자동으로 추적한다 (Init 호출 불필요).
///   - 충전량 0~99 % : 게이지 표시 + 조이스틱 비활성화(알파 35 %)
///   - 충전량 100 %  : 게이지 가득 + 조이스틱 활성화 + ReadyFlash 깜빡임
/// </summary>
public class UltimateGauge : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Radial 360 타입의 Fill Image. fillAmount(0~1) 로 게이지를 표현한다.")]
    [SerializeField] Image _fillImage;

    [Tooltip("100 % 도달 시 깜빡이는 오버레이 이미지 (선택).")]
    [SerializeField] Image _readyFlash;

    [Header("Joystick Control")]
    [Tooltip("궁극기 조이스틱을 감싸는 CanvasGroup. 게이지 미달 시 비활성화.")]
    [SerializeField] CanvasGroup _ultimateGroup;

    // ─────────────────────────────────────────────────────────────────
    PlayerController _player;
    float            _flashPhase;

    void Update()
    {
        // LocalPlayer 가 스폰되면 자동으로 연결
        if (_player == null)
        {
            _player = PlayerController.LocalPlayer;
            return;
        }

        float pct   = Mathf.Clamp01(_player.UltimateCharge / 100f);
        bool  ready = pct >= 1f;

        // 게이지 채우기
        if (_fillImage != null)
            _fillImage.fillAmount = pct;

        // 조이스틱 활성/비활성
        if (_ultimateGroup != null)
        {
            _ultimateGroup.alpha          = ready ? 1f : 0.35f;
            _ultimateGroup.interactable   = ready;
            _ultimateGroup.blocksRaycasts = ready;
        }

        // 100 % 도달 플래시 애니메이션
        if (_readyFlash != null)
        {
            if (ready)
            {
                _flashPhase += Time.deltaTime * Mathf.PI * 2f; // 1 Hz 깜빡임
                float alpha = (Mathf.Sin(_flashPhase) + 1f) * 0.5f * 0.6f;
                _readyFlash.color = new Color(1f, 1f, 1f, alpha);
            }
            else
            {
                _flashPhase        = 0f;
                _readyFlash.color  = Color.clear;
            }
        }
    }
}
