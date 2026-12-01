using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>在玩法场景模拟鱼群的三维碰撞，XY 对应水面，Z 对应堆叠深度。</summary>
internal sealed class PondFishMotion
{
    private const float PixelsPerUnit = 100f;
    private const float StepTime = 1f / 60f;
    private const float FishThickness = 0.24f;
    private const float PondGravity = 15f;
    private const float CenterPressure = 0.20f;
    private const float RimPressure = 1.05f;
    private const float RimPressureStart = 0.45f;
    private const float VacancyRadius = 3.5f;
    private const float VacancyDepth = 1.15f;
    private const float VacancyImpulse = 1.6f;
    private const int VacancyNeighborCount = 6;
    private const float WallThickness = 0.3f;
    private const float WallHeight = 14f;
    private const int WallCount = 5;
    private const int RestSteps = 12;

    private static readonly Vector2[] Anchors = BuildAnchors();
    // 体型只做小幅随机，避免同一种鱼在池子里忽大忽小（画面按内容归一后不需要再靠随机拉开层次）。
    private static readonly float[] FishScales = { 0.96f, 1.07f, 1.00f, 0.94f, 1.04f, 0.98f, 1.09f };
    private static readonly float[] FishTilts = { -32f, 53f, -57f, 15f, 36f, -42f, 4f, 63f, -24f, 24f, -11f };

    private readonly Rigidbody[] _bodies = new Rigidbody[FishPondGame.VisibleFishPoolSize];
    private readonly MeshCollider[] _colliders = new MeshCollider[FishPondGame.VisibleFishPoolSize];
    private readonly Sprite[] _sprites = new Sprite[FishPondGame.VisibleFishPoolSize];
    private readonly int[] _ranks = new int[FishPondGame.VisibleFishPoolSize];
    private readonly int[] _depthOrder = new int[FishPondGame.VisibleFishPoolSize];
    private readonly Vector3[] _pooledSpawnPositions = new Vector3[FishPondGame.VisibleFishPoolSize];
    private readonly bool[] _hasPooledSpawnPosition = new bool[FishPondGame.VisibleFishPoolSize];
    private readonly BoxCollider[] _walls = new BoxCollider[WallCount];
    private readonly Rigidbody[] _vacancyNeighbors = new Rigidbody[VacancyNeighborCount];
    private readonly float[] _vacancyDistances = new float[VacancyNeighborCount];
    private readonly Dictionary<Sprite, Mesh> _hulls = new Dictionary<Sprite, Mesh>();
    private readonly Comparison<int> _compareDepth;
    private GameObject _root;
    private GameObject _bodyPrefab;
    private PhysicMaterial _material;
    private Mesh _defaultHull;
    private Vector2 _halfSize;
    private float _carry;
    private int _shakeCount;
    private int _quietSteps;
    private bool _moving;
    private bool _stepPending;
    private bool _poseDirty;

    public PondFishMotion()
    {
        _compareDepth = CompareDepth;
        Reset();
    }

    public void Layout(Vector2 size)
    {
        Vector2 nextHalfSize = Vector2.Max(Vector2.one, size / (2f * PixelsPerUnit) - Vector2.one * 0.16f);
        if (_halfSize == nextHalfSize) return;

        Vector2 previousHalfSize = _halfSize;
        _halfSize = nextHalfSize;
        if (_root == null) return;
        PlaceWalls();

        Vector2 scale = new Vector2(_halfSize.x / previousHalfSize.x, _halfSize.y / previousHalfSize.y);
        foreach (Rigidbody body in _bodies)
        {
            if (body == null || !body.gameObject.activeSelf) continue;
            Vector3 position = body.position;
            body.position = new Vector3(position.x * scale.x, position.y * scale.y, position.z);
            body.WakeUp();
            _moving = true;
        }
    }

    public void Reset()
    {
        for (int i = 0; i < _bodies.Length; i++)
        {
            if (_bodies[i] != null) _bodies[i].gameObject.SetActive(false);
            _ranks[i] = _depthOrder[i] = i;
        }
        Array.Clear(_hasPooledSpawnPosition, 0, _hasPooledSpawnPosition.Length);
        _carry = 0f;
        _shakeCount = 0;
        _quietSteps = 0;
        _moving = false;
        _stepPending = false;
        _poseDirty = false;
    }

