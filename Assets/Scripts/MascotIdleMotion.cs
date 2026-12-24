using UnityEngine;

public class MascotIdleMotion : MonoBehaviour
{
    [SerializeField] private float bobAmplitude = 6f;
    [SerializeField] private float bobSpeed = 2f;
    [SerializeField] private float swayAngle = 3f;
    [SerializeField] private bool useLocalSpace = true;

    private Vector3 _basePos;
    private Quaternion _baseRot;

    private void Awake()
    {
        _basePos = useLocalSpace ? transform.localPosition : transform.position;
        _baseRot = useLocalSpace ? transform.localRotation : transform.rotation;
    }

    private void Update()
    {
        float t = Time.unscaledTime * bobSpeed;
        Vector3 offset = new Vector3(0f, Mathf.Sin(t) * bobAmplitude, 0f);
        Quaternion rotOffset = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f) * swayAngle);

        if (useLocalSpace)
        {
            transform.localPosition = _basePos + offset;
            transform.localRotation = _baseRot * rotOffset;
        }
        else
        {
            transform.position = _basePos + offset;
            transform.rotation = _baseRot * rotOffset;
        }
    }
}