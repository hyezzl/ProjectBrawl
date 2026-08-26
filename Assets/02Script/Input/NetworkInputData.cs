using Fusion;
using UnityEngine;

/// <summary>
/// Fusion 네트워크 입력 구조체.
/// PC(LoL식 우클릭 이동·좌클릭 공격·E 궁극기)와 모바일(브롤스타즈식 조이스틱) 입력을 통합한다.
/// </summary>
public struct NetworkInputData : INetworkInput
{
    // ── 이동 ────────────────────────────────────────────────────────
    /// <summary>
    /// 방향 이동 벡터 (모바일 왼쪽 조이스틱 / 추후 WASD 대응 예정). 정규화된 XZ 값.
    /// </summary>
    public Vector2 MoveDirection;

    /// <summary>
    /// PC 우클릭 이동 목적지 (월드 좌표). UseClickMove 가 true 일 때만 유효.
    /// </summary>
    public Vector3 MoveClickTarget;

    // ── 조준 ────────────────────────────────────────────────────────
    /// <summary>
    /// XZ 평면상 정규화된 조준 방향.
    /// PC: 마우스 커서 → 지면 투영 → 플레이어 기준 방향.
    /// 모바일: 조이스틱 방향을 XZ로 매핑.
    /// </summary>
    public Vector2 AimDirection;

    // ── 액션 플래그 ─────────────────────────────────────────────────
    /// <summary>기본 공격 발사 (PC 좌클릭 / 모바일 공격 조이스틱 릴리즈).</summary>
    public NetworkBool Attack;

    /// <summary>궁극기 발사 (PC E 릴리즈 / 모바일 궁극기 조이스틱 릴리즈). 100 % 충전 시에만 유효.</summary>
    public NetworkBool UseUltimate;

    /// <summary>조준 중 (PC E 홀드 / 모바일 조이스틱 드래그). AimIndicator 활성화 기준.</summary>
    public NetworkBool IsAiming;

    /// <summary>MoveDirection 대신 MoveClickTarget 으로 이동. PC 우클릭 시 true.</summary>
    public NetworkBool UseClickMove;

    /// <summary>Auto-Aim 발사 요청. 모바일에서 조이스틱을 드래그 없이 탭했을 때 true.</summary>
    public NetworkBool AutoAim;
}
