using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("Camera")]
    [Tooltip("Drag your Cinemachine camera here. Falls back to Camera.main if empty.")]
    public Camera gameCamera;

    [Header("Movement")]
    public float moveSpeed = 5f;
    public float jumpForce = 5f;
    public float rotationSpeed = 12f;

    [Header("Push/Pull")]
    [Tooltip("How much each unit of mass slows the player. Speed = base * clamp(1 - mass*factor, min, 1)")]
    public float pushMassFactor = 0.15f;
    [Tooltip("Slowest the player can go while pushing, as a fraction of base speed")]
    public float pushMinSpeedMultiplier = 0.2f;
    [Tooltip("Extra multiplier for how much mass slows rotation. Higher = rotation feels heavier.")]
    public float pushRotationSlowdown = 2f;
    public float pushDetectionRadius = 2.5f;
    public float pushPlaceDistance = 0.7f;
    public LayerMask pushableMask = ~0;

    public float groundCheckDistance = 1.1f;
    public LayerMask groundMask = ~0;

    private Rigidbody rb;
    private Transform visualModel;
    private bool isGrounded;
    private bool jumpPressed;

    // Raw input stored in Update, consumed in FixedUpdate
    private float horizontalInput;
    private float verticalInput;

    private bool isPushing;
    private GameObject pushedObject;
    private Rigidbody pushedRb;
    private float holdYOffset;
    private Collider pushedCollider;
    private GameObject nearestPushable;

    public bool IsGrounded => isGrounded;

    /// <summary>True while F is holding a movable object. Visuals only; movement stays in this controller.</summary>
    public bool IsPushing => isPushing;

    /// <summary>The object pressing F would grab right now, or null.</summary>
    public GameObject NearestPushable => nearestPushable;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.centerOfMass = Vector3.zero;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;

        Transform found = GetComponentInChildren<MeshRenderer>()?.transform
                       ?? GetComponentInChildren<SkinnedMeshRenderer>()?.transform;
        visualModel = found != null ? found : transform;

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            PhysicsMaterial zeroFriction = new PhysicsMaterial();
            zeroFriction.dynamicFriction = 0f;
            zeroFriction.staticFriction = 0f;
            zeroFriction.frictionCombine = PhysicsMaterialCombine.Minimum;
            col.material = zeroFriction;
        }
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // GetAxis eases back to zero after the key is released, so the
        // character keeps walking for a few frames. GetAxisRaw is -1, 0, or 1
        // on the same frame the key goes up.
        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        if (Mathf.Abs(horizontalInput) < 0.1f) horizontalInput = 0f;
        if (Mathf.Abs(verticalInput) < 0.1f) verticalInput = 0f;

        // --- Ground check ---
        CheckGrounded();

        if (isGrounded && horizontalInput == 0f && verticalInput == 0f)
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);

        // --- Jump (disabled while pushing) ---
        if (Input.GetKeyDown(KeyCode.Space) && isGrounded && !isPushing)
            jumpPressed = true;

        // --- Push detection ---
        if (!isPushing)
            DetectPushable();
        else
            nearestPushable = null;

        // --- Grab / Release ---
        if (Input.GetKeyDown(KeyCode.F))
        {
            if (isPushing)
                ReleaseObstacle();
            else if (nearestPushable != null)
                GrabObstacle(nearestPushable);
        }

        if (isPushing && pushedObject == null)
            ReleaseObstacle();
    }

    void FixedUpdate()
    {
        // --- Resolve camera ---
        Camera cam = gameCamera;
        if (cam == null) cam = Camera.main;
        if (cam == null) cam = FindObjectOfType<Camera>();

        // --- Compute camera-relative move direction ---
        Vector3 moveInput = Vector3.zero;

        if (cam != null && (Mathf.Abs(horizontalInput) > 0.001f || Mathf.Abs(verticalInput) > 0.001f))
        {
            Vector3 camForward = cam.transform.forward;
            Vector3 camRight = cam.transform.right;
            camForward.y = 0f;
            camRight.y = 0f;

            if (camForward.sqrMagnitude > 0.0001f && camRight.sqrMagnitude > 0.0001f)
            {
                camForward.Normalize();
                camRight.Normalize();
                moveInput = (camForward * verticalInput + camRight * horizontalInput).normalized;
            }
        }

        // --- Apply movement ---
        if (moveInput.sqrMagnitude > 0.01f)
        {
            float massFactor = 1f;
            if (isPushing && pushedRb != null)
                massFactor = Mathf.Clamp(1f - (pushedRb.mass * pushMassFactor), pushMinSpeedMultiplier, 1f);

            float rotationMassFactor = 1f;
            if (isPushing && pushedRb != null)
                rotationMassFactor = Mathf.Clamp(1f - (pushedRb.mass * pushMassFactor * pushRotationSlowdown), pushMinSpeedMultiplier, 1f);

            // Rotate visual model toward movement direction (camera unaffected — separate child)
            float currentRotationSpeed = rotationSpeed * rotationMassFactor;
            Quaternion targetRotation = Quaternion.LookRotation(moveInput);
            visualModel.rotation = Quaternion.Slerp(visualModel.rotation, targetRotation, currentRotationSpeed * Time.fixedDeltaTime);

            // Setting the velocity directly, after clipping it against solid objects,
            // keeps the player from tunneling through a pillar.
            float currentSpeed = moveSpeed * massFactor;
            Vector3 targetHVel = ClipHorizontalVelocity(moveInput * currentSpeed);
            rb.linearVelocity = new Vector3(targetHVel.x, rb.linearVelocity.y, targetHVel.z);
        }
        else if (isGrounded)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }

        // --- Jump ---
        if (jumpPressed)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
            jumpPressed = false;
        }

        // --- Push object ---
        if (isPushing && pushedRb != null)
        {
            Vector3 targetPos = transform.position + visualModel.forward * HoldDistance();
            targetPos.y = transform.position.y + holdYOffset;

            if (pushedCollider != null)
            {
                float halfHeight = pushedCollider.bounds.extents.y;
                Vector3 rayOrigin = targetPos + Vector3.up * halfHeight;
                int objectLayer = 1 << pushedObject.layer;
                LayerMask raycastMask = groundMask & ~objectLayer;
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit,
                                    halfHeight + 2f, raycastMask))
                {
                    targetPos.y = Mathf.Max(targetPos.y,
                                            hit.point.y + halfHeight + 0.05f);
                }
            }

            PushableObject pushable = pushedObject.GetComponent<PushableObject>();
            bool hitBoundary = false;
            if (pushable != null)
            {
                Vector3 clampedPos = pushable.ClampToGroundArea(targetPos);
                float xzDelta = Vector2.Distance(
                    new Vector2(targetPos.x, targetPos.z),
                    new Vector2(clampedPos.x, clampedPos.z));
                targetPos = clampedPos;
                hitBoundary = xzDelta > 0.05f;
            }

            // Keep the held object with the player. A blocked push only removes the
            // velocity aimed into the object, so the player can still pull and turn.
            Vector3 resolvedPos = ResolvePushPosition(targetPos);
            KeepPlayerBehindBlockedObject(targetPos, resolvedPos);

            pushedRb.MovePosition(resolvedPos);

            if (hitBoundary)
                ReleaseObstacle();
        }
    }

    float HoldDistance()
    {
        float playerRadius = 0.5f;
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
            playerRadius = Mathf.Max(box.bounds.extents.x, box.bounds.extents.z);

        float objectRadius = 0.5f;
        if (pushedCollider != null)
            objectRadius = Mathf.Max(pushedCollider.bounds.extents.x, pushedCollider.bounds.extents.z);

        return Mathf.Max(pushPlaceDistance, playerRadius + objectRadius + 0.2f);
    }

    Vector3 ClipHorizontalVelocity(Vector3 velocity)
    {
        float distance = velocity.magnitude * Time.fixedDeltaTime;
        if (distance < 0.0001f)
            return velocity;

        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
            return velocity;

        Vector3 direction = velocity / velocity.magnitude;
        const float skin = 0.08f;
        const float step = 0.2f;
        Vector3 half = Vector3.Scale(box.size * 0.5f, transform.lossyScale) * 0.95f;
        half.y = Mathf.Max(0.05f, half.y - step * 0.5f);
        Vector3 center = transform.TransformPoint(box.center) + Vector3.up * (step * 0.5f);

        RaycastHit[] hits = Physics.BoxCastAll(center, half, direction, transform.rotation, distance + skin, ~0, QueryTriggerInteraction.Ignore);
        float allowed = distance;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (!BlocksPlayer(hit.collider, hit.normal))
                continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - skin));
        }

        if (allowed >= distance - 0.0001f)
            return velocity;

        return direction * (allowed / Time.fixedDeltaTime);
    }

    bool BlocksPlayer(Collider other, Vector3 normal)
    {
        if (other == null || !other.enabled || other.isTrigger)
            return false;
        if (other.transform == transform || other.transform.IsChildOf(transform))
            return false;
        if (isPushing && pushedObject != null &&
            (other.transform == pushedObject.transform || other.transform.IsChildOf(pushedObject.transform)))
            return false;
        if (normal.y > 0.45f)
            return false;
        if (IsGround(other))
            return false;

        BoxCollider box = GetComponent<BoxCollider>();
        float feet = box != null ? box.bounds.min.y : transform.position.y - 1f;
        if (other.bounds.max.y <= feet + 0.35f)
            return false;

        return true;
    }

    void KeepPlayerBehindBlockedObject(Vector3 targetPos, Vector3 resolvedPos)
    {
        Vector3 wanted = new Vector3(targetPos.x - pushedRb.position.x, 0f, targetPos.z - pushedRb.position.z);
        Vector3 moved = new Vector3(resolvedPos.x - pushedRb.position.x, 0f, resolvedPos.z - pushedRb.position.z);
        if (wanted.sqrMagnitude < 0.0001f || moved.magnitude >= wanted.magnitude - 0.02f)
            return;

        Vector3 towardObject = pushedRb.position - transform.position;
        towardObject.y = 0f;
        if (towardObject.sqrMagnitude < 0.01f)
            return;

        Vector3 horizontal = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float intoObject = Vector3.Dot(horizontal, towardObject.normalized);
        if (intoObject <= 0f)
            return;

        horizontal -= towardObject.normalized * intoObject;
        rb.linearVelocity = new Vector3(horizontal.x, rb.linearVelocity.y, horizontal.z);
    }

    // Held objects are kinematic, so physics will not stop them. Cast the
    // object's own collider and keep it from entering anything solid.
    Vector3 ResolvePushPosition(Vector3 desired)
    {
        Vector3 start = pushedRb.position;
        Vector3 remaining = new Vector3(desired.x - start.x, 0f, desired.z - start.z);
        Vector3 resolved = start;

        for (int iteration = 0; iteration < 2 && remaining.sqrMagnitude > 0.000001f; iteration++)
        {
            float distance = remaining.magnitude;
            Vector3 direction = remaining / distance;
            if (!TryGetBlockingHit(direction, distance, out RaycastHit hit, out float allowed))
            {
                resolved += direction * distance;
                break;
            }

            resolved += direction * allowed;
            Vector3 leftover = direction * Mathf.Max(0f, distance - allowed);
            remaining = Vector3.ProjectOnPlane(leftover, hit.normal);
            remaining.y = 0f;
            if (remaining.sqrMagnitude >= leftover.sqrMagnitude - 0.000001f)
                break;
        }

        resolved.y = SampleHoldHeight(resolved, desired.y);
        return resolved;
    }

    bool TryGetBlockingHit(Vector3 direction, float distance, out RaycastHit hit, out float allowed)
    {
        const float skin = 0.15f;
        hit = default;
        allowed = distance;

        if (IsOverlappingBlocker(direction, out Vector3 separationNormal))
        {
            hit.normal = separationNormal;
            allowed = 0f;
            return true;
        }

        float queryDistance = distance + skin;
        RaycastHit[] hits = CastOwnShape(direction, queryDistance, 0.22f);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit candidate = hits[i];
            if (!BlocksMovement(candidate.collider, candidate.normal))
                continue;
            if (candidate.distance < best)
            {
                best = candidate.distance;
                hit = candidate;
                found = true;
            }
        }

        if (!found)
            return false;

        allowed = Mathf.Clamp(hit.distance - skin, 0f, distance);
        return allowed < distance;
    }

    bool IsOverlappingBlocker(Vector3 direction, out Vector3 separationNormal)
    {
        separationNormal = -direction;
        if (pushedCollider == null)
            return false;

        Collider[] overlaps = OverlapOwnShape();
        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider other = overlaps[i];
            if (other == null || other == pushedCollider)
                continue;

            bool separated = Physics.ComputePenetration(
                pushedCollider, pushedCollider.transform.position, pushedCollider.transform.rotation,
                other, other.transform.position, other.transform.rotation,
                out Vector3 sepDir, out float sepDist);

            if (!separated || sepDist <= 0.001f || !BlocksMovement(other, sepDir))
                continue;
            if (Vector3.Dot(direction, sepDir) >= 0f)
                continue;

            separationNormal = sepDir;
            return true;
        }

        return false;
    }

    bool BlocksMovement(Collider other, Vector3 normal)
    {
        if (other == null || !other.enabled || other.isTrigger)
            return false;
        if (other.transform == transform || other.transform.IsChildOf(transform))
            return false;
        if (pushedObject != null &&
            (other.transform == pushedObject.transform || other.transform.IsChildOf(pushedObject.transform)))
            return false;

        ShadowPlatform ownShadow = pushedObject != null ? pushedObject.GetComponent<ShadowPlatform>() : null;
        if (ownShadow != null && ownShadow.OwnsCollider(other))
            return false;

        if (normal.y > 0.45f)
            return false;
        if (IsGround(other))
            return false;
        if (pushedCollider != null && other.bounds.max.y <= pushedCollider.bounds.min.y + 0.45f)
            return false;

        return true;
    }

    static bool IsGround(Collider other)
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        return groundLayer >= 0 && other.gameObject.layer == groundLayer;
    }

    float SampleHoldHeight(Vector3 position, float fallbackY)
    {
        if (pushedCollider == null)
            return fallbackY;

        float halfHeight = pushedCollider.bounds.extents.y;
        Vector3 rayOrigin = new Vector3(position.x, position.y + halfHeight, position.z);
        int objectLayer = pushedObject != null ? 1 << pushedObject.layer : 0;
        LayerMask raycastMask = groundMask & ~objectLayer;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, halfHeight + 2f, raycastMask))
            return Mathf.Max(fallbackY, hit.point.y + halfHeight + 0.05f);

        return fallbackY;
    }

    RaycastHit[] CastOwnShape(Vector3 direction, float distance, float stepOffset)
    {
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
        if (pushedCollider is CapsuleCollider capsule)
        {
            GetCapsulePoints(capsule, stepOffset, out Vector3 pointA, out Vector3 pointB, out float radius);
            return Physics.CapsuleCastAll(pointA, pointB, radius, direction, distance, ~0, triggers);
        }

        if (pushedCollider is BoxCollider box)
        {
            GetBoxQuery(box, stepOffset, out Vector3 center, out Vector3 halfExtents);
            return Physics.BoxCastAll(center, halfExtents, direction, box.transform.rotation, distance, ~0, triggers);
        }

        Vector3 sphereCenter = pushedCollider.bounds.center + Vector3.up * stepOffset;
        float sphereRadius = Mathf.Max(0.05f, Mathf.Min(pushedCollider.bounds.extents.x, pushedCollider.bounds.extents.z) * 0.9f);
        return Physics.SphereCastAll(sphereCenter, sphereRadius, direction, distance, ~0, triggers);
    }

    Collider[] OverlapOwnShape()
    {
        const QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore;
        if (pushedCollider is CapsuleCollider capsule)
        {
            GetCapsulePoints(capsule, 0f, out Vector3 pointA, out Vector3 pointB, out float radius);
            return Physics.OverlapCapsule(pointA, pointB, radius, ~0, triggers);
        }

        if (pushedCollider is BoxCollider box)
        {
            GetBoxQuery(box, 0f, out Vector3 center, out Vector3 halfExtents);
            return Physics.OverlapBox(center, halfExtents, box.transform.rotation, ~0, triggers);
        }

        return Physics.OverlapSphere(pushedCollider.bounds.center, 0.2f, ~0, triggers);
    }

    static void GetCapsulePoints(CapsuleCollider capsule, float stepOffset, out Vector3 pointA, out Vector3 pointB, out float radius)
    {
        Vector3 axis = capsule.direction == 0 ? Vector3.right : capsule.direction == 2 ? Vector3.forward : Vector3.up;
        Vector3 lossy = capsule.transform.lossyScale;
        float axisScale = capsule.direction == 0 ? Mathf.Abs(lossy.x) : capsule.direction == 2 ? Mathf.Abs(lossy.z) : Mathf.Abs(lossy.y);
        float radialScale = capsule.direction == 0
            ? Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z))
            : capsule.direction == 2
                ? Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y))
                : Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));

        radius = Mathf.Max(0.05f, capsule.radius * radialScale * 0.98f);
        float height = Mathf.Max(capsule.height * axisScale, radius * 2f);
        float halfSegment = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 center = capsule.transform.TransformPoint(capsule.center) + Vector3.up * stepOffset;
        Vector3 worldAxis = capsule.transform.TransformDirection(axis);
        if (worldAxis.sqrMagnitude > 0.0001f)
            worldAxis.Normalize();
        else
            worldAxis = Vector3.up;

        pointA = center + worldAxis * halfSegment;
        pointB = center - worldAxis * halfSegment;
    }

    static void GetBoxQuery(BoxCollider box, float stepOffset, out Vector3 center, out Vector3 halfExtents)
    {
        Vector3 lossy = box.transform.lossyScale;
        halfExtents = new Vector3(
            Mathf.Abs(box.size.x * lossy.x) * 0.5f,
            Mathf.Abs(box.size.y * lossy.y) * 0.5f,
            Mathf.Abs(box.size.z * lossy.z) * 0.5f);
        halfExtents = Vector3.Max(halfExtents * 0.98f, new Vector3(0.05f, 0.05f, 0.05f));
        center = box.transform.TransformPoint(box.center);
        float lift = Mathf.Min(stepOffset, halfExtents.y);
        halfExtents.y = Mathf.Max(0.05f, halfExtents.y - lift * 0.5f);
        center += Vector3.up * (lift * 0.5f);
    }

    void CheckGrounded()
    {
        Vector3 origin = transform.position + Vector3.up * 0.3f;
        isGrounded = Physics.SphereCast(origin, 0.3f, Vector3.down, out _, groundCheckDistance, groundMask);
    }

    void DetectPushable()
    {
        nearestPushable = null;
        float closestDist = float.MaxValue;

        Collider[] hits = Physics.OverlapSphere(transform.position, pushDetectionRadius, pushableMask);

        foreach (Collider hit in hits)
        {
            if (hit.gameObject == gameObject) continue;

            Rigidbody hitRb = hit.attachedRigidbody;
            if (hitRb == null) continue;

            PushableObject pushable = hitRb.GetComponent<PushableObject>();
            if (pushable == null) continue;

            Vector3 closest = hit.ClosestPoint(transform.position);
            Vector3 toTarget = closest - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.04f && Vector3.Dot(visualModel.forward, toTarget.normalized) < 0.3f)
                continue;

            float dist = Vector3.Distance(transform.position, closest);
            if (dist < closestDist)
            {
                closestDist = dist;
                // The collider can sit on a child; grabbing needs the object
                // that owns the Rigidbody and PushableObject.
                nearestPushable = hitRb.gameObject;
            }
        }
    }

    void GrabObstacle(GameObject obj)
    {
        isPushing = true;
        pushedObject = obj;
        pushedRb = obj.GetComponent<Rigidbody>();
        pushedCollider = obj.GetComponent<Collider>();

        holdYOffset = pushedRb.position.y - transform.position.y;

        PushableObject pushable = obj.GetComponent<PushableObject>();
        if (pushable != null)
            pushable.OnGrabbed();
        else if (pushedRb != null)
        {
            pushedRb.isKinematic = true;
            pushedRb.linearVelocity = Vector3.zero;
            pushedRb.angularVelocity = Vector3.zero;
        }

        Collider[] playerCols = GetComponentsInChildren<Collider>();
        Collider[] objCols = obj.GetComponentsInChildren<Collider>();
        foreach (Collider pc in playerCols)
            foreach (Collider oc in objCols)
                Physics.IgnoreCollision(pc, oc, true);
    }

    public void ReleaseHeldObject()
    {
        if (isPushing)
            ReleaseObstacle();
    }

    void ReleaseObstacle()
    {
        if (pushedObject != null)
        {
            PushableObject pushable = pushedObject.GetComponent<PushableObject>();
            if (pushable != null)
                pushable.OnReleased();

            Collider[] playerCols = GetComponentsInChildren<Collider>();
            Collider[] objCols = pushedObject.GetComponentsInChildren<Collider>();
            foreach (Collider pc in playerCols)
                foreach (Collider oc in objCols)
                    Physics.IgnoreCollision(pc, oc, false);
        }

        isPushing = false;
        pushedObject = null;
        pushedRb = null;
        pushedCollider = null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = isPushing ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, pushDetectionRadius);

        if (nearestPushable != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(nearestPushable.transform.position, nearestPushable.GetComponent<Collider>().bounds.size);
            Gizmos.DrawLine(transform.position, nearestPushable.transform.position);
        }
    }
}
