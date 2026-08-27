using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 로비 매니저. 방 만들기 / 방 참가 / 대기실 슬롯 / 게임 시작을 담당한다.
///
/// ■ UI 구조 (Inspector 연결)
///   LobbyPanel  : 초기 화면 (방 만들기 / 참가하기)
///   RoomPanel   : 대기실 (방 코드 + 4슬롯 + 게임 시작)
///   JoinPanel   : 코드 입력 화면
/// </summary>
public class GameLauncher : MonoBehaviour, INetworkRunnerCallbacks
{
    // ── Inspector ─────────────────────────────────────────────────────
    [Header("Network")]
    [SerializeField] NetworkObject _playerPrefab;

    [Header("Lobby Panel")]
    [SerializeField] GameObject _lobbyPanel;
    [SerializeField] Button     _hostButton;
    [SerializeField] Button     _joinButton;
    [SerializeField] Button     _singleButton;  // 혼자 테스트용, 인터넷 불필요

    [Header("Room Panel")]
    [SerializeField] GameObject _roomPanel;
    [SerializeField] TMP_Text   _roomCodeText;    // "방 코드: 382719"
    [SerializeField] TMP_Text[] _playerSlots;     // 4개 텍스트 슬롯
    [SerializeField] Button     _startButton;     // Host 전용
    [SerializeField] TMP_Text   _statusText;

    [Header("Join Panel")]
    [SerializeField] GameObject     _joinPanel;
    [SerializeField] TMP_InputField _joinCodeInput;
    [SerializeField] Button         _confirmJoinButton;
    [SerializeField] Button         _backButton;

    [Header("Quit")]
    [SerializeField] Button _lobbyQuitButton;  // 로비 패널 종료 버튼
    [SerializeField] Button _roomQuitButton;   // 룸 패널 종료 버튼

    // ── Private ───────────────────────────────────────────────────────
    NetworkRunner _runner;
    bool          _isConnecting;
    bool          _isHost;
    string        _roomCode;

    readonly Dictionary<PlayerRef, NetworkObject> _spawnedPlayers = new();

    static readonly Vector3[] _spawnPoints =
    {
        new Vector3( 0f, 3f,  0f),
        new Vector3( 3f, 3f,  0f),
        new Vector3(-3f, 3f,  0f),
        new Vector3( 0f, 3f,  3f),
    };

    // ── Unity ─────────────────────────────────────────────────────────
    void Start()
    {
        _hostButton?.onClick.AddListener(OnHostClicked);
        _joinButton?.onClick.AddListener(OnJoinClicked);
        _singleButton?.onClick.AddListener(OnSingleClicked);
        _confirmJoinButton?.onClick.AddListener(OnConfirmJoinClicked);
        _backButton?.onClick.AddListener(OnBackClicked);
        _startButton?.onClick.AddListener(OnStartClicked);
        _lobbyQuitButton?.onClick.AddListener(OnQuitClicked);
        _roomQuitButton?.onClick.AddListener(OnQuitClicked);

        ShowPanel(Panel.Lobby);
    }

    // ── 버튼 핸들러 ───────────────────────────────────────────────────
    void OnHostClicked()
    {
        _roomCode = UnityEngine.Random.Range(100000, 999999).ToString();
        _isHost   = true;
        StartGame(GameMode.Host, _roomCode);
    }

    void OnJoinClicked() => ShowPanel(Panel.Join);

    void OnSingleClicked()
    {
        _roomCode = "Single";
        _isHost   = true;
        StartGame(GameMode.Single, _roomCode);
    }

    void OnConfirmJoinClicked()
    {
        string code = _joinCodeInput != null ? _joinCodeInput.text.Trim() : "";
        if (code.Length != 6)
        {
            SetStatus("6자리 코드를 입력해주세요.");
            return;
        }
        _roomCode = code;
        _isHost   = false;
        StartGame(GameMode.Client, _roomCode);
    }

    void OnBackClicked() => ShowPanel(Panel.Lobby);

