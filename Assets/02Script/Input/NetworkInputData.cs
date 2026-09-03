using Fusion;
using UnityEngine;

/// <summary>
/// Fusion 네트워크 입력 구조체.
/// </summary>
public struct NetworkInputData : INetworkInput
{
    // 이동
    public Vector2 MoveDirection;

    /// <summary>
    /// PC 우클릭 이동 목적지. UseClickMove 가 true 일 때만 유효.
    /// </summary>
    public Vector3 MoveClickTarget;

    // 조준
    /// <summary>
    /// XZ 평면상 정규화된 조준 방향.
    /// </summary>
    public Vector2 AimDirection;

    // 전투
    /// <summary>기본 공격 발사 (PC 좌클릭 / 모바일 공격 조이스틱 릴리즈)</summary>
    public NetworkBool Attack;

    /// <summary>궁극기 발사 (PC E 릴리즈 / 모바일 궁극기 조이스틱 릴리즈)</summary>
    public NetworkBool UseUltimate;

    /// <summary>조준 중 (PC E 홀드 / 모바일 조이스틱 드래그).</summary>
    public NetworkBool IsAiming;

    /// <summary>MoveDirection 대신 MoveClickTarget 으로 이동. PC 우클릭 시 true.</summary>
    public NetworkBool UseClickMove;

    /// <summary>Auto-Aim 발사 요청. 모바일에서 조이스틱을 드래그 없이 탭했을 때 true.</summary>
    public NetworkBool AutoAim;
}
