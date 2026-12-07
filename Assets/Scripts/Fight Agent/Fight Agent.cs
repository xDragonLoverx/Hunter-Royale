using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
public class FightAgent : MonoBehaviour, IAgent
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
    List<FightAgentNode> allNodes = new List<FightAgentNode>();
    List<FightAgentNode> currentPath = new List<FightAgentNode>();

    //  --VALUES--

    const float MOVESPEED = 5f;
    const float MINIDLETIME = 3f;
    const float MAXIDLETIME = 5f;
    const float MAXFLEEDISTANCE = 25f;
    const float HEARINGCOOLDOWN = 5f;
    const float ATTACKCOOLDOWN = 1f;
    const float REPATHCOOLDOWN = 2f;

    FightAgentBehavior currentBehavior;
    float speedModifier = 1f;
    bool isInHuntingMode = true;
    bool canSeePlayer;
    bool canListenForNoise = true;
    bool canRepath = true;
    bool canAttack = true;
    bool shouldRotate = true;

    FightAgentNode targetDestinationNode;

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
        targetDestinationNode = allNodes[UnityEngine.Random.Range(0, allNodes.Count)];
        currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
    }
    void Update()
    {
        switch (currentBehavior)
        {
            case FightAgentBehavior.Roaming:
                StartCoroutine(Roam());
                break;
            case FightAgentBehavior.Investigating:
                Investigate();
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
        if (currentPath.Count > 0)
        {
            if (shouldRotate)
            {
                transform.LookAt(currentPath[0].transform);
            }
            transform.position = Vector3.MoveTowards(transform.position, new Vector3(currentPath[0].transform.position.x, currentPath[0].transform.position.y, currentPath[0].transform.position.z), MOVESPEED * speedModifier * Time.deltaTime);
            if (Vector3.Distance(transform.position, currentPath[0].transform.position) <= 0.1f)
            {
                currentPath.RemoveAt(0);
            }
        }
        CheckLineOfSight();
    }

    //  ===INTERFACE METHODS==

    public void Die()
    {
        EnemyManager enemyManager = FindAnyObjectByType<EnemyManager>();
        if(enemyManager != null)
        {
            enemyManager.AlertAgents(this.gameObject);
        }
        StopAllCoroutines();
        onAlertAgent = null;
        onBecomeHunted = null;
        Destroy(gameObject);
    }
    public void StartHunting()
    {
        onBecomeHunted?.Invoke();
    }
    public void SetDestination(Vector3 destination)
    {
        StopCoroutine(Roam());
        currentBehavior = FightAgentBehavior.Investigating;
        shouldRotate = false;
        targetDestinationNode = GetClosestNode(destination);
        currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
        shouldRotate = true;
    }
    public void SetSpeedMultiplier(float value)
    {
        speedModifier = value;
    }

    //  ===CUSTOM METHODS===

    //  -Behavior-

    IEnumerator Roam()
    {
        if (Vector3.Distance(transform.position, targetDestinationNode.transform.position) <= 0.1f)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(MINIDLETIME, MAXIDLETIME));
            if (canRepath)
            {
                shouldRotate = false;
                targetDestinationNode = allNodes[UnityEngine.Random.Range(0, allNodes.Count)];
                currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
                shouldRotate = true;
            }
        }
    }
    void Investigate()
    {
        StopCoroutine(Roam());
        if (Vector3.Distance(transform.position, targetDestinationNode.transform.position) <= 0.1f)
        {
            if (isInHuntingMode)
            {
                currentBehavior = FightAgentBehavior.Roaming;
            }
            else
            {
                currentBehavior = FightAgentBehavior.Fleeing;
            }
        }

    }
    void Chase()
    {
        StopCoroutine(Roam());
        if (canRepath)
        {
            shouldRotate = false;
            targetDestinationNode = GetClosestNode(player.position);
            currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
            shouldRotate = true;
            StartCoroutine(RepathingCooldown());
        }
        if (canSeePlayer)
        {
            if(canAttack && Physics.CheckSphere(transform.position, 1.5f, playerLayerMask))
            {
                StartCoroutine(Attack());
            }
        }
        else
        {
            currentBehavior = FightAgentBehavior.Investigating;
        }
    }
    void Flee()
    {
        if (canAttack && Physics.CheckSphere(transform.position, 1.5f, playerLayerMask))
        {
            if (canRepath)
            {
                shouldRotate = false;
                targetDestinationNode = GetClosestNode(player.position);
                currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
                shouldRotate = true;
                StartCoroutine(RepathingCooldown());
            }
            StartCoroutine(Attack());
        }
        else if(Math.Abs(Vector3.Distance(transform.position, player.position)) >= MAXFLEEDISTANCE)
        {
            currentBehavior = FightAgentBehavior.Roaming;
        }
        else
        {
            if (canRepath)
            {
                shouldRotate = false;
                targetDestinationNode = GetFurthestNode(player.position);
                currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
                shouldRotate = true;
                StartCoroutine(RepathingCooldown());
            }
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
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        canAttack = false;
        yield return new WaitForSeconds(ATTACKCOOLDOWN);
        canAttack = true;
    }

    //  -Navigation-

    FightAgentNode GetClosestNode(Vector3 targetDestination)
    {
        FightAgentNode closestNode = null;
        float shortestDistance = float.MaxValue;
        foreach(FightAgentNode node in allNodes)
        {
            float distanceToCompare = Math.Abs(Vector3.Distance(targetDestination, node.transform.position));
            if(distanceToCompare < shortestDistance)
            {
                shortestDistance = distanceToCompare;
                closestNode = node;
            }
        }
        return closestNode;
    }
    FightAgentNode GetFurthestNode(Vector3 targetDestination)
    {
        FightAgentNode furthestNode = null;
        float furthestDistance = float.MinValue;
        foreach(FightAgentNode node in allNodes)
        {
            float distanceToCompare = Math.Abs(Vector3.Distance(targetDestination, node.transform.position));
            if(distanceToCompare > furthestDistance)
            {
                furthestDistance = distanceToCompare;
                furthestNode = node;
            }
        }
        return furthestNode;
    }
    List<FightAgentNode> CreatePath(FightAgentNode startNode, FightAgentNode endNode)
    {
        //  -Setup-
        currentPath.Clear();
        foreach (FightAgentNode node in allNodes)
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
                    shouldRotate = false;
                    targetDestinationNode = GetClosestNode(hitInfo.transform.position);
                    currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
                    shouldRotate = true;
                }
            }
        }
    }

    //  -Other-

    void AlertAgent(Transform objectOfInterest)
    {
        if (canListenForNoise && (currentBehavior == FightAgentBehavior.Roaming || currentBehavior == FightAgentBehavior.Investigating))
        {
            StopCoroutine(Roam());
            if (isInHuntingMode)
            {
                currentBehavior = FightAgentBehavior.Investigating;
                shouldRotate = false;
                targetDestinationNode = GetClosestNode(objectOfInterest.position);
                currentPath = CreatePath(startNode: GetClosestNode(transform.position), endNode: targetDestinationNode);
                shouldRotate = true;
            }
            else
            {
                currentBehavior = FightAgentBehavior.Fleeing;
            }
            StartCoroutine(HearingCooldown());
        }
    }
    IEnumerator HearingCooldown()
    {
        canListenForNoise = false;
        yield return new WaitForSeconds(HEARINGCOOLDOWN);
        canListenForNoise = true;
    }
    IEnumerator RepathingCooldown()
    {
        canRepath = false;
        yield return new WaitForSeconds(REPATHCOOLDOWN);
        canRepath = true;
    }
}