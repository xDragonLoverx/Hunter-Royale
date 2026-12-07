using System;
using UnityEngine;
public interface IAgent
{
    event Action<GameObject> OnDied;
    void SetDestination(Vector3 targetPosition);
    void SetSpeedMultiplier(float multiplier);
    void StartHunting();
}
