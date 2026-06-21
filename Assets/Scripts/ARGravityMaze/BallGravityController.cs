using UnityEngine;

/// <summary>
/// 小球物理控制器（托盘模式）。
/// 在 Image Target 本地坐标系中模拟重力滚动，避免 Vuforia 追踪父节点时使用世界坐标 Rigidbody 失效。
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class BallGravityController : MonoBehaviour
{
    [Header("控制开关")]
    [SerializeField] private bool controlEnabled = false;

    [Header("物理参数")]
    [SerializeField] private float gravityMultiplier = GameConstants.GravityMultiplier;
    [SerializeField] private float maxSpeed = GameConstants.MaxBallSpeed;
    [SerializeField] private float planeDrag = 0.6f;

    [SerializeField] private Transform trayReference;

    private const float SkinWidth = 0.004f;
    private const float MaxStepToRadiusRatio = 0.2f;
    private const int MaxMoveSubSteps = 12;
    private const int MaxDepenetrationPasses = 8;

    private Rigidbody ballRigidbody;
    private SphereCollider sphereCollider;
    private float mazeHalfExtent;
    private bool hasMazeBounds;
    private Vector3 localVelocity;

    private void Awake()
    {
        ballRigidbody = GetComponent<Rigidbody>();
        sphereCollider = GetComponent<SphereCollider>();

        ballRigidbody.useGravity = false;
        ballRigidbody.isKinematic = true;
        ballRigidbody.constraints = RigidbodyConstraints.FreezeRotation;
        ballRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        ballRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    private void FixedUpdate()
    {
        if (!controlEnabled || trayReference == null)
            return;

        IntegrateLocalMotion();
        ApplyLocalMotionWithCollision();
        ResolveWallPenetration();
        ConstrainLocalPosition();
        LimitLocalSpeed();
    }

    private void IntegrateLocalMotion()
    {
        Vector3 localGravity = trayReference.InverseTransformDirection(Physics.gravity);
        Vector3 localGravityOnPlane = new Vector3(localGravity.x, 0f, localGravity.z);

        if (localGravityOnPlane.sqrMagnitude > 0.0001f)
            localVelocity += localGravityOnPlane * gravityMultiplier * Time.fixedDeltaTime;

        localVelocity *= Mathf.Clamp01(1f - planeDrag * Time.fixedDeltaTime);
        localVelocity.y = 0f;
    }

    /// <summary>
    /// 分步移动 + SphereCast，防止高速时一帧穿过薄墙。
    /// </summary>
    private void ApplyLocalMotionWithCollision()
    {
        if (localVelocity.sqrMagnitude < 0.000001f)
            return;

        Vector3 worldVelocity = GetWorldPlaneVelocity();
        if (worldVelocity.sqrMagnitude < 0.000001f)
            return;

        float radius = GetCollisionRadius();
        float maxStepDistance = radius * MaxStepToRadiusRatio;
        float remainingTime = Time.fixedDeltaTime;
        Vector3 worldPosition = transform.position;

        for (int step = 0; step < MaxMoveSubSteps && remainingTime > 0.000001f; step++)
        {
            float speed = worldVelocity.magnitude;
            if (speed < 0.000001f)
                break;

            float stepTime = remainingTime;
            float stepDistance = speed * stepTime;

            if (stepDistance > maxStepDistance)
            {
                stepTime = maxStepDistance / speed;
                stepDistance = maxStepDistance;
            }

            Vector3 worldDelta = worldVelocity * stepTime;
            MoveWithSphereCast(ref worldPosition, worldDelta, radius, ref worldVelocity);

            remainingTime -= stepTime;
        }

        transform.position = worldPosition;
        SyncLocalVelocityFromWorld(worldVelocity);
    }

    private void MoveWithSphereCast(
        ref Vector3 worldPosition,
        Vector3 worldDelta,
        float radius,
        ref Vector3 worldVelocity)
    {
        float distance = worldDelta.magnitude;
        if (distance < 0.0000001f)
            return;

        Vector3 direction = worldDelta / distance;
        float castRadius = Mathf.Max(0.001f, radius - SkinWidth);

        if (Physics.SphereCast(
                worldPosition,
                castRadius,
                direction,
                out RaycastHit hit,
                distance + SkinWidth,
                ~0,
                QueryTriggerInteraction.Ignore)
            && IsWallCollider(hit.collider, hit.normal))
        {
            float moveDistance = Mathf.Max(0f, hit.distance - SkinWidth);
            worldPosition += direction * moveDistance;

            Vector3 wallNormal = hit.normal;
            wallNormal = Vector3.ProjectOnPlane(wallNormal, trayReference.up);

            if (wallNormal.sqrMagnitude > 0.0001f)
            {
                wallNormal.Normalize();
                worldVelocity = Vector3.ProjectOnPlane(worldVelocity, wallNormal);
            }
            else
            {
                worldVelocity = Vector3.zero;
            }

            return;
        }

        worldPosition += worldDelta;
    }

    /// <summary>
    /// 若已嵌入墙体，用 ComputePenetration 推出。
    /// </summary>
    private void ResolveWallPenetration()
    {
        if (sphereCollider == null)
            return;

        float radius = GetCollisionRadius();

        for (int pass = 0; pass < MaxDepenetrationPasses; pass++)
        {
            Collider[] overlaps = Physics.OverlapSphere(
                transform.position,
                radius,
                ~0,
                QueryTriggerInteraction.Ignore);

            bool resolvedAny = false;

            foreach (Collider other in overlaps)
            {
                if (!IsWallCollider(other, Vector3.zero))
                    continue;

                if (!Physics.ComputePenetration(
                        sphereCollider,
                        transform.position,
                        transform.rotation,
                        other,
                        other.transform.position,
                        other.transform.rotation,
                        out Vector3 separationDirection,
                        out float separationDistance))
                    continue;

                transform.position += separationDirection * (separationDistance + SkinWidth);

                Vector3 worldVelocity = GetWorldPlaneVelocity();
                worldVelocity -= Vector3.Project(worldVelocity, separationDirection);
                SyncLocalVelocityFromWorld(worldVelocity);

                resolvedAny = true;
            }

            if (!resolvedAny)
                break;
        }
    }

    private Vector3 GetWorldPlaneVelocity()
    {
        Vector3 worldVelocity = trayReference.TransformVector(
            new Vector3(localVelocity.x, 0f, localVelocity.z));
        return Vector3.ProjectOnPlane(worldVelocity, trayReference.up);
    }

    private void SyncLocalVelocityFromWorld(Vector3 worldVelocity)
    {
        worldVelocity = Vector3.ProjectOnPlane(worldVelocity, trayReference.up);
        Vector3 local = trayReference.InverseTransformDirection(worldVelocity);
        localVelocity = new Vector3(local.x, 0f, local.z);
    }

    private void ConstrainLocalPosition()
    {
        Vector3 localPos = transform.localPosition;

        float minLocalY = GameConstants.GroundThickness + GameConstants.BallRadius + 0.01f;
        float maxLocalY = GameConstants.WallHeight + GameConstants.CeilingThickness
            - GameConstants.BallRadius - 0.005f;

        bool trayInverted = Vector3.Dot(trayReference.up, Physics.gravity.normalized) > 0.2f;
        localPos.y = trayInverted ? maxLocalY : minLocalY;

        if (hasMazeBounds)
        {
            float horizontalLimit = mazeHalfExtent - GameConstants.BallRadius - 0.008f;
            localPos.x = Mathf.Clamp(localPos.x, -horizontalLimit, horizontalLimit);
            localPos.z = Mathf.Clamp(localPos.z, -horizontalLimit, horizontalLimit);
        }

        transform.localPosition = localPos;
    }

    private void LimitLocalSpeed()
    {
        Vector2 horizontal = new Vector2(localVelocity.x, localVelocity.z);
        if (horizontal.sqrMagnitude <= maxSpeed * maxSpeed)
            return;

        horizontal = horizontal.normalized * maxSpeed;
        localVelocity = new Vector3(horizontal.x, 0f, horizontal.y);
    }

    private float GetCollisionRadius()
    {
        if (sphereCollider == null)
            return GameConstants.BallRadius;

        float maxScale = Mathf.Max(
            Mathf.Abs(transform.lossyScale.x),
            Mathf.Abs(transform.lossyScale.y),
            Mathf.Abs(transform.lossyScale.z));

        return sphereCollider.radius * maxScale;
    }

    private bool IsSelfCollider(Collider other)
    {
        if (other == null)
            return false;

        return other.transform == transform || other.transform.IsChildOf(transform);
    }

    /// <summary>
    /// 只对迷宫墙体做碰撞，忽略地面/顶盖/出口触发器。
    /// </summary>
    private bool IsWallCollider(Collider collider, Vector3 contactNormal)
    {
        if (collider == null || collider.isTrigger || IsSelfCollider(collider))
            return false;

        string objectName = collider.gameObject.name;
        if (objectName == "Ground" || objectName == "Ceiling" || objectName == "ExitVisual")
            return false;

        Transform node = collider.transform;
        while (node != null && node != trayReference)
        {
            string nodeName = node.name;
            if (nodeName == "Walls" || nodeName == "PerimeterWalls")
                return true;

            if (nodeName == "MazeRoot")
                break;

            node = node.parent;
        }

        if (contactNormal.sqrMagnitude > 0.0001f)
        {
            float verticalNormal = Mathf.Abs(Vector3.Dot(contactNormal.normalized, trayReference.up));
            if (verticalNormal > 0.65f)
                return false;
        }

        return objectName.StartsWith("Wall") || objectName.Contains("Perimeter");
    }

    public void SetTrayReference(Transform reference)
    {
        trayReference = reference;
    }

    public void SetMazeBounds(float halfExtent)
    {
        mazeHalfExtent = halfExtent;
        hasMazeBounds = halfExtent > 0f;
    }

    public void SetMazeReference(Transform reference)
    {
        SetTrayReference(reference);
    }

    public void SetControlEnabled(bool enabled)
    {
        controlEnabled = enabled;

        if (!enabled)
            localVelocity = Vector3.zero;
    }

    public void ResetBall(Vector3 worldPosition)
    {
        localVelocity = Vector3.zero;

        if (trayReference != null)
            transform.localPosition = trayReference.InverseTransformPoint(worldPosition);
        else
            transform.position = worldPosition;

        if (controlEnabled && trayReference != null)
        {
            ConstrainLocalPosition();
            ResolveWallPenetration();
        }
    }
}
