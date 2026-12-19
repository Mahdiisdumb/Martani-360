using UnityEngine;
using UnityEngine.XR;
using System.Collections.Generic;
//MORE VIBE CODDING HELLL
public class EchoMovementEnhanced : MonoBehaviour
{
    [Header("Player")]
    public Rigidbody playerBody;
    public Transform cameraRig;
    [Header("Hands")]
    public Transform leftHand;
    public Transform rightHand;
    public float grabRadius = 0.3f;
    public LayerMask grabbableMask;
    [Header("Thruster Controls")]
    public float thrusterForce = 20f;
    [Header("Boost Controls")]
    public float boostForce = 100f;
    public float boostCooldown = 1f;
    public float lastBoostTime = -1f;
    [Header("Brake Controls")]
    public float brakingStrength = 10f;
    [Header("Launch Tuning")]
    public float launchMultiplier = 3f;
    public float maxLaunchSpeed = 20f;
    public bool invertLaunchDirection = true;
    public float spinMultiplier = 10f;
    [Header("Rotation Tuning")]
    public float rotationTorque = 5f;
    public InputDevice leftDevice;
    public InputDevice rightDevice;
    public bool leftGrabbing = false;
    public bool rightGrabbing = false;//should i fix the fucking two hand grab bug that sends you flying into the fucking sun?
    public Vector3 leftAnchor;
    public Vector3 rightAnchor;
    public Vector3 previousLeftPos;
    public Vector3 previousRightPos;
    public Queue<Vector3> leftVelocities = new();
    public Queue<Vector3> rightVelocities = new();
    public int velocitySampleSize = 5;
    //these privates gotta be public bro🥀
  /*  void Start()
    {
        CacheDevice(ref leftDevice, XRNode.LeftHand);
        CacheDevice(ref rightDevice, XRNode.RightHand);
    } //uhh fucking alloocate the devices to the fucking hands 🥀
  */
    void Update()
    {
        CacheDevice(ref leftDevice, XRNode.LeftHand);
        CacheDevice(ref rightDevice, XRNode.RightHand);
        //FUCKING REDUNTANT CODE BRO
        AddVelocitySample(leftVelocities, leftHand.position, ref previousLeftPos);
        AddVelocitySample(rightVelocities, rightHand.position, ref previousRightPos);
        //uhbububuhh!chchch im going retarded from this fuck ass code
        HandleGrabbing();
        //well no shit sherlock!
        ApplyPlantMovement(leftGrabbing, leftHand, leftAnchor, previousLeftPos);
        ApplyPlantMovement(rightGrabbing, rightHand, rightAnchor, previousRightPos);
        //this is code rot CODE ROT!
        HandleThrusters();
        //fuckin echo vr rip off code!!!!!!
        HandleBoost();
        HandleBrake();
        HandleRotation();
        //fucking time to add pitch and yaw now

        previousLeftPos = leftHand.position;
        previousRightPos = rightHand.position;
    }

    void CacheDevice(ref InputDevice device, XRNode node)
    {
        if (!device.isValid)
            device = InputDevices.GetDeviceAtXRNode(node);
    }
    //fucking allocation method
    bool GetGripState(XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        return device.TryGetFeatureValue(CommonUsages.gripButton, out var grip) && grip;
    }
    //grip system
    void HandleGrabbing()
    {
        bool leftGrip = GetGripState(XRNode.LeftHand);
        bool rightGrip = GetGripState(XRNode.RightHand);
        //fucking GRIP SHERLOCK!
        if (leftGrip && !leftGrabbing)
            TryPlant(leftHand, ref leftGrabbing, ref leftAnchor);//plant
        if (rightGrip && !rightGrabbing)
            TryPlant(rightHand, ref rightGrabbing, ref rightAnchor);//plant

        if (!leftGrip && leftGrabbing)
            ReleaseGrab(ref leftGrabbing, GetAverageVelocity(leftVelocities), leftHand);
        if (!rightGrip && rightGrabbing)
            ReleaseGrab(ref rightGrabbing, GetAverageVelocity(rightVelocities), rightHand);
        //time for the mahdiisdumb to code checks
        if (leftGrabbing && rightGrabbing) {
            //fucking release the grip on both!
            ReleaseGrab(ref leftGrabbing, GetAverageVelocity(leftVelocities), leftHand);
            ReleaseGrab(ref rightGrabbing, GetAverageVelocity(rightVelocities), rightHand);
            //thanks fucking autofill!
        }
    }
    void TryPlant(Transform hand, ref bool grabbingFlag, ref Vector3 anchor)
    {
        Collider[] hits = Physics.OverlapSphere(hand.position, grabRadius, grabbableMask);//colosire making me retarded
        foreach (var hit in hits)
        {
            if (hit.CompareTag("Disc")) continue; //what the fuck bro
            anchor = hit.ClosestPoint(hand.position);//uhhbububububu shireliking lick j jmjhhjkbnuiohjbhjkn i swear im going retarded from this code rot
            grabbingFlag = true;
            //GRAB THE FUCKING ANCHOR POINT AND SET THE FLAG TO TRUE
            playerBody.linearVelocity = Vector3.zero;
            playerBody.angularVelocity = Vector3.zero;
            //fucking what?? let me guess it fucking stops the player froom moving but on grab
            break;
        }
    }

