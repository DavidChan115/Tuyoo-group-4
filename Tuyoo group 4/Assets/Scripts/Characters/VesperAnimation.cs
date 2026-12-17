using UnityEngine;

/// <summary>Visuals only. Movement and light placement remain owned by the gameplay controllers.</summary>
[RequireComponent(typeof(Animator))]
public sealed class VesperAnimation : MonoBehaviour
{
    [SerializeField] private Rigidbody body;
    [SerializeField] private PointLightController lantern;

    private Animator animator;
    private bool held;
    private PlayerController player;
    private float gestureUntil;
    private int state;

    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int EmptyIdle = Animator.StringToHash("Base Layer.EmptyIdle");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int EmptyWalk = Animator.StringToHash("Base Layer.EmptyWalk");
    private static readonly int Jump = Animator.StringToHash("Base Layer.Jump");
    private static readonly int EmptyJump = Animator.StringToHash("Base Layer.EmptyJump");
    private static readonly int PutDown = Animator.StringToHash("Base Layer.Put Down");
    private static readonly int PickUp = Animator.StringToHash("Base Layer.Pick Up");
    private static readonly int MagicalReach = Animator.StringToHash("Base Layer.Magical Reach");
    private static readonly int MagicalHold = Animator.StringToHash("Base Layer.Magical Hold");
    private static readonly int EmptyMagicalReach = Animator.StringToHash("Base Layer.Empty Magical Reach");
    private static readonly int EmptyMagicalHold = Animator.StringToHash("Base Layer.Empty Magical Hold");
    private static readonly int MagicalWalk = Animator.StringToHash("Base Layer.Magical Walk");
    private static readonly int EmptyMagicalWalk = Animator.StringToHash("Base Layer.Empty Magical Walk");

    private bool weaving;
    private float weaveUntil;
    private float releaseUntil;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        player = body.GetComponent<PlayerController>();
        held = lantern.IsHeld;
    }

    private void LateUpdate()
    {
        Vector3 velocity = body.linearVelocity;
        bool moving = velocity.x * velocity.x + velocity.z * velocity.z > 0.04f;
        bool changed = held != lantern.IsHeld;
        held = lantern.IsHeld;

        // Remote pull. Walking uses the cast arm on the normal walk cycle.
        // Standing still reaches, then holds. The object stays on the ground.
        if (player.IsPushing)
        {
            if (!weaving)
                weaveUntil = Time.time + 0.8f;
            weaving = true;
            if (moving)
                Blend(held ? MagicalWalk : EmptyMagicalWalk, 0.08f);
            else
            {
                int reach = held ? MagicalReach : EmptyMagicalReach;
                int hold = held ? MagicalHold : EmptyMagicalHold;
                Blend(Time.time < weaveUntil ? reach : hold, 0.08f);
            }
            return;
        }

        if (weaving)
            releaseUntil = Time.time + 0.7f;
        weaving = false;

        // Letting go of an object lowers the casting hand. A short blend made that drop look snatched.
        float ease = Time.time < releaseUntil ? 0.65f : 0.08f;

        // The controller's ground cast still touches the floor on the launch frame.
        if (!player.IsGrounded || velocity.y > 1f)
        {
            gestureUntil = 0f;
            Blend(held ? Jump : EmptyJump, 0.08f);
        }
        else if (changed)
        {
            Blend(held ? PickUp : PutDown, ease);
            gestureUntil = Time.time + (held ? 0.58f : 0.48f);
        }
        else if (Time.time >= gestureUntil)
        {
            if (moving)
                Blend(held ? Walk : EmptyWalk, ease);
            else
                Blend(held ? Idle : EmptyIdle, ease);
        }
    }

    private void Blend(int next, float seconds)
    {
        if (next == state) return;
        state = next;
        animator.CrossFadeInFixedTime(next, seconds);
    }
}
