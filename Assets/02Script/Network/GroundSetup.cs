using UnityEngine;

/// <summary>
/// 씬 최초 실행 시 지면 역할을 하는 BoxCollider 평면을 자동 생성한다.
/// 씬에 빈 오브젝트 "GroundSetup" 를 만들고 이 컴포넌트를 추가하면 된다.
/// (콜라이더가 없는 타일맵 씬에서 캐릭터가 땅을 밟을 수 있게 한다.)
/// </summary>
public class GroundSetup : MonoBehaviour
{
    [Tooltip("지면 콜라이더의 가로/세로 크기 (맵 크기에 맞게 조절)")]
    [SerializeField] Vector2 _size = new Vector2(200f, 200f);

    [Tooltip("지면 Y 높이 (기본 0)")]
    [SerializeField] float _groundY = 0f;

    [Tooltip("Ground 레이어 번호 (TagManager 에서 Ground 레이어 추가 후 설정)")]
    [SerializeField] int _groundLayer = 0; // Default layer

    void Awake()
    {
        // 이미 씬에 GroundCollider 오브젝트가 있으면 중복 생성 방지
        if (GameObject.Find("GroundCollider") != null) return;

        var go = new GameObject("GroundCollider");
        go.layer = _groundLayer;
        go.transform.position = new Vector3(0f, _groundY - 0.05f, 0f); // 지면보다 살짝 아래

        var box         = go.AddComponent<BoxCollider>();
        box.size        = new Vector3(_size.x, 0.1f, _size.y); // 아주 얇은 판
        box.center      = Vector3.zero;

        Debug.Log($"[GroundSetup] 지면 콜라이더 생성 완료  크기: {_size.x} × {_size.y}");
    }
}
