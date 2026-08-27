using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 공격/궁극기 범위를 채워진 반투명 부채꼴 Mesh 로 표시한다.
///
/// ■ 세팅
///   플레이어 프리팹 자식에 빈 오브젝트를 만들고 이 컴포넌트를 추가한다.
///   Material 슬롯에 반투명 머티리얼을 연결한다.
///   (URP: Universal Render Pipeline/Unlit, Surface Type: Transparent 권장)
///
/// ■ 나중에 스킬 데이터 연동 시
///   SetRange(angle, radius) 를 호출해 각도/반지름을 갱신한다.
/// </summary>
public class AttackRangeIndicator : MonoBehaviour
{
    [Header("임시 값 - 나중에 스킬 데이터로 교체")]
    [SerializeField] float _angle  = 60f;
    [SerializeField] float _radius = 3f;

    [Header("시각 설정")]
    [SerializeField] int      _segments = 20;
    [SerializeField] Material _material;

    MeshFilter   _meshFilter;
    MeshRenderer _meshRenderer;
    Mesh         _mesh;

    void Awake()
    {
        _meshFilter   = gameObject.AddComponent<MeshFilter>();
        _meshRenderer = gameObject.AddComponent<MeshRenderer>();

        _meshRenderer.material          = _material;
        _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _meshRenderer.receiveShadows    = false;

        _mesh            = new Mesh { name = "AttackRangeMesh" };
        _meshFilter.mesh = _mesh;

        gameObject.SetActive(false);
    }

    /// <summary>부채꼴을 표시한다.</summary>
    /// <param name="direction">조준 방향 (XZ 평면, 월드 스페이스)</param>
    public void Show(Vector3 direction)
    {
        gameObject.SetActive(true);

        // 오브젝트 자체를 direction 방향으로 회전 → 메쉬는 항상 Z+ 기준으로만 생성
        var flatDir = new Vector3(direction.x, 0f, direction.z);
        if (flatDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(flatDir);

        BuildMesh();
    }

    /// <summary>부채꼴을 숨긴다.</summary>
    public void Hide() => gameObject.SetActive(false);

    /// <summary>나중에 스킬 데이터 시스템에서 호출해 각도/반지름을 갱신한다.</summary>
    public void SetRange(float angle, float radius)
    {
        _angle  = angle;
        _radius = radius;
    }

    void BuildMesh()
    {
        // 항상 Z+(forward) 기준으로 부채꼴 생성
        // 방향은 transform.rotation 으로 제어하므로 여기선 각도 계산 불필요
        float halfAngle = _angle / 2f;

        var vertices  = new Vector3[_segments + 2];
        var triangles = new int[_segments * 3];

        vertices[0] = Vector3.zero;

        for (int i = 0; i <= _segments; i++)
        {
            float a = (-halfAngle + (_angle / _segments) * i) * Mathf.Deg2Rad;
            vertices[i + 1] = new Vector3(Mathf.Sin(a), 0.01f, Mathf.Cos(a)) * _radius;
        }

        for (int i = 0; i < _segments; i++)
        {
            triangles[i * 3]     = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = i + 2;
        }

        _mesh.Clear();
        _mesh.vertices  = vertices;
        _mesh.triangles = triangles;
        _mesh.RecalculateNormals();
    }
}