    void ReleaseGrab(ref bool grabbingFlag, Vector3 handVelocity, Transform hand)
    {
        if (invertLaunchDirection)
            handVelocity = -handVelocity;

        if (handVelocity.magnitude > maxLaunchSpeed)
            handVelocity = handVelocity.normalized * maxLaunchSpeed;

        playerBody.AddForce(handVelocity * launchMultiplier, ForceMode.Impulse);

        Vector3 launchTorque/*variables my ass*/ = Vector3.Cross(hand.forward, handVelocity) * spinMultiplier;
        playerBody.AddTorque(launchTorque, ForceMode.Impulse);

        grabbingFlag = false;
        //what the fuck
    }

    void ApplyPlantMovement(bool isGrabbing, Transform hand, Vector3 anchor, Vector3 previousHandPos)
    {
        if (!isGrabbing) return;
        //what what else do you fucking do?
        Vector3 handDelta = hand.position - previousHandPos;
        playerBody.MovePosition(playerBody.position - handDelta);

        playerBody.linearVelocity = Vector3.zero;
        playerBody.angularVelocity = Vector3.zero;
        //yea bro ig
        Debug.DrawLine(hand.position, anchor, Color.yellow);//what the fuck ive never actually seen MAYBE BECAUSE I VIBECODDED IT
    }

    void HandleThrusters()
    {
        bool thrusterLeft = leftDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out var yKey) && yKey;
        bool thrusterRight = rightDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out var bKey) && bKey;

        if (thrusterLeft)
            playerBody.AddForce(leftHand.forward * thrusterForce, ForceMode.Impulse);
        if (thrusterRight)
            playerBody.AddForce(rightHand.forward * thrusterForce, ForceMode.Impulse);
    }//if hit top button gydfjighvbdfigdifjh  fucking boost and thruster code rot vibe code

    void HandleBoost()
    {
        bool boostPressed = leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out var boostClick) && boostClick;

        if (boostPressed && Time.time - lastBoostTime > boostCooldown)
        {
            Vector3 boostDir = cameraRig.forward;//yea where ever you looking at bro
            playerBody.AddForce(boostDir * boostForce, ForceMode.Impulse);
            lastBoostTime = Time.time;
        }
    }//boost is also coderotted
    void HandleBrake()
    {
        bool brakePressed = rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out var brakeClick) && brakeClick;
        if (brakePressed)
            playerBody.AddForce(-playerBody.linearVelocity * brakingStrength * Time.deltaTime, ForceMode.Acceleration);
    }
    //brake and its like in echo where you slowly stop moving
    void HandleRotation()
    {
        if (leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out var input))
        {
            playerBody.AddTorque(cameraRig.up * input.x * rotationTorque);//isnt this supposed to be right and left because it looks like y and x
            playerBody.AddTorque(cameraRig.right * -input.y * rotationTorque);
            //pitch and yaw time
            playerBody.AddTorque(cameraRig.forward * input.x * rotationTorque);
            //roll time
            playerBody.AddTorque(cameraRig.forward * -input.y * rotationTorque);

        }
    }
    //dude the rest is just code rot bro im not looking at this
    void AddVelocitySample(Queue<Vector3> queue, Vector3 currentPos, ref Vector3 previousPos)
    {
        Vector3 velocity = (currentPos - previousPos) / Time.deltaTime;
        if (queue.Count >= velocitySampleSize) queue.Dequeue();
        queue.Enqueue(velocity);
    }

    Vector3 GetAverageVelocity(Queue<Vector3> queue)
    {
        if (queue.Count == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        foreach (var v in queue) sum += v;
        return sum / queue.Count;
    }

    void OnDrawGizmosSelected()
    {
        if (leftHand)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(leftHand.position, grabRadius);
            Gizmos.DrawLine(leftHand.position, leftAnchor);
        }
        if (rightHand)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(rightHand.position, grabRadius);
            Gizmos.DrawLine(rightHand.position, rightAnchor);
        }
    }
}
//vibecode check passed