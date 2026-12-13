using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draws the light's centre-ray as a glowing path and drives mirror
/// reflections along that same path. Gameplay lights stay as Spotlights so
/// ShadowPlatform still works; this is only the readable bounce diagram.
/// </summary>
[RequireComponent(typeof(Light))]
public class LightPathBeam : MonoBehaviour
{
    public static LightPathBeam Instance { get; private set; }

    [Header("Path")]
    [Tooltip("How many mirror bounces the visible path (and reflected lights) follow.")]
    [Min(1)]
    public int maxBounces = 6;
    [Tooltip("Objects on these layers can stop or bounce the beam.")]
    public LayerMask hitMask = ~0;

    [Header("Look")]
    [ColorUsage(true, true)]
    public Color beamColor = new Color(1f, 0.78f, 0.35f, 1f);
    [Range(0.02f, 0.6f)]
    public float beamWidth = 0.16f;
    [Range(0f, 8f)]
    public float beamIntensity = 2.4f;
    [Tooltip("Seconds the beam takes to fade in once the cone reaches a mirror, and to fade out once it leaves.")]
    [Min(0.01f)]
    public float fadeDuration = 0.5f;

    Light sourceLight;
    LineRenderer line;
    Material lineMaterial;
    readonly List<Vector3> points = new List<Vector3>(8);
    readonly List<Vector3> drawnPoints = new List<Vector3>(8);
    readonly HashSet<MirrorReflection> litMirrors = new HashSet<MirrorReflection>();
    // What each reflected ray actually hits. A miss stays null, so a wide cone
    // cannot build a shadow bridge the beam itself does not point at.
    readonly Dictionary<MirrorReflection, Collider> bounceHit = new Dictionary<MirrorReflection, Collider>();
    Collider sourceHit;
    float beamAlpha;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    void Awake()
    {
        sourceLight = ResolveSpotLight();
        if (sourceLight == null || sourceLight.type != LightType.Spot)
        {
            enabled = false;
            return;
        }

        Instance = this;
        EnsureLine();
    }

    void OnEnable()
    {
        if (sourceLight != null && sourceLight.type == LightType.Spot)
            Instance = this;
    }

    Light ResolveSpotLight()
    {
        PointLightController controller = GetComponent<PointLightController>();
        if (controller != null && controller.spotLight != null && controller.spotLight.type == LightType.Spot)
            return controller.spotLight;

        Light own = GetComponent<Light>();
        if (own != null && own.type == LightType.Spot)
            return own;

        return null;
    }

    void OnDisable()
    {
        if (Instance == this)
            Instance = null;
        if (line != null)
            line.enabled = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        if (lineMaterial != null)
            Destroy(lineMaterial);
    }

    void LateUpdate()
    {
        bool sourceOn = sourceLight != null && sourceLight.enabled && sourceLight.intensity > 0.01f;
        if (!sourceOn)
        {
            points.Clear();
            litMirrors.Clear();
            bounceHit.Clear();
            sourceHit = null;
            DisableAllMirrors();
        }
        else
        {
            TracePath();
            SyncMirrors();
        }

        // The line exists only while the cone is actually on a mirror. Turning
        // away freezes that path and fades it, instead of swinging it with the character.
        bool aimedAtMirror = sourceOn && litMirrors.Count > 0;
        if (aimedAtMirror)
        {
            drawnPoints.Clear();
            drawnPoints.AddRange(points);
        }

        float target = aimedAtMirror ? 1f : 0f;
        beamAlpha = Mathf.MoveTowards(beamAlpha, target, Time.deltaTime / Mathf.Max(0.01f, fadeDuration));
        DrawPath();
    }

