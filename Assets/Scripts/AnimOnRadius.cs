using UnityEngine;
public class AnimOnRadius : MonoBehaviour
{
    public string Tag;
    public float Radius = 5f;
    public Transform centerPoint;
    public Animator obj;
    public AnimationClip clip;
    public AnimationClip endclip;
    private bool isInsideRadius;
    void Update()
    {
        if (centerPoint == null || obj == null || clip == null)
            return;
        GameObject[] taggedObjects = GameObject.FindGameObjectsWithTag(Tag);
        bool foundObject = false;
        foreach (GameObject target in taggedObjects)
        {
            float distance = Vector3.Distance(
                centerPoint.position,
                target.transform.position
            );

            if (distance <= Radius)
            {
                foundObject = true;
                break;
            }
        }
        if (foundObject && !isInsideRadius)
        {
            obj.Play(clip.name);
        }
        if (!foundObject && isInsideRadius)
        {
            if (endclip != null)
                obj.Play(endclip.name);
        }
        isInsideRadius = foundObject;
    }
    void OnDrawGizmos()
    {
        if (centerPoint != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(centerPoint.position, Radius);
        }
    }
}