    public void SetFish(int index, bool visible, Transform parent, bool enterAtBottom = false)
    {
        Rigidbody body = _bodies[index];
        if (!visible)
        {
            if (body == null || !body.gameObject.activeSelf) return;
            Vector3 removedPosition = body.position;
            _pooledSpawnPositions[index] = removedPosition;
            _hasPooledSpawnPosition[index] = true;
            body.gameObject.SetActive(false);
            ReleaseAroundVacancy(removedPosition);
            _moving = true;
            _quietSteps = 0;
            return;
        }

        if (body == null)
        {
            EnsurePhysics(parent);
            body = CreateBody(index);
        }
        if (body.gameObject.activeSelf) return;
        Vector3 spawn = enterAtBottom && _hasPooledSpawnPosition[index]
            ? new Vector3(_pooledSpawnPositions[index].x, _pooledSpawnPositions[index].y, BottomSpawnZ(index))
            : SpawnPoint(index, enterAtBottom);
        _hasPooledSpawnPosition[index] = false;
        body.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, 0f, RestTilt(index)));
        body.gameObject.SetActive(true);
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();
        _moving = true;
        if (enterAtBottom) UpdateRanks();
    }

    private void ReleaseAroundVacancy(Vector3 vacancy)
    {
        Array.Clear(_vacancyNeighbors, 0, _vacancyNeighbors.Length);
        for (int i = 0; i < _vacancyDistances.Length; i++)
            _vacancyDistances[i] = float.PositiveInfinity;

        // 只给空位附近最近的几条鱼一个轻推，其余鱼通过刚体接触接收位移。
        foreach (Rigidbody neighbor in _bodies)
        {
            if (neighbor == null || !neighbor.gameObject.activeSelf) continue;
            Vector3 offset = neighbor.position - vacancy;
            float depth = Mathf.Abs(offset.z);
            if (depth >= VacancyDepth) continue;
            Vector2 planarOffset = new Vector2(offset.x, offset.y);
            float distanceSquared = planarOffset.sqrMagnitude;
            if (distanceSquared >= VacancyRadius * VacancyRadius) continue;

            float score = distanceSquared + depth * depth;
            for (int slot = 0; slot < VacancyNeighborCount; slot++)
            {
                if (score >= _vacancyDistances[slot]) continue;
                for (int move = VacancyNeighborCount - 1; move > slot; move--)
                {
                    _vacancyDistances[move] = _vacancyDistances[move - 1];
                    _vacancyNeighbors[move] = _vacancyNeighbors[move - 1];
                }
                _vacancyDistances[slot] = score;
                _vacancyNeighbors[slot] = neighbor;
                break;
            }
        }

        for (int i = 0; i < VacancyNeighborCount; i++)
        {
            Rigidbody neighbor = _vacancyNeighbors[i];
            if (neighbor == null) continue;
            Vector3 delta = vacancy - neighbor.position;
            float depth = Mathf.Abs(delta.z);
            delta.z = 0f;
            float distance = delta.magnitude;
            neighbor.WakeUp();
            float proximity = 1f - distance / VacancyRadius;
            float depthWeight = 1f - depth / VacancyDepth;
            float impulse = VacancyImpulse * proximity * depthWeight * Mathf.Clamp01(distance / 0.5f);
            neighbor.AddForce(delta.normalized * impulse, ForceMode.VelocityChange);
        }
    }

    internal void SetShape(int index, Sprite sprite)
    {
        if (_sprites[index] == sprite) return;
        _sprites[index] = sprite;
        if (_colliders[index] == null) return;
        _colliders[index].sharedMesh = Hull(sprite);
        // 鱼种换了，物理体积也要跟着换成这个鱼种的实际内容尺寸。
        ApplyBodyScale(index);
        if (_bodies[index].gameObject.activeSelf)
        {
            _bodies[index].WakeUp();
            _moving = true;
        }
    }

    public int DrawRank(int index) => _ranks[index];

    internal bool IsSettled => !_moving && !_stepPending;

    internal void SwimTo(int index, Vector2 position, float angle)
    {
        Rigidbody body = _bodies[index];
        position /= PixelsPerUnit;
        body.position = new Vector3(position.x, position.y, body.position.z);
        body.rotation = Quaternion.Euler(0f, 0f, angle);
        body.Sleep();
    }

    public float SizeScale(int index)
    {
        return FishScales[(index * 3 + index / 7) % FishScales.Length];
    }

    public Vector2 Position(int index)
    {
        Rigidbody body = _bodies[index];
        return body == null || !body.gameObject.activeSelf
            ? (Vector2)SpawnPoint(index) * PixelsPerUnit
            : (Vector2)body.position * PixelsPerUnit;
    }

    public float Rotation(int index)
    {
        Rigidbody body = _bodies[index];
        return body == null || !body.gameObject.activeSelf ? RestTilt(index) : body.rotation.eulerAngles.z;
    }

    public bool Shake(Vector2 input)
    {
        float strength = Mathf.Min(1f, input.magnitude);
        if (strength < 0.05f) return false;
        Vector2 direction = input.normalized;
        Vector2 across = new Vector2(-direction.y, direction.x);
        bool shookFish = false;
        for (int i = 0; i < _bodies.Length; i++)
        {
            Rigidbody body = _bodies[i];
            if (body == null || !body.gameObject.activeSelf) continue;
            float phase = i * 2.4f + _shakeCount * 1.71f;
            Vector2 sideways = direction * (1.7f + 0.6f * Mathf.Cos(phase)) + across * (0.35f * Mathf.Sin(phase));
            body.AddForce(new Vector3(sideways.x, sideways.y, 0.65f + 1.15f * Mathf.Abs(Mathf.Sin(phase))) * strength,
                ForceMode.VelocityChange);
            body.AddTorque(Vector3.forward * (Mathf.Sin(phase) * strength * 2.4f), ForceMode.VelocityChange);
            shookFish = true;
        }
        if (shookFish)
        {
            _moving = true;
            _shakeCount++;
            _quietSteps = 0;
        }
        return shookFish;
    }

    public void FixedStep()
    {
        // FixedUpdate 先于 Unity 的物理步。下一次 FixedUpdate 再检查上一步的速度。
        if (_stepPending) FinishStep();
        _stepPending = _moving && PrepareStep();
        _poseDirty |= _stepPending;
    }

    public bool Advance(float seconds)
    {
        // 编辑器截图和自检会在不进入 Play Mode 的情况下显式推进物理。
        if (!Application.isPlaying && _moving && seconds > 0f)
        {
            _carry += Mathf.Min(seconds, 0.1f);
            int steps = Mathf.FloorToInt(_carry / StepTime);
            if (steps > 0)
            {
                _carry -= steps * StepTime;
                SimulateSteps(steps);
            }
        }

        if (!_poseDirty) return false;
        _poseDirty = false;
        UpdateRanks();
        return true;
    }

    internal void SettleInitial()
    {
        _stepPending = false;
        SimulateSteps(65);
        UpdateRanks();
    }

    internal void Dispose()
    {
        foreach (Mesh hull in _hulls.Values) DestroyGenerated(hull);
        _hulls.Clear();
        DestroyGenerated(_defaultHull);
        DestroyGenerated(_material);
    }

    private static void DestroyGenerated(UnityEngine.Object resource)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(resource);
        else UnityEngine.Object.DestroyImmediate(resource);
    }

    private void SimulateSteps(int steps)
    {
        if (!_moving || _root == null || !_root.activeInHierarchy) return;

        SimulationMode previousMode = Physics.simulationMode;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();
            for (int i = 0; i < steps && _moving && PrepareStep(); i++)
            {
                Physics.Simulate(StepTime);
                FinishStep();
                _poseDirty = true;
            }
        }
        finally
        {
            Physics.simulationMode = previousMode;
        }
    }

    private bool PrepareStep()
    {
        _moving = false;
        foreach (Rigidbody body in _bodies)
        {
            if (body == null || !body.gameObject.activeSelf || body.IsSleeping()) continue;
            Vector2 position = body.position;
            var pondPosition = new Vector2(position.x / _halfSize.x, position.y / _halfSize.y);
            float radius = pondPosition.magnitude;
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RimPressureStart, 1f, radius));
            Vector2 towardCenter = -pondPosition * CenterPressure - pondPosition.normalized * (RimPressure * rim);
            body.AddForce(new Vector3(towardCenter.x, towardCenter.y, -PondGravity), ForceMode.Acceleration);
            _moving = true;
        }
        if (_moving) return true;
        _carry = 0f;
        _quietSteps = 0;
        return false;
    }

    private void FinishStep()
    {
        foreach (Rigidbody body in _bodies)
        {
            if (body == null || !body.gameObject.activeSelf || body.IsSleeping()) continue;
            if (body.velocity.sqrMagnitude <= 0.0064f && body.angularVelocity.sqrMagnitude <= 0.04f) continue;
            _quietSteps = 0;
            return;
        }

        _quietSteps++;
        if (_quietSteps < RestSteps) return;
        foreach (Rigidbody body in _bodies)
            if (body != null && body.gameObject.activeSelf) body.Sleep();
        _quietSteps = 0;
        _carry = 0f;
        _moving = false;
    }

    private void UpdateRanks()
    {
        Array.Sort(_depthOrder, _compareDepth);
        for (int i = 0; i < _ranks.Length; i++) _ranks[_depthOrder[i]] = i;
    }

    private int CompareDepth(int a, int b)
    {
        Rigidbody first = _bodies[a];
        Rigidbody second = _bodies[b];
        // 同一堆叠高度的小幅接触震动不改变遮挡顺序。
        int firstDepth = first != null && first.gameObject.activeSelf ? Mathf.RoundToInt(first.position.z * 14f) : int.MinValue;
        int secondDepth = second != null && second.gameObject.activeSelf ? Mathf.RoundToInt(second.position.z * 14f) : int.MinValue;
        int comparison = firstDepth.CompareTo(secondDepth);
        return comparison != 0 ? comparison : a.CompareTo(b);
    }

    private void EnsurePhysics(Transform parent)
    {
        if (_root != null) return;
        GameObject pondPrefab = Resources.Load<GameObject>("PondPlay/PondPhysics");
        _bodyPrefab = Resources.Load<GameObject>("PondPlay/FishBody");
        if (pondPrefab == null || _bodyPrefab == null)
            throw new InvalidOperationException("Missing PondPhysics or FishBody prefab in Resources/PondPlay.");

        _root = UnityEngine.Object.Instantiate(pondPrefab, parent, false);
        _root.name = pondPrefab.name;
        _material = new PhysicMaterial("PondFish") { staticFriction = 0.20f, dynamicFriction = 0.14f, bounciness = 0.05f };
        for (int i = 0; i < _walls.Length; i++)
            _walls[i] = _root.transform.GetChild(i).GetComponent<BoxCollider>();
        PlaceWalls();
    }

    private void PlaceWalls()
    {
        float width = (_halfSize.x + WallThickness) * 2f;
        float height = (_halfSize.y + WallThickness) * 2f;
        _walls[0].center = new Vector3(0f, 0f, -WallThickness * 0.5f);
        _walls[0].size = new Vector3(width, height, WallThickness);
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            BoxCollider vertical = _walls[1 + side];
            vertical.center = new Vector3(sign * (_halfSize.x + WallThickness * 0.5f), 0f, WallHeight * 0.5f);
            vertical.size = new Vector3(WallThickness, height, WallHeight);
            BoxCollider horizontal = _walls[3 + side];
            horizontal.center = new Vector3(0f, sign * (_halfSize.y + WallThickness * 0.5f), WallHeight * 0.5f);
            horizontal.size = new Vector3(width, WallThickness, WallHeight);
        }
    }

    private Rigidbody CreateBody(int index)
    {
        GameObject bodyObject = UnityEngine.Object.Instantiate(_bodyPrefab, _root.transform, false);
        bodyObject.name = "FishBody_" + index;
        Rigidbody body = bodyObject.GetComponent<Rigidbody>();
        MeshCollider collider = bodyObject.GetComponent<MeshCollider>();
        _bodies[index] = body;
        _colliders[index] = collider;
        float scale = SizeScale(index);
        body.mass = scale * scale;
        body.maxAngularVelocity = 4f;
        body.sleepThreshold = 0.055f;
        body.solverIterations = 10;
        body.solverVelocityIterations = 3;
        collider.sharedMaterial = _material;
        collider.sharedMesh = Hull(_sprites[index]);
        ApplyBodyScale(index);
        return body;
    }

    /// <summary>
    /// 刚体体积按鱼种的目标可见面积缩放，和画面里的鱼身重合。
    /// 以前固定按鱼身 266×179 铺，细长的鱼物理体积远大于画面，鱼群会被撑得又大又散。
    /// </summary>
    private void ApplyBodyScale(int index)
    {
        Rigidbody body = _bodies[index];
        if (body == null) return;
        Sprite sprite = _sprites[index];
        Vector2 content = PondGrid.FishContentSize(sprite);
        float fit = PondGrid.FishScaleToSize(sprite, SizeScale(index) / PixelsPerUnit);
        if (content.x <= 0f || content.y <= 0f)
        {
            body.transform.localScale = new Vector3(fit, fit, FishThickness);
            return;
        }
        body.transform.localScale = new Vector3(content.x * fit, content.y * fit, FishThickness);
    }

    private Mesh Hull(Sprite sprite)
    {
        if (sprite == null)
        {
            if (_defaultHull == null) _defaultHull = MakeHull(null);
            return _defaultHull;
        }
        if (!_hulls.TryGetValue(sprite, out Mesh mesh))
        {
            mesh = MakeHull(sprite);
            _hulls.Add(sprite, mesh);
        }
        return mesh;
    }

    private static Mesh MakeHull(Sprite sprite)
    {
        const int corners = 12;
        var outline = new List<Vector2>();
        if (sprite != null)
            for (int path = 0; path < sprite.GetPhysicsShapeCount(); path++)
            {
                var shape = new List<Vector2>();
                sprite.GetPhysicsShape(path, shape);
                Vector2 center = sprite.bounds.center;
                // 用可见内容的包围盒归一，fishBody 再按内容尺寸缩放，物理体积才和画面一致。
                Vector2 size = PondGrid.FishContentSize(sprite);
                if (size.x <= 0f || size.y <= 0f) size = sprite.bounds.size;
                foreach (Vector2 point in shape)
                {
                    Vector2 relative = point - center;
                    outline.Add(new Vector2(relative.x / size.x, relative.y / size.y));
                }
            }

        var points = new List<Vector2>(corners);
        for (int i = 0; i < corners; i++)
        {
            float angle = i * Mathf.PI * 2f / corners;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 support = direction * 0.45f;
            float farthest = float.NegativeInfinity;
            foreach (Vector2 point in outline)
            {
                float along = Vector2.Dot(point, direction);
                if (along <= farthest) continue;
                farthest = along;
                support = point * 0.9f;
            }
            if (!points.Contains(support)) points.Add(support);
        }
        if (points.Count < 3) return MakeHull(null);

        int count = points.Count;
        var vertices = new Vector3[count * 2];
        var triangles = new List<int>(12 * count);
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            vertices[i] = new Vector3(points[i].x, points[i].y, -0.5f);
            vertices[i + count] = new Vector3(points[i].x, points[i].y, 0.5f);
            triangles.AddRange(new[] { i, next, i + count, i + count, next, next + count });
            if (i > 0 && i < count - 1)
                triangles.AddRange(new[] { 0, i + 1, i, count, count + i, count + i + 1 });
        }
        var mesh = new Mesh { name = "FishHull", hideFlags = HideFlags.DontSave };
        mesh.vertices = vertices;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private Vector3 SpawnPoint(int index, bool enterAtBottom = false)
    {
        var spread = new Vector2(Mathf.Clamp(_halfSize.x - 1.35f, 0f, 2.9f),
            Mathf.Clamp(_halfSize.y - 1.35f, 0f, 3.5f));
        Vector2 point = Vector2.Scale(Anchors[index], spread);
        if (enterAtBottom) return new Vector3(point.x, point.y, 0.22f);
        int depth = index * 13 % _bodies.Length;
        return new Vector3(point.x, point.y, 0.52f + depth * 0.18f);
    }

    private float BottomSpawnZ(int index)
    {
        float lowest = float.PositiveInfinity;
        for (int i = 0; i < _bodies.Length; i++)
        {
            if (i == index || _bodies[i] == null || !_bodies[i].gameObject.activeSelf) continue;
            lowest = Mathf.Min(lowest, _bodies[i].position.z);
        }
        return float.IsPositiveInfinity(lowest) ? 0.22f : lowest - 0.05f;
    }

    private static float RestTilt(int index)
    {
        return FishTilts[(index * 7 + index / 11) % FishTilts.Length];
    }

    private static Vector2[] BuildAnchors()
    {
        const float goldenAngle = 2.399963f;
        var anchors = new Vector2[FishPondGame.VisibleFishPoolSize];
        var random = new System.Random(84072);
        for (int i = 0; i < anchors.Length; i++)
        {
            float radius = Mathf.Sqrt((i + 0.5f) / anchors.Length) * 0.94f;
            radius += ((float)random.NextDouble() - 0.5f) * 0.15f;
            float angle = i * goldenAngle + ((float)random.NextDouble() - 0.5f) * 0.4f;
            anchors[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        for (int i = anchors.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            Vector2 point = anchors[i];
            anchors[i] = anchors[other];
            anchors[other] = point;
        }
        return anchors;
    }
}