    /// <summary>
    /// While the cone is on a mirror, a light may build a shadow bridge only
    /// when the beam ray from that light hits the shadow object. Direct cone
    /// shadows stay unchanged until a mirror is involved.
    /// </summary>
    public bool AllowsShadow(Light light, GameObject caster)
    {
        if (litMirrors.Count == 0)
            return true;
        if (light == null || caster == null)
            return false;

        if (light == sourceLight)
            return HitsCaster(sourceHit, caster);

        foreach (KeyValuePair<MirrorReflection, Collider> pair in bounceHit)
        {
            if (pair.Key != null && pair.Key.ReflectionLight == light)
                return HitsCaster(pair.Value, caster);
        }

        return false;
    }

    static bool HitsCaster(Collider hit, GameObject caster)
    {
        if (hit == null || caster == null)
            return false;

        Transform hitTransform = hit.transform;
        Transform casterTransform = caster.transform;
        if (hitTransform == casterTransform
            || hitTransform.IsChildOf(casterTransform)
            || casterTransform.IsChildOf(hitTransform))
            return true;

        Rigidbody body = hit.attachedRigidbody;
        return body != null && body.gameObject == caster;
    }

    void EnsureLine()
    {
        line = GetComponent<LineRenderer>();
        if (line == null)
            line = gameObject.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Custom/LightPathBeam");
        lineMaterial = shader != null
            ? new Material(shader) { name = "Light Path Beam" }
            : new Material(Shader.Find("Sprites/Default")) { name = "Light Path Beam Fallback" };

        line.sharedMaterial = lineMaterial;
        line.useWorldSpace = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = LightProbeUsage.Off;
        line.reflectionProbeUsage = ReflectionProbeUsage.Off;
        line.textureMode = LineTextureMode.Stretch;
        line.alignment = LineAlignment.View;
        line.numCapVertices = 4;
        line.numCornerVertices = 3;
        line.positionCount = 0;
        line.widthMultiplier = 1f;
    }

    void TracePath()
    {
        points.Clear();
        litMirrors.Clear();
        bounceHit.Clear();
        sourceHit = null;

        Vector3 origin = sourceLight.transform.position;
        Vector3 direction = sourceLight.transform.forward.normalized;
        float remaining = sourceLight.range;
        float coneAngle = sourceLight.spotAngle;
        Transform ignoreRoot = sourceLight.transform.root;
        Light incomingLight = sourceLight;
        MirrorReflection fromMirror = null;

        points.Add(origin);

        for (int bounce = 0; bounce <= maxBounces && remaining > 0.05f; bounce++)
        {
            // The centre ray can slip past a mirror that is still inside the cone.
            // Touching the mirror at all — just reaching it, or covering it — reflects.
            bool hitMirror = TryFindMirrorInCone(origin, direction, remaining, coneAngle, ignoreRoot, fromMirror,
                out MirrorReflection mirror, out Vector3 contact);

            if (hitMirror)
            {
                points.Add(contact);
                Collider mirrorCollider = mirror.GetComponent<Collider>();
                if (fromMirror == null)
                    sourceHit = mirrorCollider;
                else
                    bounceHit[fromMirror] = mirrorCollider;

                direction = Vector3.Reflect(direction, mirror.GetFaceNormal()).normalized;
                origin = contact + direction * 0.04f;
                remaining = mirror.spotRange;
                coneAngle = mirror.spotAngle;
                ignoreRoot = mirror.transform;
                litMirrors.Add(mirror);
                bounceHit[mirror] = null;
                mirror.ApplyIncoming(incomingLight, direction, contact);
                if (mirror.ReflectionLight != null && mirror.ReflectionLight.enabled)
                    incomingLight = mirror.ReflectionLight;
                else
                    break;
                fromMirror = mirror;
                continue;
            }

            // This cone misses every mirror. A reflected beam still ends on
            // whatever its centre ray hits, so shadow bridges stay tied to the beam.
            if (fromMirror != null && Cast(origin, direction, remaining, ignoreRoot, out RaycastHit hit))
            {
                points.Add(hit.point);
                bounceHit[fromMirror] = hit.collider;
            }
            else if (fromMirror != null)
            {
                points.Add(origin + direction * remaining);
            }
            break;
        }
    }

