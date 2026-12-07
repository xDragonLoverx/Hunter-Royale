using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class FightAgent : MonoBehaviour
{
    //  --ACTIONS--

    Action<Transform> onAlertAgent;
    Action onBecomeHunted;

    //  --CLASS ENUMS--

    enum FightAgentBehavior
    {
        Roaming,
        Investigating,
        Chasing,
        Fleeing,
        DestroyingObstacle
    }

    //  --COMPONENTS--

    [SerializeField] LayerMask playerLayerMask;
    [SerializeField] LayerMask destructibleObstacleLayerMask;

    Transform player;
    List<Vector3> pointsOfInterest = new List<Vector3>();
    List<FightAgentNode> allNodes = new List<FightAgentNode>();
    List<FightAgentNode> currentPath = new List<FightAgentNode>();

    //  --VALUES--

    const float MOVESPEED = 5f;
    const float ROTATESPEED = 10f;
    const float MINIDLETIME = 3f;
    const float MAXIDLETIME = 5f;
    const float MAXFLEEDISTANCE = 1000f;
    const float HEARINGCOOLDOWN = 5f;
    const float ATTACKCOOLDOWN = 1f;

    bool isInHuntingMode = true;
    bool canSeePlayer;
    bool canListenForNoise = true;
    bool canAttack = true;
    FightAgentBehavior currentBehavior;
    Transform placeToLookAt;

    //  --GETTERS--

    public Action<Transform> OnAlertAgent { get { return onAlertAgent; } }
    public Action OnBecomeHunted { get { return onBecomeHunted; } }

    //  ===UNITY METHODS===

    void Awake()
    {
        player = GameObject.FindWithTag("Player").transform;
        GameObject[] nodeCollection = GameObject.FindGameObjectsWithTag("Node");
        foreach(GameObject node in nodeCollection)
        {
            if(node.TryGetComponent(out FightAgentNode nodeScript))
            {
                allNodes.Add(nodeScript);
            }
        }
    }
    void OnEnable()
    {
        onAlertAgent = AlertAgent;
        onBecomeHunted = () => isInHuntingMode = false;
    }
    void OnDisable()
    {
        onAlertAgent = null;
        onBecomeHunted = null;
    }
    void Start()
    {
        placeToLookAt = player;
    }
    void Update()
    {
        switch (currentBehavior)
        {
            case FightAgentBehavior.Roaming:
                StartCoroutine(Roam());
                break;
            case FightAgentBehavior.Investigating:
                StartCoroutine(Investigate());
                break;
            case FightAgentBehavior.Chasing:
                Chase();
                break;
            case FightAgentBehavior.Fleeing:
                Flee();
                break;
            case FightAgentBehavior.DestroyingObstacle:
                DestroyObstacle();
                break;
        }
        StartCoroutine(LookAtTarget(placeToLookAt));

        if (currentPath.Count > 0)
        {
            transform.position = Vector3.MoveTowards(transform.position, new Vector3(currentPath[0].transform.position.x, 0f, currentPath[0].transform.position.z), MOVESPEED * Time.deltaTime);
            if (Vector3.Distance(transform.position, currentPath[0].transform.position) <= 0.1f)
            {
                currentPath.RemoveAt(0);
            }
        }
        else
        {
            currentPath = CreatePath();
        }
    }

    //  ===CUSTOM METHODS===

    //  -Behavior-

    IEnumerator Roam()
    {
        if (Vector3.Distance(transform.position, targetDestination) <= 0.1f)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(MINIDLETIME, MAXIDLETIME));
            targetDestination = allNodes[UnityEngine.Random.Range(0, allNodes.Count)].transform.position;
        }
    }
    IEnumerator Investigate()
    {
        if (pointsOfInterest.Count > 0)
        {
            if (Vector3.Distance(transform.position, pointsOfInterest[0]) <= 0.1f)
            {
                pointsOfInterest.RemoveAt(0);
                yield return new WaitForSeconds(UnityEngine.Random.Range(MINIDLETIME, MAXIDLETIME));
            }
        }
        else
        {
            currentBehavior = FightAgentBehavior.Roaming;
        }
    }
    void Chase()
    {
        if (canSeePlayer)
        {
            placeToLookAt = player;
            if(canAttack && Physics.CheckSphere(transform.position, 1.5f, playerLayerMask))
            {
                StartCoroutine(Attack());
            }
        }
        else
        {
            pointsOfInterest.Insert(0, player.position);
            if(pointsOfInterest.Count > 5)
            {
                pointsOfInterest.RemoveAt(pointsOfInterest.Count - 1);
            }
            currentBehavior = FightAgentBehavior.Investigating;
        }
    }
    void Flee()
    {
        if (canSeePlayer && canAttack && Physics.CheckSphere(transform.position, 1.5f, playerLayerMask))
        {
            //targetDestination = player.position;
            StartCoroutine(Attack());
        }
        else if(Vector3.Distance(transform.position, player.position) > MAXFLEEDISTANCE)
        {
            currentBehavior = FightAgentBehavior.Roaming;
        }
    }
    void DestroyObstacle()
    {
        if (canAttack && Physics.CheckSphere(transform.position, 1.5f, destructibleObstacleLayerMask))
        {
            StartCoroutine(Attack());
        }
    }
    IEnumerator Attack()
    {
        Debug.Log("Attacka");

        canAttack = false;
        yield return new WaitForSeconds(ATTACKCOOLDOWN);
        canAttack = true;
    }

    //  -Navigation-

    List<FightAgentNode> CreatePath(FightAgentNode startNode, FightAgentNode endNode)
    {
        //  -Setup-
        foreach(FightAgentNode node in allNodes)
        {
            node.OnSetGScore?.Invoke(float.MaxValue);
            node.OnSetHScore?.Invoke(Math.Abs(Vector3.Distance(node.transform.position, endNode.transform.position)));
            node.OnSetCameFrom?.Invoke(null);
        }
        startNode.OnSetGScore?.Invoke(0f);
        List<FightAgentNode> openSet = new List<FightAgentNode>() {startNode};
        List<FightAgentNode> closedSet = new List<FightAgentNode>();
        //  -Algorithm-
        while(openSet.Count > 0)
        {
            FightAgentNode currentNode = openSet[0];
            float lowestFScore = float.MaxValue;
            for(int i = 0; i < openSet.Count; i++)
            {
                if (openSet[i].FScore < lowestFScore)
                {
                    lowestFScore = openSet[i].FScore;
                    currentNode = openSet[i];
                }
            }
            if(currentNode == endNode)
            {
                List<FightAgentNode> path = new List<FightAgentNode>() {currentNode};
                while(currentNode.CameFrom  != null)
                {
                    currentNode = currentNode.CameFrom;
                    path.Insert(0, currentNode);
                }
                return path;
            }
            openSet.Remove(currentNode);
            closedSet.Add(currentNode);
            foreach(FightAgentNode connectedNode in currentNode.ConnectedNodes)
            {
                if (closedSet.Contains(connectedNode))
                {
                    continue;
                }
                float newGScore = currentNode.GScore + Math.Abs(Vector3.Distance(connectedNode.transform.position, currentNode.transform.position));
                if (!openSet.Contains(connectedNode))
                {
                    openSet.Add(connectedNode);
                }
                else if (newGScore >= connectedNode.GScore)
                {
                    continue;
                }
                connectedNode.OnSetCameFrom?.Invoke(currentNode);
                connectedNode.OnSetGScore?.Invoke(newGScore);
                connectedNode.OnSetHScore?.Invoke(Math.Abs(Vector3.Distance(connectedNode.transform.position, endNode.transform.position)));
            }
        }

        return new List<FightAgentNode>() {startNode};
    }

    void CheckLineOfSight()
    {
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hitInfo))
        {
            if(hitInfo.transform == player)
            {
                canSeePlayer = true;
                if (isInHuntingMode)
                {
                    currentBehavior = FightAgentBehavior.Chasing;
                }
                else
                {
                    currentBehavior = FightAgentBehavior.Fleeing;
                }
            }
            else
            {
                canSeePlayer = false;
                if (hitInfo.transform.tag.Equals("Destructible Obstacle") && isInHuntingMode)
                {
                    currentBehavior = FightAgentBehavior.DestroyingObstacle;
                    placeToLookAt = hitInfo.transform;
                }
            }
        }
    }

    //  -Other-

    void AlertAgent(Transform objectOfInterest)
    {
        if (canListenForNoise && (currentBehavior == FightAgentBehavior.Roaming || currentBehavior == FightAgentBehavior.Investigating))
        {
            Debug.Log("Whoa something here");

            pointsOfInterest.Insert(0, objectOfInterest.position);
            if(pointsOfInterest.Count > 5)
            {
                pointsOfInterest.RemoveAt(pointsOfInterest.Count - 1);
            }
            currentBehavior = FightAgentBehavior.Investigating;
            StartCoroutine(HearingCooldown());
        }
    }
    IEnumerator LookAtTarget(Transform placeToLookAt)
    {
        Quaternion lookRotation = Quaternion.LookRotation(placeToLookAt.position - transform.position);
        float progress = 0f;
        while (progress < 1f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, progress);
            transform.eulerAngles = new Vector3(0f, transform.eulerAngles.y, transform.eulerAngles.z);
            progress += Time.deltaTime * ROTATESPEED;
            yield return null;
        }
        CheckLineOfSight();
    }
    IEnumerator HearingCooldown()
    {
        canListenForNoise = false;
        yield return new WaitForSeconds(HEARINGCOOLDOWN);
        canListenForNoise = true;
    }
}