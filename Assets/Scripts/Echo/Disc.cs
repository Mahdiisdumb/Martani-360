using UnityEngine;
//now this is vibe codded HELL!!
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
// public class ZeroGravityDisc : MonoBehaviour literally depercated name
public class HitBall : MonoBehaviour
{
    [Header("Physics")]
    public float hitMultiplier = 1.25f;
    public float maxSpeed = 35f;
    private Rigidbody rb;
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();//well no shit!
        rb.useGravity = false;//why because its fucking echo vr rip off😭🥀
        rb.isKinematic = false;
        rb.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic; //WELL NO SHIT!
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        //RigidbodyInterpolation.Interpolate; that has to be coderot
    }
    private void OnCollisionEnter(Collision collision)
    {
        VRPhysicsHand hand = collision.collider.GetComponent<VRPhysicsHand>(); //why is the fucking thing getting CUT OFF
        //where the fuck is VRPhysicsHand? is it attached to Some godamn namespace i dont know where???
        if (hand == null)
            return;
        //well of fucking course return nothing because what is there to do
        Vector3 hitVelocity = hand.Velocity;

        if (hitVelocity.sqrMagnitude < 0.01f)
            return;

        rb.AddForce(hitVelocity * hitMultiplier,ForceMode.Impulse); //yes add fucking force to the disc because its a fucking disc and it needs to be a fucking echo vr knockoff

        if (rb.linearVelocity.magnitude > maxSpeed)
        {
            rb.linearVelocity =rb.linearVelocity.normalized * maxSpeed; //well no shit!
        }
    }
}
//vibecode check passed