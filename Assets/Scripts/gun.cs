using UnityEngine;
using UnityEngine.XR;
using System.Collections;
using System.Collections.Generic;
using Photon.VR;

public class GunScript : MonoBehaviour
{
    public GameObject bulletPrefab;
    public Transform firePoint;
    public float fireForce = 1000f;
    public float cooldown = 0.5f;
    public string gunSyncId = "Gun_01";

    private bool canFire = true;
    private bool isOwnedLocally = true;
    private InputDevice rightHand;

    public void SetOwnership(bool localOwner)
    {
        isOwnedLocally = localOwner;
    }

    private void OnEnable()
    {
        RelayGameEvents.OnRpcReceived += HandleRpc;
    }

    private void OnDisable()
    {
        RelayGameEvents.OnRpcReceived -= HandleRpc;
    }

    void Start()
    {
        var devices = new List<InputDevice>();
        InputDevices.GetDevicesAtXRNode(XRNode.RightHand, devices);
        if (devices.Count > 0) rightHand = devices[0];
    }

    void Update()
    {
        if (!isOwnedLocally || !canFire || !rightHand.isValid) return;

        bool triggerPressed;
        if (rightHand.TryGetFeatureValue(CommonUsages.triggerButton, out triggerPressed) && triggerPressed)
        {
            RelayGameEvents.SendRpc(gunSyncId, "FireBullet", "", firePoint.position, firePoint.forward);
            StartCoroutine(FireCooldown());
        }
    }

    private void HandleRpc(string method, string senderId, RelayRpcPayload payload)
    {
        if (method != "FireBullet" || payload == null) return;
        if (payload.targetKey != gunSyncId) return;

        FireBullet(new Vector3(payload.x, payload.y, payload.z), new Vector3(payload.dx, payload.dy, payload.dz));
    }

    void FireBullet(Vector3 position, Vector3 direction)
    {
        if (bulletPrefab == null) return;
        GameObject bullet = Instantiate(bulletPrefab, position, Quaternion.LookRotation(direction));
        Rigidbody rb = bullet.GetComponent<Rigidbody>();
        rb?.AddForce(direction * fireForce);
    }

    private IEnumerator FireCooldown()
    {
        canFire = false;
        yield return new WaitForSeconds(cooldown);
        canFire = true;
    }
}
