using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 게임 시작 로비 매니저.
/// Host 또는 Client 로 NetworkRunner 를 시작하고 룸에 입장한다.
///
/// ■ 씬 세팅
///   빈 오브젝트 "GameLauncher" 에 이 컴포넌트를 추가.
///   Lobby UI Canvas 를 만들고 아래 요소들을 Inspector 에 연결:
///     - _lobbyPanel      : 로비 전체 Panel
///     - _roomNameInput   : 룸 이름 InputField (TMP)
///     - _hostButton      : "방 만들기" Button
///     - _joinButton      : "빠른 참가" Button
///     - _statusText      : 상태 메시지 TextMeshPro
///
/// ■ 플레이어 프리팹 세팅
///   _playerPrefab 에 NetworkObject + PlayerController 가 붙은 프리팹을 연결.
/// </summary>
public class GameLauncher : MonoBehaviour, INetworkRunnerCallbacks
{
    // ── Inspector ─────────────────────────────────────────────────────
    [Header("Network")]
    [Tooltip("NetworkObject + PlayerController 가 붙은 플레이어 프리팹")]
    [SerializeField] NetworkObject _playerPrefab;

    [Header("UI References")]
    [SerializeField] GameObject     _lobbyPanel;
    [SerializeField] TMP_InputField _roomNameInput;
    [SerializeField] Button         _hostButton;
    [SerializeField] Button         _joinButton;
    [SerializeField] Button         _singleButton;  // 혼자 테스트용
    [SerializeField] TMP_Text       _statusText;

    // ── Private ───────────────────────────────────────────────────────
    NetworkRunner _runner;
    bool          _isConnecting;

    // 플레이어별 스폰된 오브젝트 추적 (중복 스폰 방지 + 퇴장 시 디스폰)
    readonly Dictionary<PlayerRef, NetworkObject> _spawnedPlayers = new();

    static readonly Vector3[] _spawnPoints =
    {
        new Vector3( 0f, 3f,  0f),
        new Vector3( 3f, 3f,  0f),
        new Vector3(-3f, 3f,  0f),
        new Vector3( 0f, 3f,  3f),
        new Vector3( 0f, 3f, -3f),
    };

    // ── Unity ─────────────────────────────────────────────────────────
    void Start()
    {
        _hostButton?.onClick.AddListener(OnHostClicked);
        _joinButton?.onClick.AddListener(OnJoinClicked);
        _singleButton?.onClick.AddListener(OnSingleClicked);  // 혼자 테스트
        SetStatus("방 이름을 입력하고 시작하세요.");
    }

    void OnHostClicked()   => StartGame(GameMode.Host);
    void OnJoinClicked()   => StartGame(GameMode.AutoHostOrClient);
    void OnSingleClicked() => StartGame(GameMode.Single); // 로컬 전용, 인터넷 불필요

    // ── 게임 시작 ─────────────────────────────────────────────────────
    async void StartGame(GameMode mode)
    {
        if (_isConnecting) return;
        _isConnecting = true;
        SetStatus("연결 중...");
        SetButtonsInteractable(false);

        if (_runner != null)
        {
            await _runner.Shutdown();
            _runner = null;
        }

        _runner              = gameObject.AddComponent<NetworkRunner>();
        _runner.ProvideInput = true;
        _runner.AddCallbacks(this);

        InputHandler.Instance?.RegisterWithRunner(_runner);

        string roomName = _roomNameInput != null && _roomNameInput.text.Length > 0
            ? _roomNameInput.text
            : "ProjectBrawlRoom";

        var result = await _runner.StartGame(new StartGameArgs
        {
            GameMode     = mode,
            SessionName  = roomName,
            Scene        = SceneRef.FromIndex(
                               UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex),
            SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>(),
        });

        if (result.Ok)
        {
            SetStatus($"입장 완료! ({mode})");
            _lobbyPanel?.SetActive(false);
        }
        else
        {
            SetStatus($"연결 실패: {result.ShutdownReason}");
            SetButtonsInteractable(true);
        }

        _isConnecting = false;
    }

    // ── INetworkRunnerCallbacks ────────────────────────────────────────
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        // 스폰 권한 체크 (Host모드 = IsServer, Shared모드 = MasterClient, Single모드 = IsServer)
        if (!runner.IsServer && !runner.IsSharedModeMasterClient) return;

        // 이미 스폰된 플레이어 중복 방지
        if (_spawnedPlayers.ContainsKey(player)) return;

        if (_playerPrefab == null)
        {
            Debug.LogWarning("[GameLauncher] _playerPrefab 이 연결되지 않았습니다!");
            return;
        }

        int idx        = player.RawEncoded % _spawnPoints.Length;
        var playerObj  = runner.Spawn(_playerPrefab, _spawnPoints[idx], Quaternion.identity, player);
        _spawnedPlayers[player] = playerObj;
        SetStatus($"플레이어 {player} 입장");
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        // 퇴장 시 스폰 오브젝트 정리
        if (_spawnedPlayers.TryGetValue(player, out var obj))
        {
            if (obj != null) runner.Despawn(obj);
            _spawnedPlayers.Remove(player);
        }
        SetStatus($"플레이어 {player} 퇴장");
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
    {
        SetStatus($"연결 종료: {reason}");
        SetButtonsInteractable(true);
        _lobbyPanel?.SetActive(true);
        _isConnecting = false;
        if (_runner != null) { Destroy(_runner); _runner = null; }
    }

    public void OnConnectedToServer(NetworkRunner r) => SetStatus("서버 연결 성공");

    public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason)
    {
        SetStatus($"연결 끊김: {reason}");
        SetButtonsInteractable(true);
        _lobbyPanel?.SetActive(true);
    }

    void SetStatus(string msg)
    {
        if (_statusText != null) _statusText.text = msg;
        Debug.Log($"[GameLauncher] {msg}");
    }

    void SetButtonsInteractable(bool v)
    {
        if (_hostButton != null) _hostButton.interactable = v;
        if (_joinButton != null) _joinButton.interactable = v;
    }

    // ── 미사용 콜백 스텁 ──────────────────────────────────────────────
    public void OnInput(NetworkRunner r, NetworkInput i)                                                     { }
    public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput i)                                 { }
    public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest q, byte[] t)      { }
    public void OnConnectFailed(NetworkRunner r, NetAddress a, NetConnectFailedReason reason)                { }
    public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list)                                { }
    public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data)             { }
    public void OnHostMigration(NetworkRunner r, HostMigrationToken t)                                       { }
    public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey k, ReadOnlySpan<byte> d)   { }
    public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey k, float progress)         { }
    public void OnSceneLoadDone(NetworkRunner r)                                                              { }
    public void OnSceneLoadStart(NetworkRunner r)                                                             { }
    public void OnObjectExitAOI(NetworkRunner r, NetworkObject o, PlayerRef p)                               { }
    public void OnObjectEnterAOI(NetworkRunner r, NetworkObject o, PlayerRef p)                              { }
}
