using UnityEngine;

public class Projectile : MonoBehaviour
{
    [SerializeField] float Speed;
    void Start()
    {
        GetComponent<Rigidbody>().linearVelocity = transform.forward * Speed;
    }
    public void SetSpeed(float value)
    {
        Speed *= value;
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.layer == 9)
        {
            if (collision.gameObject.TryGetComponent<IAgent>(out var agent))
            {
                agent.Die();
            }
        }
        Destroy(gameObject);
    }
}
