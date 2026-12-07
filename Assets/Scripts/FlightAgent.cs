using UnityEngine;
using UnityEngine.SceneManagement;

/*
TODO:
Update movement code so that agent doesn't get stuck
make sure that agent works
*/
public enum Behavior{Hunted, Hunting, Wandering}

public class FlightAgent : MonoBehaviour, IAgent
{
    [Header("Agent Behavior")]
    [SerializeField] Behavior behavior;

    [Header("Agent Movement")]
    [SerializeField] float speed;
    [SerializeField] float detectionRange;
    [SerializeField] float lookAheadDistance = 2f;
    [SerializeField] float agentRadius = 0.4f;
    [SerializeField] float turnSpeed = 5f;
    [SerializeField] LayerMask wallLayer;
    float distance;
    Rigidbody rb;

    
    Vector3 destination;
    [Header("Player Detection")]
    [SerializeField] GameObject player;
    [SerializeField] Transform playerTransform;
    [Header("Agent Cooldowns and Checks")]
    [SerializeField] float leapStrength;
    [SerializeField] float restCDTime;
     [SerializeField] GameObject GameManager;
    public bool DoesPlayerHaveWeapon;
    float restingTime;
    bool isResting;
    bool foundHidingSpot;

    // Progress: Should be good
    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    // Progress: Should be good
    void Update()   
    {
        if(!isResting) RunBehaviors();
        if (isResting)
        {
            restingTime += Time.deltaTime;
            if(restingTime >= restCDTime)
            {
                ToggleRest();
            }
        }
        if (Vector3.Distance(transform.position, playerTransform.position) <= 1.6f && !DoesPlayerHaveWeapon)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    //Progress: Should be good, may need to figure out if Idle is needed
    void RunBehaviors()
    {
        switch (behavior){
            case Behavior.Hunted:
                Hunted();
                break;
            case Behavior.Hunting:
                Hunting();
                break;
            case Behavior.Wandering:
                Wandering();
                break;
        }
    }

    //Progress: Done
    void Hunted()
    {
        if (!foundHidingSpot)
        {
            destination = findHidingSpot(transform.position);
        }
        MoveToDestination(destination);
        distance = Vector3.Distance(transform.position, destination);
        if(distance <= 2f)
        {
            Debug.Log("Reached Distance");
            ToggleRest();
            foundHidingSpot = false;
            behavior = Behavior.Wandering;
        }
    }

    //Progress: Done
    void Hunting()
    {
        distance = Vector3.Distance(transform.position, playerTransform.position);
        //if it gets too far from the player
        if(distance >= 50f)
        {
            ToggleBehavior(Behavior.Wandering);
        }
        else if (distance <= 1.6f)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        else if(distance <= 5f)
        {
            //perform leap attack
            Vector3 leapDirection = transform.forward * leapStrength;
            rb.AddForce(leapDirection, ForceMode.Impulse);
            //rest
            ToggleRest();
        }
        else
        {
            //keep chasing player
            destination = playerTransform.position;
            MoveToDestination(destination);
        }        
    }
    //Should be good. Basically hunted behavior but always searching for player.
    //Hopefully should make it look like it is wandering around the map
    void Wandering()
    {
        SearchPlayer();
        if (!foundHidingSpot)
        {
            destination = findHidingSpot(transform.position);
            MoveToDestination(destination);
        }
        MoveToDestination(destination);
        distance = Vector3.Distance(transform.position, destination);
        if (Vector3.Distance(transform.position, playerTransform.position) <= 1.6f && !DoesPlayerHaveWeapon)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        if(distance <= 5f)
        {
            //Debug.Log("Reached Distance");
            ToggleRest();
            foundHidingSpot = false;
        }
    }

    //Progress: Done
    void ToggleRest()
    {
        Debug.Log("Flight agent is resting");
        if (!isResting)
        {
            rb.linearVelocity = Vector3.zero;
            restingTime = 0;
            isResting = true;
        }
        else
        {
            isResting = false;
        }
    }

    //Progress: Done. Should be good for a prototype
    Vector3 findHidingSpot(Vector3 position)
    {
        //initial best position is where agent currently is
        Vector3 bestPos = position;
        float furthestDistance = 0f;
        float searchSize = 10f;

        Vector3[] directions =
        {
            Vector3.forward,
            Vector3.back,
            Vector3.left,
            Vector3.right,
            new Vector3(1, 0, 1).normalized,
            new Vector3(-1, 0, 1).normalized,
            new Vector3(1, 0, -1).normalized,
            new Vector3(-1, 0, -1).normalized
        };

        for(int i = 1; i <= 10; i++)
        {
            //find new destination that goes further and further if possible
            foreach(Vector3 direction in directions)
            {
                Vector3 candidate = position + direction * (i * searchSize);
                RaycastHit hit;

                float pathDistance = 0f;
                //start at candidate, aim down, checks if it is hitting ground, then uses position for something idk
                if (Physics.Raycast(candidate, Vector3.down, out hit, 4f))
                {
                    //Debug.Log("Tried to raycast: " + hit.point);
                    
                    if (!hit.collider.CompareTag("Ground"))
                    {
                        continue;
                    }
                    else
                    {
                        //Debug.Log("Hit ground: " + hit.point);
                        candidate = hit.point;
                        pathDistance = Vector3.Distance(transform.position, candidate);
                    }
                }
                

                if (pathDistance > furthestDistance)
                {
                    furthestDistance = pathDistance;
                    bestPos = candidate;
                }
            }
        }
        Debug.Log("Best Postition: " + bestPos);
        foundHidingSpot = true;
        return bestPos;
    }

    //Progress: Working, but not perfect. Will get stuck on walls, but for a prototype it should be ok. Will need to revise later
    void MoveToDestination(Vector3 destination)
    {
        Vector3 targetDir = destination - transform.position;
        targetDir.y = 0f;

        if (targetDir.sqrMagnitude < 0.01f)
            return;

        targetDir.Normalize();

        Vector3 origin = transform.position + Vector3.up * 0.5f;

        float[] angles =
        {
            0f, -30f, 30f, -60f, 60f,
            -90f, 90f, -135f, 135f, 180f
        };

        Vector3 bestDirection = Vector3.zero;
        float bestScore = float.NegativeInfinity;

        foreach (float angle in angles)
        {
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * targetDir;

            bool blocked = Physics.SphereCast(origin, agentRadius, direction, out RaycastHit hit, lookAheadDistance, wallLayer);

            Debug.DrawRay(
                origin,
                direction * lookAheadDistance,
                blocked ? Color.red : Color.green
            );

            if (blocked)
                continue;

            // How much closer would this direction bring us?
            Vector3 possiblePosition =
                transform.position + direction * speed * Time.deltaTime;

            float currentDistance =
                Vector3.Distance(transform.position, destination);

            float newDistance =
                Vector3.Distance(possiblePosition, destination);

            float score = currentDistance - newDistance;

            // Small preference for continuing in the current direction
            score += Vector3.Dot(transform.forward, direction) * 0.2f;

            // Small randomness to prevent repetitive movement patterns
            score += Random.Range(0f, 0.05f);

            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = direction;
            }
        }

        if (bestDirection == Vector3.zero)
        {
            // No available direction: stop and let recovery handle it
            return;
        }

        Quaternion targetRotation =
            Quaternion.LookRotation(bestDirection, Vector3.up);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );

