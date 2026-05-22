using UnityEngine;

public class VRSeatRecenter : MonoBehaviour
{
    public Vector3 fixedLocalPosition;
    public Quaternion fixedLocalRotation;

    void Start()
    {
        fixedLocalPosition = transform.localPosition;
        fixedLocalRotation = transform.localRotation;
    }

    void LateUpdate()
    {
        transform.localPosition = fixedLocalPosition;
        transform.localRotation = fixedLocalRotation;
    }
}
