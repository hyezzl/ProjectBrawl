using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// 게임 상태 및 스폰 포인트를 관리하는 싱글톤 매니저.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Lobby Spawn Points")]
    [SerializeField] Transform[] _lobbySpawnPoints;

    [Header("Game Spawn Points")]
    [SerializeField] Transform[] _gameSpawnPoints;

    // 게임 시작 이벤트 - GameLauncher가 구독하여 UI를 닫음
    public static event Action OnGameStarted;

    void Awake()
    {
        Instance = this;
    }

    // 대기방 스폰 포인트 반환 (인덱스 순환)
    public Vector3 GetLobbySpawnPoint(int index)
    {
        if (_lobbySpawnPoints == null || _lobbySpawnPoints.Length == 0)
            return new Vector3(index * 2f, 1f, 0f);

        return _lobbySpawnPoints[index % _lobbySpawnPoints.Length].position;
    }

    // Host가 "게임 시작" 버튼을 눌렀을 때 GameLauncher에서 호출
    public void StartGame(NetworkRunner runner, Dictionary<PlayerRef, NetworkObject> spawnedPlayers)
    {
        if (!runner.IsServer) return;

        int i = 0;
        foreach (var kvp in spawnedPlayers)
        {
            var pc = kvp.Value?.GetComponent<PlayerController>();
            if (pc == null) { i++; continue; }

            Vector3 spawnPos = GetGameSpawnPoint(i);
            pc.RPC_TeleportToGameSpawn(spawnPos);
            i++;
        }
        // UI 닫기는 각 클라이언트의 RPC_TeleportToGameSpawn에서 HasInputAuthority 체크 후 처리
    }

    // PlayerController RPC에서 호출 - 각 클라이언트에서 로컬 이벤트 발행
    public void TriggerGameStarted() => OnGameStarted?.Invoke();

    Vector3 GetGameSpawnPoint(int index)
    {
        if (_gameSpawnPoints == null || _gameSpawnPoints.Length == 0)
            return new Vector3(index * 5f - 7.5f, 1f, 10f);

        return _gameSpawnPoints[index % _gameSpawnPoints.Length].position;
    }
}
