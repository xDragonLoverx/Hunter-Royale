using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    Vector3 PlayerPos;
    Vector3 WeaponPos;
    LinkedList<GameObject> Agents;
    bool PlayerIsHunting = false;

    [SerializeField] float heatRadius;
    [SerializeField] int HeatCap;
    int HeatValue = 0;
    [SerializeField] float HeatCooldown;
    bool CanHeatAuction = false;

    float Player_WeaponDist;
    [SerializeField] float HerdingDist;
    [SerializeField] float HerdingCooldown;
    bool CanHerdAuction = false;
    [SerializeField] GameObject[] Waypoints;
    [SerializeField] LayerMask SightLayer;

    [SerializeField] private Transform playerTransform;
    [SerializeField] private GameObject[] startingAgents;

    void Update()
    {
        if (!PlayerIsHunting)
        {
            Player_WeaponDist = Vector3.Distance(PlayerPos, WeaponPos);
            if (Player_WeaponDist <= HerdingDist && CanHerdAuction)
            {
                CanHerdAuction = false;
                HerdingAuction();
                StartCoroutine(HerdAuctionCooldown());
            }
            if (HeatValue >= HeatCap && CanHeatAuction)
            {
                CanHeatAuction = false;
                HeatAuction();
                StartCoroutine(HeatAuctionCooldown());
            }
        }
    }
    private void FixedUpdate()
    {
        if (CanHeatAuction && !PlayerIsHunting)
        {
            CheckRadius(); //Checkradius placed in FixedUpdate so that the heat meter will not build build up at different rates depending on computer performance
        }
    }

    //Check how many agents are within a certain radius of the player, incrementing the heat meter for each;
    //if those agents also have line of sight, increment the meter more
    void CheckRadius()
    {
        // Reset heat values so it doesn't keep adding
        HeatValue = 0;

        foreach (GameObject agent in Agents)
        {
            if (agent == null) // Skips over any agent that may not be existing anymore
            {
                continue;
            }

            // calculation
            float distanceToPlayer = Vector3.Distance(agent.transform.position, PlayerPos);

            if (distanceToPlayer <= heatRadius)
            {
                HeatValue++;
            }


            // Line of Sight
            if (Physics.Raycast(agent.transform.position, Vector3.Normalize(PlayerPos - agent.transform.position), out RaycastHit hit, heatRadius, SightLayer))
            {
                if (hit.collider.gameObject.layer == 10)
                {
                    HeatValue++;
                }
            }
        }
    }

    //Alert remaining agents when one has died, change their characteristics depending on how many are alive
    //Flight agent is coded differently, action needs to be used
    //Using IAgent interface so i can call the agents uniformly without having to mess with yalls agents scripts
    public void AlertAgents(GameObject deadAgent = null)
    {
        if (deadAgent != null && Agents.Contains(deadAgent))
        {
            Agents.Remove(deadAgent);
        }
        if (Agents.Count == 0) return;

        // Finds a far room/waypoint away from the player and scatter the surviving agents
        Transform farRoom = FindFarRoom();
        Vector3 targetPos = farRoom != null ? farRoom.position : transform.position;

        foreach (GameObject agentObj in Agents)
        {
            if (agentObj.TryGetComponent<IAgent>(out var agent))
            {
                agent.SetDestination(targetPos);
            }
        }

        if (Agents.Count == 1)
        {
            // Last agent alive enters Hunting mode
            GameObject lastAgentObj = Agents.Last.Value;
            if (lastAgentObj != null && lastAgentObj.TryGetComponent<IAgent>(out var lastAgent))
            {
                lastAgent.StartHunting();
            }
        }
        else if (Agents.Count == 3)
        {
            // boost everyone's agents movement speed by 25%
            foreach (GameObject agentObj in Agents)
            {
                if (agentObj.TryGetComponent<IAgent>(out var agent))
                {
                    agent.SetSpeedMultiplier(1.25f);
                }
            }
        }
    }

    // this should be in each agents die() method
    /*
    if (!gameObject.scene.isLoaded) return;

    if (enemyManager != null)
    {
        enemyManager.AlertAgents(this.gameObject);
    }
    */


    // Finding furthest path from player
    Transform FindFarRoom()
    {

        // Start at 0 b/c nothing checked yet
        float furthest = 0f;

        // Find player position as ref for far room 
        Vector3 playerPos = PlayerPos;

        Transform bestChoice = null; // Actual pos info for sending agent to

        // Searching through each
        foreach (GameObject waypoint in Waypoints)
        {

            // in case a waypoint is missing? shrug
            if (waypoint == null)
            {
                continue;
            }


            // Collect transform of curr waypoint
            Transform t = waypoint.transform;

            // The distance calculation using player pos and the waypoint being compared in the foreach loop
            float distance = Vector3.Distance(playerPos, t.position);

            // comparisons and updates based on furthest and best choice against previous waypoints checked
            if (distance > furthest)
            {
                bestChoice = t;

                furthest = distance;
            }
    
        }
        // Returns farthest after cycling through list
        return bestChoice;

    }

    //When the player gets too close to the weapon, find the closest agent to the weapon and bring them there
    void HerdingAuction()
    {
        GameObject closestAgent = null;

        float highestBid = 0f;
        float ClosestDistance = float.PositiveInfinity;

        foreach (GameObject agent in Agents)
        {
            if(agent == null) continue;

            float distanceToWeapon = Vector3.Distance(agent.transform.position, WeaponPos);

            if(distanceToWeapon <= ClosestDistance)
            {
                float bid = distanceToWeapon;
                ClosestDistance = distanceToWeapon;
                if(bid > highestBid)
                {
                    highestBid = bid;
                    closestAgent = agent;
                    Debug.Log("Herding Auction chose " + agent);
                }
            }
        }

        if (closestAgent != null)
        {
            if (closestAgent.TryGetComponent<IAgent>(out var agent))
            {
                agent.SetDestination(WeaponPos);
            }
        }
    }

    //Once the heat meter has maxed out, find the two closest agents and send them to patrol elsewhere
    void HeatAuction()
    {
        GameObject closestAgent = null;
        GameObject secondClosestAgent = null;

        float highestBid = 0f;
        float secondHighestBid = 0f;

        // Iterates through each
        foreach (GameObject agent in Agents)
        {
            // Skip for agents that aren't in anymore
            if (agent == null)
            {
                continue;
            }

            // Calculation agent vs player
            float distanceToPlayer = Vector3.Distance(agent.transform.position, PlayerPos);
   

            // Only agents affecting heat are bidding
            if (distanceToPlayer <= heatRadius)
            {

                float bid = heatRadius - distanceToPlayer; // closer = more points
                
                // Seeing which has highest bid
                if (bid > highestBid)
                {
                    // Previous closest becomes 2nd closest
                    secondHighestBid = highestBid;
                    secondClosestAgent = closestAgent;

                    // Assigning closest agent
                    highestBid = bid;
                    closestAgent = agent;
                }
                else if (bid > secondHighestBid) // For 2nd highest bid
                {
                    secondHighestBid = bid;
                    secondClosestAgent = agent;
                }

            }

        }

        // Finding far rooms
        Transform firstFarRoom = FindFarRoom(); //

        // sent to highest bidder
        if (closestAgent != null && firstFarRoom != null)
        {
            if (closestAgent.TryGetComponent<IAgent>(out var agent))
            {
                agent.SetDestination(firstFarRoom.position);
            }
        }

        // Finding 2nd far room
        Transform secondFarRoom = FindFarRoom();

        if (secondClosestAgent != null && secondFarRoom != null)
        {
            if (secondClosestAgent.TryGetComponent<IAgent>(out var agent))
            {
                agent.SetDestination(secondFarRoom.position);
            }
        }

    }

    //When player acquires the weapon and begins hunting the agent, update the enemy manager�s state
    public void SetPlayerHunting(bool isHunting) 
    {
        PlayerIsHunting = isHunting;
    }
    public LinkedList<GameObject> GetAgentList()
    {
        return Agents;
    }

    //Cooldown between when the heat auction can be called again
    private IEnumerator HeatAuctionCooldown()
    {
        yield return new WaitForSeconds(HeatCooldown);
        CanHeatAuction = true;
    }
    //Cooldown between when the heat auction can be called again
    private IEnumerator HerdAuctionCooldown()
    {
        yield return new WaitForSeconds(HerdingCooldown);
        CanHerdAuction = true;
    }

}
