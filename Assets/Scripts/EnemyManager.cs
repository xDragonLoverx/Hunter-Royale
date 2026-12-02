using System.Collections;
using System.Collections.Generic;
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
        foreach (GameObject agent in Agents)
        {
            float distanceToPlayer = Vector3.Distance(agent.transform.position, PlayerPos);
            if (distanceToPlayer <= heatRadius)
            {
                HeatValue++;
            }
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
    void AlertAgents(GameObject deadAgent = null)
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
    void FindFarRoom()
    {
        float furthest = 0;
        Transform bestChoice = CurrentWaypoint;

        foreach (Transform t in Waypoints)
        {
            if (t != CurrentWaypoint)
            {
                if (Vector3.Distance(Player.transform.position, t.position) > furthest)
                {
                    bestChoice = t; furthest = Vector3.Distance(Player.transform.position, t.position);
                }
            }
            return bestChoice;
        }

    }

    //When the player gets too close to the weapon, find the closest agent to the weapon and bring them there
    void HerdingAuction()
    {

    }

    //Once the heat meter has maxed out, find the two closest agents and send them to patrol elsewhere
    void HeatAuction()
    {
        GameObject closestAgent = null;
        GameObject secondClosestAgent = null;

        float highestBid;
        float secondHighestBid;

        for each agent in Agents
        {
            float distanceToPlayer = Vector3.Distance(agent.pos, PlayerPos)
   
            // Only agents affecting heat are bidding
            if (distanceToPlayer <= HeatRadius)
            {
                float bid = 0
                bid += HeatRadius - distanceToPlayer // closer = more points

                if (distanceToPlayer < closestBid)
                {
                    // Previous closest becomes 2nd closest
                    secondHighesttBid = HighestBid
                    secondClosestAgent = closestAgent

                    // Assigning closest agent
                    highestBid = bid
                    closestAgent = agent

                else if (bid > secondHighestBid)
                {
                    secondHighestBid = bid
                    secondClosestAgent = agent
                }

                }

        }

         // Finding far rooms
        Transform firstFarRoom = FindFarRoom()

        // Finding next far room
        Transform secondFarRoom = findFarRoom()

        if (closestAgent != null)
        {
            closestAgent.SetDestination(firstFarRoom)
        }
    
        if (secondClosestAgent != null)
        {
            secondClosestAgent.SetDestination(secondFarRoom)
        }

        }

    }

    //When player acquires the weapon and begins hunting the agent, update the enemy manager’s state
    public void SetPlayerHunting(bool isHunting) 
    {
        PlayerIsHunting = isHunting;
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