    void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnStartClicked()
    {
        if (_runner == null) return;

        int count = 0;
        foreach (var _ in _runner.ActivePlayers) count++;

        if (count < 2)
        {
            SetStatus("최소 2명이 필요합니다.");
            return;
        }

        // 로비 패널을 숨기고 게임 시작
        ShowPanel(Panel.None);
        SetStatus("게임 시작!");
    }

    // ── 게임 연결 ─────────────────────────────────────────────────────
    async void StartGame(GameMode mode, string roomName)
    {
        if (_isConnecting) return;
        _isConnecting = true;
        SetStatus("연결 중...");

        if (_runner != null)
        {
            await _runner.Shutdown();
            _runner = null;
        }

        _runner              = gameObject.AddComponent<NetworkRunner>();
        _runner.ProvideInput = true;
        _runner.AddCallbacks(this);
        InputHandler.Instance?.RegisterWithRunner(_runner);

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
            // Single 모드는 혼자 테스트용 → 대기실 없이 바로 게임 시작
            if (mode == GameMode.Single)
            {
                ShowPanel(Panel.None);
                SetStatus("싱글 모드 시작");
            }
            else
            {
                ShowPanel(Panel.Room);
                if (_roomCodeText != null)
                    _roomCodeText.text = $"방 코드: {_roomCode}";

                _startButton?.gameObject.SetActive(_isHost);
                UpdateSlots();
            }
        }
        else
        {
            SetStatus($"연결 실패: {result.ShutdownReason}");
            ShowPanel(Panel.Lobby);
        }

        _isConnecting = false;
    }

    // ── 슬롯 업데이트 ─────────────────────────────────────────────────
    void UpdateSlots()
    {
        if (_playerSlots == null || _runner == null) return;

        var players = new List<PlayerRef>(_runner.ActivePlayers);

        for (int i = 0; i < _playerSlots.Length; i++)
        {
            if (_playerSlots[i] == null) continue;

            if (i < players.Count)
            {
                bool isMe = players[i] == _runner.LocalPlayer;
                _playerSlots[i].text = isMe ? "나" : $"Player {i + 1}";
            }
            else
            {
                _playerSlots[i].text = "대기 중...";
            }
        }

        // Host일 때만 시작 버튼 활성화 (2명 이상)
        if (_startButton != null && _isHost)
            _startButton.interactable = players.Count >= 2;
    }

    // ── INetworkRunnerCallbacks ────────────────────────────────────────
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (runner.IsServer && !_spawnedPlayers.ContainsKey(player) && _playerPrefab != null)
        {
            int idx = player.RawEncoded % _spawnPoints.Length;
            var obj = runner.Spawn(_playerPrefab, _spawnPoints[idx], Quaternion.identity, player);
            _spawnedPlayers[player] = obj;
        }
        UpdateSlots();
    }

    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (_spawnedPlayers.TryGetValue(player, out var obj))
        {
            if (obj != null) runner.Despawn(obj);
            _spawnedPlayers.Remove(player);
        }
        UpdateSlots();
    }

    public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
    {
        SetStatus($"연결 종료: {reason}");
        ShowPanel(Panel.Lobby);
        _isConnecting = false;
        if (_runner != null) { Destroy(_runner); _runner = null; }
    }

    public void OnConnectedToServer(NetworkRunner r) => SetStatus("서버 연결됨");

    public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason)
    {
        SetStatus($"연결 끊김: {reason}");
        ShowPanel(Panel.Lobby);
    }

    // ── 패널 전환 ─────────────────────────────────────────────────────
    enum Panel { None, Lobby, Room, Join }

    void ShowPanel(Panel panel)
    {
        _lobbyPanel?.SetActive(panel == Panel.Lobby);
        _roomPanel?.SetActive(panel == Panel.Room);
        _joinPanel?.SetActive(panel == Panel.Join);
    }

    void SetStatus(string msg)
    {
        if (_statusText != null) _statusText.text = msg;
        Debug.Log($"[GameLauncher] {msg}");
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
