using System;
using UnityEngine;
public interface IAgent
{
    void SetDestination(Vector3 targetPosition);
    void SetSpeedMultiplier(float multiplier);
    void StartHunting();
    void Die();
}