    bool TryFindMirrorInCone(Vector3 origin, Vector3 direction, float range, float coneAngle, Transform ignoreRoot,
        MirrorReflection ignoreMirror, out MirrorReflection best, out Vector3 contact)
    {
        best = null;
        contact = default;
        float bestDist = float.MaxValue;

        foreach (MirrorReflection mirror in MirrorReflection.All)
        {
            if (mirror == null || mirror == ignoreMirror)
                continue;
            if (!mirror.TryGetConeContact(origin, direction, range, coneAngle, out Vector3 point))
                continue;

            float dist = Vector3.Distance(origin, point);
            if (dist >= bestDist)
                continue;
            if (!LineClear(origin, point, ignoreRoot, mirror))
                continue;

            bestDist = dist;
            best = mirror;
            contact = point;
        }

        return best != null;
    }

    bool LineClear(Vector3 origin, Vector3 contact, Transform ignoreRoot, MirrorReflection mirror)
    {
        Vector3 toContact = contact - origin;
        float dist = toContact.magnitude;
        if (dist <= 0.08f)
            return true;

        if (!Cast(origin, toContact / dist, dist - 0.05f, ignoreRoot, out RaycastHit hit))
            return true;

        return hit.collider.GetComponentInParent<MirrorReflection>() == mirror;
    }

    bool Cast(Vector3 origin, Vector3 direction, float range, Transform ignoreRoot, out RaycastHit closest)
    {
        closest = default;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, range, hitMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.transform;
            if (hitTransform == ignoreRoot || hitTransform.IsChildOf(ignoreRoot))
                continue;
            if (hitTransform.CompareTag("Player"))
                continue;
            // The generated bridge sits on the ground under the beam. It is not
            // the shadow object, and hitting it would turn the bridge off again.
            if (hitTransform.name == "ShadowPlatformMesh")
                continue;
            if (sourceLight != null &&
                (hitTransform == sourceLight.transform || hitTransform.IsChildOf(sourceLight.transform)))
                continue;
            if (hit.distance < 0.02f || hit.distance >= best)
                continue;

            best = hit.distance;
            closest = hit;
            found = true;
        }

        return found;
    }

    void DrawPath()
    {
        if (line == null)
            return;

        if (drawnPoints.Count < 2 || beamAlpha <= 0.001f)
        {
            line.enabled = false;
            if (beamAlpha <= 0.001f)
                drawnPoints.Clear();
            return;
        }

        line.enabled = true;
        line.startWidth = beamWidth;
        line.endWidth = beamWidth * 0.55f;
        // Vertex colour carries the fade. The shader multiplies it once, so the
        // line eases out over fadeDuration instead of popping.
        line.startColor = new Color(beamAlpha, beamAlpha, beamAlpha, 1f);
        line.endColor = new Color(beamAlpha, beamAlpha, beamAlpha, 0.45f);
        line.positionCount = drawnPoints.Count;
        for (int i = 0; i < drawnPoints.Count; i++)
            line.SetPosition(i, drawnPoints[i]);

        if (lineMaterial != null)
        {
            if (lineMaterial.HasProperty(ColorId))
                lineMaterial.SetColor(ColorId, beamColor);
            if (lineMaterial.HasProperty(IntensityId))
                lineMaterial.SetFloat(IntensityId, beamIntensity);
            lineMaterial.color = beamColor;
        }
    }

    void SyncMirrors()
    {
        foreach (MirrorReflection mirror in MirrorReflection.All)
        {
            if (mirror == null)
                continue;
            if (!litMirrors.Contains(mirror))
                mirror.DisableReflection();
        }
    }

    void DisableAllMirrors()
    {
        foreach (MirrorReflection mirror in MirrorReflection.All)
        {
            if (mirror != null)
                mirror.DisableReflection();
        }
    }
}
