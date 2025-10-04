using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target; // punto a mirar (por ejemplo, el GameObject con CityGenerator)
    public float radius = 30f;
    public float height = 20f;
    public float speed = 0.2f; // revoluciones por segundo -> ajusta
    public Vector3 lookOffset = Vector3.zero;

    void Start()
    {
        if (target == null)
            target = FindObjectOfType<CityGenerator>()?.transform;
    }

    void Update()
    {
        if (target == null) return;

        float angle = Time.time * speed * Mathf.PI * 2f;
        float x = Mathf.Cos(angle) * radius;
        float z = Mathf.Sin(angle) * radius;
        Vector3 pos = target.position + new Vector3(x, height, z);
        transform.position = pos;

        transform.LookAt(target.position + lookOffset);
    }
}