        transform.position += bestDirection * speed * Time.deltaTime;
    }
  
    //Progress: Should be done. Will want to make sure the bool value changes
    void SearchPlayer()
    {
        distance = Vector3.Distance(transform.position, playerTransform.position);
        if(distance > detectionRange)
        {
            return;
        }

        Vector3 directionToPlayer = (playerTransform.position - transform.position).normalized;

        RaycastHit hit;
        Debug.DrawRay(transform.position, directionToPlayer * detectionRange, Color.red, 0.1f);
        if (Physics.SphereCast(transform.position, agentRadius, directionToPlayer, out hit, detectionRange))
        {
            
            if (hit.collider.gameObject.layer == player.layer)
            {
                Debug.Log("Hit");
                if (!DoesPlayerHaveWeapon)
                {
                    Debug.Log("Flight Agent changing to Hunting");
                    ToggleBehavior(Behavior.Hunting);
                }
                else
                {
                    Debug.Log("Flight Agent changing to Hunted");
                    ToggleBehavior(Behavior.Hunted);
                }
            }
        }
    }
    
    //Progress: Done. This can be used for the player script to change behaviors for this agent
    public void ToggleBehavior(Behavior newBehavior)
    {
        behavior = newBehavior;
    }
    public void SetDestination(Vector3 targetPositon)
    {
        destination = targetPositon;
        MoveToDestination(destination);
    }
    public void SetSpeedMultiplier(float multiplier)
    {
        speed *= multiplier;
    }
    public void StartHunting()
    {
        ToggleBehavior(Behavior.Hunting);
    }
    public void Die()
    {
        if (!gameObject.scene.isLoaded) return;

        if (GameManager != null)
        {
            GameManager.GetComponent<EnemyManager>().AlertAgents(this.gameObject);
        }
        Destroy(gameObject);
    }

    
}
